using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A form whose GTK window closed lets its peers go (#649). Destroying a <c>GtkWindow</c> destroys and
/// frees every widget inside it, so a form that stayed realized afterwards held pointers into freed
/// memory: the next application theme change (any later test setting <see cref="Application.Theme"/>)
/// pushed colours through them and took the process down in <c>gtk_widget_override_color</c>. The
/// release happens inside the window's own "destroy" signal, so this also proves the window peer can be
/// disposed from there. Without a display the fixture reports itself ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class GtkClosedFormTests {
  private static Observations? _observed;
  private static string? _skipReason;

  private sealed class Observations {
    public string? Failure;
    public bool ClosedSeenRealized;
    public bool WindowReleased;
    public bool ChildrenReleased;
    public bool SurvivedThemeChange;
  }

  [OneTimeSetUp]
  public void RunTheFormOnce() {
    if (!OperatingSystem.IsLinux()) {
      _skipReason = "GTK is only exercised on Linux.";
      return;
    }

    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))) {
      _skipReason = "No DISPLAY: these assertions need a real GTK display.";
      return;
    }

    BackendRegistry.Register(new GtkBackend());
    var observed = new Observations();
    var form = new Form { Text = "gtk closed form", Width = 320, Height = 160 };
    var native = new CheckBox { Bounds = new Rectangle(10, 10, 200, 22), Text = "native", UseNativeWidget = true };
    var drawn = new CheckBox { Bounds = new Rectangle(10, 40, 200, 22), Text = "drawn", UseNativeWidget = false };
    var text = new TextBox { Bounds = new Rectangle(10, 70, 200, 26), Text = "text" };
    form.Controls.AddRange(native, drawn, text);
    form.FormClosed += (_, _) => observed.ClosedSeenRealized = form.WindowPeer is not null && native.Peer is not null;

    var timer = new Timer { Interval = 300 };
    timer.Tick += (_, _) => {
      timer.Stop();
      form.Close();
    };

    form.Load += (_, _) => timer.Start();
    try {
      Application.Run(form);
      observed.WindowReleased = form.WindowPeer is null;
      observed.ChildrenReleased = native.Peer is null && drawn.Peer is null && text.Peer is null;

      // What crashed the full suite: a theme change reaching the closed form's widgets.
      Application.Theme = DarkTheme.Instance;
      Application.Theme = null;
      observed.SurvivedThemeChange = true;
    } catch (Exception exception) {
      observed.Failure = exception.ToString();
    } finally {
      Application.Theme = null;
    }

    _observed = observed;
  }

  private static Observations Result() {
    if (_skipReason is { } reason)
      Assert.Ignore(reason);

    Assert.That(_observed, Is.Not.Null, "the GTK loop produced no observations");
    Assert.That(_observed!.Failure, Is.Null, _observed.Failure);
    return _observed;
  }

  [Test]
  public void FormClosed_still_sees_the_live_form()
      => Assert.That(Result().ClosedSeenRealized, Is.True);

  [Test]
  public void The_closed_form_is_unrealized()
      => Assert.That(Result().WindowReleased, Is.True);

  [Test]
  public void Its_controls_are_unrealized_with_it()
      => Assert.That(Result().ChildrenReleased, Is.True);

  [Test]
  public void A_theme_change_after_the_close_touches_no_destroyed_widget()
      => Assert.That(Result().SurvivedThemeChange, Is.True);
}
