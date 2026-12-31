using System.Drawing;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// The checks of who owns a native view (#1138): each control is created, disposed and expected to leave no view
/// behind, also when it is disposed in the middle of its own event. The views are counted with weak references, which
/// the Objective-C runtime clears when the view is freed.
/// </summary>
internal static partial class RuntimeCheck {
  private const int _Each = 40;

  /// <summary>What AppKit itself may keep of a kind, such as the view under the last press.</summary>
  private const int _Kept = 1;

  private static (string Name, Func<Control> Create, Action<Control>? Change)[] Kinds => [
    ("Label", static () => new Label { Text = "x" }, null),
    ("LinkLabel", static () => new LinkLabel { Text = "x" }, null),
    ("Button", static () => new Button { Text = "x" }, null),
    ("CheckBox", static () => new CheckBox { Text = "x" }, null),
    ("RadioButton", static () => new RadioButton { Text = "x" }, null),
    ("ComboBox", NewCombo, null),
    ("ListBox", NewList, null),
    ("ProgressBar", static () => new ProgressBar { Value = 40 }, null),
    ("TrackBar", static () => new TrackBar { TickStyle = TickStyle.None }, null),
    ("HScrollBar", static () => new HScrollBar(), null),
    ("TextBox", static () => new TextBox { Text = "x", MaxLength = 9 }, null),
    ("multiline TextBox", static () => new TextBox { Multiline = true, Text = "x", MaxLength = 9 }, null),
    ("RichTextBox", static () => new RichTextBox { Text = "x" }, null),
    ("GroupBox", static () => new GroupBox { Text = "x", Controls = { new Button { Text = "y" } } }, null),
    ("Panel", static () => new Panel { Controls = { new Button { Text = "y" } } }, null),
    ("Panel in the order of its children", static () => new Panel { ChildOrder = ContainerChildOrder.WindowsForms, Controls = { new Label { Text = "y" }, new Button { Text = "z" } } }, static c => AppKit.Get(c.Handle, "accessibilityChildren")),
    ("GroupBox in the order of its children", static () => new GroupBox { ChildOrder = ContainerChildOrder.WindowsForms, Controls = { new Label { Text = "y" }, new Button { Text = "z" } } }, static c => AppKit.Get(c.Handle, "accessibilityChildren")),
    ("NumericUpDown", static () => new NumericUpDown(), null),
    ("DataGridView", static () => new DataGridView(), null),
    ("ListView", static () => new ListView(), null),
    ("TreeView", static () => new TreeView(), null),
    ("TabControl", static () => new TabControl { TabPages = { new TabPage { Text = "x" } } }, null),
    ("TextBox that turns multiline", static () => new TextBox { Text = "x" }, static c => ((TextBox)c).Multiline = true),
    ("TextBox that turns single-line", static () => new TextBox { Multiline = true }, static c => ((TextBox)c).Multiline = false),
    ("TextBox that turns into a password", static () => new TextBox { Text = "x" }, static c => ((TextBox)c).UseSystemPasswordChar = true),
    ("Button with a cursor", static () => new Button { Text = "x", Cursor = Cursors.Hand }, null),
    ("TextBox with the focus", static () => new TextBox { Text = "x" }, static c => c.Focus()),
    ("ListBox with the focus", NewList, static c => c.Focus()),
  ];

  private static (string Name, Action<State> Run)[] Views => [
    .. Kinds.Select(static kind => ($"views: none is left of a disposed {kind.Name}", (Action<State>)(s => {
      if (OperatingSystem.IsMacOS())
        CountLeft(s, kind.Create, kind.Change);
    }))),
    ("views: none is left of a closed form", static s => {
      if (!OperatingSystem.IsMacOS())
        return;

      using var views = new WeakViews();
      using (new Pool())
        for (var i = 0; i < 10; ++i) {
          var form = new Form { Bounds = new(200, 200, 200, 100), Controls = { new Button { Text = "x" }, new TextBox() } };
          form.Show();
          views.Watch(form.Handle);
          views.Watch(AppKit.Get(form.Handle, "contentView"));
          foreach (var control in form.Controls)
            views.Watch(control.Handle);
          Application.DoEvents();
          form.Close();
          form.Dispose();
          Application.DoEvents();
        }

      Wait(() => views.Alive == 0); // AppKit takes a window off the screen over several turns
      Front(s);
      Expect(views.Alive <= _Kept, $"{views.Alive} of {views.Count} alive: {views.Names}");
    }),
    ("views: a minimized form comes back", static s => {
      using var form = new Form { Bounds = new(200, 200, 200, 100) };
      form.Show();
      Application.DoEvents();
      form.WindowState = FormWindowState.Minimized;
      form.WindowState = FormWindowState.Normal; // before the window server has answered
      Settle(false);
      form.WindowState = FormWindowState.Minimized;
      Settle(true);
      form.WindowState = FormWindowState.Normal;
      Settle(false);
      form.Close();
      Front(s);

      void Settle(bool minimized) {
        if (!OperatingSystem.IsMacOS())
          return;

        var until = Environment.TickCount64 + 1500; // the animation to the Dock and back
        Wait(() => Environment.TickCount64 > until && InDock() == minimized);
        Expect(InDock() == minimized, $"in the Dock {InDock()}, expected {minimized}");
      }

      bool InDock() => (AppKit.Get(form.Handle, "isMiniaturized") & 0xFF) != 0;
    }),
    ("views: the working set stays level", static s => {
      if (!OperatingSystem.IsMacOS())
        return;

      List<string> grown = [];
      foreach (var (name, create, _) in Kinds) {
        if (name is not ("Button" or "TextBox" or "ListBox" or "Panel"))
          continue;

        // A leak grows the working set in every round; the runtime's own heap and tiering grow it in one.
        Repeat(200); // what is made once
        var more = long.MaxValue;
        for (var round = 0; round < 3 && more > WorkingSetPerThousand; ++round) {
          var before = Environment.WorkingSet;
          Repeat(1000);
          more = Math.Min(more, (Environment.WorkingSet - before) / 1024);
          Console.WriteLine($"working set: {more} KB more after 1000 of {name}");
        }

        if (more > WorkingSetPerThousand)
          grown.Add($"{more} KB of {name}");

        void Repeat(int count) {
          for (var i = 0; i < count; ++i)
            using (new Pool())
            using (var control = create())
              s.Form.Controls.Add(control);
        }
      }

      Expect(grown.Count == 0, string.Join(", ", grown));
    }),
    ("views: a control disposed inside a group box leaves the screen", static s => {
      using var group = new GroupBox { Bounds = new(10, 100, 200, 80), Text = "Group" };
      var button = new Button { Bounds = new(10, 20, 80, 24), Text = "x" };
      group.Controls.Add(button);
      s.Form.Controls.Add(group);
      Application.DoEvents();
      if (!OperatingSystem.IsMacOS())
        return;

      var view = AppKit.Get(button.Handle, "retain");
      var shown = AppKit.Get(view, "superview") != 0;
      button.Dispose();
      var left = AppKit.Get(view, "superview") != 0;
      AppKit.Get(view, "release");
      Expect(shown && !left, $"shown {shown}, still there {left}");
    }),
    ("dispose: a button in its own Click", static s => InOwnEvent(s, new Button { Text = "x" },
        static (b, gone) => b.Click += (_, _) => gone(), static b => Press(b))),
    ("dispose: a check box in its own CheckedChanged", static s => InOwnEvent(s, new CheckBox { Text = "x" },
        static (b, gone) => b.CheckedChanged += (_, _) => gone(), static b => {
          b.Focus();
          SendKeys.SendWait(" ");
        })),
    ("dispose: a text box in its own KeyDown", static s => InOwnEvent(s, new TextBox(),
        static (b, gone) => b.KeyDown += (_, _) => gone(), static b => Type(b))),
    ("dispose: a text box in its own KeyPress", static s => InOwnEvent(s, new TextBox(),
        static (b, gone) => b.KeyPress += (_, _) => gone(), static b => Type(b))),
    ("dispose: a text box in its own TextChanged", static s => InOwnEvent(s, new TextBox(),
        static (b, gone) => b.TextChanged += (_, _) => gone(), static b => Type(b))),
    ("dispose: a multiline text box in its own KeyDown", static s => InOwnEvent(s, new TextBox { Multiline = true },
        static (b, gone) => b.KeyDown += (_, _) => gone(), static b => Type(b))),
    ("dispose: a multiline text box in its own TextChanged", static s => InOwnEvent(s, new TextBox { Multiline = true },
        static (b, gone) => b.TextChanged += (_, _) => gone(), static b => Type(b))),
    ("dispose: a list in its own SelectedIndexChanged", static s => InOwnEvent(s, NewList(),
        static (b, gone) => b.SelectedIndexChanged += (_, _) => gone(), static b => {
          b.Focus();
          SendKeys.SendWait("{DOWN}");
        })),
    ("dispose: a combo box in its own SelectedIndexChanged", static s => InOwnEvent(s, NewCombo(),
        static (b, gone) => b.SelectedIndexChanged += (_, _) => gone(), static b => {
          if (OperatingSystem.IsMacOS()) {
            AppKit.Send(b.Handle, "selectItemAtIndex:", 1);
            AppKit.Act(b.Handle, "action");
          } else
            b.SelectedIndex = 1;
        })),
    ("dispose: an owner-drawn control in its own KeyDown", static s => InOwnEvent(s, new DataGridView(),
        static (b, gone) => b.KeyDown += (_, _) => gone(), static b => {
          b.Focus();
          SendKeys.SendWait("{DOWN}");
        })),
    ("dispose: a control in its own LostFocus", static s => InOwnEvent(s, new TextBox(),
        static (b, gone) => b.LostFocus += (_, _) => gone(), b => {
          b.Focus();
          Application.DoEvents();
          s.Box.Focus();
        })),
    ("dispose: a button in its own Click, with a dialog shown after", static s => {
      using var views = new WeakViews();
      var button = new Button { Bounds = new(10, 100, 120, 24), Text = "x" };
      var results = new List<DialogResult>();
      button.Click += (_, _) => {
        button.Dispose();
        for (var i = 0; i < 2; ++i) {
          // A form closed from its own button, while the disposed button's event is still running.
          using var dialog = new Form { Bounds = new(200, 200, 200, 100) };
          var ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
          dialog.Controls.Add(ok);
          dialog.Shown += (_, _) => dialog.BeginInvoke(() => Press(ok));
          results.Add(dialog.ShowDialog(s.Form));
        }
      };
      using (new Pool()) {
        s.Form.Controls.Add(button);
        views.Watch(button.Handle);
        Application.DoEvents();
        Press(button);
        Application.DoEvents();
      }

      Front(s);
      Expect(results is [DialogResult.OK, DialogResult.OK], string.Join(", ", results));
      Expect(views.Alive == 0, "the button's view is still alive");
      Expect(s.Type("ok") == "ok", $"typed \"{s.Box.Text}\" afterwards");
    }),
    ("dispose: a form closed and disposed from its own button", static s => {
      using var views = new WeakViews();
      using (new Pool()) {
        var form = new Form { Bounds = new(200, 200, 200, 100) };
        var close = new Button { Text = "Close" };
        close.Click += (_, _) => {
          form.Close();
          form.Dispose();
          Application.DoEvents();
        };
        form.Controls.Add(close);
        form.Show();
        views.Watch(form.Handle);
        views.Watch(close.Handle);
        Application.DoEvents();
        Press(close);
        Application.DoEvents();
      }

      Wait(() => views.Alive == 0);
      Front(s);
      Expect(views.Alive == 0, $"{views.Alive} of the window and its button still alive: {views.Names}");
    }),
    ("dispose: a pending tick and a queued call find the control gone", static s => {
      var late = 0;
      var button = new Button { Bounds = new(10, 100, 120, 24), Text = "x" };
      s.Form.Controls.Add(button);
      using var timer = new Timer { Interval = 20 };
      timer.Tick += (_, _) => {
        timer.Stop();
        ++late;
        button.Text = "late";
        button.Enabled = false;
        button.Focus();
      };
      s.Form.BeginInvoke(() => {
        ++late;
        button.Bounds = new(20, 100, 120, 24);
      });
      timer.Start();
      Thread.Sleep(60);
      button.Dispose();
      Wait(() => late == 2);
      Expect(late == 2, $"{late} of the two ran");
    }),
    ("dispose: a control after its form", static s => {
      var form = new Form { Bounds = new(200, 200, 200, 100) };
      var (button, box) = (new Button { Text = "x" }, new TextBox { Text = "y" });
      form.Controls.Add(button);
      form.Controls.Add(box);
      form.Show();
      box.Focus();
      Application.DoEvents();
      form.Dispose();
      Application.DoEvents();
      box.Text = "z";
      button.Dispose();
      box.Dispose();
      Front(s);
    }),
  ];

  /// <summary>Gives the keyboard back to the main form after another one closed.</summary>
  private static void Front(State s) {
    s.Form.Activate();
    Wait(() => Form.ActiveForm == s.Form);
    Expect(Form.ActiveForm == s.Form, "the main form did not become active again");
  }

  /// <summary>The most the working set may grow, in KB, over 1000 controls that were created and disposed.</summary>
  private const int WorkingSetPerThousand = 2500;

  private static void Press(Button button) {
    if (OperatingSystem.IsMacOS())
      AppKit.Send(button.Handle, "performClick:", 0);
    else
      button.PerformClick();
  }

  private static void CountLeft(State s, Func<Control> create, Action<Control>? change) {
    using var views = new WeakViews();
    using (new Pool()) {
      for (var i = 0; i < _Each; ++i) {
        var control = create();
        control.Bounds = new(10, 100, 120, 40);
        s.Form.Controls.Add(control);
        Watch(control);
        if (change is not null) {
          change(control);
          Watch(control);
        }

        Application.DoEvents();
        control.Dispose();
      }

      s.Box.Focus();
      Application.DoEvents();
    }

    Console.WriteLine($"views: {views.Alive} of {views.Count} alive");
    Expect(views.Alive <= _Kept, $"{views.Alive} of {views.Count} alive: {views.Names}");

    void Watch(Control control) {
      views.Watch(control.Handle);
      foreach (var child in control.Controls)
        views.Watch(child.Handle);
    }
  }

  /// <summary>Has <paramref name="control"/> dispose itself in its own event and turn the loop there; its view lives until the event is over and no longer.</summary>
  private static void InOwnEvent<T>(State s, T control, Action<T, Action> listen, Action<T> work) where T : Control {
    using var views = new WeakViews();
    var raised = 0;
    var aliveInside = -1;
    listen(control, () => {
      if (++raised > 1)
        return;

      control.Dispose();
      Application.DoEvents();
      aliveInside = views.Alive;
    });
    using (new Pool()) {
      control.Bounds = new(10, 100, 120, 60);
      s.Form.Controls.Add(control);
      views.Watch(control.Handle);
      Application.DoEvents();
      work(control);
      Application.DoEvents();
      s.Box.Focus();
      Application.DoEvents();
    }

    Application.DoEvents();
    Expect(raised >= 1 && control.IsDisposed, $"raised {raised} times, disposed {control.IsDisposed}");
    Expect(s.Type("ok") == "ok", $"typed \"{s.Box.Text}\" afterwards");
    if (!OperatingSystem.IsMacOS())
      return;

    Expect(aliveInside == 1, "the view was freed in the middle of its event");
    Expect(views.Alive == 0, "the view is still alive");
  }

  /// <summary>An autorelease pool, so that a view is freed when the block ends and not when the loop turns. Nothing outside macOS.</summary>
  private readonly ref struct Pool {
    private readonly nint _pool;

    public Pool() => _pool = OperatingSystem.IsMacOS() ? AppKit.objc_autoreleasePoolPush() : 0;

    public void Dispose() {
      if (_pool != 0)
        AppKit.objc_autoreleasePoolPop(_pool);
    }
  }

  /// <summary>Weak references to native objects. Counts nothing outside macOS.</summary>
  private sealed class WeakViews : IDisposable {
    private readonly List<nint> _slots = [];

    public int Count => _slots.Count;

    public int Alive {
      get {
        var alive = 0;
        foreach (var slot in _slots)
          if (AppKit.objc_loadWeakRetained(slot) is var view and not 0) {
            ++alive;
            AppKit.Get(view, "release");
          }

        return alive;
      }
    }

    /// <summary>The classes of the live ones.</summary>
    public string Names {
      get {
        List<string> names = [];
        foreach (var slot in _slots)
          if (AppKit.objc_loadWeakRetained(slot) is var view and not 0) {
            names.Add(Marshal.PtrToStringUTF8(AppKit.object_getClassName(view)) ?? "?");
            AppKit.Get(view, "release");
          }

        return string.Join(", ", names);
      }
    }

    public void Watch(nint view) {
      if (view == 0 || !OperatingSystem.IsMacOS())
        return;

      var slot = Marshal.AllocHGlobal(nint.Size); // a fixed place: the runtime writes to it when the view goes
      AppKit.objc_initWeak(slot, view);
      _slots.Add(slot);
    }

    public void Dispose() {
      foreach (var slot in _slots) {
        AppKit.objc_destroyWeak(slot);
        Marshal.FreeHGlobal(slot);
      }

      _slots.Clear();
    }
  }

  private static partial class AppKit {
    [LibraryImport(_ObjC)]
    public static partial nint objc_initWeak(nint location, nint instance);

    [LibraryImport(_ObjC)]
    public static partial nint objc_loadWeakRetained(nint location);

    [LibraryImport(_ObjC)]
    public static partial void objc_destroyWeak(nint location);

    [LibraryImport(_ObjC)]
    public static partial nint object_getClassName(nint instance);
  }
}
