using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#512: the Hawkynt.NativeForms.WinForms compatibility members behave like WinForms.</summary>
[TestFixture]
internal sealed class WinFormsCompatTests {
  [Test]
  public void Given_UseWaitCursor_When_TurnedOn_Then_TheControlAndEveryChildShowTheWaitCursor() {
    var form = new Form();
    var panel = new Panel();
    var field = new TextBox { Cursor = Cursors.IBeam };
    var button = new Button();
    form.Controls.Add(panel);
    panel.Controls.Add(field);
    panel.Controls.Add(button);

    form.UseWaitCursor = true;

    Assert.Multiple(() => {
      Assert.That(form.UseWaitCursor, Is.True);
      Assert.That(panel.UseWaitCursor, Is.True, "WinForms sets it on every child");
      Assert.That(field.UseWaitCursor, Is.True);
      Assert.That(new[] { form.Cursor, panel.Cursor, field.Cursor, button.Cursor }, Is.All.SameAs(Cursors.Wait));
    });
  }

  [Test]
  public void Given_UseWaitCursor_When_TurnedOff_Then_EachControlGetsItsCursorBackAndInheritedOnesInheritAgain() {
    var form = new Form();
    var field = new TextBox { Cursor = Cursors.IBeam };
    var button = new Button();
    form.Controls.Add(field);
    form.Controls.Add(button);
    form.UseWaitCursor = true;

    form.UseWaitCursor = false;
    form.Cursor = Cursors.Hand;

    Assert.Multiple(() => {
      Assert.That(form.UseWaitCursor, Is.False);
      Assert.That(field.UseWaitCursor, Is.False);
      Assert.That(field.Cursor, Is.SameAs(Cursors.IBeam), "its own cursor comes back");
      Assert.That(button.Cursor, Is.SameAs(Cursors.Hand), "an inherited cursor follows the parent again");
    });
  }

  [Test]
  public void Given_UseWaitCursor_When_SetToItsCurrentValue_Then_NothingChanges() {
    var button = new Button { Cursor = Cursors.Hand };

    button.UseWaitCursor = false;
    button.UseWaitCursor = true;
    button.UseWaitCursor = true;
    button.UseWaitCursor = false;

    Assert.That(button.Cursor, Is.SameAs(Cursors.Hand));
  }

  [Test]
  public void Given_FlatAppearance_When_ItsMembersAreSet_Then_TheButtonsFlatColorsFollow() {
    var check = new CheckBox();

    check.FlatAppearance.BorderColor = System.Drawing.Color.Red;
    check.FlatAppearance.BorderSize = 0;
    check.FlatAppearance.CheckedBackColor = System.Drawing.Color.Orange;
    check.FlatAppearance.MouseDownBackColor = System.Drawing.Color.Blue;
    check.FlatAppearance.MouseOverBackColor = System.Drawing.Color.Lime;

    Assert.Multiple(() => {
      Assert.That(check.FlatBorderColor, Is.EqualTo(System.Drawing.Color.Red));
      Assert.That(check.FlatBorderSize, Is.Zero);
      Assert.That(check.FlatCheckedBackColor, Is.EqualTo(System.Drawing.Color.Orange));
      Assert.That(check.FlatMouseDownBackColor, Is.EqualTo(System.Drawing.Color.Blue));
      Assert.That(check.FlatMouseOverBackColor, Is.EqualTo(System.Drawing.Color.Lime));
      Assert.That(check.FlatAppearance.MouseOverBackColor, Is.EqualTo(System.Drawing.Color.Lime), "a fresh view reads the same");
      Assert.That(() => check.FlatAppearance.BorderSize = -1, Throws.TypeOf<ArgumentOutOfRangeException>(), "as in WinForms");
    });
  }
}
