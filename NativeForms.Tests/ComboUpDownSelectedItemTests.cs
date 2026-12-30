using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// WinForms' selection hooks and height of the list-backed pickers (#765): <c>ComboBox.OnSelectedItemChanged</c> and
/// <c>PreferredHeight</c>, and <c>DomainUpDown.OnSelectedItemChanged(object, EventArgs)</c>.
/// </summary>
[TestFixture]
internal sealed class ComboUpDownSelectedItemTests {
  private sealed class WatchedCombo : ComboBox {
    public List<string> Calls { get; } = [];

    protected override void OnSelectedItemChanged(EventArgs e) {
      this.Calls.Add("item");
      base.OnSelectedItemChanged(e);
    }

    protected override void OnSelectedIndexChanged(EventArgs e) {
      this.Calls.Add("index");
      base.OnSelectedIndexChanged(e);
    }
  }

  private sealed class WatchedUpDown : DomainUpDown {
    public List<string> Calls { get; } = [];

    public void Announce() => this.OnSelectedItemChanged(this, EventArgs.Empty);

    protected override void OnSelectedItemChanged(EventArgs e) {
      this.Calls.Add("toolkit");
      base.OnSelectedItemChanged(e);
    }
  }

  [Test]
  public void Given_code_selecting_an_item_Then_the_item_hook_runs_before_the_index_one() {
    var combo = new WatchedCombo();
    combo.Items.AddRange(["a", "b"]);
    combo.SelectedIndex = 1;
    combo.SelectedItem = "b";
    Assert.That(combo.Calls, Is.EqualTo(new[] { "item", "index" }));
  }

  [Test]
  public void Given_a_running_backend_Then_the_preferred_height_is_a_line_and_the_field_chrome() {
    var combo = new ComboBox();
    var form = new Form();
    form.Controls.Add(combo);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    Assert.That(combo.PreferredHeight, Is.EqualTo(backend.MeasureText("Ag", combo.Font).Height + 8));
  }

  [Test]
  public void Given_a_domain_up_down_When_the_winforms_shape_is_called_Then_the_hook_and_the_event_run() {
    var updown = new WatchedUpDown();
    var raised = 0;
    updown.SelectedItemChanged += (_, _) => ++raised;
    updown.Announce();
    Assert.That((string.Join(",", updown.Calls), raised), Is.EqualTo(("toolkit", 1)));
  }
}
