using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The group sections: header row (title image, caption, subtitle, task link, collapse glyph), the
// footer row, collapsing and the two group events.
public partial class ListView {
  /// <summary>The width of the collapse glyph's zone at the trailing end of a collapsible header.</summary>
  private const int _CollapseGlyphZone = 18;

  /// <summary>The flat-row count that marks a group's footer row (a header row is -1).</summary>
  private const int _FooterRow = -2;

  /// <summary>Raised when a group's <see cref="ListViewGroup.CollapsedState"/> changed between expanded and
  /// collapsed, by a click on its header or in code.</summary>
  public event EventHandler<ListViewGroupEventArgs>? GroupCollapsedStateChanged {
    add => this.Opt.GroupCollapsedStateChanged += value;
    remove {
      if (_options is { } options)
        options.GroupCollapsedStateChanged -= value;
    }
  }

  /// <summary>Raised when a group's <see cref="ListViewGroup.TaskLink"/> is clicked.</summary>
  public event EventHandler<ListViewGroupEventArgs>? GroupTaskLinkClick {
    add => this.Opt.GroupTaskLinkClick += value;
    remove {
      if (_options is { } options)
        options.GroupTaskLinkClick -= value;
    }
  }

  /// <summary>Raises <see cref="GroupCollapsedStateChanged"/>.</summary>
  protected virtual void OnGroupCollapsedStateChanged(ListViewGroupEventArgs e) => _options?.GroupCollapsedStateChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="GroupTaskLinkClick"/>.</summary>
  protected virtual void OnGroupTaskLinkClick(ListViewGroupEventArgs e) => _options?.GroupTaskLinkClick?.Invoke(this, e);

  /// <summary>Attaches the groups to this list after the collection changed.</summary>
  private void AttachGroups() {
    var groups = this.Groups;
    for (var i = 0; i < groups.Count; ++i)
      groups[i].Owner = this;
  }

  /// <summary>Called by an attached group after one of its properties changed.</summary>
  internal void OnGroupChanged(ListViewGroup group, bool layout, bool collapsedStateChanged) {
    if (layout) {
      _flatDirty = true;
      this.ClampScroll();
    }

    this.Invalidate();
    if (collapsedStateChanged && group.CollapsedState != ListViewGroupCollapsedState.Default)
      this.OnGroupCollapsedStateChanged(new ListViewGroupEventArgs(this.Groups.IndexOf(group)));
  }

  /// <summary>Whether a group's items are hidden.</summary>
  private static bool IsCollapsed(ListViewGroup? group) => group?.CollapsedState == ListViewGroupCollapsedState.Collapsed;

  /// <summary>The flat row under a client point, with its top, or -1 over the header band or past the rows.</summary>
  private int FlatRowAt(int y, out int rowTop) {
    rowTop = this.HeaderHeight;
    if (y < rowTop)
      return -1;

    var rowCount = this.FlatRowCount;
    for (var r = _topIndex; r < rowCount && rowTop < this.Height; ++r) {
      var rowHeight = this.RowHeightOf(this.GetFlatRow(r));
      if (y < rowTop + rowHeight)
        return r;

      rowTop += rowHeight;
    }

    return -1;
  }

  /// <summary>
  /// Handles a press on a group header row: its task link raises <see cref="GroupTaskLinkClick"/>, anywhere
  /// else on a collapsible header toggles <see cref="ListViewGroup.CollapsedState"/>. <see langword="false"/>
  /// when the point is on no group header.
  /// </summary>
  private bool HandleGroupHeaderPress(int x, int y) {
    if (_flatRows is null)
      return false;

    var r = this.FlatRowAt(y, out _);
    if (r < 0)
      return false;

    var row = this.GetFlatRow(r);
    if (row.Count >= 0 || row.Count == _FooterRow)
      return false;

    if (row.GroupIndex < 0)
      return true; // the default section's header: nothing to do, but it is no empty space either

    var group = this.Groups[row.GroupIndex];
    if (group.TaskLink.Length > 0 && this.TaskLinkBounds(group, 0, this.ItemHeight) is var link && x >= link.Left && x < link.Right) {
      this.OnGroupTaskLinkClick(new ListViewGroupEventArgs(row.GroupIndex));
      return true;
    }

    if (group.CollapsedState != ListViewGroupCollapsedState.Default)
      group.CollapsedState = group.CollapsedState == ListViewGroupCollapsedState.Collapsed
          ? ListViewGroupCollapsedState.Expanded
          : ListViewGroupCollapsedState.Collapsed;

    return true;
  }

  /// <summary>The right edge the header's trailing parts end at: inside the scroll bar and the collapse glyph.</summary>
  private int HeaderTrailingEdge(ListViewGroup group) {
    var right = this.Width - _CellPad - (this.ScrollBarVisible ? _ScrollBarWidth : 0);
    return group.CollapsedState == ListViewGroupCollapsedState.Default ? right : right - _CollapseGlyphZone;
  }

  /// <summary>Where a group's task link sits in a header row at <paramref name="y"/>, measured with the backend
  /// so a click can be tested without a paint.</summary>
  private Rectangle TaskLinkBounds(ListViewGroup group, int y, int rowHeight) {
    var width = this.Backend?.MeasureText(group.TaskLink, this.Font).Width ?? (group.TaskLink.Length * 7);
    var right = this.HeaderTrailingEdge(group);
    return new Rectangle(right - width, y, width, rowHeight);
  }

  /// <summary>Draws a group's header row: title image, accent caption, subtitle, task link, collapse glyph
  /// and the accent separator rule.</summary>
  private void PaintGroupHeader(IGraphics g, ITheme theme, int groupIndex, int y, int rowHeight) {
    var width = this.Width;
    if (groupIndex < 0) {
      g.DrawText(Strings.DefaultListViewGroupHeader, this.Font, theme.Accent, new Rectangle(_CellPad + 2, y, Math.Max(0, width - 8), rowHeight), ContentAlignment.MiddleLeft);
      g.DrawLine(theme.Accent, _CellPad, y + rowHeight - 2, width - _CellPad, y + rowHeight - 2);
      return;
    }

    var group = this.Groups[groupIndex];
    var left = this.PaintGroupTitleImage(g, theme, group, _CellPad + 2, y, rowHeight);
    var right = this.HeaderTrailingEdge(group);
    if (group.TaskLink.Length > 0) {
      var link = this.TaskLinkBounds(group, y, rowHeight);
      g.DrawText(group.TaskLink, this.Font, theme.Accent, link, ContentAlignment.MiddleLeft);
      right = link.Left - _IconGap;
    }

    var captionWidth = Math.Max(0, right - left);
    var caption = TextTrim.ToWidth(g, group.Header, this.Font, captionWidth);
    if (group.HeaderAlignment != ContentAlignment.MiddleLeft) {
      // Centred or right: the caption and its subtitle move together, as one line of text.
      var used = g.MeasureText(caption, this.Font).Width;
      if (group.Subtitle.Length > 0)
        used += (2 * _IconGap) + g.MeasureText(group.Subtitle, this.Font).Width;
      var slack = Math.Max(0, captionWidth - used);
      left += group.HeaderAlignment == ContentAlignment.MiddleCenter ? slack / 2 : slack;
      captionWidth = Math.Max(0, right - left);
    }

    g.DrawText(caption, this.Font, theme.Accent, new Rectangle(left, y, captionWidth, rowHeight), ContentAlignment.MiddleLeft);
    if (group.Subtitle.Length > 0) {
      var after = left + g.MeasureText(caption, this.Font).Width + (2 * _IconGap);
      if (after < right)
        g.DrawText(TextTrim.ToWidth(g, group.Subtitle, this.Font, right - after), this.Font, theme.DisabledText, new Rectangle(after, y, right - after, rowHeight), ContentAlignment.MiddleLeft);
    }

    if (group.CollapsedState != ListViewGroupCollapsedState.Default) {
      var glyphLeft = this.HeaderTrailingEdge(group);
      GlyphRenderer.DrawSortArrow(g, theme.Accent, new Rectangle(glyphLeft + 4, y, _SortArrowWidth, rowHeight), ascending: group.CollapsedState == ListViewGroupCollapsedState.Expanded);
    }

    g.DrawLine(theme.Accent, _CellPad, y + rowHeight - 2, width - _CellPad, y + rowHeight - 2);
  }

  /// <summary>Draws a group's footer row in the quiet text colour.</summary>
  private void PaintGroupFooter(IGraphics g, ITheme theme, int groupIndex, int y, int rowHeight) {
    if (groupIndex < 0)
      return;

    var group = this.Groups[groupIndex];
    var width = Math.Max(0, this.Width - (2 * (_CellPad + 2)));
    g.DrawText(TextTrim.ToWidth(g, group.Footer, this.Font, width), this.Font, theme.DisabledText, new Rectangle(_CellPad + 2, y, width, rowHeight), group.FooterAlignment);
  }

  /// <summary>Adds one group's rows to the flattened presentation: its header, its item rows unless it is
  /// collapsed, and its footer row when it has one and shows its items.</summary>
  private void AddGroupRows(List<int> display, List<FlatRow> rows, int groupIndex, List<int> bucket, int itemsPerRow) {
    rows.Add(new FlatRow(groupIndex, 0, -1));
    var group = groupIndex >= 0 ? this.Groups[groupIndex] : null;
    if (IsCollapsed(group))
      return;

    var start = display.Count;
    display.AddRange(bucket);
    for (var offset = 0; offset < bucket.Count; offset += itemsPerRow)
      rows.Add(new FlatRow(-1, start + offset, Math.Min(itemsPerRow, bucket.Count - offset)));

    if (group is { Footer.Length: > 0 })
      rows.Add(new FlatRow(groupIndex, 0, _FooterRow));
  }
}
