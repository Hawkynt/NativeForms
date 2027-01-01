using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1165, #1174: the order of sibling windows. A screen reader reads them from the top one down, so they keep the order of
/// <see cref="Control.Controls"/> until one covers another: then the later one is on top, or the earlier one with the child
/// order of Windows Forms.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed partial class Win32SiblingOrderTests {
  [SetUp]
  public void Open() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts real Win32 child windows.");
  }

  /// <summary>The texts of the children, topmost first.</summary>
  private static string Stack(Form form) {
    Application.DoEvents(); // the children are stacked once the layout is done
    var all = new List<string>();
    for (var handle = NativeMethods.GetWindow(form.Handle, NativeMethods.GW_CHILD); handle != 0; handle = NativeMethods.GetWindow(handle, NativeMethods.GW_HWNDNEXT))
      all.Add(form.Controls.FirstOrDefault(c => c.Handle == handle)?.Text ?? "grip");
    return string.Join(' ', all);
  }

  /// <summary>Three controls: the first two apart, the third over the second.</summary>
  private static Control[] Three() => [
    new Button { Text = "a", Bounds = new(10, 10, 60, 24) },
    new TextBox { Text = "b", Bounds = new(10, 50, 60, 24) },
    new Button { Text = "c", Bounds = new(40, 60, 60, 24) },
  ];

  [TestCase(100, "a b c")]
  [TestCase(60, "a c b")]
  public void Given_no_child_order_then_only_a_sibling_over_another_goes_above_it(int top, string expected) {
    var children = Three();
    children[2].Top = top;
    var added = "";

    Show(children, form => {
      added = Stack(form);
      form.Close();
    });

    Assert.That(added, Is.EqualTo(expected));
  }

  [Test]
  public void Given_no_child_order_When_children_change_then_the_later_one_stays_on_top() {
    var children = Three();
    var seen = new List<string>();

    Show(children, form => {
      children[1].BringToFront(); // over the button now
      seen.Add(Stack(form));
      children[1].SendToBack();
      seen.Add(Stack(form));
      form.Controls.Add(new Panel { Text = "d", Bounds = new(10, 10, 100, 100) });
      seen.Add(Stack(form));
      form.Controls.Remove(children[2]);
      seen.Add(Stack(form));
      form.Close();
    });

    Assert.That(seen, Is.EqualTo(new[] { "a b c", "c b a", "d c b a", "d b a" }));
  }

  [Test]
  public void Given_no_child_order_When_a_sibling_moves_hides_or_shows_then_the_order_follows_what_it_covers() {
    var children = Three();
    var seen = new List<string>();

    Show(children, form => {
      children[2].Top = 100;
      seen.Add(Stack(form));
      children[2].Top = 10;
      seen.Add(Stack(form));
      children[2].Visible = false;
      seen.Add(Stack(form));
      children[2].Visible = true;
      seen.Add(Stack(form));
      form.Close();
    });

    Assert.That(seen, Is.EqualTo(new[] { "a b c", "c a b", "a b c", "c a b" }));
  }

  [TestCase("", ExpectedResult = "")]
  [TestCase("0 20 40", ExpectedResult = "0 1 2")]
  [TestCase("0 5 10", ExpectedResult = "2 1 0")]
  [TestCase("0 20 25 50", ExpectedResult = "0 2 1 3")]
  [TestCase("0 20 40 5", ExpectedResult = "3 0 1 2")]
  [TestCase("0 20 40 45", ExpectedResult = "0 1 3 2")]
  [TestCase("0 10 20", ExpectedResult = "0 1 2")]
  public string Given_places_in_a_row_ten_wide_then_a_later_one_goes_above_those_it_covers(string places) {
    var bounds = places.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(static x => new Rectangle(int.Parse(x), 0, 10, 10)).ToArray();
    var order = new int[bounds.Length];
    var reordered = Win32SiblingOrder.Stack(bounds, order);

    Assert.That(reordered, Is.EqualTo(!order.SequenceEqual(order.Order())));
    return string.Join(' ', order);
  }

  [Test]
  public void Given_the_child_order_of_Windows_Forms_then_the_windows_follow_the_collection() {
    var children = Three();
    string shown = "", front = "", back = "", added = "";

    Show(children, form => {
      shown = Stack(form);
      children[2].BringToFront();
      front = Stack(form);
      children[0].SendToBack();
      back = Stack(form);
      form.Controls.Add(new Button { Text = "d", Bounds = new(10, 100, 60, 24) });
      added = Stack(form);
      form.Close();
    }, ContainerChildOrder.WindowsForms);

    Assert.That((shown, front, back, added), Is.EqualTo(("a b c", "c a b", "c b a", "c b a d")));
  }

  [Test]
  public void Given_a_shown_form_When_the_child_order_is_set_then_the_first_is_on_top() {
    var stack = "";

    Show(Three(), form => {
      form.ChildOrder = ContainerChildOrder.WindowsForms;
      stack = Stack(form);
      form.Close();
    });

    Assert.That(stack, Is.EqualTo("a b c"));
  }

  [Test]
  public void Given_a_child_whose_window_is_rebuilt_then_it_keeps_its_place() {
    var children = Three();
    var rebuilt = "";

    Show(children, form => {
      ((TextBox)children[1]).Multiline = true;
      rebuilt = Stack(form);
      form.Close();
    });

    Assert.That(rebuilt, Is.EqualTo("a c b")); // the last one covers it
  }

  [TestCase(ContainerChildOrder.LastOnTop)]
  [TestCase(ContainerChildOrder.WindowsForms)]
  public void Given_a_size_grip_When_children_are_added_then_it_stays_on_top(ContainerChildOrder order) {
    var stack = "";

    Show(Three(), form => {
      form.Controls.Add(new Button { Text = "d", Bounds = form.ClientRectangle });
      form.Controls[0].SendToBack();
      stack = Stack(form);
      form.Close();
    }, order, SizeGripStyle.Show);

    Assert.That(stack, Does.StartWith("grip "));
  }

  [Test]
  public void Given_the_topmost_sibling_then_it_is_hit_as_the_form_reports([Values] ContainerChildOrder order, [Values] bool native) {
    var over = new Panel { Bounds = new(40, 30, 80, 60), BackColor = Color.Blue };
    Control under = native ? new Button { Bounds = new(10, 10, 80, 60) } : new Panel { Bounds = new(10, 10, 80, 60), BackColor = Color.Red };
    Look before = default, after = default;

    Show(order == ContainerChildOrder.WindowsForms ? [over, under] : [under, over], form => {
      before = Look.At(form, new(60, 50));
      under.BringToFront();
      Application.DoEvents();
      after = Look.At(form, new(60, 50));
      form.Close();
    }, order);

    using (Assert.EnterMultipleScope()) {
      Assert.That(before, Is.EqualTo(new Look(over, over)));
      Assert.That(after, Is.EqualTo(new Look(under, under)));
    }
  }

  [TestCase(ContainerChildOrder.LastOnTop)]
  [TestCase(ContainerChildOrder.WindowsForms)]
  public void Given_overlapping_siblings_When_tab_is_pressed_then_the_focus_follows_the_tab_index(ContainerChildOrder order) {
    Control[] children = [
      new Button { Name = "third", TabIndex = 2, Bounds = new(10, 10, 80, 40) },
      new TextBox { Name = "first", TabIndex = 0, Bounds = new(20, 20, 80, 24) },
      new Button { Name = "second", TabIndex = 1, Bounds = new(30, 30, 80, 40) },
    ];
    var focused = new List<string>();

    Show(children, form => {
      children[1].Focus();
      var step = new Timer { Interval = 20 };
      step.Tick += (_, _) => {
        focused.Add(children.FirstOrDefault(c => c.Handle == GetFocus())?.Name ?? "none");
        if (focused.Count < 4) {
          NativeMethods.PostMessageW(GetFocus(), NativeMethods.WM_KEYDOWN, (nint)(int)Keys.Tab, 1);
          return;
        }

        step.Dispose();
        form.Close();
      };
      step.Start();
    }, order);

    Assert.That(focused, Is.EqualTo(new[] { "first", "second", "third", "first" }));
  }

  [Test]
  public void Given_docked_siblings_then_the_last_added_is_outermost_and_fill_takes_the_rest() {
    Control[] children = [
      new Panel { Dock = DockStyle.Top, Height = 20 },
      new Panel { Dock = DockStyle.Left, Width = 30 },
      new Panel { Dock = DockStyle.Fill },
    ];
    var client = Size.Empty;
    Rectangle[] windows = [];

    Show(children, form => {
      client = form.ClientSize;
      windows = [.. children.Select(c => WindowBounds(form, c))];
      form.Close();
    });

    Assert.That(windows, Is.EqualTo(new Rectangle[] {
      new(30, 0, client.Width - 30, 20),
      new(0, 0, 30, client.Height),
      new(30, 20, client.Width - 30, client.Height - 20),
    }));
  }

  /// <summary>What is on top at a point: the window the system hits and the child the form names; what is seen is in <see cref="SiblingOrderTests"/>.</summary>
  private readonly record struct Look(Control? Hit, Control? Named) {
    internal static Look At(Form form, Point point) {
      var hit = ChildWindowFromPointEx(form.Handle, (uint)point.X | (long)point.Y << 32, 0);
      return new(form.Controls.FirstOrDefault(c => c.Handle == hit), form.GetChildAtPoint(point));
    }
  }

  private static Rectangle WindowBounds(Form form, Control control) {
    NativeMethods.GetWindowRect(control.Handle, out var window);
    var corner = new NativeMethods.POINT { x = window.left, y = window.top };
    NativeMethods.ScreenToClient(form.Handle, ref corner);
    return new(corner.x, corner.y, window.right - window.left, window.bottom - window.top);
  }

  /// <summary>Runs a form with the children on its own thread and hands it over once it is on the screen.</summary>
  private static void Show(Control[] children, Action<Form> shown, ContainerChildOrder order = ContainerChildOrder.LastOnTop, SizeGripStyle grip = SizeGripStyle.Auto) {
    Exception? failure = null;
    var thread = new Thread(() => {
      try {
        var form = new Form { ClientSize = new(200, 150), ChildOrder = order, SizeGripStyle = grip };
        form.Controls.AddRange(children);
        form.Shown += (_, _) => {
          Application.DoEvents();
          shown(form);
        };
        Application.Run(form, new Win32Backend());
      } catch (Exception exception) {
        failure = exception;
      }
    }) { IsBackground = true };
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    Assert.That(thread.Join(TimeSpan.FromSeconds(30)), Is.True, "the form did not close");
    Assert.That(failure, Is.Null);
  }

  [LibraryImport("user32.dll")]
  private static partial nint GetFocus();

  /// <remarks>The POINT travels by value, as one 64-bit argument.</remarks>
  [LibraryImport("user32.dll")]
  private static partial nint ChildWindowFromPointEx(nint parent, long point, uint flags);
}
