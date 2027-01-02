using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #138: <see cref="Form.Owner"/> — an owned window stays above its owner, the way a floating tool pane
/// does in Windows Forms and Visual Studio, instead of disappearing behind it when the owner is clicked.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed partial class FormOwnerTests {
  private static HeadlessWindowPeer PeerOf(Form form) => (HeadlessWindowPeer)form.WindowPeer!;

  [Test]
  public void Given_an_owner_set_before_the_form_is_shown_then_its_window_is_owned_by_the_owners() {
    var backend = new HeadlessBackend();
    var main = new Form();
    var tool = new Form { Owner = main };
    Hawkynt.NativeForms.Backends.IWindowPeer? owner = null, mainWindow = null;
    backend.RunAction = () => {
      tool.Show();
      owner = PeerOf(tool).LastOwner;
      mainWindow = main.WindowPeer;
      tool.Close();
    };

    Application.Run(main, backend);

    Assert.That(owner, Is.Not.Null.And.SameAs(mainWindow));
  }

  [Test]
  public void Given_a_shown_form_when_its_owner_changes_then_the_window_follows_and_null_clears_it() {
    var backend = new HeadlessBackend();
    var main = new Form();
    var tool = new Form();
    IWindowPeerProbe? afterSet = null, afterClear = null;
    backend.RunAction = () => {
      tool.Show();
      tool.Owner = main;
      afterSet = new(PeerOf(tool).LastOwner);
      tool.Owner = null;
      afterClear = new(PeerOf(tool).LastOwner);
      tool.Close();
    };

    Application.Run(main, backend);

    Assert.Multiple(() => {
      Assert.That(afterSet!.Owner, Is.SameAs(main.WindowPeer));
      Assert.That(afterClear!.Owner, Is.Null);
      Assert.That(tool.Owner, Is.Null);
    });
  }

  [Test]
  public void A_form_cannot_own_itself() {
    var form = new Form();

    Assert.Throws<ArgumentException>(() => form.Owner = form);
  }

  [Test]
  public void Ownership_cannot_form_a_cycle() {
    var a = new Form();
    var b = new Form { Owner = a };

    Assert.Multiple(() => {
      Assert.Throws<ArgumentException>(() => a.Owner = b);
      Assert.That(a.Owner, Is.Null, "the rejected value is not kept");
    });
  }

  [Test]
  public void A_floated_dock_pane_is_owned_by_the_form_holding_the_dock_panel() {
    var backend = new HeadlessBackend();
    var main = new Form();
    var dock = new DockPanel { Dock = DockStyle.Fill };
    main.Controls.Add(dock);
    var pane = new DockContent("p");
    Form? floatWindow = null;
    backend.RunAction = () => {
      dock.AddDocument(pane);
      pane.Float();
      floatWindow = pane.Parent as Form;
    };

    Application.Run(main, backend);

    Assert.That(floatWindow?.Owner, Is.SameAs(main));
  }

  [Test]
  public void On_Win32_the_owner_is_the_native_owner_window() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Reads the real Win32 owner.");

    using var owner = new WindowPeer();
    using var owned = new WindowPeer();

    owned.SetOwner(owner);
    var set = NativeMethods.GetWindow(owned.Handle, NativeMethods.GW_OWNER);
    owned.SetOwner(null);
    var cleared = NativeMethods.GetWindow(owned.Handle, NativeMethods.GW_OWNER);

    Assert.Multiple(() => {
      Assert.That(set, Is.EqualTo(owner.Handle));
      Assert.That(cleared, Is.EqualTo((nint)0));
    });
  }

  /// <summary>Snapshot of the owner a peer held at one moment.</summary>
  private sealed partial record IWindowPeerProbe(Backends.IWindowPeer? Owner);
}
