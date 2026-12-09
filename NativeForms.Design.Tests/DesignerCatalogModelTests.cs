using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#111: the catalog model's lookups and merging, independent of what the generator emits.</summary>
[TestFixture]
internal sealed class DesignerCatalogModelTests {
  private static DesignerTypeInfo Entry(string fullName, bool toolbox = true)
    => new(fullName, typeof(Button), "Controls", null!, toolbox, static () => new Button(), [], []);

  [Test]
  public void Given_TwoTypesWithOneSimpleName_When_Found_Then_OnlyTheFullNamesResolve() {
    var ours = Entry("Hawkynt.NativeForms.Button");
    var theirs = Entry("Vendor.Button");
    var catalog = new DesignerCatalog([ours, theirs], []);
    Assert.Multiple(() => {
      Assert.That(catalog.Find("Button"), Is.Null, "ambiguous");
      Assert.That(catalog.Find("Hawkynt.NativeForms.Button"), Is.SameAs(ours));
      Assert.That(catalog.Find("Vendor.Button"), Is.SameAs(theirs));
    });
  }

  [Test]
  public void Given_CatalogsWithTheSameType_When_Combined_Then_TheEarlierWins() {
    var first = Entry("Vendor.Gauge");
    var second = Entry("Vendor.Gauge");
    var combined = DesignerCatalog.Combine(new([first], ["Vendor.Mood"]), new([second, Entry("Other.Dial")], ["Other.Mood", "Vendor.Mood"]));
    Assert.Multiple(() => {
      Assert.That(combined.Find("Gauge"), Is.SameAs(first));
      Assert.That(combined.Types, Has.Count.EqualTo(2));
      Assert.That(combined.EnumTypes, Is.EqualTo(new[] { "Vendor.Mood", "Other.Mood" }));
      Assert.That(combined.IsEnumType("Mood"), Is.True);
    });
  }

  [Test]
  public void Given_NoTypes_When_Queried_Then_EverythingIsEmpty() {
    var empty = DesignerCatalog.Combine();
    Assert.Multiple(() => {
      Assert.That(empty.Types, Is.Empty);
      Assert.That(empty.Toolbox, Is.Empty);
      Assert.That(empty.Find("Button"), Is.Null);
      Assert.That(empty.IsEnumType("DockStyle"), Is.False);
    });
  }

  [Test]
  public void Given_AGlobalNamespaceType_When_Found_Then_ItsNameIsItsFullName() {
    var type = Entry("Gadget");
    Assert.Multiple(() => {
      Assert.That(type.Name, Is.EqualTo("Gadget"));
      Assert.That(type.IconKey, Is.EqualTo("Gadget"), "the icon key defaults to the simple name");
      Assert.That(new DesignerCatalog([type], []).Find("Gadget"), Is.SameAs(type));
    });
  }

  [Test]
  public void Given_NullArguments_When_Used_Then_TheyThrow() {
    var catalog = new DesignerCatalog([], []);
    var property = new DesignerPropertyInfo("Text", typeof(string), static o => ((Control)o).Text, static (o, v) => ((Control)o).Text = (string)v!, "Misc", null, false, null);
    Assert.Multiple(() => {
      Assert.That(() => new DesignerCatalog(null!, []), Throws.ArgumentNullException);
      Assert.That(() => new DesignerCatalog([], null!), Throws.ArgumentNullException);
      Assert.That(() => catalog.Find(null!), Throws.ArgumentNullException);
      Assert.That(() => catalog.IsEnumType(null!), Throws.ArgumentNullException);
      Assert.That(() => DesignerCatalog.Combine(null!), Throws.ArgumentNullException);
      Assert.That(() => property.GetValue(null!), Throws.ArgumentNullException);
      Assert.That(() => property.SetValue(null!, "x"), Throws.ArgumentNullException);
      Assert.That(() => Entry("X").GetDefaultValue(null!), Throws.ArgumentNullException);
      Assert.That(() => Entry("X").ShouldSerialize(null!, property), Throws.ArgumentNullException);
      Assert.That(() => new DesignerPropertyInfo("P", typeof(int), null!, static (_, _) => { }, "Misc", null, false, null), Throws.ArgumentNullException);
    });
  }
}
