using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>The members a drop-down shares with the strips (#1030): renderer colours, own colours and font, size,
/// enabled state, and the ones kept for code that reads them.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class ToolStripDropDownLookTests {
  [TearDown]
  public void Reset() => ToolStripManager.Renderer = null!;

  private sealed class Table : ProfessionalColorTable {
    public override Color ToolStripDropDownBackground => Color.FromArgb(0x10, 0x20, 0x30);
    public override Color MenuItemSelected => Color.FromArgb(0x40, 0x50, 0x60);
    public override Color MenuBorder => Color.FromArgb(0x70, 0x80, 0x90);
  }

  private static ToolStripProfessionalRenderer Styled() => new(new Table());

  private static ContextMenuStrip Menu(params string[] captions) {
    var menu = new ContextMenuStrip();
    foreach (var caption in captions)
      menu.Items.Add(new ToolStripMenuItem(caption));
    return menu;
  }

  private static HeadlessBackend Open(ToolStripDropDown menu) {
    var backend = new HeadlessBackend();
    var panel = new Panel { Bounds = new(10, 10, 200, 150) };
    var form = new Form();
    form.Controls.Add(panel);
    Application.Run(form, backend);
    menu.Show(panel, new Point(0, 0));
    return backend;
  }

  private static HeadlessPopupPeer Popup(HeadlessBackend backend, int index = 0) => backend.Created.OfType<HeadlessPopupPeer>().ElementAt(index);

  private static List<string> Paint(HeadlessBackend backend, int index = 0) => Popup(backend, index).RaisePaint().Operations;

  private static string Hex(Color color) => $"#{color.ToArgb():X8}";

  [Test]
  public void Given_ARendererWithItsOwnColours_Then_TheMenuIsPaintedInThem() {
    var menu = Menu("Copy", "Paste");
    menu.Renderer = Styled();
    var backend = Open(menu);
    Popup(backend).RaiseMouseMove(20, 5);

    var painted = Paint(backend);

    Assert.Multiple(() => {
      Assert.That(menu.RenderMode, Is.EqualTo(ToolStripRenderMode.Custom));
      Assert.That(painted[0], Does.StartWith("fill #FF102030"));
      Assert.That(painted, Has.Some.StartsWith("fill #FF405060"), "the hot row");
      Assert.That(painted[^1], Does.Contain("#FF708090"), "the border");
    });
  }

  [Test]
  public void Given_NoRendererColours_Then_TheMenuStaysInTheTheme() {
    var menu = Menu("Copy");
    menu.RenderMode = ToolStripRenderMode.System;
    var backend = Open(menu);

    Assert.That(Paint(backend)[0], Does.StartWith("fill " + Hex(backend.Theme.ControlBackground)));
    Assert.That(menu.Renderer, Is.InstanceOf<ToolStripSystemRenderer>());
  }

  [Test]
  public void Given_AStripWithARenderer_Then_TheDropDownsOfItsItemsFollowIt_AndAnAssignedOneFollowsTheManager() {
    var strip = new MenuStrip { Renderer = Styled() };
    var file = new ToolStripMenuItem("File");
    file.DropDownItems.Add(new ToolStripMenuItem("Open"));
    strip.Items.Add(file);
    var menu = Menu("Copy");

    Assert.That(file.DropDown.Renderer, Is.SameAs(strip.Renderer));
    Assert.That(menu.Renderer, Is.SameAs(ToolStripManager.Renderer));

    var custom = Styled();
    ToolStripManager.Renderer = custom;
    Assert.That(menu.Renderer, Is.SameAs(custom));
  }

  [Test]
  public void Given_ARenderMode_Then_ItReplacesTheRenderer_AndCustomCannotBeChosen() {
    var menu = new ContextMenuStrip { Renderer = Styled() };

    menu.RenderMode = ToolStripRenderMode.Professional;

    Assert.That((menu.RenderMode, menu.Renderer is ToolStripProfessionalRenderer { }), Is.EqualTo((ToolStripRenderMode.Professional, true)));
    menu.Renderer = null!;
    Assert.That(menu.RenderMode, Is.EqualTo(ToolStripRenderMode.ManagerRenderMode));
    Assert.Throws<NotSupportedException>(() => menu.RenderMode = ToolStripRenderMode.Custom);
    Assert.Throws<ArgumentOutOfRangeException>(() => menu.RenderMode = (ToolStripRenderMode)9);
  }

  [Test]
  public void Given_ItsOwnColoursAndFont_Then_TheyArePainted_AndEmptyGoesBack() {
    var menu = Menu("Copy");
    menu.BackColor = Color.FromArgb(1, 2, 3);
    menu.ForeColor = Color.FromArgb(4, 5, 6);
    var backend = Open(menu);
    var painted = Paint(backend);

    Assert.Multiple(() => {
      Assert.That(painted[0], Does.StartWith("fill #FF010203"));
      Assert.That(painted, Has.Some.Contains("Copy").And.Some.Contains("#FF040506"));
      Assert.That((menu.BackColor, menu.ForeColor), Is.EqualTo((Color.FromArgb(1, 2, 3), Color.FromArgb(4, 5, 6))));
    });
    menu.BackColor = Color.Empty;
    Assert.That(menu.BackColor, Is.EqualTo(backend.Theme.ControlBackground));
  }

  [Test]
  public void Given_AnOpenAndAClosedMenu_Then_SizeIsItsPopups_AndTheSizeItWouldOpenWith() {
    var menu = Menu("Copy", "Paste");
    Assert.That(menu.Size, Is.EqualTo(Size.Empty), "no backend to measure on yet");
    var backend = Open(menu);
    var shown = Popup(backend).ShowCalls.Single().Size;

    Assert.That((menu.Size, menu.Width, menu.Height), Is.EqualTo((shown, shown.Width, shown.Height)));
    menu.Close();
    Assert.That(menu.Size, Is.EqualTo(shown));
    menu.Items.Add(new ToolStripMenuItem("Delete"));
    Assert.That(menu.Height, Is.EqualTo(shown.Height + backend.Theme.RowHeight));
  }

  [Test]
  public void Given_AFixedOrALeastSize_Then_TheMenuOpensWithIt_AndASizeAloneIsMeasuredOver() {
    var menu = Menu("Copy");
    menu.Size = new(1, 1);
    menu.MinimumSize = new(400, 0);
    var backend = Open(menu);
    Assert.That(menu.Size, Is.EqualTo(new Size(400, 2 + backend.Theme.RowHeight)));

    menu.Close();
    menu.AutoSize = false;
    menu.Size = new(120, 90);
    Assert.That(Popup(Open(menu)).ShowCalls.Single().Size, Is.EqualTo(new Size(120, 90)));
  }

  [Test]
  public void Given_ADisabledMenu_Then_ItsItemsAreDisabledAndClickNothing() {
    var menu = Menu("Copy");
    var clicked = 0;
    menu.Items[0].Click += (_, _) => ++clicked;

    menu.Enabled = false;
    var popup = Popup(Open(menu));
    popup.RaiseMouseDown(20, 5);

    Assert.That((menu.Items[0].Enabled, clicked), Is.EqualTo((false, 0)));
    menu.Enabled = true;
    Assert.That(menu.Items[0].Enabled, Is.True);
  }

  [Test]
  public void Given_WhatGeneratedAndLibraryCodeSets_Then_ItReadsBack() {
    var menu = new ContextMenuStrip();
    Assert.That((menu.Name, menu.Padding, menu.Margin, menu.AutoSize, menu.Enabled, menu.Focused, menu.IsDisposed),
      Is.EqualTo((string.Empty, Padding.Empty, Padding.Empty, true, true, false, false)));

    menu.SuspendLayout();
    menu.Name = "edit";
    menu.Padding = new(1);
    menu.Margin = new(2);
    menu.ResumeLayout(false);
    menu.PerformLayout();
    menu.Dispose();

    Assert.That((menu.Name, menu.Padding, menu.Margin, menu.IsDisposed), Is.EqualTo(("edit", new Padding(1), new Padding(2), true)));
  }

  [Test]
  public void Given_AnyStrip_When_HeldAsIToolStrip_Then_ItsRendererCanBeSet() {
    IToolStrip[] strips = [new ToolStrip(), new MenuStrip(), new StatusStrip(), new ContextMenuStrip()];
    var renderer = Styled();
    foreach (var strip in strips)
      strip.Renderer = renderer;

    Assert.That(strips.Select(static s => s.RenderMode), Is.All.EqualTo(ToolStripRenderMode.Custom));
  }
}
