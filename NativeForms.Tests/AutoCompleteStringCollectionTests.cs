using System.ComponentModel;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="AutoCompleteStringCollection.CollectionChanged"/> and the settable
/// <see cref="TextBox.AutoCompleteCustomSource"/> (#766), with the notifications WinForms raises.
/// </summary>
[TestFixture]
internal sealed class AutoCompleteStringCollectionTests {
  private static List<(CollectionChangeAction Action, object? Element)> Watch(AutoCompleteStringCollection collection) {
    var seen = new List<(CollectionChangeAction, object?)>();
    collection.CollectionChanged += (_, e) => seen.Add((e.Action, e.Element));
    return seen;
  }

  [Test]
  public void Add_and_Insert_report_the_string_added() {
    var collection = new AutoCompleteStringCollection();
    var seen = Watch(collection);

    collection.Add("b");
    collection.Insert(0, "a");

    Assert.That(seen, Is.EqualTo(new[] { (CollectionChangeAction.Add, (object?)"b"), (CollectionChangeAction.Add, (object?)"a") }));
    Assert.That(collection, Is.EqualTo(new[] { "a", "b" }));
  }

  [Test]
  public void Remove_and_RemoveAt_report_the_string_removed() {
    var collection = new AutoCompleteStringCollection { "a", "b", "c" };
    var seen = Watch(collection);

    collection.Remove("b");
    collection.RemoveAt(0);

    Assert.That(seen, Is.EqualTo(new[] { (CollectionChangeAction.Remove, (object?)"b"), (CollectionChangeAction.Remove, (object?)"a") }));
  }

  [Test]
  public void Replacing_an_item_reports_the_removal_then_the_addition() {
    var collection = new AutoCompleteStringCollection { "old" };
    var seen = Watch(collection);

    collection[0] = "new";

    Assert.That(seen, Is.EqualTo(new[] { (CollectionChangeAction.Remove, (object?)"old"), (CollectionChangeAction.Add, (object?)"new") }));
  }

  [Test]
  public void AddRange_and_Clear_report_one_refresh_each() {
    var collection = new AutoCompleteStringCollection();
    var seen = Watch(collection);

    collection.AddRange("a", "b", "c");
    collection.Clear();

    Assert.That(seen, Is.EqualTo(new[] { (CollectionChangeAction.Refresh, (object?)null), (CollectionChangeAction.Refresh, (object?)null) }));
  }

  [Test]
  public void A_subclass_can_raise_the_notification_itself() {
    var collection = new Raising();
    var seen = Watch(collection);

    collection.Raise();

    Assert.That(seen, Is.EqualTo(new[] { (CollectionChangeAction.Refresh, (object?)null) }));
  }

  [Test]
  public void A_text_box_takes_an_assigned_source_and_completes_from_it() {
    var source = new AutoCompleteStringCollection { "apple", "apricot", "banana" };
    var box = new TextBox { AutoCompleteMode = AutoCompleteMode.Suggest, AutoCompleteSource = AutoCompleteSource.CustomSource };

    box.AutoCompleteCustomSource = source;

    Assert.That(box.AutoCompleteCustomSource, Is.SameAs(source));
    var form = new Form();
    form.Controls.Add(box);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    backend.Created.OfType<HeadlessTextBoxPeer>().Single().SimulateTyping("ap");
    Assert.That(box.SuggestionsForTest, Is.EqualTo(new[] { "apple", "apricot" }));
  }

  [Test]
  public void Assigning_null_leaves_an_empty_source() {
    var box = new TextBox();
    box.AutoCompleteCustomSource.Add("x");

    box.AutoCompleteCustomSource = null!;

    Assert.That(box.AutoCompleteCustomSource, Is.Empty);
  }

  private sealed class Raising : AutoCompleteStringCollection {
    public void Raise() => this.OnCollectionChanged(new(CollectionChangeAction.Refresh, null));
  }
}
