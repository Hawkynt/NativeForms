using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The help assistive technology reads (#441): <see cref="AccessibleObject.Help"/> and
/// <see cref="AccessibleObject.GetHelpTopic"/> of a control ask its <see cref="Control.QueryAccessibilityHelp"/>,
/// which <see cref="HelpProvider"/> answers; and F1 help bubbling up to the form.
/// </summary>
[TestFixture]
internal sealed class QueryAccessibilityHelpTests {
  private sealed class Surface : OwnerDrawnControl;

  [Test]
  public void Given_NoHandler_Then_TheControlHasNoHelp_AndNoTopic() {
    var control = new Surface();

    var topic = control.AccessibilityObject.GetHelpTopic(out var file);

    Assert.Multiple(() => {
      Assert.That(control.AccessibilityObject.Help, Is.Null);
      Assert.That(topic, Is.EqualTo(-1));
      Assert.That(file, Is.Null);
    });
  }

  [Test]
  public void Given_AHandler_Then_EveryRequestAsksIt_WithTheControlAsSender() {
    var control = new Surface();
    var asked = 0;
    control.QueryAccessibilityHelp += (sender, e) => {
      Assert.That(sender, Is.SameAs(control));
      e.HelpString = "Help #" + ++asked;
    };

    Assert.Multiple(() => {
      Assert.That(control.AccessibilityObject.Help, Is.EqualTo("Help #1"));
      Assert.That(control.AccessibilityObject.Help, Is.EqualTo("Help #2"));
    });
  }

  [Test]
  public void Given_ANumericKeyword_Then_ItIsTheTopic_InTheNamespacesFile() {
    var control = new Surface();
    control.QueryAccessibilityHelp += (_, e) => {
      e.HelpNamespace = "app.chm";
      e.HelpKeyword = "42";
    };

    var topic = control.AccessibilityObject.GetHelpTopic(out var file);

    Assert.Multiple(() => {
      Assert.That(topic, Is.EqualTo(42));
      Assert.That(file, Is.EqualTo("app.chm"));
    });
  }

  [Test]
  public void Given_AWordKeyword_Then_TheTopicIsZero() {
    var control = new Surface();
    control.QueryAccessibilityHelp += (_, e) => e.HelpKeyword = "orders";

    Assert.That(control.AccessibilityObject.GetHelpTopic(out _), Is.EqualTo(0));
  }

  [Test]
  public void Given_AHelpProvider_Then_TheScreenReaderHearsTheHelpString_AndTheKeywordIsTheTopic() {
    var control = new Surface();
    using var provider = new HelpProvider { HelpNamespace = "manual.chm" };
    provider.SetHelpString(control, "Enter the order number.");
    provider.SetHelpKeyword(control, "17");

    var topic = control.AccessibilityObject.GetHelpTopic(out var file);

    Assert.Multiple(() => {
      Assert.That(control.AccessibilityObject.Help, Is.EqualTo("Enter the order number."));
      Assert.That(topic, Is.EqualTo(17));
      Assert.That(file, Is.EqualTo("manual.chm"));
    });
  }

  [Test]
  public void Given_AHelpProviderNotShowingHelp_Then_ItDoesNotAnswer() {
    var control = new Surface();
    using var provider = new HelpProvider();
    provider.SetHelpString(control, "Hidden");
    provider.SetShowHelp(control, false);

    Assert.That(control.AccessibilityObject.Help, Is.Null);
  }

  [Test]
  public void Given_AHelpProviderDisposed_Then_ItStopsAnswering() {
    var control = new Surface();
    var provider = new HelpProvider();
    provider.SetHelpString(control, "Gone");

    provider.Dispose();

    Assert.That(control.AccessibilityObject.Help, Is.Null);
  }

  [Test]
  public void Given_F1InATextBoxWithoutHandler_And_AFormHandler_Then_TheFormsHandlerRuns() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var box = new TextBox { Bounds = new(20, 30, 150, 24) };
    form.Controls.Add(box);
    Application.Run(form, backend);
    var requests = new List<object?>();
    form.HelpRequested += (sender, e) => {
      requests.Add(sender);
      Assert.That(e.MousePos, Is.EqualTo(box.PointToScreen(new(0, box.Height))), "the request is about the text box");
    };

    var handled = backend.Created.OfType<HeadlessTextBoxPeer>().Single().SimulateKeyDown(Keys.F1);

    Assert.Multiple(() => {
      Assert.That(handled, Is.True);

      // Windows Forms raises the bubbled request as the control whose handler runs: the form.
      Assert.That(requests, Is.EqualTo(new object?[] { form }));
    });
  }
}
