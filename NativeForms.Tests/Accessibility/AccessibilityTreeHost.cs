using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Demo;
using System.Diagnostics;

namespace Hawkynt.NativeForms.Tests.Accessibility;

/// <summary>
/// Shows a form on the real backend of this machine and reads its accessibility tree back through the
/// platform's assistive-technology API: AT-SPI on Linux (<see cref="AtSpiTreeReader"/>), UI Automation on
/// Windows (<see cref="UiaTreeReader"/>), NSAccessibility on macOS (the gallery's <c>--a11y-tree</c>
/// switch, <see cref="AccessibilityTree"/>, run as a child process because AppKit answers on the main
/// thread only).
/// </summary>
internal static class AccessibilityTreeHost {
  /// <summary>The snapshot suffix of this machine's platform API: <c>atspi</c>, <c>uia</c> or <c>ax</c>.</summary>
  public static string Platform
      => OperatingSystem.IsWindows() ? "uia" : OperatingSystem.IsMacOS() ? "ax" : "atspi";

  /// <summary>
  /// Why the tree cannot be read here, or <see langword="null"/> when it can. Linux needs a display and an
  /// AT-SPI bus; Windows and macOS always have their API.
  /// </summary>
  public static string? Unavailable() {
    if (OperatingSystem.IsWindows())
      return null;

    if (OperatingSystem.IsMacOS())
      return File.Exists(Path.Combine(AppContext.BaseDirectory, "Hawkynt.NativeForms.Demo.dll"))
          ? null
          : "The gallery is not beside the tests, and macOS reads its trees there.";

    if (!OperatingSystem.IsLinux())
      return "No accessibility reader for this platform.";

    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      return "No DISPLAY: the AT-SPI tree needs real GTK widgets (run under Xvfb).";

    var connection = AtSpiTreeReader.Connect(out var failure);
    AtSpiTreeReader.Disconnect(connection);
    return connection == 0 ? "AT-SPI unavailable: " + failure : null;
  }

  /// <summary>Registers this machine's backend for the in-process readers (Linux and Windows).</summary>
  public static void RegisterBackend() {
    if (OperatingSystem.IsWindows())
      BackendRegistry.Register(new Win32Backend());
    else if (OperatingSystem.IsLinux())
      BackendRegistry.Register(new GtkBackend());
  }

  /// <summary>
  /// Runs <paramref name="form"/>, lets <paramref name="prepare"/> act on it once it is shown, then reads
  /// the platform tree of every window title <paramref name="read"/> asks for, and closes the form.
  /// </summary>
  /// <param name="form">The form to show; it is closed and disposed afterwards.</param>
  /// <param name="read">Called with a session that reads the form's window tree, off the UI thread where the platform needs that.</param>
  /// <param name="prepare">Runs on the UI thread before the first read; may be null.</param>
  /// <returns>The failure, or <see langword="null"/>.</returns>
  public static string? Run(Form form, Action<Session> read, Action<Form>? prepare = null) {
    string? failure = null;
    var done = 0;
    var ticks = 0;
    var timer = new Timer { Interval = 100 };
    timer.Tick += (_, _) => {
      ++ticks;
      try {
        if (ticks == 3) {
          prepare?.Invoke(form);
          var handle = form.Peer?.NativeHandle ?? 0;
          var title = form.Text;
          var worker = new Thread(() => {
            try {
              read(new Session(() => ReadOffThread(handle, title), action => {
                form.Invoke(action);
                Thread.Sleep(300); // lets the platform publish what the action changed
              }));
            } catch (Exception exception) {
              failure = exception.ToString();
            } finally {
              Volatile.Write(ref done, 1);
            }
          }) { IsBackground = true };
          if (OperatingSystem.IsWindows())
            worker.SetApartmentState(ApartmentState.MTA);

          worker.Start();
        }

        if (ticks > 3 && Volatile.Read(ref done) == 1 || ticks > 1800) {
          if (ticks > 1800)
            failure ??= "the accessibility read did not finish within three minutes";

          timer.Stop();
          form.Close();
        }
      } catch (Exception exception) {
        failure = exception.ToString();
        timer.Stop();
        form.Close();
      }
    };

    form.Load += (_, _) => timer.Start();

    // A closed form keeps its controls subscribed to application-wide events (a theme change) until its
    // peers are torn down; left alive, they would reach widgets GTK has already destroyed in later tests.
    form.FormClosed += (_, _) => form.DisposePeerTree();
    try {
      Application.Run(form);
    } finally {
      timer.Dispose();
    }

    return failure;
  }

  private static Dictionary<string, AccessibleNode>? _macGallery;

  /// <summary>
  /// The macOS trees of the gallery, read once by starting it with <c>--a11y-tree</c>: <c>page N</c> for
  /// each page.
  /// </summary>
  public static IReadOnlyDictionary<string, AccessibleNode> MacGallery() => _macGallery ??= RunGallery([]);

  /// <summary>The macOS tree of one <see cref="AccessibilityCases"/> entry, read by its own gallery process.</summary>
  public static AccessibleNode? MacCase(string name)
      => RunGallery(["--a11y-case", name]).GetValueOrDefault("case " + name);

  /// <summary>
  /// Starts the gallery with <paramref name="arguments"/> and, each time it says a window stands, calls
  /// <paramref name="read"/> with the section's name and what reads the window's tree from outside, as VoiceOver does.
  /// </summary>
  public static void ShowOnMac(string[] arguments, Action<string, Func<AccessibleNode?>> read) {
    if (!AxTreeReader.IsTrusted()) {
      const string reason = "This process may not read the accessibility tree of others: allow it in System Settings, Privacy & Security, Accessibility.";
      if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")))
        Assert.Ignore(reason);

      Assert.Fail(reason);
    }

    var start = GalleryStart(arguments);
    start.RedirectStandardInput = true;
    using var process = Process.Start(start) ?? throw new InvalidOperationException("the gallery did not start");
    var errors = process.StandardError.ReadToEndAsync();
    using var overdue = new System.Threading.Timer(_ => process.Kill(true), null, TimeSpan.FromMinutes(3), Timeout.InfiniteTimeSpan);
    try {
      while (process.StandardOutput.ReadLine() is { } line)
        if (line.StartsWith("ready ", StringComparison.Ordinal)) {
          read(line["ready ".Length..], () => AxTreeReader.ReadWindow(process.Id));
          process.StandardInput.WriteLine();
        }

      process.WaitForExit();
      if (process.ExitCode != 0)
        throw new InvalidOperationException($"the gallery exited {process.ExitCode}:\n{errors.Result}");
    } finally {
      if (!process.HasExited)
        process.Kill(true);
    }
  }

  private static ProcessStartInfo GalleryStart(string[] arguments) {
    var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet") {
      UseShellExecute = false,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
    };
    start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Hawkynt.NativeForms.Demo.dll"));
    foreach (var argument in arguments)
      start.ArgumentList.Add(argument);

    return start;
  }

  private static Dictionary<string, AccessibleNode> RunGallery(string[] extra) {
    var directory = Path.Combine(Path.GetTempPath(), "nativeforms-a11y-" + Environment.ProcessId);
    Directory.CreateDirectory(directory);
    var file = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".txt");
    var start = GalleryStart(["--a11y-tree", file, .. extra]);

    using var process = Process.Start(start) ?? throw new InvalidOperationException("the gallery did not start");
    var output = process.StandardOutput.ReadToEndAsync();
    var errors = process.StandardError.ReadToEndAsync();
    if (!process.WaitForExit(TimeSpan.FromMinutes(3))) {
      process.Kill(true);
      throw new InvalidOperationException("the gallery's --a11y-tree run did not finish within three minutes");
    }

    var text = File.Exists(file) ? File.ReadAllText(file) : string.Empty;
    File.Delete(file);
    if (process.ExitCode != 0)
      throw new InvalidOperationException($"the gallery's --a11y-tree run exited {process.ExitCode}:\n{text}\n{output.Result}\n{errors.Result}");

    var trees = new Dictionary<string, AccessibleNode>();
    foreach (var section in ("\n" + text).Split("\n## ", StringSplitOptions.RemoveEmptyEntries)) {
      var newline = section.IndexOf('\n');
      if (newline > 0 && AccessibleNode.Parse(section[(newline + 1)..]) is { } tree)
        trees[section[..newline].Trim()] = tree;
    }

    if (trees.Count == 0)
      throw new InvalidOperationException($"the gallery's --a11y-tree run wrote no tree:\n{text}\n{output.Result}\n{errors.Result}");

    return trees;
  }

  /// <summary>What a test does while its form is shown.</summary>
  /// <param name="Read">Reads the window's tree as the platform reports it now.</param>
  /// <param name="OnUiThread">Runs an action on the form's thread and waits for it.</param>
  public sealed record Session(Func<AccessibleNode?> Read, Action<Action> OnUiThread);

  private static AccessibleNode? ReadOffThread(nint handle, string title) {
    if (OperatingSystem.IsWindows())
      return UiaTreeReader.ReadWindow(handle);

    var connection = AtSpiTreeReader.Connect(out var failure);
    if (connection == 0)
      throw new InvalidOperationException(failure);

    try {
      return AtSpiTreeReader.ReadWindow(connection, title, TimeSpan.FromSeconds(10), out failure)
          ?? throw new InvalidOperationException(failure);
    } finally {
      AtSpiTreeReader.Disconnect(connection);
    }
  }
}
