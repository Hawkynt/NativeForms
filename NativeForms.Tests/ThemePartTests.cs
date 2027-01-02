using System.Drawing;
#if !NETFRAMEWORK // .NET Framework gets these aliases globally (build/NetFrameworkAliases.cs)
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #129: owner-drawn controls ask the surface for the platform's own parts first, and draw the
/// toolkit's rendering only when the surface declines — so a painted twin matches the stock control
/// beside it in whatever visual style the desktop runs.
/// </summary>
[TestFixture]
internal sealed partial class ThemePartTests {
  private static RecordingGraphics Paint(Control control, bool acceptParts = true, Size? size = null, ITheme? theme = null) {
    var backend = new HeadlessBackend();
    if (theme is not null)
      backend.Theme = theme;

    control.Bounds = new(Point.Empty, size ?? new Size(160, 24));
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    var graphics = new RecordingGraphics { AcceptsThemeParts = acceptParts, Surface = new(Point.Empty, control.Size) };
    canvas.RaisePaint(graphics);
    return graphics;
  }

  private static string[] Parts(RecordingGraphics g) => g.Operations.Where(o => o.StartsWith("part ", StringComparison.Ordinal)).ToArray();

  [TestCase(CheckState.Unchecked, true, "Normal")]
  [TestCase(CheckState.Checked, true, "Checked")]
  [TestCase(CheckState.Indeterminate, true, "Mixed")]
  [TestCase(CheckState.Checked, false, "Disabled, Checked")]
  [TestCase(CheckState.Indeterminate, false, "Disabled, Mixed")]
  public void Given_a_part_renderer_when_a_check_box_paints_then_its_square_is_the_platform_part(CheckState state, bool enabled, string expected) {
    var box = new CheckBox { Text = "x", ThreeState = true, CheckState = state, Enabled = enabled };

    var g = Paint(box);

    Assert.Multiple(() => {
      Assert.That(Parts(g), Has.Length.EqualTo(1));
      Assert.That(Parts(g)[0], Does.StartWith($"part CheckBox {expected} "));
      Assert.That(g.Operations, Has.None.StartsWith("line "), "no painted check mark");
    });
  }

  [Test]
  public void Given_no_part_renderer_when_a_check_box_paints_then_the_toolkit_drawing_is_kept() {
    var g = Paint(new CheckBox { Text = "x", Checked = true }, acceptParts: false);

    Assert.Multiple(() => {
      Assert.That(Parts(g), Is.Empty);
      Assert.That(g.Operations, Has.Some.StartsWith("line "), "the painted check mark");
    });
  }

  // A lone radio button takes the check when it gets the focus, so the unchecked state is the
  // disabled sibling's, which cannot be focused.
  [TestCase(true, true, "Checked")]
  [TestCase(true, false, "Disabled, Checked")]
  [TestCase(false, false, "Disabled")]
  public void A_radio_button_draws_the_platform_circle(bool isChecked, bool enabled, string expected) {
    var g = Paint(new RadioButton { Text = "x", Checked = isChecked, Enabled = enabled });

    Assert.Multiple(() => {
      Assert.That(Parts(g), Has.Length.EqualTo(1));
      Assert.That(Parts(g)[0], Does.StartWith($"part RadioButton {expected} "));
      Assert.That(g.Operations, Has.None.StartsWith("ellipse"), "no painted ring");
    });
  }

  [Test]
  public void A_vertical_scroll_bar_draws_track_both_arrows_and_thumb() {
    var g = Paint(new VScrollBar { Maximum = 100, LargeChange = 10, Value = 0 }, size: new Size(17, 200));

    var parts = Parts(g).Select(p => p.Split(' ')[1]).ToArray();

    Assert.That(parts, Is.EqualTo(new[] { "ScrollBarTrackVertical", "ScrollBarArrowUp", "ScrollBarArrowDown", "ScrollBarThumbVertical" }));
  }

  [Test]
  public void A_horizontal_scroll_bar_draws_the_horizontal_parts() {
    var g = Paint(new HScrollBar { Maximum = 100, LargeChange = 10 }, size: new Size(200, 17));

    var parts = Parts(g).Select(p => p.Split(' ')[1]).ToArray();

    Assert.That(parts, Is.EqualTo(new[] { "ScrollBarTrackHorizontal", "ScrollBarArrowLeft", "ScrollBarArrowRight", "ScrollBarThumbHorizontal" }));
  }

  [Test]
  public void A_scroll_bar_with_nothing_to_scroll_greys_its_arrows() {
    var g = Paint(new VScrollBar { Minimum = 0, Maximum = 0 }, size: new Size(17, 200));

    Assert.That(Parts(g).Where(p => p.Contains("Arrow", StringComparison.Ordinal)), Has.All.Contains(" Disabled "));
  }

  [Test]
  public void A_combo_box_draws_the_platform_drop_down_button() {
    var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, UseNativeWidget = false };

    var g = Paint(combo);

    Assert.That(Parts(g), Has.One.StartsWith("part ComboDropDownButton Normal "));
  }

  [Test]
  public void A_disabled_combo_box_draws_a_disabled_button() {
    var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, UseNativeWidget = false, Enabled = false };

    var g = Paint(combo);

    Assert.That(Parts(g), Has.One.StartsWith("part ComboDropDownButton Disabled "));
  }

  [Test]
  public void A_numeric_up_down_draws_the_platform_spin_buttons() {
    var g = Paint(new NumericUpDown { UseNativeWidget = false });

    var parts = Parts(g).Select(p => p.Split(' ')[1]).ToArray();

    Assert.That(parts, Is.EqualTo(new[] { "SpinUp", "SpinDown" }));
  }

  [Test]
  public void A_tree_draws_the_platform_expand_glyphs() {
    var tree = new TreeView();
    var root = new TreeNode("root");
    root.Nodes.Add(new TreeNode("child") { Nodes = { new TreeNode("leaf") } });
    tree.Nodes.Add(root);
    root.Expand();

    var g = Paint(tree, size: new Size(200, 120));

    Assert.Multiple(() => {
      Assert.That(Parts(g), Has.One.StartsWith("part TreeGlyphExpanded "));
      Assert.That(Parts(g), Has.One.StartsWith("part TreeGlyphCollapsed "));
    });
  }

  [Test]
  public void A_progress_bar_with_the_accent_fill_draws_track_and_fill() {
    var graphics = new RecordingGraphics { AcceptsThemeParts = true };

    GlyphRenderer.DrawProgressBar(graphics, new DefaultTheme(), new Rectangle(0, 0, 102, 10), 50, 0, 100);

    Assert.That(graphics.Operations, Is.EqualTo(new[] { "part ProgressTrack Normal 0,0,102,10", "part ProgressFill Normal 1,1,50,8" }));
  }

  [Test]
  public void An_empty_progress_bar_draws_only_its_track() {
    var graphics = new RecordingGraphics { AcceptsThemeParts = true };

    GlyphRenderer.DrawProgressBar(graphics, new DefaultTheme(), new Rectangle(0, 0, 102, 10), 0, 0, 100);

    Assert.That(graphics.Operations, Is.EqualTo(new[] { "part ProgressTrack Normal 0,0,102,10" }));
  }

  [Test]
  public void A_progress_bar_with_a_custom_fill_keeps_the_toolkit_drawing() {
    var graphics = new RecordingGraphics { AcceptsThemeParts = true };

    GlyphRenderer.DrawProgressBar(graphics, new DefaultTheme(), new Rectangle(0, 0, 102, 10), 50, 0, 100, Color.Red);

    Assert.That(graphics.Operations, Has.None.StartsWith("part "));
  }

  [Test]
  public void A_platform_header_face_replaces_the_fill_and_the_separator() {
    var graphics = new RecordingGraphics { AcceptsThemeParts = true };
    var theme = new DefaultTheme();

    GlyphRenderer.DrawHeaderCell(graphics, theme, new Rectangle(0, 0, 80, 20), "Name", ContentAlignment.MiddleLeft, 4, separator: true);

    Assert.Multiple(() => {
      Assert.That(graphics.Operations[0], Is.EqualTo("part HeaderItem Normal 0,0,80,20"));
      Assert.That(graphics.Operations, Has.None.StartsWith("fill "));
      Assert.That(graphics.Operations, Has.None.StartsWith("line "));
      Assert.That(graphics.Operations, Has.Some.Contains("Name"));
    });
  }

  [TestCase(14)]
  [TestCase(20)]
  [TestCase(28)]
  public void The_check_glyphs_take_the_theme_size(int size) {
    var theme = new SizedTheme(size);

    var check = Parts(Paint(new CheckBox { Text = "x" }, theme: theme, size: new Size(160, 40)))[0];
    var radio = Parts(Paint(new RadioButton { Text = "x", Enabled = false }, theme: theme, size: new Size(160, 40)))[0];

    Assert.Multiple(() => {
      Assert.That(check, Does.EndWith($",{size},{size}"));
      Assert.That(radio, Does.EndWith($",{size},{size}"));
    });
  }

  [Test]
  public void The_default_check_box_size_is_the_toolkit_constant() {
    Assert.That(((ITheme)new DefaultTheme()).CheckBoxSize, Is.EqualTo(GlyphRenderer.CheckBoxSize));
  }

  [Test]
  public void The_expand_glyph_grows_with_the_check_box_size_and_never_shrinks_below_its_base() {
    Assert.Multiple(() => {
      Assert.That(ExpandGlyph.SizeFor(new SizedTheme(14)), Is.EqualTo(ExpandGlyph.BoxSize));
      Assert.That(ExpandGlyph.SizeFor(new SizedTheme(28)), Is.EqualTo(2 * ExpandGlyph.BoxSize));
      Assert.That(ExpandGlyph.SizeFor(new SizedTheme(7)), Is.EqualTo(ExpandGlyph.BoxSize));
    });
  }

  /// <summary>The default theme with another check-box size.</summary>
  private sealed partial class SizedTheme(int checkBoxSize) : ITheme {
    private static readonly ITheme _Base = new DefaultTheme();
    public Color WindowBackground => _Base.WindowBackground;
    public Color ControlBackground => _Base.ControlBackground;
    public Color ControlText => _Base.ControlText;
    public Color DisabledText => _Base.DisabledText;
    public Color FieldBackground => _Base.FieldBackground;
    public Color Accent => _Base.Accent;
    public Color SelectionBackground => _Base.SelectionBackground;
    public Color SelectionText => _Base.SelectionText;
    public Color Border => _Base.Border;
    public Color GridLine => _Base.GridLine;
    public Color HeaderBackground => _Base.HeaderBackground;
    public Color HeaderText => _Base.HeaderText;
    public bool IsHighContrast => false;
    public Font DefaultFont => _Base.DefaultFont;
    public int RowHeight => _Base.RowHeight;
    public int ScrollBarSize => _Base.ScrollBarSize;
    public int DoubleClickTime => _Base.DoubleClickTime;
    public int CheckBoxSize => checkBoxSize;
  }
}
