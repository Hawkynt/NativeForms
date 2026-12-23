using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

[TestFixture]
internal sealed class NotifyIconTests {
  [Test]
  public void Showing_realizes_the_peer_and_flushes_the_buffered_state() {
    var backend = new HeadlessBackend();
    using var icon = new NotifyIcon(backend) { Text = "Sync running" };
    icon.SetIcon(2, 2, new[] { 1, 2, 3, 4 });
    Assert.That(backend.NotifyIcons, Is.Empty, "nothing native exists while hidden");

    icon.Visible = true;

    var peer = backend.NotifyIcons.Single();
    Assert.Multiple(() => {
      Assert.That(peer.Visible, Is.True);
      Assert.That(peer.ToolTip, Is.EqualTo("Sync running"));
      Assert.That((peer.IconWidth, peer.IconHeight), Is.EqualTo((2, 2)));
      Assert.That(peer.IconPixels, Is.EqualTo(new[] { 1, 2, 3, 4 }));
    });
  }

  [Test]
  public void State_changes_forward_to_the_realized_peer() {
    var backend = new HeadlessBackend();
    using var icon = new NotifyIcon(backend) { Visible = true };
    var peer = backend.NotifyIcons.Single();

    icon.Text = "Done";
    icon.SetIcon(1, 1, new[] { 42 });
    icon.Visible = false;

    Assert.Multiple(() => {
      Assert.That(peer.ToolTip, Is.EqualTo("Done"));
      Assert.That(peer.IconPixels, Is.EqualTo(new[] { 42 }));
      Assert.That(peer.Visible, Is.False);
      Assert.That(backend.NotifyIcons, Has.Count.EqualTo(1), "hiding keeps the peer for the next show");
    });
  }

  [Test]
  public void SetIcon_validates_the_pixel_count() {
    using var icon = new NotifyIcon(new HeadlessBackend());
    Assert.Throws<ArgumentException>(() => icon.SetIcon(2, 2, new[] { 1, 2, 3 }));
    Assert.Throws<ArgumentOutOfRangeException>(() => icon.SetIcon(0, 2, Array.Empty<int>()));
  }

  [Test]
  public void Clicks_forward_from_the_shell() {
    var backend = new HeadlessBackend();
    using var icon = new NotifyIcon(backend) { Visible = true };
    var clicks = 0;
    var doubleClicks = 0;
    icon.Click += (sender, e) => {
      ++clicks;
      Assert.That(sender, Is.SameAs(icon));
      Assert.That(e, Is.SameAs(EventArgs.Empty));
    };
    icon.DoubleClick += (_, _) => ++doubleClicks;
    var peer = backend.NotifyIcons.Single();

    peer.FireClick();
    peer.FireClick();
    peer.FireDoubleClick();

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(2));
      Assert.That(doubleClicks, Is.EqualTo(1));
    });
  }

  [Test]
  public void Showing_without_a_running_loop_keeps_the_wish() {
    var icon = new NotifyIcon { Text = "Later" };

    icon.Visible = true; // no application loop: nothing to realize against yet

    Assert.That(icon.Visible, Is.True);
    icon.Dispose();
  }

  [Test]
  public void Dispose_removes_the_icon_and_releases_the_peer() {
    var backend = new HeadlessBackend();
    var icon = new NotifyIcon(backend) { Visible = true };
    var peer = backend.NotifyIcons.Single();

    icon.Dispose();

    Assert.Multiple(() => {
      Assert.That(peer.Disposed, Is.True);
      Assert.That(peer.Visible, Is.False);
      Assert.That(icon.Visible, Is.False);
    });
  }
}

/// <summary>#463: balloon tips, mouse events, the context menu and the icon image.</summary>
[TestFixture]
internal sealed class NotifyIconWinFormsTests {
  [Test]
  public void Given_ShowBalloonTip_Then_ANotificationShowsAndClickingItRaisesBalloonTipClicked() {
    var backend = new HeadlessBackend();
    using var icon = new NotifyIcon(backend) {
      Visible = true,
      BalloonTipTitle = "Sync",
      BalloonTipText = "All files are up to date.",
      BalloonTipIcon = ToolTipIcon.Info,
    };
    var events = new List<string>();
    icon.BalloonTipShown += (sender, _) => events.Add(sender == icon ? "shown" : "?");
    icon.BalloonTipClicked += (sender, _) => events.Add(sender == icon ? "clicked" : "?");
    icon.BalloonTipClosed += (sender, _) => events.Add(sender == icon ? "closed" : "?");
    var peer = backend.NotifyIcons.Single();

    icon.ShowBalloonTip(3000);
    peer.FireBalloon("shown");
    peer.FireBalloon("clicked");
    peer.FireBalloon("closed");

    Assert.Multiple(() => {
      Assert.That(peer.Balloons.Single(), Is.EqualTo(("Sync", "All files are up to date.", ToolTipIcon.Info, 3000)));
      Assert.That(events, Is.EqualTo(new[] { "shown", "clicked", "closed" }));
    });
  }

  [Test]
  public void Given_TheOverloadWithItsOwnContent_Then_TheBalloonPropertiesStayAsTheyAre() {
    var backend = new HeadlessBackend();
    using var icon = new NotifyIcon(backend) { BalloonTipText = "kept" };

    icon.ShowBalloonTip(0, null, "Disk almost full", ToolTipIcon.Warning);

    Assert.Multiple(() => {
      Assert.That(backend.NotifyIcons.Single().Balloons.Single(), Is.EqualTo(("", "Disk almost full", ToolTipIcon.Warning, 0)));
      Assert.That(icon.BalloonTipText, Is.EqualTo("kept"));
      Assert.That(icon.Visible, Is.False, "a notification does not put the icon in the tray");
    });
  }

  [Test]
  public void Given_NoBalloonText_Then_ShowBalloonTipThrowsAsInWinForms() {
    using var icon = new NotifyIcon(new HeadlessBackend());

    Assert.Multiple(() => {
      Assert.Throws<InvalidOperationException>(() => icon.ShowBalloonTip(1000));
      Assert.Throws<ArgumentException>(() => icon.ShowBalloonTip(1000, "t", "", ToolTipIcon.None));
      Assert.Throws<ArgumentOutOfRangeException>(() => icon.ShowBalloonTip(-1, "t", "x", ToolTipIcon.None));
    });
  }

  [Test]
  public void Given_MouseInput_Then_DownMoveAndUpForwardWithTheButtonAndScreenPosition() {
    var backend = new HeadlessBackend();
    using var icon = new NotifyIcon(backend) { Visible = true };
    var seen = new List<string>();
    icon.MouseDown += (sender, e) => seen.Add($"down {e.Button} {e.X},{e.Y} {sender == icon}");
    icon.MouseMove += (_, e) => seen.Add($"move {e.X},{e.Y}");
    icon.MouseUp += (_, e) => seen.Add($"up {e.Button}");
    var peer = backend.NotifyIcons.Single();

    peer.FireMouse("down", MouseButtons.Left, 1900, 1060);
    peer.FireMouse("move", MouseButtons.None, 1901, 1061);
    peer.FireMouse("up", MouseButtons.Left, 1901, 1061);

    Assert.That(seen, Is.EqualTo(new[] { "down Left 1900,1060 True", "move 1901,1061", "up Left" }));
  }

  [Test]
  public void Given_AContextMenuStrip_When_TheIconIsRightClicked_Then_TheMenuOpensAtThePointer() {
    var backend = new HeadlessBackend();
    using var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Exit"));
    using var icon = new NotifyIcon(backend) { Visible = true, ContextMenuStrip = menu };
    var opened = 0;
    menu.Opening += (_, _) => ++opened;
    var peer = backend.NotifyIcons.Single();

    peer.FireMouse("up", MouseButtons.Left, 10, 10);
    peer.FireMouse("up", MouseButtons.Right, 1900, 1060);

    var popup = backend.Created.OfType<HeadlessPopupPeer>().First();
    Assert.Multiple(() => {
      Assert.That(opened, Is.EqualTo(1), "only the right button opens it");
      Assert.That(popup.ShowCalls.First().Location, Is.EqualTo(new System.Drawing.Point(1900, 1060)));
    });
  }

  [Test]
  public void Given_AnIconImage_Then_ItsFirstFrameBecomesTheTrayIcon() {
    var backend = new HeadlessBackend();
    using var icon = new NotifyIcon(backend) { Visible = true };
    var image = new Drawing.AnimatedImage(new Drawing.DecodedImage(1, 2, [new Drawing.ImageFrame([7, 8], 0)]));

    icon.Icon = image;

    var peer = backend.NotifyIcons.Single();
    Assert.Multiple(() => {
      Assert.That(icon.Icon, Is.SameAs(image));
      Assert.That((peer.IconWidth, peer.IconHeight), Is.EqualTo((1, 2)));
      Assert.That(peer.IconPixels, Is.EqualTo(new[] { 7, 8 }));
      Assert.Throws<ArgumentException>(() => icon.Icon = new HeadlessImage(1, 1, [0]), "no pixels to hand over");
    });

    icon.SetIcon(1, 1, [9]);
    Assert.That(icon.Icon, Is.Null, "pixels set directly replace the image");
  }
}
