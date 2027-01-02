using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Control.Handle"/> exposes the native object behind a control for platform interop the
/// toolkit does not cover, and <see cref="Control.HandleCreated"/>/<see cref="Control.HandleDestroyed"/>
/// tell the application when it comes and goes. Reading it never forces realization.
/// </summary>
[TestFixture]
internal sealed partial class ControlHandleTests {
  private static (Form Form, Button Button) ShownFormWithButton(Action<Form, Button>? before = null) {
    var button = new Button { Text = "OK" };
    var form = new Form();
    form.Controls.Add(button);
    before?.Invoke(form, button);
    Application.Run(form, new HeadlessBackend());
    return (form, button);
  }

  [Test]
  public void Given_an_unrealized_control_then_it_has_no_handle_and_reading_it_does_not_realize_it() {
    var button = new Button();
    var form = new Form();
    form.Controls.Add(button);

    Assert.Multiple(() => {
      Assert.That(button.Handle, Is.EqualTo((nint)0));
      Assert.That(button.IsHandleCreated, Is.False);
      Assert.That(form.Handle, Is.EqualTo((nint)0));
      Assert.That(form.IsHandleCreated, Is.False, "reading Handle did not realize the form");
    });
  }

  [Test]
  public void Given_a_shown_form_then_the_form_and_its_children_have_distinct_native_handles() {
    var (form, button) = ShownFormWithButton();

    Assert.Multiple(() => {
      Assert.That(form.IsHandleCreated, Is.True);
      Assert.That(button.IsHandleCreated, Is.True);
      Assert.That(form.Handle, Is.Not.EqualTo((nint)0));
      Assert.That(button.Handle, Is.Not.EqualTo((nint)0));
      Assert.That(button.Handle, Is.Not.EqualTo(form.Handle));
    });
  }

  [Test]
  public void The_handle_is_the_peers_native_handle() {
    var (form, _) = ShownFormWithButton();

    Assert.That(form.Handle, Is.EqualTo(((IControlPeer)form.WindowPeer!).NativeHandle));
  }

  [Test]
  public void HandleCreated_fires_once_per_control_with_the_handle_and_the_child_handles_in_place() {
    var log = new List<string>();
    var handleInHandler = (nint)0;
    var childHandleInHandler = (nint)0;

    ShownFormWithButton((form, button) => {
      form.HandleCreated += (_, _) => {
        log.Add("form");
        handleInHandler = form.Handle;
        childHandleInHandler = button.Handle;
      };
      button.HandleCreated += (_, _) => log.Add("button");
    });

    Assert.Multiple(() => {
      Assert.That(log, Is.EqualTo(new[] { "button", "form" }), "children first, so a parent's handler sees them");
      Assert.That(handleInHandler, Is.Not.EqualTo((nint)0));
      Assert.That(childHandleInHandler, Is.Not.EqualTo((nint)0));
    });
  }

  [Test]
  public void Removing_a_realized_control_raises_HandleDestroyed_once_while_the_handle_is_still_valid() {
    var (form, button) = ShownFormWithButton();
    var handle = button.Handle;
    var seen = new List<nint>();
    button.HandleDestroyed += (_, _) => seen.Add(button.Handle);

    form.Controls.Remove(button);

    Assert.Multiple(() => {
      Assert.That(seen, Is.EqualTo(new[] { handle }));
      Assert.That(button.Handle, Is.EqualTo((nint)0));
      Assert.That(button.IsHandleCreated, Is.False);
    });
  }

  [Test]
  public void Adding_to_a_live_form_raises_HandleCreated() {
    var (form, _) = ShownFormWithButton();
    var late = new Label { Text = "late" };
    var created = 0;
    late.HandleCreated += (_, _) => ++created;

    form.Controls.Add(late);

    Assert.Multiple(() => {
      Assert.That(created, Is.EqualTo(1));
      Assert.That(late.Handle, Is.Not.EqualTo((nint)0));
    });
  }

  [Test]
  public void Recreating_the_peer_raises_Destroyed_then_Created_and_changes_the_handle() {
    var (_, button) = ShownFormWithButton((_, b) => b.UseNativeWidget = true);
    var before = button.Handle;
    var log = new List<string>();
    button.HandleDestroyed += (_, _) => log.Add("destroyed");
    button.HandleCreated += (_, _) => log.Add("created");

    button.FlatStyle = FlatStyle.Flat; // crosses the native-widget gate: widget → canvas

    Assert.Multiple(() => {
      Assert.That(log, Is.EqualTo(new[] { "destroyed", "created" }));
      Assert.That(button.Handle, Is.Not.EqualTo(before));
      Assert.That(button.Handle, Is.Not.EqualTo((nint)0));
    });
  }

  [Test]
  public void An_unsubscribed_handler_is_not_called() {
    var calls = 0;
    void Handler(object? sender, EventArgs e) => ++calls;

    ShownFormWithButton((_, button) => {
      button.HandleCreated += Handler;
      button.HandleCreated -= Handler;
    });

    Assert.That(calls, Is.Zero);
  }

  [Test]
  public void Overrides_see_the_events_before_subscribers_can_be_skipped() {
    var probe = new HandleProbe();
    var form = new Form();
    form.Controls.Add(probe);
    Application.Run(form, new HeadlessBackend());

    form.Controls.Remove(probe);

    Assert.That(probe.Log, Is.EqualTo(new[] { "OnHandleCreated", "OnHandleDestroyed" }));
  }

  [Test]
  public void A_peer_that_does_not_report_a_handle_reports_zero() {
    IControlPeer peer = new HandleLessPeer();

    Assert.That(peer.NativeHandle, Is.EqualTo((nint)0));
  }

  private sealed class HandleProbe : Panel {
    public List<string> Log { get; } = [];

    protected override void OnHandleCreated(EventArgs e) {
      this.Log.Add(nameof(this.OnHandleCreated));
      base.OnHandleCreated(e);
    }

    protected override void OnHandleDestroyed(EventArgs e) {
      this.Log.Add(nameof(this.OnHandleDestroyed));
      base.OnHandleDestroyed(e);
    }
  }

  /// <summary>A third-party peer written before <see cref="IControlPeer.NativeHandle"/> existed.</summary>
  private sealed partial class HandleLessPeer : IControlPeer {
    public void SetBounds(System.Drawing.Rectangle bounds) { }
    public void SetText(string text) { }
    public void SetVisible(bool visible) { }
    public void SetEnabled(bool enabled) { }
    public void SetFont(Hawkynt.NativeForms.Drawing.Font font) { }
    public void SetColors(System.Drawing.Color foreColor, System.Drawing.Color backColor) { }
    public void SetCursor(Cursor cursor) { }
    public System.Drawing.Point PointToScreen(System.Drawing.Point clientPoint) => clientPoint;
    public void Focus() { }
    public void ShowToolTip(string? text) { }
    public void Dispose() { }
#pragma warning disable CS0067 // never raised: the peer only has to exist
    public event EventHandler? GotFocus;
    public event EventHandler? LostFocus;
    public event EventHandler<MouseEventArgs>? PointerMove;
    public event EventHandler? PointerLeave;
    public event EventHandler<ContextMenuRequestedEventArgs>? ContextMenuRequested;
#pragma warning restore CS0067
  }
}
