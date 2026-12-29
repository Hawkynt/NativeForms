using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.StartupProbe;

namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// The checks of what a native widget reports and what it holds (#1087). On macOS every widget reports through
/// objects it shares with the others, so each check works two of a kind and expects only the second to answer.
/// </summary>
internal static partial class RuntimeCheck {
  /// <summary>The most managed bytes a realized control of the mix may hold on macOS, its peer and its place in the maps included (1021 measured, 1187 before #1087).</summary>
  private const int HeldPerControl = 1100;

  private static (string Name, Action<State> Run)[] Widgets => [
    ("widgets: a button reports its own press", static s => Pair<Button>(s, static () => new() { Text = "Press" },
        static (b, hit) => b.Click += (_, _) => hit(), static b => AppKit.Send(b.Handle, "performClick:", 0))),
    ("widgets: a check box reports its own change", static s => Pair<CheckBox>(s, static () => new() { Text = "Check" },
        static (b, hit) => b.CheckedChanged += (_, _) => hit(), static b => AppKit.Send(b.Handle, "performClick:", 0))),
    ("widgets: a radio button reports its own change", static s => Pair<RadioButton>(s, static () => new() { Text = "Choose" },
        static (b, hit) => b.CheckedChanged += (_, _) => hit(), static b => AppKit.Send(b.Handle, "performClick:", 0))),
    ("widgets: a track bar reports its own value", static s => Pair<TrackBar>(s, static () => new() { TickStyle = TickStyle.None, Maximum = 10 },
        static (b, hit) => b.ValueChanged += (_, _) => hit(), static b => {
          AppKit.Send(b.Handle, "setIntegerValue:", 7);
          AppKit.Act(b.Handle, "action");
        })),
    ("widgets: a scroll bar reports its own gesture", static s => Pair<HScrollBar>(s, static () => new(),
        static (b, hit) => b.Scroll += (_, _) => hit(), static b => AppKit.Act(b.Handle, "action"))),
    ("widgets: a combo box reports its own choice", static s => Pair(s, NewCombo,
        static (b, hit) => b.SelectedIndexChanged += (_, _) => hit(), static b => {
          AppKit.Send(b.Handle, "selectItemAtIndex:", 1);
          AppKit.Act(b.Handle, "action");
        })),
    ("widgets: a combo box reports its own list opening", static s => Pair(s, NewCombo,
        static (b, hit) => b.DropDown += (_, _) => hit(), static b => AppKit.Announce("NSMenuDidBeginTrackingNotification", AppKit.Get(b.Handle, "menu")))),
    ("widgets: a combo box reports its own list closing", static s => Pair(s, NewCombo,
        static (b, hit) => b.DropDownClosed += (_, _) => hit(), static b => {
          AppKit.Announce("NSMenuDidBeginTrackingNotification", AppKit.Get(b.Handle, "menu"));
          AppKit.Announce("NSMenuDidEndTrackingNotification", AppKit.Get(b.Handle, "menu"));
        })),
    ("widgets: a list reports its own selection", static s => Pair(s, NewList,
        static (b, hit) => b.SelectedIndexChanged += (_, _) => hit(), static b => AppKit.SelectRow(AppKit.Get(b.Handle, "documentView"), 1))),
    ("widgets: a list reports its own double click", static s => Pair(s, static () => {
          var list = NewList();
          list.SelectedIndex = 1;
          return list;
        }, static (b, hit) => b.MouseDoubleClick += (_, _) => hit(), static b => AppKit.Act(AppKit.Get(b.Handle, "documentView"), "doubleAction"))),
    ("widgets: a list shows its own rows", static s => Pair(s, NewList, static (_, hit) => hit(), static b => {
      var rows = AppKit.Get(AppKit.Get(b.Handle, "documentView"), "numberOfRows");
      Expect(rows == b.Items.Count, $"{rows} rows for {b.Items.Count} items");
    }, expected: (1, 1))),
    ("widgets: a text box reports its own typing", static s => Pair<TextBox>(s, static () => new(),
        static (b, hit) => b.TextChanged += (_, _) => hit(), static b => Type(b))),
    ("widgets: a multiline text box reports its own typing", static s => Pair<TextBox>(s, static () => new() { Multiline = true },
        static (b, hit) => b.TextChanged += (_, _) => hit(), static b => Type(b))),
    ("widgets: a text box reports typing after it became multiline and back", static s => Pair<TextBox>(s, static () => new(),
        static (b, hit) => b.TextChanged += (_, _) => hit(), static b => {
          b.Multiline = true;
          Type(b);
          Expect(b.Text == "a", $"typed \"{b.Text}\" into several lines");
          b.Multiline = false;
          Type(b, "b"); // another letter: AppKit selects a field's text on focus, and the same one would change nothing
          Expect(b.Text.Contains('b'), $"typed \"{b.Text}\" into one line again");
        }, expected: (0, 2))),
    ("widgets: a disposed button's view reports nothing", static s => {
      if (!OperatingSystem.IsMacOS())
        return;

      var clicks = 0;
      var button = new Button { Bounds = new(10, 100, 120, 24) };
      button.Click += (_, _) => ++clicks;
      s.Form.Controls.Add(button);
      var view = AppKit.Get(button.Handle, "retain"); // the view outlives its control here
      AppKit.Send(view, "performClick:", 0);
      button.Dispose();
      AppKit.Send(view, "performClick:", 0);
      AppKit.Get(view, "release");
      Expect(clicks == 1, $"{clicks} clicks, one of them before the disposal");
    }),
    ("widgets: a button at a disposed one's address reports only its own press", static s => {
      if (!OperatingSystem.IsMacOS())
        return;

      var old = 0;
      var seen = new HashSet<nint>();
      var reused = false;
      for (var i = 0; i < 2000 && !reused; ++i) {
        var pool = AppKit.objc_autoreleasePoolPush(); // so that the view is freed here, not when the loop turns
        var button = new Button { Bounds = new(10, 100, 120, 24) };
        s.Form.Controls.Add(button);
        var view = button.Handle;
        if (reused = !seen.Add(view)) {
          var own = 0;
          button.Click += (_, _) => ++own;
          AppKit.Send(view, "performClick:", 0);
          Expect(own == 1 && old == 0, $"the new button reported {own} times, the old ones {old} times");
        } else
          button.Click += (_, _) => ++old;

        button.Dispose();
        Application.DoEvents();
        AppKit.Get(view, "release"); // what the peer still owns, so AppKit may use the address again
        AppKit.objc_autoreleasePoolPop(pool);
      }

      Console.WriteLine($"address reuse: {(reused ? $"after {seen.Count} buttons" : "never")}");
      Expect(reused, $"no address came back in {seen.Count} buttons");
    }),
    ("heap: a realized control holds little and leaves nothing", static s => {
      const int each = 60;
      Mixed(s, each).Dispose(); // what is made once per process
      Application.DoEvents();
      var before = ManagedHeap.LiveBytes();
      var panel = Mixed(s, each);
      Application.DoEvents();
      var held = (ManagedHeap.LiveBytes() - before) / (each * 5);
      panel.Dispose();
      Application.DoEvents();
      var left = (ManagedHeap.LiveBytes() - before) / (each * 5);
      Console.WriteLine($"heap per control: {held} bytes held, {left} left after disposal");
      Expect(!OperatingSystem.IsMacOS() || held <= HeldPerControl, $"{held} bytes held per control, {HeldPerControl} allowed");
      Expect(left <= 40, $"{left} bytes per control left after disposal");
    }),
  ];

  private static ComboBox NewCombo() {
    var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    combo.Items.Add("one");
    combo.Items.Add("two");
    return combo;
  }

  private static ListBox NewList() {
    var list = new ListBox { Height = 60 };
    list.Items.Add("one");
    list.Items.Add("two");
    return list;
  }

  private static void Type(TextBox box, string keys = "a") {
    box.Focus();
    Application.DoEvents();
    SendKeys.SendWait(keys);
  }

  private static Panel Mixed(State state, int each) {
    var panel = new Panel { Bounds = new(0, 0, 300, 200) };
    for (var i = 0; i < each; ++i) {
      panel.Controls.Add(new Button());
      panel.Controls.Add(new CheckBox());
      panel.Controls.Add(NewCombo());
      panel.Controls.Add(NewList());
      panel.Controls.Add(new TextBox());
    }

    state.Form.Controls.Add(panel);
    return panel;
  }

  /// <summary>
  /// Works the second of two realized controls through AppKit and expects <paramref name="expected"/> reports of
  /// each, <c>(0, 1)</c> by default. The widgets of the other platforms report by other means, so it returns there.
  /// </summary>
  private static void Pair<T>(State state, Func<T> create, Action<T, Action> listen, Action<T> work, (int First, int Second)? expected = null) where T : Control {
    if (!OperatingSystem.IsMacOS())
      return;

    using T first = create(), second = create();
    first.Bounds = new(10, 100, 120, Math.Max(24, first.Height));
    second.Bounds = new(150, 100, 120, Math.Max(24, second.Height));
    state.Form.Controls.Add(first);
    state.Form.Controls.Add(second);
    Application.DoEvents();
    var counts = (First: 0, Second: 0);
    listen(first, () => ++counts.First);
    listen(second, () => ++counts.Second);
    Expect(second.IsNativeWidget, "it is not a native widget");
    work(second);
    Application.DoEvents();
    Expect(counts == (expected ?? (0, 1)), $"the first reported {counts.First} times, the second {counts.Second} times");
  }

  /// <summary>The few messages that work an AppKit widget as its user would.</summary>
  private static partial class AppKit {
    private const string _ObjC = "/usr/lib/libobjc.A.dylib";

    [LibraryImport(_ObjC)]
    public static partial nint objc_autoreleasePoolPush();

    [LibraryImport(_ObjC)]
    public static partial void objc_autoreleasePoolPop(nint pool);

    [LibraryImport(_ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(_ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(_ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Message(nint receiver, nint selector);

    [LibraryImport(_ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Message(nint receiver, nint selector, nint first);

    [LibraryImport(_ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Message(nint receiver, nint selector, nint first, nint second);

    [LibraryImport(_ObjC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint Message(nint receiver, nint selector, string text);

    public static nint Get(nint receiver, string property) => Message(receiver, sel_registerName(property));

    public static void Send(nint receiver, string message, nint argument) => Message(receiver, sel_registerName(message), argument);

    /// <summary>Has a control send the action it keeps under <paramref name="action"/> to its target.</summary>
    public static void Act(nint control, string action)
        => Message(control, sel_registerName("sendAction:to:"), Get(control, action), Get(control, "target"));

    /// <summary>Selects a row the way a click does, not through the control.</summary>
    public static void SelectRow(nint table, nint row)
        => Message(table, sel_registerName("selectRowIndexes:byExtendingSelection:"), Message(objc_getClass("NSIndexSet"), sel_registerName("indexSetWithIndex:"), row), 0);

    /// <summary>Posts the notification a menu announces itself with.</summary>
    public static void Announce(string name, nint menu)
        => Message(
            Get(objc_getClass("NSNotificationCenter"), "defaultCenter"),
            sel_registerName("postNotificationName:object:"),
            Message(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), name),
            menu);
  }
}
