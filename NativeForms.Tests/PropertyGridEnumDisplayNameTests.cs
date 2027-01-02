using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// An enum row can show readable names ("SQL Server login") instead of member names (<c>SqlLogin</c>)
/// through a display-name delegate — reflection-free, so no attribute is read at run time.
/// </summary>
[TestFixture]
internal sealed class PropertyGridEnumDisplayNameTests {
  private enum Authentication { Integrated, SqlLogin, AzureAd }

  private static string Display(Authentication value) => value switch {
    Authentication.Integrated => "Windows authentication",
    Authentication.SqlLogin => "SQL Server login",
    _ => "Microsoft Entra ID",
  };

  [Test]
  public void The_row_offers_and_shows_the_display_names() {
    var auth = Authentication.SqlLogin;
    var row = new PropertyGrid().AddEnumRow("Auth", () => auth, v => auth = v, Display);

    Assert.Multiple(() => {
      Assert.That(row.Choices, Is.EqualTo(new[] { "Windows authentication", "SQL Server login", "Microsoft Entra ID" }));
      Assert.That(row.Get(), Is.EqualTo("SQL Server login"));
      Assert.That(row.Editor, Is.EqualTo(PropertyGridEditor.Choice));
    });
  }

  [Test]
  public void Picking_a_display_name_sets_its_member() {
    var auth = Authentication.Integrated;
    var row = new PropertyGrid().AddEnumRow("Auth", () => auth, v => auth = v, Display);

    row.Set!("Microsoft Entra ID");

    Assert.That(auth, Is.EqualTo(Authentication.AzureAd));
  }

  [Test]
  public void An_unknown_name_leaves_the_value_alone() {
    var auth = Authentication.SqlLogin;
    var row = new PropertyGrid().AddEnumRow("Auth", () => auth, v => auth = v, Display);

    row.Set!("SqlLogin-typo");

    Assert.That(auth, Is.EqualTo(Authentication.SqlLogin));
  }

  [Test]
  public void Category_and_description_are_applied() {
    var row = new PropertyGrid().AddEnumRow("Auth", () => Authentication.Integrated, _ => { }, Display, "Connection", "How to log in.");

    Assert.Multiple(() => {
      Assert.That(row.Category, Is.EqualTo("Connection"));
      Assert.That(row.Description, Is.EqualTo("How to log in."));
    });
  }

  [Test]
  public void A_null_display_name_delegate_throws()
      => Assert.Throws<ArgumentNullException>(() => new PropertyGrid().AddEnumRow("Auth", () => Authentication.Integrated, _ => { }, (Func<Authentication, string>)null!));

  [Test]
  public void The_cell_paints_the_display_name() {
    var grid = new PropertyGrid { Bounds = new(0, 0, 300, 300) };
    grid.AddEnumRow("Auth", () => Authentication.SqlLogin, _ => { }, Display);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);

    var g = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, grid.Peer)).RaisePaint();

    Assert.That(g.TextRects.Any(t => t.Text == "SQL Server login"), Is.True);
  }
}
