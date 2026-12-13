using System.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#261: the base of a project's user controls.</summary>
[TestFixture]
internal sealed class UserControlTests {
  private sealed class AddressBox : UserControl {
    public AddressBox() {
      this.Size = new(300, 60);
      this.Controls.Add(new Label { Text = "Street", Bounds = new(4, 6, 60, 20) });
      this.Controls.Add(new TextBox { Bounds = new(70, 4, 220, 23), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right });
    }
  }

  [Test]
  public void A_user_control_is_a_panel_that_lays_out_its_own_controls_where_a_form_puts_it() {
    var form = new Form { ClientSize = new(500, 200) };
    var box = new AddressBox { Location = new(10, 10) };
    form.Controls.Add(box);
    box.Width = 400;
    Assert.Multiple(() => {
      Assert.That(box, Is.InstanceOf<Panel>());
      Assert.That(box.Controls.Select(c => c.Text).ToArray(), Is.EqualTo(new[] { "Street", "" }));
      Assert.That(box.Controls[1].Width, Is.EqualTo(320), "the anchored box grows with it");
      Assert.That(box.Controls[1].Bounds.Location, Is.EqualTo(new Point(70, 4)));
    });

    box.ClientSize = new(250, 40);
    Assert.That((box.Size, box.Controls[1].Width), Is.EqualTo((new Size(250, 40), 170)), "ClientSize is its size, as for a form");
  }
}
