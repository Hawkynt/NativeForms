using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1165: what ATK answers about the children of a container with <see cref="ContainerChildOrder.WindowsForms"/>, asked in
/// process: the count, the child at an index, a child's index in its parent, <c>children-changed</c> and the child at a
/// point agree while children come, go and move, and nothing of it outlives the form.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed unsafe partial class GtkChildOrderAccessibilityTests {
  private const string Gtk = "libgtk-3.so.0";
  private const string Atk = "libatk-1.0.so.0";
  private const string GObject = "libgobject-2.0.so.0";

  [LibraryImport(Gtk)] private static partial nint gtk_widget_get_accessible(nint widget);
  [LibraryImport(Gtk)] private static partial nint gtk_widget_get_parent(nint widget);
  [LibraryImport(Atk)] private static partial int atk_object_get_n_accessible_children(nint accessible);
  [LibraryImport(Atk)] private static partial nint atk_object_ref_accessible_child(nint accessible, int index);
  [LibraryImport(Atk)] private static partial int atk_object_get_index_in_parent(nint accessible);
  [LibraryImport(Atk)] private static partial nint atk_object_get_name(nint accessible);
  [LibraryImport(Atk)] private static partial nint atk_component_ref_accessible_at_point(nint component, int x, int y, int coordinates);
  [LibraryImport(Atk)] private static partial void atk_component_get_extents(nint component, out int x, out int y, out int width, out int height, int coordinates);
  [LibraryImport(GObject)] private static partial void g_object_unref(nint instance);
  [LibraryImport(GObject)] private static partial void g_object_weak_ref(nint instance, delegate* unmanaged[Cdecl]<nint, nint, void> gone, nint data);
  [LibraryImport(GObject, StringMarshalling = StringMarshalling.Utf8)]
  private static partial nuint g_signal_connect_data(nint instance, string signal, nint handler, nint data, nint destroy, int flags);

  /// <summary>What a client knows from the events alone.</summary>
  private static readonly List<nint> _heard = [];
  private static readonly List<string> _wrong = [];
  private static readonly HashSet<nint> _alive = [];

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnAdd(nint parent, uint index, nint child, nint data) {
    if (index > _heard.Count)
      _wrong.Add($"add at {index} of {_heard.Count}");
    else
      _heard.Insert((int)index, child);
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnRemove(nint parent, uint index, nint child, nint data) {
    if (index >= _heard.Count || _heard[(int)index] != child)
      _wrong.Add($"remove at {index} of {_heard.Count}");
    _heard.Remove(child);
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnGone(nint data, nint instance) => _alive.Remove(instance);

  [SetUp]
  public void Open() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("GTK is only exercised on Linux.");
    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("No DISPLAY: these assertions need real GTK widgets.");

    BackendRegistry.Register(new GtkBackend());
    _heard.Clear();
    _wrong.Clear();
    _alive.Clear();
  }

  [Test]
  public void Given_the_child_order_of_Windows_Forms_When_children_change_then_everything_ATK_answers_follows_the_collection(
      [Values("Form", "Panel", "GroupBox")] string container, [Values] bool whileShown)
      => Follow(container, whileShown ? ContainerChildOrder.LastOnTop : ContainerChildOrder.WindowsForms, ContainerChildOrder.WindowsForms);

  /// <summary>#1205: a client that has read the window hears of every child that comes later.</summary>
  [Test]
  public void Given_no_child_order_When_children_change_then_everything_ATK_answers_follows_the_collection(
      [Values("Form", "Panel", "GroupBox", "Expander")] string container)
      => Follow(container, ContainerChildOrder.LastOnTop, ContainerChildOrder.LastOnTop);

  private static void Follow(string container, ContainerChildOrder order, ContainerChildOrder shownOrder) {
    var form = new Form { Text = "atk order", ClientSize = new(320, 260) };
    Control host = form;
    if (container == "Panel")
      form.Controls.Add(host = new Panel { Bounds = new(5, 5, 310, 250), ChildOrder = order });
    else if (container == "GroupBox")
      form.Controls.Add(host = new GroupBox { Text = "frame", Bounds = new(5, 5, 310, 250), ChildOrder = order });
    else if (container == "Expander")
      form.Controls.Add(host = new Expander { Text = "more", Bounds = new(5, 5, 310, 250) });
    else
      form.ChildOrder = order;

    // The first three overlap, the others do not.
    Button Make(int i) => new() { Text = "B" + i, Bounds = new(10 + i * 10, i < 3 ? 25 + i * 10 : 60 + i * 30, 90, 26) };
    for (var i = 0; i < 4; ++i)
      host.Controls.Add(Make(i));

    List<string> steps = [];
    Drive(form, () => {
      var parent = gtk_widget_get_accessible(gtk_widget_get_parent(host.Controls[0].Peer!.NativeHandle));
      foreach (var child in Children(parent))
        _heard.Add(child);
      g_signal_connect_data(parent, "children-changed::add", (nint)(delegate* unmanaged[Cdecl]<nint, uint, nint, nint, void>)&OnAdd, 0, 0, 0);
      g_signal_connect_data(parent, "children-changed::remove", (nint)(delegate* unmanaged[Cdecl]<nint, uint, nint, nint, void>)&OnRemove, 0, 0, 0);
      Watch(parent);

      void Step(string name, Action change) {
        change();
        for (var i = 0; i < 20; ++i) { // a new widget has its place after the next frame
          Application.DoEvents();
          Thread.Sleep(10);
        }

        var children = Children(parent);
        children.ForEach(Watch);
        var expected = string.Join(' ', host.Controls.Select(static c => c.Text));
        var read = string.Join(' ', children.Select(Name).Where(static n => n.StartsWith('B')));
        if (read != expected)
          steps.Add($"{name}: read {read} for {expected}");
        if (!children.SequenceEqual(_heard))
          steps.Add($"{name}: the events tell {string.Join(' ', _heard.Select(h => children.Contains(h) ? Name(h) : "?"))}");
        for (var i = 0; i < children.Count; ++i)
          if (atk_object_get_index_in_parent(children[i]) != i)
            steps.Add($"{name}: {Name(children[i])} says it is at {atk_object_get_index_in_parent(children[i])}, not {i}");
        foreach (var child in host.Controls) {
          var bounds = child.Bounds;
          var point = new System.Drawing.Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
          var there = host.Controls.Where(c => c.Bounds.Contains(point));
          var top = (shownOrder == ContainerChildOrder.WindowsForms ? there.First() : there.Last()).Text;
          atk_component_get_extents(gtk_widget_get_accessible(child.Peer!.NativeHandle), out var x, out var y, out var width, out var height, 0);
          var hit = atk_component_ref_accessible_at_point(parent, x + width / 2, y + height / 2, 0);
          if (hit == 0 || Name(hit) != top)
            steps.Add($"{name}: {(hit == 0 ? "nothing" : Name(hit))} at the middle of {child.Text}, not {top}");
          if (hit != 0)
            g_object_unref(hit);
        }
      }

      Step("shown", () => {
        if (host is Form f)
          f.ChildOrder = shownOrder;
        else if (host is Panel p)
          p.ChildOrder = shownOrder;
        else if (host is GroupBox g)
          g.ChildOrder = shownOrder;
      });
      Step("last to the front", () => host.Controls[3].BringToFront());
      Step("one to the front", () => host.Controls[2].BringToFront());
      Step("first to the back", () => host.Controls[0].SendToBack());
      Step("added", () => host.Controls.Add(Make(4)));
      Step("added over others", () => host.Controls.Add(new Button { Text = "B5", Bounds = new(30, 40, 90, 26) }));
      Step("moved in the collection", () => host.Controls.SetChildIndex(host.Controls[1], 4));
      Step("removed", () => host.Controls.Remove(host.Controls[2]));
      Step("disposed", () => host.Controls[0].Dispose());
    });

    using (Assert.EnterMultipleScope()) {
      Assert.That(steps, Is.Empty);
      Assert.That(_wrong, Is.Empty);
      Assert.That(_alive, Is.Empty, "accessible objects outlived the form");
    }
  }

  private static void Watch(nint accessible) {
    if (_alive.Add(accessible))
      g_object_weak_ref(accessible, &OnGone, 0);
  }

  private static List<nint> Children(nint parent) {
    var result = new List<nint>();
    var count = atk_object_get_n_accessible_children(parent);
    for (var i = 0; i < count; ++i) {
      var child = atk_object_ref_accessible_child(parent, i);
      result.Add(child);
      if (child != 0)
        g_object_unref(child);
    }

    return result;
  }

  private static string Name(nint accessible) => Marshal.PtrToStringUTF8(atk_object_get_name(accessible)) ?? "";

  private static void Drive(Form form, Action act) {
    Exception? failure = null;
    var timer = new Timer { Interval = 300 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        act();
      } catch (Exception exception) {
        failure = exception;
      } finally {
        form.Close();
      }
    };
    form.Load += (_, _) => timer.Start();
    form.FormClosed += (_, _) => form.DisposePeerTree();
    Application.Run(form);
    Application.DoEvents();
    if (failure is not null)
      Assert.Fail(failure.ToString());
  }
}
