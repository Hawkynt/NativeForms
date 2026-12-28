using System.Drawing;

namespace Hawkynt.NativeForms.Demo;

// Controls hosted in a drop-down, worked with through the system's own input queue (#1037).
internal static partial class Shoot {
  private const ushort _WinTab = 0x09, _WinReturn = 0x0D, _WinEscape = 0x1B, _WinDown = 0x28;
  private const ushort _MacReturn = 0x24, _MacTab = 0x30, _MacEscape = 0x35, _MacDown = 0x7D;

  /// <summary>How many ticks a state may take to arrive: three seconds.</summary>
  private const int _Patience = 20;

  /// <summary>
  /// Opens a drop-down with hosted controls from a text box and a completion list below it, clicks and types into
  /// both and says what arrived. At most one gesture per tick, so each is delivered by the platform's own message loop.
  /// </summary>
  public static void HostedDropDown(Form owner, Action<string> note, ref int failures) {
    if (!InjectionAvailable) {
      note("  hosted drop-down: skipped, this session delivers no input");
      return;
    }

    var failed = 0;
    using var form = new Form { Text = "NativeForms - hosted drop-down", Bounds = new(140, 140, 460, 400) };
    var editor = new TextBox { Bounds = new(20, 20, 200, 26) };
    var other = new TextBox { Bounds = new(20, 320, 200, 26) };
    form.Controls.Add(editor);
    form.Controls.Add(other);
    var deactivated = 0;
    form.Deactivate += (_, _) => ++deactivated;

    var box = new TextBox { Size = new(180, 26) };
    var clicks = 0;
    // Painted, as a stock push button does not report the focus on Windows.
    var button = new Button { Text = "Go", Bounds = new(10, 4, 80, 26), UseNativeWidget = false };
    button.Click += (_, _) => ++clicks;
    var panel = new Panel { Size = new(180, 36) };
    panel.Controls.Add(button);
    var dropDown = new ToolStripDropDown();
    dropDown.Items.Add(new ToolStripControlHost(box));
    dropDown.Items.Add(new ToolStripControlHost(panel));

    var list = new ListBox { Size = new(180, 90) };
    list.Items.AddRange(["alpha", "beta", "gamma"]);
    var completion = new ToolStripDropDown { AutoClose = false };
    completion.Items.Add(new ToolStripControlHost(list));

    var combo = new ComboBox { Size = new(180, 26), DropDownStyle = ComboBoxStyle.DropDownList };
    combo.Items.AddRange(["one", "two", "three"]);
    var tree = new TreeView { Size = new(180, 80) };
    tree.Nodes.Add("root");
    var menu = new ContextMenuStrip();
    menu.Items.Add("All");
    menu.Items.Add(new ToolStripControlHost(combo));
    menu.Items.Add(new ToolStripControlHost(tree));

    // What each gesture leads to, waited for, and the next gesture.
    (string? What, Func<bool>? Held, Action? Then)[] steps = [
      (null, null, () => {
        if (OperatingSystem.IsWindows())
          ShootInput.Activate(form.Text);
        else
          ShootInputMac.Activate();
        editor.Focus();
      }),
      (null, null, () => dropDown.Show(editor, 0, 28)),
      ("opens and leaves the keyboard in the form", () => dropDown.IsOpen && editor.Focused && !box.Focused, () => {
        deactivated = 0;
        InjectClick(Middle(box));
      }),
      ("a click focuses the hosted text box", () => box.Focused && !editor.Focused, () => InjectType('Z')),
      ("a key reaches it and not the form", () => box.Text.Length == 1 && editor.Text.Length == 0, () => Key(_WinTab, _MacTab, '\t')),
      ("Tab moves to the button on the hosted panel", () => button.Focused, () => InjectClick(Middle(button))),
      ("a click presses that button and the drop-down stays", () => clicks == 1 && dropDown.IsOpen, () => box.Size = new(260, 26)),
      ("the drop-down grows with the hosted text box", () => box.Width == 260 && dropDown.IsOpen, () => InjectClick(Middle(box))),
      ("a click brings the keyboard back to it", () => box.Focused, () => Key(_WinEscape, _MacEscape, '\u001B')),
      ("Escape closes it and the keyboard is back in the form", () => !dropDown.IsOpen && editor.Focused, null),
      ("the form counted as active all along", () => deactivated == 0, () => InjectType('X')),
      ("typing goes to the form again", () => editor.Text.Length == 1 && box.Text.Length == 1, () => dropDown.Show(editor, 0, 28)),
      (null, null, () => InjectClick(Middle(box))),
      ("it opens again", () => dropDown.IsOpen && box.Focused, () => InjectClick(Middle(other))),
      ("a press outside closes it", () => !dropDown.IsOpen, () => {
        editor.Focus();
        completion.Show(editor, 0, 28);
      }),
      (null, null, () => InjectType('A')),
      ("a completion list leaves the keyboard in the text box", () => completion.IsOpen && editor.Focused && editor.Text.EndsWith('A'),
        () => InjectClick(list.PointToScreen(new(20, 12)))),
      ("a click picks an entry of it", () => completion.IsOpen && list.SelectedIndex == 0, completion.Close),
      ("closing it leaves the keyboard in the text box", () => !completion.IsOpen && editor.Focused, () => menu.Show(editor, 0, 28)),
      (null, null, () => InjectClick(Middle(combo))),
      ("a hosted combo box opens its list over the menu", () => combo.DroppedDown && menu.IsOpen, null),
      // By keyboard: where the list opens is the platform's, below the box or over it.
      (null, null, () => Key(_WinDown, _MacDown, '\uF701')),
      (null, null, () => Key(_WinReturn, _MacReturn, '\r')),
      ("the keyboard picks an entry of that list and the menu stays", () => !combo.DroppedDown && combo.SelectedIndex >= 0 && menu.IsOpen,
        () => InjectClick(tree.PointToScreen(new(40, 10)))),
      ("a click selects a node of a hosted tree", () => tree.SelectedNode?.Text == "root" && menu.IsOpen, menu.Close),
    ];

    var step = 0;
    var waited = 0;
    var clock = new Timer { Interval = 150 };
    clock.Tick += (_, _) => {
      if (step < steps.Length) {
        var (what, held, then) = steps[step];
        var current = step;
        try {
          var holds = held?.Invoke() ?? true;
          if (!holds && ++waited < _Patience)
            return; // a loaded machine delivers late

          waited = 0;
          ++step;
          if (what is not null)
            Expect(what, holds);

          then?.Invoke();
        } catch (Exception e) {
          step = current + 1;
          Expect($"step {step} threw {e.GetType().Name}: {e.Message}", false);
        }

        return;
      }

      clock.Stop();
      form.Close();
    };
    clock.Start();
    form.ShowDialog(owner);
    clock.Stop();
    failures += failed;

    static Point Middle(Control control) => control.PointToScreen(new(control.Width / 2, control.Height / 2));

    static void Key(ushort windows, ushort mac, char character) {
      if (OperatingSystem.IsWindows())
        ShootInput.Press(windows);
      else
        ShootInputMac.Press(mac, character);
    }

    void Expect(string what, bool held) {
      note($"  hosted drop-down: {(held ? string.Empty : "FAILED: ")}{what}");
      if (held)
        return;

      ++failed;
      note($"    open {dropDown.IsOpen}/{completion.IsOpen}, focus editor {editor.Focused} box {box.Focused} button {button.Focused} list {list.Focused}, "
          + $"text \"{editor.Text}\" \"{box.Text}\", clicks {clicks}, deactivated {deactivated}, picked {list.SelectedIndex}, "
          + $"menu {menu.IsOpen} combo {combo.DroppedDown}/{combo.SelectedIndex} node {tree.SelectedNode?.Text}"
          + (OperatingSystem.IsMacOS() ? $", {ShootInputMac.Activation()}" : string.Empty));
    }
  }
}
