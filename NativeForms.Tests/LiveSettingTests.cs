using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Live regions (#441): a <see cref="Label"/> or a <see cref="ToolStripStatusLabel"/> whose
/// <c>LiveSetting</c> is not <see cref="AutomationLiveSetting.Off"/> has its new text announced by the
/// accessibility peer when it changes.
/// </summary>
[TestFixture]
internal sealed class LiveSettingTests {
  private static (Form Form, HeadlessBackend Backend) Show(Control control) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(control);
    form.RealizeWindow(backend);
    return (form, backend);
  }

  [Test]
  public void Given_ALabel_Then_LiveSettingIsOff() => Assert.That(new Label().LiveSetting, Is.EqualTo(AutomationLiveSetting.Off));

  [Test]
  public void Given_APoliteLabel_When_ItsTextChanges_Then_ThePeerAnnouncesIt() {
    var label = new Label { Text = "Ready", LiveSetting = AutomationLiveSetting.Polite };
    Show(label);
    var peer = (HeadlessPeer)label.Peer!;

    label.Text = "Saved";

    Assert.That(peer.LiveRegions, Is.EqualTo(new[] { ("Saved", AutomationLiveSetting.Polite) }));
  }

  [Test]
  public void Given_AnAssertiveLabel_Then_TheAnnouncementIsAssertive_WithoutTheMnemonicMarker() {
    var label = new Label { LiveSetting = AutomationLiveSetting.Assertive };
    Show(label);

    label.Text = "&Error";

    Assert.That(((HeadlessPeer)label.Peer!).LiveRegions, Is.EqualTo(new[] { ("Error", AutomationLiveSetting.Assertive) }));
  }

  [Test]
  public void Given_ALabelWithLiveSettingOff_When_ItsTextChanges_Then_NothingIsAnnounced() {
    var label = new Label { LiveSetting = AutomationLiveSetting.Polite };
    label.LiveSetting = AutomationLiveSetting.Off;
    Show(label);

    label.Text = "Saved";

    Assert.That(((HeadlessPeer)label.Peer!).LiveRegions, Is.Empty);
  }

  [Test]
  public void Given_AStatusLabel_When_ItsTextChanges_Then_TheStripsPeerAnnouncesIt() {
    var status = new ToolStripStatusLabel("Ready") { LiveSetting = AutomationLiveSetting.Polite };
    var quiet = new ToolStripStatusLabel("Ln 1");
    var strip = new StatusStrip();
    strip.Items.Add(status);
    strip.Items.Add(quiet);
    Show(strip);
    var peer = (HeadlessPeer)strip.Peer!;

    status.Text = "3 files copied";
    quiet.Text = "Ln 2";

    Assert.That(peer.LiveRegions, Is.EqualTo(new[] { ("3 files copied", AutomationLiveSetting.Polite) }));
  }

  [Test]
  public void Given_ALiveLinkLabel_When_ItsTextChanges_Then_ThePeerAnnouncesIt() {
    var link = new LinkLabel { LiveSetting = AutomationLiveSetting.Polite };
    Show(link);

    link.Text = "3 updates";

    Assert.That(((HeadlessPeer)link.Peer!).LiveRegions, Is.EqualTo(new[] { ("3 updates", AutomationLiveSetting.Polite) }));
  }

  [Test]
  public void Given_AStatusLabel_Then_LiveSettingIsOff() => Assert.That(new ToolStripStatusLabel().LiveSetting, Is.EqualTo(AutomationLiveSetting.Off));
}
