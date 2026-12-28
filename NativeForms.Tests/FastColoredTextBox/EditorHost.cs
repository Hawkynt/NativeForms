using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.FastColoredTextBoxPort;

/// <summary>An editor realized in a window of the headless backend, with the keys and clicks a user makes.</summary>
internal sealed class EditorHost {
  public EditorHost(FastColoredTextBoxNS.FastColoredTextBox editor, HeadlessPrintSystem? printing = null) {
    this.Editor = editor;
    this.Backend = new HeadlessBackend { PrintSystem = printing };
    this.Form = new Form { Bounds = new(0, 0, 640, 480) };
    editor.Bounds = new(0, 0, 400, 200);
    this.Form.Controls.Add(editor);
    Application.Run(this.Form, this.Backend);
    editor.Focus();
    this.Canvas.RaisePaint();
  }

  public EditorHost(string text) : this(new FastColoredTextBoxNS.FastColoredTextBox { Text = text }) { }

  public FastColoredTextBoxNS.FastColoredTextBox Editor { get; }
  public HeadlessBackend Backend { get; }
  public Form Form { get; }
  public HeadlessCanvasPeer Canvas => (HeadlessCanvasPeer)this.Editor.Peer!;

  /// <summary>Types the characters as the platform reports them.</summary>
  public void Type(string text) {
    foreach (var c in text)
      this.Canvas.RaiseKeyPress(c);
  }

  public void Press(Keys key, KeyModifiers modifiers = KeyModifiers.None) {
    this.Canvas.RaiseKeyDown(key, modifiers);
    this.Canvas.RaiseKeyUp(key, modifiers);
  }

  /// <summary>Lets the timers of the delayed events fire once.</summary>
  public void Tick() {
    foreach (var timer in this.Backend.Timers.ToArray())
      if (timer.IsRunning)
        timer.FireTick();
  }

  public List<string> Paint() => this.Canvas.RaisePaint().Operations;
}
