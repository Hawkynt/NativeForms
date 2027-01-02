namespace Hawkynt.NativeForms.Tests;

/// <summary>#436: the changed events WinForms declares on <c>TextBoxBase</c> and <c>ToolStripItem</c>.</summary>
[TestFixture]
internal sealed class MemberChangedEventsTests {
  private static Func<int> Count(Action<EventHandler> subscribe) {
    var count = 0;
    subscribe((_, _) => ++count);
    return () => count;
  }

  [Test]
  public void Given_TextBoxSettings_When_Changed_Then_TheirChangedEventsRaiseOnce() {
    var box = new TextBox();
    var acceptsTab = Count(h => box.AcceptsTabChanged += h);
    var border = Count(h => box.BorderStyleChanged += h);
    var multiline = Count(h => box.MultilineChanged += h);
    var readOnly = Count(h => box.ReadOnlyChanged += h);

    for (var i = 0; i < 2; ++i) {
      box.AcceptsTab = true;
      box.BorderStyle = BorderStyle.None;
      box.Multiline = true;
      box.ReadOnly = true;
    }

    Assert.That(new[] { acceptsTab(), border(), multiline(), readOnly() }, Is.All.EqualTo(1));
  }

  [Test]
  public void Given_AToolStripItem_When_TextEnabledOrVisibleChange_Then_EachRaisesOnce() {
    var item = new ToolStripButton();
    var text = Count(h => item.TextChanged += h);
    var enabled = Count(h => item.EnabledChanged += h);
    var visible = Count(h => item.VisibleChanged += h);

    for (var i = 0; i < 2; ++i) {
      item.Text = "&Open";
      item.Enabled = false;
      item.Visible = false;
    }

    Assert.That(new[] { text(), enabled(), visible() }, Is.All.EqualTo(1));
  }
}
