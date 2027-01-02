using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <c>OwnedForms</c>, <c>AddOwnedForm</c>/<c>RemoveOwnedForm</c>, <c>Modal</c> and <c>ShowWithoutActivation</c>.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class FormOwnedFormsTests {
  [Test]
  public void OwnedForms_lists_the_forms_whose_owner_is_this_one_in_the_order_they_got_it() {
    var main = new Form();
    var find = new Form { Owner = main };
    var tool = new Form();
    tool.Owner = main;

    Assert.Multiple(() => {
      Assert.That(main.OwnedForms, Is.EqualTo(new[] { find, tool }));
      Assert.That(find.OwnedForms, Is.Empty);
    });
  }

  [Test]
  public void Changing_or_clearing_the_owner_takes_the_form_out_of_the_old_owners_list() {
    var first = new Form();
    var second = new Form();
    var tool = new Form { Owner = first };

    tool.Owner = second;
    var afterMove = (first.OwnedForms, second.OwnedForms);
    tool.Owner = null;

    Assert.Multiple(() => {
      Assert.That(afterMove.Item1, Is.Empty);
      Assert.That(afterMove.Item2, Is.EqualTo(new[] { tool }));
      Assert.That(second.OwnedForms, Is.Empty);
    });
  }

  [Test]
  public void AddOwnedForm_and_RemoveOwnedForm_set_and_clear_the_owner() {
    var main = new Form();
    var other = new Form();
    var tool = new Form();

    main.AddOwnedForm(tool);
    var owner = tool.Owner;
    other.RemoveOwnedForm(tool);
    var stillOwned = tool.Owner;
    main.RemoveOwnedForm(tool);
    main.AddOwnedForm(null);
    main.RemoveOwnedForm(null);

    Assert.Multiple(() => {
      Assert.That(owner, Is.SameAs(main));
      Assert.That(stillOwned, Is.SameAs(main), "another form cannot release it");
      Assert.That(tool.Owner, Is.Null);
      Assert.That(main.OwnedForms, Is.Empty);
    });
  }

  [Test]
  public void Modal_is_true_only_while_the_form_runs_as_a_dialog() {
    var backend = new HeadlessBackend();
    var dialog = new Form();
    var during = false;
    dialog.Shown += (_, _) => {
      during = dialog.Modal;
      dialog.Close();
    };
    var before = dialog.Modal;

    dialog.ShowDialog(null, backend);

    Assert.Multiple(() => {
      Assert.That(before, Is.False);
      Assert.That(during, Is.True);
      Assert.That(dialog.Modal, Is.False);
    });
  }

  private sealed class Toast : Form {
    protected override bool ShowWithoutActivation => true;
  }

  [Test]
  public void A_form_that_shows_without_activation_asks_its_window_to_show_inactive() {
    var backend = new HeadlessBackend();
    var main = new Form();
    var toast = new Toast();
    var plain = new Form();
    bool? toastInactive = null, plainInactive = null;
    backend.RunAction = () => {
      toast.Show();
      plain.Show();
      toastInactive = ((HeadlessWindowPeer)toast.WindowPeer!).ShownWithoutActivation;
      plainInactive = ((HeadlessWindowPeer)plain.WindowPeer!).ShownWithoutActivation;
      toast.Close();
      plain.Close();
    };

    Application.Run(main, backend);

    Assert.Multiple(() => {
      Assert.That(toastInactive, Is.True);
      Assert.That(plainInactive, Is.False);
    });
  }
}
