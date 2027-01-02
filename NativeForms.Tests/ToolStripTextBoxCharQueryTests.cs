using System.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The character and line queries of <see cref="ToolStripTextBox"/> (#766): each answers as the hosted
/// <see cref="TextBox"/> does.
/// </summary>
[TestFixture]
internal sealed class ToolStripTextBoxCharQueryTests {
  [Test]
  public void The_line_queries_answer_for_the_hosted_box() {
    var item = new ToolStripTextBox { Multiline = true, Text = "one\ntwo\nthree" };
    item.Select(5, 0);

    Assert.Multiple(() => {
      Assert.That(item.GetLineFromCharIndex(9), Is.EqualTo(item.TextBox.GetLineFromCharIndex(9)).And.EqualTo(2));
      Assert.That(item.GetFirstCharIndexFromLine(1), Is.EqualTo(4));
      Assert.That(item.GetFirstCharIndexOfCurrentLine(), Is.EqualTo(4));
    });
  }

  [Test]
  public void The_position_queries_answer_for_the_hosted_box() {
    var item = new ToolStripTextBox { Text = "abc" };

    Assert.Multiple(() => {
      Assert.That(item.GetPositionFromCharIndex(1), Is.EqualTo(item.TextBox.GetPositionFromCharIndex(1)));
      Assert.That(item.GetCharIndexFromPosition(new Point(3, 3)), Is.EqualTo(item.TextBox.GetCharIndexFromPosition(new Point(3, 3))));
      Assert.That(item.GetCharFromPosition(new Point(3, 3)), Is.EqualTo(item.TextBox.GetCharFromPosition(new Point(3, 3))));
    });
  }

  [Test]
  public void A_negative_line_throws_as_the_box_does()
    => Assert.That(() => new ToolStripTextBox().GetFirstCharIndexFromLine(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
}
