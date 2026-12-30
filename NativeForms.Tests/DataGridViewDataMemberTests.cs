namespace Hawkynt.NativeForms.Tests;

/// <summary>#469: <see cref="DataGridView.DataMember"/> picks the list a member of the data source names.</summary>
[TestFixture]
internal sealed class DataGridViewDataMemberTests {
  [Test]
  public void DataMember_shows_the_list_the_member_names_and_raises_its_changed_event() {
    var roster = new BoundRoster();
    var grid = new DataGridView();
    var changed = 0;
    grid.DataMemberChanged += (_, _) => ++changed;

    grid.DataSource = roster.Teams;
    Assert.That(grid.Items, Has.Count.EqualTo(2), "the teams themselves");

    grid.DataMember = "Members";
    grid.DataMember = "Members";
    Assert.Multiple(() => {
      Assert.That(grid.Items, Is.EqualTo(roster.Teams[0].Members), "the first team's members");
      Assert.That(changed, Is.EqualTo(1));
    });

    grid.DataMember = null!;
    Assert.Multiple(() => {
      Assert.That(grid.DataMember, Is.Empty);
      Assert.That(grid.Items, Has.Count.EqualTo(2));
    });
  }

  [Test]
  public void Over_a_binding_source_DataMember_shows_the_current_items_list() {
    var roster = new BoundRoster();
    var source = new BindingSource { DataSource = roster.Teams };
    source.MoveNext();
    var grid = new DataGridView { DataMember = "Members" };

    grid.DataSource = source;

    Assert.That(grid.Items, Is.EqualTo(roster.Teams[1].Members));
  }
}
