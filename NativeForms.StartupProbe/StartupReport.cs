using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Hawkynt.NativeForms.StartupProbe;

/// <summary>
/// The startup report of PRD §4 (#277), shared by the probe and the demo's <c>--measure-startup</c>: a thin
/// owner-drawn strip docked to the form's top edge marks the first paint, and the first timer tick after it
/// writes one <see cref="Prefix"/> line of JSON and closes the form. <c>NativeForms.Benchmarks startup</c> reads
/// that line.
/// </summary>
/// <remarks>
/// The strip is docked last, so it claims its edge before any other docked child and nothing covers it: a
/// covered surface may never be asked to paint (Win32 clips siblings), and then no first paint would be seen.
/// A form that lays out its chrome by hand can still put a sibling over the strip, as the demo's menu bar
/// does; on Win32 the strip's window is therefore raised to the top of its siblings once it exists.
/// Memory is read on the tick after the paint, once the paint's own transients are behind it: the working set as it
/// is, then the managed heap after a collection, so the number is what the form holds and not when the runtime last
/// happened to collect (3673 KB against 2250 KB for the same form on the macOS runners, #705).
/// </remarks>
internal static partial class StartupReport {
  /// <summary>Starts the report line; the JSON object follows on the same line.</summary>
  public const string Prefix = "startup-report ";

  /// <summary>How long after the form loaded a first paint may take before the report gives up.</summary>
  private const int PaintTimeoutMilliseconds = 30_000;

  private static Stopwatch _sinceMain = null!;
  private static Form _form = null!;
  private static PaintSentinel _sentinel = null!;
  private static string _scenario = string.Empty;
  private static double _loadedMs = -1;
  private static double _paintMs = -1;
  private static double _sinceProcessStartMs = -1;
  private static bool _reported;

  /// <summary>0 once the report is written, 2 when no first paint was seen.</summary>
  public static int ExitCode { get; private set; } = 2;

  /// <summary>Arms the report on <paramref name="form"/>, which must not be shown yet.</summary>
  /// <param name="form">The form being measured.</param>
  /// <param name="sinceMain">The stopwatch started first thing in <c>Main</c>.</param>
  /// <param name="scenario">The name the report carries.</param>
  public static void Attach(Form form, Stopwatch sinceMain, string scenario) {
    _form = form;
    _sinceMain = sinceMain;
    _scenario = scenario;
    _sentinel = new PaintSentinel { Dock = DockStyle.Top, Height = 2 };
    form.Controls.Add(_sentinel);
    form.Load += static (_, _) => {
      _loadedMs = _sinceMain.Elapsed.TotalMilliseconds;
      if (OperatingSystem.IsWindows() && _sentinel.Handle != 0)
        SetWindowPos(_sentinel.Handle, HwndTop, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);

      var watchdog = new Timer { Interval = PaintTimeoutMilliseconds };
      watchdog.Tick += (_, _) => {
        watchdog.Stop();
        if (_reported)
          return;

        Console.Error.WriteLine($"startup-report: no first paint within {PaintTimeoutMilliseconds} ms of loading");
        _form.Close();
      };
      watchdog.Start();
    };
  }

  /// <summary>
  /// The <c>reference</c> scenario: a fixed amount of managed work without the toolkit, timed like a form's start.
  /// The harness reads how slow the machine is today from it.
  /// </summary>
  public static void Reference() {
    var random = new Random(1);
    var words = new List<string>();
    for (var i = 0; i < 60_000; ++i)
      words.Add(random.Next().ToString(System.Globalization.CultureInfo.InvariantCulture));

    words.Sort(string.CompareOrdinal);
    var counts = new Dictionary<char, int>();
    foreach (var word in words)
      foreach (var letter in word)
        counts[letter] = counts.GetValueOrDefault(letter) + 1;

    using var self = Process.GetCurrentProcess();
    var elapsed = (DateTime.Now - self.StartTime).TotalMilliseconds;
    var line = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{{\"scenario\":\"reference\",\"letters\":{counts.Count},\"startup_ms\":{elapsed:F1}}}");
    Console.Out.WriteLine(Prefix + line);
    Console.Out.Flush();
  }

  private static void FirstPaint() {
    _paintMs = _sinceMain.Elapsed.TotalMilliseconds;

    // Read here rather than at start, so the query does not sit on the path it measures.
    using var self = Process.GetCurrentProcess();
    _sinceProcessStartMs = (DateTime.Now - self.StartTime).TotalMilliseconds;

    var settle = new Timer { Interval = 1 };
    settle.Tick += (_, _) => {
      settle.Stop();
      Report();
      _form.Close();
    };
    settle.Start();
  }

  private static void Report() {
    _reported = true;
    var workingSet = Environment.WorkingSet;
    GC.Collect();
    GC.WaitForPendingFinalizers();
    var heap = GC.GetTotalMemory(forceFullCollection: true);
    using var buffer = new MemoryStream();
    using (var json = new Utf8JsonWriter(buffer)) {
      json.WriteStartObject();
      json.WriteString("scenario", _scenario);
      json.WriteString("runtime", RuntimeFeature.IsDynamicCodeSupported ? "jit" : "aot");
      json.WriteString("os", OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux");
      json.WriteNumber("processors", Environment.ProcessorCount);
      json.WriteNumber("controls", CountControls(_form) - 2);
      json.WriteNumber("startup_ms", Math.Round(_sinceProcessStartMs, 1));
      json.WriteNumber("main_to_paint_ms", Math.Round(_paintMs, 1));
      json.WriteNumber("main_to_loaded_ms", Math.Round(_loadedMs, 1));
      json.WriteNumber("working_set_kb", workingSet / 1024);
      json.WriteNumber("managed_heap_kb", heap / 1024);
      json.WriteEndObject();
    }

    Console.Out.WriteLine(Prefix + System.Text.Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length));
    Console.Out.Flush();
    ExitCode = 0;
  }

  /// <summary>Every control in the tree, the form and the sentinel included; the report subtracts both.</summary>
  private static int CountControls(Control control) {
    var count = 1;
    foreach (var child in control.Controls)
      count += CountControls(child);

    return count;
  }

  private const nint HwndTop = 0;
  private const uint SwpNoSize = 0x0001;
  private const uint SwpNoMove = 0x0002;
  private const uint SwpNoActivate = 0x0010;

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int width, int height, uint flags);

  /// <summary>The strip whose first paint is the form's.</summary>
  private sealed class PaintSentinel : OwnerDrawnControl {
    private bool _painted;

    protected override void OnPaint(PaintEventArgs e) {
      if (_painted)
        return;

      _painted = true;
      FirstPaint();
    }
  }
}
