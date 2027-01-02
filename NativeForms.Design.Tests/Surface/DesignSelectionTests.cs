namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#112: primary and secondary selection, and the form only ever selected alone.</summary>
[TestFixture]
internal sealed class DesignSelectionTests {
  private const string Root = DesignDocument.RootName;

  [Test]
  public void Given_Nothing_When_Read_Then_EmptyWithoutPrimary() {
    var selection = new DesignSelection();
    Assert.Multiple(() => {
      Assert.That(selection.Count, Is.Zero);
      Assert.That(selection.Primary, Is.Null);
    });
  }

  [Test]
  public void Given_Set_When_Read_Then_OnlyThatOneAndPrimary() {
    var selection = new DesignSelection();
    selection.Set(["a", "b"]);
    selection.Set("c");
    Assert.Multiple(() => {
      Assert.That(selection.Names, Is.EqualTo(new[] { "c" }));
      Assert.That(selection.Primary, Is.EqualTo("c"));
    });
  }

  [Test]
  public void Given_SetWithDuplicatesAndTheForm_When_Read_Then_DistinctWithoutTheForm() {
    var selection = new DesignSelection();
    selection.Set([Root, "a", "b", "a"]);
    Assert.That(selection.Names, Is.EqualTo(new[] { "a", "b" }));
  }

  [Test]
  public void Given_OnlyTheForm_When_Set_Then_TheFormIsSelected() {
    var selection = new DesignSelection();
    selection.Set([Root]);
    Assert.That(selection.Primary, Is.EqualTo(Root));
  }

  [Test]
  public void Given_Selection_When_Added_Then_TheNewOneIsPrimaryAndTheOthersStay() {
    var selection = new DesignSelection();
    selection.Set("a");
    selection.Add("b");
    Assert.That(selection.Names, Is.EqualTo(new[] { "b", "a" }));
  }

  [Test]
  public void Given_TheFormSelected_When_AComponentIsAdded_Then_TheFormIsDeselected() {
    var selection = new DesignSelection();
    selection.Set(Root);
    selection.Add("a");
    Assert.That(selection.Names, Is.EqualTo(new[] { "a" }));
  }

  [Test]
  public void Given_Components_When_TheFormIsAdded_Then_OnlyTheFormIsSelected() {
    var selection = new DesignSelection();
    selection.Set(["a", "b"]);
    selection.Add(Root);
    Assert.That(selection.Names, Is.EqualTo(new[] { Root }));
  }

  [Test]
  public void Given_Selected_When_Toggled_Then_DeselectedAndTheNextBecomesPrimary() {
    var selection = new DesignSelection();
    selection.Set(["a", "b"]);
    selection.Toggle("a");
    Assert.That(selection.Primary, Is.EqualTo("b"));
  }

  [Test]
  public void Given_Unselected_When_Toggled_Then_AddedAsPrimary() {
    var selection = new DesignSelection();
    selection.Set("a");
    selection.Toggle("b");
    Assert.That(selection.Names, Is.EqualTo(new[] { "b", "a" }));
  }

  [Test]
  public void Given_SecondarySelection_When_MadePrimary_Then_TheOthersStay() {
    var selection = new DesignSelection();
    selection.Set(["a", "b", "c"]);
    selection.MakePrimary("c");
    Assert.That(selection.Names, Is.EqualTo(new[] { "c", "a", "b" }));
  }

  [Test]
  public void Given_Unselected_When_MadePrimary_Then_SelectedAlone() {
    var selection = new DesignSelection();
    selection.Set(["a", "b"]);
    selection.MakePrimary("x");
    Assert.That(selection.Names, Is.EqualTo(new[] { "x" }));
  }

  [Test]
  public void Given_GoneNames_When_Retained_Then_DroppedInOrder() {
    var selection = new DesignSelection();
    selection.Set(["a", "b", "c"]);
    Assert.Multiple(() => {
      Assert.That(selection.Retain(n => n != "a"), Is.True);
      Assert.That(selection.Names, Is.EqualTo(new[] { "b", "c" }));
      Assert.That(selection.Retain(_ => true), Is.False);
    });
  }

  [Test]
  public void Given_Change_When_Made_Then_ChangedFiresOnlyOnRealChanges() {
    var selection = new DesignSelection();
    var changes = 0;
    selection.Changed += (_, _) => ++changes;
    selection.Set("a");
    selection.Set("a");
    selection.MakePrimary("a");
    selection.Add("b");
    Assert.That(changes, Is.EqualTo(2));
  }

  [Test]
  public void Given_Null_When_Passed_Then_Refused() {
    var selection = new DesignSelection();
    Assert.Multiple(() => {
      Assert.Throws<ArgumentNullException>(() => selection.Add(null!));
      Assert.Throws<ArgumentNullException>(() => selection.Toggle(null!));
      Assert.Throws<ArgumentNullException>(() => selection.Set((IEnumerable<string>)null!));
    });
  }
}
