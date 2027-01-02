using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #771: the label's image hooks and widths, the link label's cursor and hit test, the tip arguments' public
/// constructors, and an owner's close reaching its owned forms with <see cref="CloseReason.FormOwnerClosing"/>.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed partial class LabelAndTipMembersTests {
  private sealed partial class Picture(int width, int height) : IImage {
    public int Width => width;
    public int Height => height;
    public void Dispose() { }
  }

  private sealed class ProbeLabel : Label {
    public readonly List<(IImage Image, Rectangle Bounds, ContentAlignment Align)> Drawn = [];

    public Rectangle Place(IImage image, Rectangle r, ContentAlignment align) => this.CalcImageRenderBounds(image, r, align);

    public bool Transparent {
      get => this.RenderTransparent;
      set => this.RenderTransparent = value;
    }

    protected override void DrawImage(IGraphics g, IImage image, Rectangle r, ContentAlignment align) => this.Drawn.Add((image, r, align));
  }

  private sealed class ProbeLinkLabel : LinkLabel {
    public Link? At(int x, int y) => this.PointInLink(x, y);

    public Cursor? Override {
      get => this.OverrideCursor;
      set => this.OverrideCursor = value;
    }
  }

  [TestCase(ContentAlignment.TopLeft, 12, 22)]
  [TestCase(ContentAlignment.TopCenter, 30, 22)]
  [TestCase(ContentAlignment.TopRight, 46, 22)]
  [TestCase(ContentAlignment.MiddleLeft, 12, 35)]
  [TestCase(ContentAlignment.MiddleCenter, 30, 35)]
  [TestCase(ContentAlignment.BottomRight, 46, 46)]
  public void CalcImageRenderBounds_places_the_image_at_its_size_as_WinForms_does(ContentAlignment align, int x, int y) {
    var label = new ProbeLabel();

    var bounds = label.Place(new Picture(20, 10), new(10, 20, 60, 40), align);

    Assert.That(bounds, Is.EqualTo(new Rectangle(x, y, 20, 10)));
  }

  [Test]
  public void The_label_paints_its_image_through_the_overridable_DrawImage() {
    var backend = new HeadlessBackend();
    var picture = new Picture(16, 16);
    var label = new ProbeLabel { Image = picture, Bounds = new(0, 0, 80, 30) };
    var form = new Form();
    form.Controls.Add(label);
    Application.Run(form, backend);

    label.Invalidate();
    backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();

    Assert.That(label.Drawn, Is.Not.Empty);
    var (image, bounds, align) = label.Drawn[^1];
    Assert.Multiple(() => {
      Assert.That(image, Is.SameAs(picture));
      Assert.That(bounds.Size, Is.EqualTo(new Size(16, 16)), "the slot the layout gave the image");
      Assert.That(align, Is.EqualTo(ContentAlignment.MiddleCenter));
    });
  }

  [Test]
  public void RenderTransparent_follows_the_back_colour_and_ignores_writes() {
    var label = new ProbeLabel();
    var opaque = label.Transparent;
    label.Transparent = true;
    var afterWrite = label.Transparent;
    label.BackColor = Color.Transparent;

    Assert.Multiple(() => {
      Assert.That(opaque, Is.False);
      Assert.That(afterWrite, Is.False, "the setter changes nothing, as in WinForms");
      Assert.That(label.Transparent, Is.True);
    });
  }

  [Test]
  public void PreferredWidth_is_the_one_line_width_and_the_current_width_before_realization() {
    var label = new Label { Text = "a fairly long caption", AutoSize = false, Width = 40 };
    var before = label.PreferredWidth;
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(label);
    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo(40));
      Assert.That(label.PreferredWidth, Is.EqualTo(label.PreferredSize.Width));
      Assert.That(label.PreferredWidth, Is.GreaterThan(40), "one line, not wrapped to the width it has");
    });
  }

  [Test]
  public void PointInLink_finds_the_link_under_a_point_and_null_elsewhere() {
    var backend = new HeadlessBackend();
    var label = new ProbeLinkLabel { Text = "open the site", AutoSize = false, Bounds = new(0, 0, 200, 30) };
    label.Links.Clear();
    label.Links.Add(5, 3);
    var form = new Form();
    form.Controls.Add(label);
    Application.Run(form, backend);
    label.Invalidate();
    backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();

    var hits = Enumerable.Range(0, 200).Select(x => label.At(x, 15)).Where(l => l is not null).Distinct().ToList();

    Assert.Multiple(() => {
      Assert.That(hits, Is.EqualTo(new[] { label.Links[0] }));
      Assert.That(label.At(1, 15), Is.Null, "the unlinked start of the text");
      Assert.That(label.At(199, 29), Is.Null, "past the text");
    });
  }

  [Test]
  public void OverrideCursor_shows_its_cursor_and_null_gives_the_ambient_one_back() {
    var label = new ProbeLinkLabel();
    var initially = label.Override;

    label.Override = Cursors.Cross;
    var shown = label.Cursor;
    label.Override = null;

    Assert.Multiple(() => {
      Assert.That(initially, Is.Null);
      Assert.That(shown, Is.SameAs(Cursors.Cross));
      Assert.That(label.Override, Is.Null);
      Assert.That(label.Cursor, Is.Not.SameAs(Cursors.Cross));
    });
  }

  [Test]
  public void Hovering_a_link_sets_the_hand_as_the_override_cursor() {
    var backend = new HeadlessBackend();
    var label = new ProbeLinkLabel { Text = "link", AutoSize = false, Bounds = new(0, 0, 200, 30) };
    var form = new Form();
    form.Controls.Add(label);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    label.Invalidate();
    canvas.RaisePaint();
    var onLink = Enumerable.Range(0, 200).First(x => label.At(x, 15) is not null);

    canvas.RaiseMouseMove(onLink, 15);
    var over = label.Override;
    canvas.RaiseMouseMove(199, 29);

    Assert.Multiple(() => {
      Assert.That(over, Is.SameAs(Cursors.Hand));
      Assert.That(label.Override, Is.Null);
    });
  }

  [Test]
  public void A_new_LinkCollection_is_a_view_onto_the_labels_links() {
    var label = new LinkLabel { Text = "one two" };
    var view = new LinkLabel.LinkCollection(label);

    view.Clear();
    view.Add(4, 3);

    Assert.Multiple(() => {
      Assert.That(label.Links, Has.Count.EqualTo(1));
      Assert.That(label.Links[0].Start, Is.EqualTo(4));
      Assert.Throws<ArgumentNullException>(() => _ = new LinkLabel.LinkCollection(null!));
    });
  }

  [Test]
  public void PopupEventArgs_built_by_code_carry_the_window_and_the_balloon_flag() {
    var control = new Button();

    var args = new PopupEventArgs(control, control, true, new Size(30, 20));

    Assert.Multiple(() => {
      Assert.That(args.AssociatedWindow, Is.SameAs(control));
      Assert.That(args.AssociatedControl, Is.SameAs(control));
      Assert.That(args.IsBalloon, Is.True);
      Assert.That(args.ToolTipSize, Is.EqualTo(new Size(30, 20)));
    });
  }

  [Test]
  public void The_tip_tells_Popup_whether_it_is_a_balloon_and_whose_window_it_is() {
    var backend = new HeadlessBackend();
    var panel = new Panel { Bounds = new(10, 10, 200, 150) };
    var form = new Form();
    form.Controls.Add(panel);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    var toolTip = new ToolTip { IsBalloon = true };
    toolTip.SetToolTip(panel, "hint");
    PopupEventArgs? seen = null;
    toolTip.Popup += (_, e) => seen = e;

    canvas.RaiseMouseMove(20, 30);
    backend.Timers[0].FireTick();

    Assert.Multiple(() => {
      Assert.That(seen, Is.Not.Null);
      Assert.That(seen!.IsBalloon, Is.True);
      Assert.That(seen.AssociatedWindow, Is.SameAs(panel));
    });
  }

  [Test]
  public void DrawToolTipEventArgs_built_by_code_draw_in_the_given_font_and_colours() {
    var graphics = new RecordingGraphics { Surface = new(0, 0, 120, 40) };
    var control = new Button();
    var font = new Font("Serif", 14);
    var args = new DrawToolTipEventArgs(graphics, control, control, new(0, 0, 120, 40), "tip", Color.Navy, Color.Gold, font);

    args.DrawBackground();
    args.DrawText(TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

    Assert.Multiple(() => {
      Assert.That(args.AssociatedWindow, Is.SameAs(control));
      Assert.That(args.Font, Is.EqualTo(font));
      Assert.That(graphics.Operations, Has.Some.StartsWith("fill #FF000080 0,0,120,40"));
      Assert.That(graphics.Operations, Has.Some.StartsWith("text \"tip\" #FFFFD700 MiddleRight"));
      Assert.That(graphics.DrewTextWithFont("tip", font), Is.True);
    });
  }

  [Test]
  public void The_tip_hands_its_draw_handler_the_theme_font() {
    var backend = new HeadlessBackend();
    var panel = new Panel { Bounds = new(10, 10, 200, 150) };
    var form = new Form();
    form.Controls.Add(panel);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    var toolTip = new ToolTip { OwnerDraw = true };
    toolTip.SetToolTip(panel, "hint");
    DrawToolTipEventArgs? seen = null;
    toolTip.Draw += (_, e) => seen = e;

    canvas.RaiseMouseMove(20, 30);
    backend.Timers[0].FireTick();
    backend.Created.OfType<HeadlessPopupPeer>().Single().RaisePaint();

    Assert.Multiple(() => {
      Assert.That(seen, Is.Not.Null);
      Assert.That(seen!.Font, Is.EqualTo(backend.Theme.DefaultFont));
      Assert.That(seen.AssociatedWindow, Is.SameAs(panel));
    });
  }

  [Test]
  public void Closing_an_owner_asks_its_owned_forms_first_and_closes_them_with_it() {
    var backend = new HeadlessBackend();
    var main = new Form();
    var tool = new Form();
    var sequence = new List<string>();
    main.FormClosing += (_, e) => sequence.Add($"main closing:{e.CloseReason}");
    main.FormClosed += (_, e) => sequence.Add($"main closed:{e.CloseReason}");
    tool.FormClosing += (_, e) => sequence.Add($"tool closing:{e.CloseReason}");
    tool.FormClosed += (_, e) => sequence.Add($"tool closed:{e.CloseReason}");
    backend.RunAction = () => {
      tool.Show(main);
      main.Close();
    };

    Application.Run(main, backend);

    Assert.That(sequence, Is.EqualTo(new[] {
      "tool closing:FormOwnerClosing",
      "main closing:ProgrammaticClosing",
      "tool closed:FormOwnerClosing",
      "main closed:ProgrammaticClosing",
    }));
  }

  [Test]
  public void An_owned_form_can_veto_its_owners_close() {
    var backend = new HeadlessBackend();
    var main = new Form();
    var tool = new Form();
    var mainCancelled = false;
    tool.FormClosing += (_, e) => e.Cancel = e.CloseReason == CloseReason.FormOwnerClosing;
    main.FormClosing += (_, e) => mainCancelled = e.Cancel;
    backend.RunAction = () => {
      tool.Show(main);
      main.Close();
    };

    Application.Run(main, backend);

    Assert.Multiple(() => {
      Assert.That(mainCancelled, Is.True, "the owner hears the veto as a preset Cancel");
      Assert.That(main.WindowPeer, Is.Not.Null, "the owner stays open");
      Assert.That(tool.WindowPeer, Is.Not.Null, "and so does the owned form");
    });
  }
}
