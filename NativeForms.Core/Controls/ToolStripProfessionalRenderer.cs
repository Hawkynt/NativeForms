using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The default strip look (<see cref="ToolStripRenderMode.Professional"/>): a hot item is filled with the
/// theme's header colour, a pressed one with its selection colour, and a checked one is framed in the accent —
/// the flat, filled highlight the platforms' own toolbars use, in the theme's colours.
/// </summary>
/// <remarks>
/// Given a <see cref="ProfessionalColorTable"/> of its own, the renderer paints the buttons, the overflow button, the
/// strip's background, border and grip and the separators from that table, as Windows Forms' renderer does: a
/// gradient from each part's <c>…Begin</c> over its <c>…Middle</c> to its <c>…End</c> colour, a border in
/// <see cref="ProfessionalColorTable.ButtonSelectedBorder"/> around a hot, pressed or checked button, a bottom line in
/// <see cref="ProfessionalColorTable.ToolStripBorder"/>. A menu strip runs its own
/// <see cref="ProfessionalColorTable.MenuStripGradientBegin"/>-to-<see cref="ProfessionalColorTable.MenuStripGradientEnd"/>
/// gradient across and has no border; a status strip runs the <c>StatusStripGradient…</c> pair across with a top line in
/// <see cref="ProfessionalColorTable.StatusStripBorder"/>. Which colour paints which state follows dotnet/winforms'
/// <c>ToolStripProfessionalRenderer</c> (MIT).
/// </remarks>
public class ToolStripProfessionalRenderer : ToolStripRenderer {
  private readonly ProfessionalColorTable? _table;

  /// <summary>Creates a renderer in the theme's look.</summary>
  public ToolStripProfessionalRenderer() { }

  /// <summary>Creates a renderer that paints from <paramref name="professionalColorTable"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="professionalColorTable"/> is <see langword="null"/>.</exception>
  public ToolStripProfessionalRenderer(ProfessionalColorTable professionalColorTable) {
    ArgumentNullException.ThrowIfNull(professionalColorTable);
    _table = professionalColorTable;
  }

  /// <summary>The colours the renderer paints with: the table it was created with, else the theme's.</summary>
  public ProfessionalColorTable ColorTable => _table ?? ProfessionalColorTable.Shared;

  /// <summary>The table the renderer was created with, or <see langword="null"/> while it paints in the theme's colours.</summary>
  internal ProfessionalColorTable? OwnColorTable => _table;

  /// <summary>Whether the strip's border leaves its corners out, so it reads as rounded. Defaults to <see langword="true"/>.</summary>
  public bool RoundedEdges { get; set; } = true;

  /// <inheritdoc/>
  private protected override bool FillsPressed => true;

  /// <inheritdoc/>
  protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e) {
    var b = e.ItemBounds;
    if (_table is { } table) {
      PaintButton(e.Graphics, table, b, e.Pressed, e.Selected && e.Enabled, e.Checked);
      return;
    }

    if (e.Pressed)
      GlyphRenderer.FillSelection(e.Graphics, e.Theme, b);
    else if ((e.Selected && e.Enabled) || e.Checked)
      e.Graphics.FillRectangle(e.Theme.HeaderBackground, b);

    if (e.Checked)
      e.Graphics.DrawRectangle(e.Theme.Accent, new(b.X, b.Y, b.Width - 1, b.Height - 1));
  }

  /// <inheritdoc/>
  protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e) {
    if (_table is { } table)
      Fill(e.Graphics, table.OverflowButtonGradientBegin, table.OverflowButtonGradientMiddle, table.OverflowButtonGradientEnd, e.ItemBounds, GradientDirection.Vertical);

    base.OnRenderOverflowButtonBackground(e);
  }

  /// <inheritdoc/>
  /// <remarks>With a colour table of its own, the panel gradient across the panel (<see cref="ProfessionalColorTable.ToolStripPanelGradientBegin"/>
  /// to <see cref="ProfessionalColorTable.ToolStripPanelGradientEnd"/>); with the theme's, the panel's own background.</remarks>
  protected override void OnRenderToolStripPanelBackground(ToolStripPanelRenderEventArgs e) {
    if (_table is not { } table)
      return;

    var panel = e.ToolStripPanel;
    Fill(e.Graphics, table.ToolStripPanelGradientBegin, table.ToolStripPanelGradientEnd, table.ToolStripPanelGradientEnd, new(0, 0, panel.Width, panel.Height), GradientDirection.Horizontal);
    e.Handled = true;
  }

  /// <inheritdoc/>
  /// <remarks>With a colour table of its own, the content panel gradient (<see cref="ProfessionalColorTable.ToolStripContentPanelGradientBegin"/>
  /// to <see cref="ProfessionalColorTable.ToolStripContentPanelGradientEnd"/>); with the theme's, the panel's own background.</remarks>
  protected override void OnRenderToolStripContentPanelBackground(ToolStripContentPanelRenderEventArgs e) {
    if (_table is not { } table)
      return;

    var panel = e.ToolStripContentPanel;
    Fill(e.Graphics, table.ToolStripContentPanelGradientBegin, table.ToolStripContentPanelGradientEnd, table.ToolStripContentPanelGradientEnd, new(0, 0, panel.Width, panel.Height), GradientDirection.Vertical);
    e.Handled = true;
  }

  /// <inheritdoc/>
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
    if (_table is not { } table) {
      base.OnRenderToolStripBackground(e);
      return;
    }

    switch (e.ToolStrip) {
      case MenuStrip:
        FillAcross(e, table.MenuStripGradientBegin, table.MenuStripGradientEnd);
        return;
      case StatusStrip:
        FillAcross(e, table.StatusStripGradientBegin, table.StatusStripGradientEnd);
        return;
    }

    var across = e.ToolStrip is ToolStrip { IsVertical: true } ? GradientDirection.Horizontal : GradientDirection.Vertical;
    Fill(e.Graphics, table.ToolStripGradientBegin, table.ToolStripGradientMiddle, table.ToolStripGradientEnd, e.AffectedBounds, across);
  }

  /// <inheritdoc/>
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
    if (_table is not { } table) {
      base.OnRenderToolStripBorder(e);
      return;
    }

    var b = e.AffectedBounds;
    switch (e.ToolStrip) {
      case MenuStrip:
        return;
      case StatusStrip:
        e.Graphics.DrawLine(table.StatusStripBorder, b.X, b.Y, b.Right - 1, b.Y);
        return;
    }

    var corner = this.RoundedEdges ? 1 : 0;
    if (e.ToolStrip is ToolStrip { IsVertical: true })
      e.Graphics.DrawLine(table.ToolStripBorder, b.Right - 1, b.Y + corner, b.Right - 1, b.Bottom - 1 - corner);
    else
      e.Graphics.DrawLine(table.ToolStripBorder, b.X + corner, b.Bottom - 1, b.Right - 1 - corner, b.Bottom - 1);
  }

  /// <inheritdoc/>
  /// <remarks>With a table: two-pixel dots four apart down the grip, each a <see cref="ProfessionalColorTable.GripDark"/>
  /// one over a <see cref="ProfessionalColorTable.GripLight"/> one a pixel further right and down.</remarks>
  protected override void OnRenderGrip(ToolStripGripRenderEventArgs e) {
    if (_table is not { } table) {
      base.OnRenderGrip(e);
      return;
    }

    if (e.GripStyle != ToolStripGripStyle.Visible)
      return;

    const int padding = 2;
    var b = e.GripBounds;
    var vertical = e.GripDisplayStyle == ToolStripGripDisplayStyle.Vertical;
    var length = vertical ? b.Height : b.Width;
    var across = (vertical ? b.Width : b.Height) / 2;
    var count = (length - (padding * 2)) / 4;
    for (var i = 0; i < count; ++i) {
      var along = padding + 1 + (i * 4);
      var (x, y) = vertical ? (b.X + across, b.Y + along) : (b.X + along, b.Y + across);
      e.Graphics.FillRectangle(table.GripLight, new(x, y, 2, 2));
      e.Graphics.FillRectangle(table.GripDark, new(x - 1, y - 1, 2, 2));
    }
  }

  /// <inheritdoc/>
  /// <remarks>With a table: a <see cref="ProfessionalColorTable.SeparatorDark"/> line with a
  /// <see cref="ProfessionalColorTable.SeparatorLight"/> one beside it, a pixel along.</remarks>
  protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) {
    if (_table is not { } table) {
      base.OnRenderSeparator(e);
      return;
    }

    var b = e.ItemBounds;
    var g = e.Graphics;
    if (e.Vertical) {
      b = new(b.X, b.Y + 3, b.Width, Math.Max(0, b.Height - 6));
      if (b.Height >= 4)
        b = new(b.X, b.Y + 2, b.Width, b.Height - 4);

      var x = b.X + (b.Width / 2);
      g.DrawLine(table.SeparatorDark, x, b.Y, x, b.Bottom - 1);
      g.DrawLine(table.SeparatorLight, x + 1, b.Y + 1, x + 1, b.Bottom);
    } else {
      if (b.Width >= 4)
        b = new(b.X + 2, b.Y, b.Width - 4, b.Height);

      var y = b.Y + (b.Height / 2);
      g.DrawLine(table.SeparatorDark, b.X, y, b.Right - 1, y);
      g.DrawLine(table.SeparatorLight, b.X + 1, y + 1, b.Right - 1, y + 1);
    }
  }

  /// <summary>
  /// A button from the table: pressed, hot or checked, each with its fill and the
  /// <see cref="ProfessionalColorTable.ButtonSelectedBorder"/>; a hot checked button takes the pressed fill. With
  /// <see cref="ProfessionalColorTable.UseSystemColors"/> the fills are the solid <c>…Highlight</c> colours.
  /// </summary>
  private static void PaintButton(IGraphics g, ProfessionalColorTable table, Rectangle b, bool pressed, bool hot, bool isChecked) {
    var solid = table.UseSystemColors;
    if (pressed || (hot && isChecked)) {
      if (solid)
        g.FillRectangle(table.ButtonPressedHighlight, b);
      else
        Fill(g, table.ButtonPressedGradientBegin, table.ButtonPressedGradientMiddle, table.ButtonPressedGradientEnd, b, GradientDirection.Vertical);
    } else if (hot) {
      if (solid)
        g.FillRectangle(table.ButtonSelectedHighlight, b);
      else
        Fill(g, table.ButtonSelectedGradientBegin, table.ButtonSelectedGradientMiddle, table.ButtonSelectedGradientEnd, b, GradientDirection.Vertical);
    } else if (isChecked) {
      if (solid)
        g.FillRectangle(table.ButtonCheckedHighlight, b);
      else
        Fill(g, table.ButtonCheckedGradientBegin, table.ButtonCheckedGradientMiddle, table.ButtonCheckedGradientEnd, b, GradientDirection.Vertical);
    } else
      return;

    g.DrawRectangle(table.ButtonSelectedBorder, new(b.X, b.Y, b.Width - 1, b.Height - 1));
  }

  /// <summary>
  /// A menu or status strip's background: a gradient from <paramref name="begin"/> on the leading edge to
  /// <paramref name="end"/> on the trailing one (the right edge leads right to left); a vertical strip is a solid
  /// <paramref name="begin"/>.
  /// </summary>
  private static void FillAcross(ToolStripRenderEventArgs e, Color begin, Color end) {
    if (e.ToolStrip.Orientation != Orientation.Horizontal) {
      e.Graphics.FillRectangle(begin, e.AffectedBounds);
      return;
    }

    if (e.ToolStrip.IsRightToLeft)
      (begin, end) = (end, begin);

    if (begin == end)
      e.Graphics.FillRectangle(begin, e.AffectedBounds);
    else
      e.Graphics.FillGradient(begin, end, e.AffectedBounds, GradientDirection.Horizontal);
  }

  /// <summary>Fills <paramref name="bounds"/> from <paramref name="begin"/> over <paramref name="middle"/> to
  /// <paramref name="end"/>: one solid fill when the three agree, else a gradient per half.</summary>
  private static void Fill(IGraphics g, Color begin, Color middle, Color end, Rectangle bounds, GradientDirection direction) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (begin == middle && middle == end) {
      g.FillRectangle(begin, bounds);
      return;
    }

    if (begin == middle || middle == end) {
      g.FillGradient(begin, end, bounds, direction);
      return;
    }

    var vertical = direction == GradientDirection.Vertical;
    var half = (vertical ? bounds.Height : bounds.Width) / 2;
    var first = vertical ? bounds with { Height = half } : bounds with { Width = half };
    var second = vertical ? new Rectangle(bounds.X, bounds.Y + half, bounds.Width, bounds.Height - half) : new Rectangle(bounds.X + half, bounds.Y, bounds.Width - half, bounds.Height);
    g.FillGradient(begin, middle, first, direction);
    g.FillGradient(middle, end, second, direction);
  }
}
