using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// <c>nativeforms-designer --smoke [MyForm.cs]</c>: proves the app works on a real display without a
/// person in front of it. It copies the form (or, without one, creates a new form as File &gt; New does)
/// into a temporary folder, opens the copy, lets the window render, adds a button from the toolbox,
/// renders the form to a PNG through the command layer, saves, reads the saved file back, and closes.
/// The exit code says whether every step passed; the original files are never written.
/// </summary>
internal sealed class DesignerSmoke {
  /// <summary>How long the whole run may take before it counts as hung, in milliseconds.</summary>
  public const int TimeoutMilliseconds = 60_000;

  private readonly DesignerWindow _window;
  private readonly SmokePrompts _prompts;
  private readonly string? _file;
  private readonly string? _project;
  private readonly TextWriter _log;
  private readonly Timer _timer = new() { Interval = 250 };
  private readonly DateTime _deadline;
  private string _folder = "";
  private string? _added;
  private int _step;

  private DesignerSmoke(DesignerWindow window, SmokePrompts prompts, string? file, string? project, TextWriter log) {
    _window = window;
    _prompts = prompts;
    _file = file;
    _project = project;
    _log = log;
    _deadline = DateTime.UtcNow.AddMilliseconds(TimeoutMilliseconds);
  }

  /// <summary>The process exit code: 0 when every step passed, 1 otherwise (or before the run finished).</summary>
  public int ExitCode { get; private set; } = 1;

  /// <summary>Hooks the run onto a window that is about to be shown; read <see cref="ExitCode"/> after it closed.</summary>
  public static DesignerSmoke Attach(DesignerWindow window, SmokePrompts prompts, string? file, string? project, TextWriter log) {
    var smoke = new DesignerSmoke(window, prompts, file, project, log);
    smoke._timer.Tick += (_, _) => smoke.Step();
    window.Load += (_, _) => smoke._timer.Start();
    window.FormClosed += (_, _) => smoke._timer.Stop();
    return smoke;
  }

  private void Step() {
    try {
      if (DateTime.UtcNow > _deadline)
        throw new InvalidOperationException($"timed out after {TimeoutMilliseconds} ms at step {_step}");
      if (_prompts.Errors.Count > 0)
        throw new InvalidOperationException(_prompts.Errors[0]);

      switch (_step++) {
        case 0:
          this.OpenCopy();
          break;
        case 1:
          // A tick of the message loop later the window is on screen and laid out.
          this.Check(_window.SurfaceView is { Width: > 0, Height: > 0 }, "the design surface has no size");
          this.Check(_window.Toolbox.Nodes.Count > 0, "the toolbox is empty");
          this.Pass($"rendered {_window.Session!.DisplayName}: surface {_window.SurfaceView!.Width}x{_window.SurfaceView.Height}");
          // Capture the original form before the smoke test adds its own button.
          if (Environment.GetEnvironmentVariable("NATIVEFORMS_SMOKE_PNG") is { Length: > 0 } path) {
            var png = (byte[])_window.Surface!.Commands.Execute("form.render").Value!;
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            stream.Write(png);
          }
          break;
        case 2:
          _added = _window.AddFromToolbox("Button");
          this.Check(_added is not null && _window.Surface!.Scene.Contains(_added), "a toolbox button was not added");
          this.Pass($"added {_added}");
          break;
        case 3:
          // form.render through the backend's own off-screen bitmap, the path a tool host takes.
          var render = _window.Surface!.Commands.Execute("form.render");
          var (width, height, _) = ImageDecoder.DecodePng((byte[])render.Value!);
          var expected = _window.Surface.Scene.Root.Size;
          this.Check(width == expected.Width && height == expected.Height, $"form.render gave {width}x{height}, not {expected.Width}x{expected.Height}");
          this.Pass($"rendered the form to a {width}x{height} PNG");
          break;
        case 4:
          this.Check(_window.Save(), "the save failed");
          var reopened = DesignerSession.Open(_window.Session!.Paths);
          this.Check(reopened.History.Document.FindComponent(_added!) is not null, "the saved file lost the button");
          this.Check(!_window.Session.IsDirty, "the document is still dirty after the save");
          this.Pass($"saved {_window.Session.Paths.DesignerFile}");
          break;
        default:
          this.ExitCode = 0;
          _log.WriteLine("smoke: passed");
          this.Finish();
          break;
      }
    } catch (Exception e) {
      _log.WriteLine("smoke: FAILED: " + e.Message);
      this.ExitCode = 1;
      this.Finish();
    }
  }

  private void OpenCopy() {
    _folder = Path.Combine(Path.GetTempPath(), "nativeforms-designer-smoke-" + Guid.NewGuid().ToString("N")[..8]);
    Directory.CreateDirectory(_folder);
    string target;
    if (_file is null) {
      target = FormFiles.Create(new(_folder, "SmokeForm", "Smoke", "Form")).DesignerFile;
      this.Pass("created a new form");
    } else {
      var paths = DesignerPaths.Resolve(_file, _project);
      target = Path.Combine(_folder, Path.GetFileName(paths.DesignerFile));
      File.Copy(paths.DesignerFile, target);
      if (File.Exists(paths.CodeFile))
        File.Copy(paths.CodeFile, Path.Combine(_folder, Path.GetFileName(paths.CodeFile)));
      this.Pass($"copied {Path.GetFileName(paths.DesignerFile)}");
    }

    this.Check(_window.Open(target, _project), "the form did not open");
    this.Pass($"opened {target}");
  }

  private void Check(bool condition, string failure) {
    if (!condition)
      throw new InvalidOperationException(failure);
  }

  private void Pass(string step) => _log.WriteLine("smoke: " + step);

  private void Finish() {
    _timer.Stop();
    try {
      if (_folder.Length > 0 && this.ExitCode == 0)
        Directory.Delete(_folder, recursive: true);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
    }

    _window.Close();
  }
}

/// <summary>The prompts of a smoke run: nobody answers, so every question gets the answer that loses nothing, and errors are collected.</summary>
internal sealed class SmokePrompts : IDesignerPrompts {
  /// <summary>The errors the app reported.</summary>
  public List<string> Errors { get; } = [];

  /// <inheritdoc/>
  public SaveChoice AskSaveChanges(string documentName) => SaveChoice.Discard;

  /// <inheritdoc/>
  public bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts) => false;

  /// <inheritdoc/>
  public string? AskOpenFile() => null;

  /// <inheritdoc/>
  public NewFormRequest? AskNewForm(string folder, string namespaceName) => null;

  /// <inheritdoc/>
  public string? AskSaveAsFile(string current) => null;

  /// <inheritdoc/>
  public void ShowError(string message) => this.Errors.Add(message);
}
