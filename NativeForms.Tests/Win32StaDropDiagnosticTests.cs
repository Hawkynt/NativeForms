using System.Diagnostics;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// OLE drag and drop needs a single-threaded apartment. Without <c>[STAThread]</c> on <c>Main</c> the
/// window silently fell back to <c>WM_DROPFILES</c> (Explorer drops only, no hover events); the
/// fallback now explains itself once through <see cref="Trace"/>.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class Win32StaDropDiagnosticTests {
  private sealed class Recorder : TraceListener {
    public readonly List<string> Lines = [];
    public override void Write(string? message) { }
    public override void WriteLine(string? message) {
      if (message is not null)
        this.Lines.Add(message);
    }
  }

  private static List<string> TracedWhileCreatingWindows(int windows) {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Creates real Win32 windows.");

    Win32Ole.ForgetThreadState();
    var recorder = new Recorder();
    Trace.Listeners.Add(recorder);
    try {
      for (var i = 0; i < windows; ++i)
        new WindowPeer().Dispose();
    } finally {
      Trace.Listeners.Remove(recorder);
    }

    return recorder.Lines;
  }

  [Test]
  [Apartment(ApartmentState.MTA)]
  public void An_MTA_UI_thread_explains_once_that_drag_and_drop_needs_STAThread() {
    var lines = TracedWhileCreatingWindows(2).FindAll(l => l.Contains("STAThread"));

    Assert.That(lines, Has.Count.EqualTo(1));
    Assert.That(lines[0], Does.Contain("WM_DROPFILES"));
  }

  [Test]
  [Apartment(ApartmentState.STA)]
  public void An_STA_UI_thread_traces_nothing()
      => Assert.That(TracedWhileCreatingWindows(1).FindAll(l => l.Contains("STAThread")), Is.Empty);
}
