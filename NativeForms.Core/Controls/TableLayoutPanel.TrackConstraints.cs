using System.Drawing;

namespace Hawkynt.NativeForms;

// #1187: per-track MinimumSize/MaximumSize clamping (water-filling for Percent tracks) and SharedSizeGroup
// synchronization across auto-sized tracks and tables in the same IsSharedSizeScope. Tables without limits
// or shared groups allocate none of these buffers and keep their fast path untouched.
public partial class TableLayoutPanel {
  private static volatile bool _anySharedSizeGroups;

  [ThreadStatic]
  private static int _sharedRefreshDepth;

  private int[]? _naturalColumnSizes;
  private int[]? _naturalRowSizes;
  private int[]? _appliedColumnShared;
  private int[]? _appliedRowShared;
  private int _naturalColumnCount;
  private int _naturalRowCount;

  /// <summary>Whether any <see cref="TableLayoutStyle.SharedSizeGroup"/> has been assigned in this process.</summary>
  internal static bool HasAnySharedSizeGroups => _anySharedSizeGroups;

  internal static void MarkSharedSizeGroupsUsed() => _anySharedSizeGroups = true;

  private TableLayoutStyle? StyleAt(bool horizontal, int track)
    => horizontal
      ? track < this.ColumnStyles.Count ? this.ColumnStyles[track] : null
      : track < this.RowStyles.Count ? this.RowStyles[track] : null;

  private bool AxisHasBounds(bool horizontal, int tracks) {
    var styled = Math.Min(tracks, horizontal ? this.ColumnStyles.Count : this.RowStyles.Count);
    for (var i = 0; i < styled; ++i)
      if (this.StyleAt(horizontal, i)!.HasBounds)
        return true;

    return false;
  }

  private bool AxisHasSharedGroups(bool horizontal, int tracks) {
    if (!_anySharedSizeGroups)
      return false;

    var styled = Math.Min(tracks, horizontal ? this.ColumnStyles.Count : this.RowStyles.Count);
    for (var i = 0; i < styled; ++i)
      if (this.StyleAt(horizontal, i) is { SizeType: SizeType.AutoSize, SharedSizeGroup: not null })
        return true;

    return false;
  }

  private bool HasSharedSizeGroups() {
    if (!_anySharedSizeGroups)
      return false;

    for (var i = 0; i < this.ColumnStyles.Count; ++i)
      if (this.ColumnStyles[i] is { SizeType: SizeType.AutoSize, SharedSizeGroup: not null })
        return true;

    for (var i = 0; i < this.RowStyles.Count; ++i)
      if (this.RowStyles[i] is { SizeType: SizeType.AutoSize, SharedSizeGroup: not null })
        return true;

    return false;
  }

  /// <summary>
  /// Exact weighted water-filling under per-track [<paramref name="mins"/>, <paramref name="maxs"/>]
  /// constraints. Tracks hitting a bound lock to it and the remaining percent tracks redistribute what is
  /// left. Allocates nothing for up to 64 tracks.
  /// </summary>
  private static void DistributePercentConstrained(
      Span<int> sizes,
      ReadOnlySpan<float> weights,
      ReadOnlySpan<int> mins,
      ReadOnlySpan<int> maxs,
      int remaining) {
    var count = sizes.Length;
    Span<byte> active = count <= 64 ? stackalloc byte[count] : new byte[count];
    var activeCount = 0;
    for (var i = 0; i < count; ++i)
      if (weights[i] > 0) {
        active[i] = 1;
        ++activeCount;
      }

    var pool = remaining;
    while (activeCount > 0) {
      double totalWeight = 0;
      for (var i = 0; i < count; ++i)
        if (active[i] != 0)
          totalWeight += weights[i];
      if (totalWeight <= 0)
        break;

      var effectivePool = Math.Max(0, pool);
      double clampedSum = 0;
      var anyMin = false;
      var anyMax = false;
      for (var i = 0; i < count; ++i) {
        if (active[i] == 0)
          continue;

        var raw = effectivePool * (weights[i] / totalWeight);
        if (raw < mins[i]) {
          anyMin = true;
          clampedSum += mins[i];
        } else if (raw > maxs[i]) {
          anyMax = true;
          clampedSum += maxs[i];
        } else
          clampedSum += raw;
      }

      if (!anyMin && !anyMax)
        break;

      var lockMin = anyMin && (!anyMax || clampedSum >= effectivePool);
      var lockMax = anyMax && (!anyMin || clampedSum <= effectivePool);
      var lockedAny = false;
      for (var i = 0; i < count; ++i) {
        if (active[i] == 0)
          continue;

        var raw = effectivePool * (weights[i] / totalWeight);
        if (lockMin && raw <= mins[i]) {
          sizes[i] = mins[i];
          pool -= mins[i];
          active[i] = 0;
          --activeCount;
          lockedAny = true;
        } else if (lockMax && raw >= maxs[i]) {
          sizes[i] = maxs[i];
          pool -= maxs[i];
          active[i] = 0;
          --activeCount;
          lockedAny = true;
        }
      }

      if (!lockedAny)
        break;
    }

    if (activeCount <= 0)
      return;

    double finalWeight = 0;
    var lastActive = -1;
    for (var i = 0; i < count; ++i)
      if (active[i] != 0) {
        finalWeight += weights[i];
        lastActive = i;
      }

    var distribute = Math.Max(0, pool);
    var assigned = 0;
    for (var i = 0; i < count; ++i) {
      if (active[i] == 0)
        continue;

      var share = i == lastActive ? distribute - assigned : (int)(distribute * (double)weights[i] / finalWeight);
      if (share < mins[i])
        share = mins[i];
      else if (share > maxs[i])
        share = maxs[i];

      sizes[i] = share;
      assigned += share;
    }

    // If clamping the last track left a rounding remainder, distribute it to remaining active tracks with headroom.
    var leftover = distribute - assigned;
    for (var i = count - 1; i >= 0 && leftover > 0; --i) {
      if (active[i] == 0 || sizes[i] >= maxs[i])
        continue;

      var add = Math.Min(leftover, maxs[i] - sizes[i]);
      sizes[i] += add;
      leftover -= add;
    }
  }

  /// <summary>The control that bounds <see cref="TableLayoutStyle.SharedSizeGroup"/> for this table.</summary>
  private static Control SharedSizeScopeRoot(Control control) {
    var current = control;
    while (true) {
      if (current.IsSharedSizeScope)
        return current;
      if (current.Parent is not { } parent)
        return current;
      current = parent;
    }
  }

  /// <summary>Records the pre-shared natural sizes for an axis with shared-size tracks.</summary>
  private void RecordNaturalSharedSizes(bool horizontal, int tracks, ReadOnlySpan<int> natural) {
    ref var buffer = ref (horizontal ? ref _naturalColumnSizes : ref _naturalRowSizes);
    if (buffer is null || buffer.Length < tracks)
      buffer = new int[tracks];
    natural[..tracks].CopyTo(buffer);
    if (horizontal)
      _naturalColumnCount = tracks;
    else
      _naturalRowCount = tracks;
  }

  /// <summary>Records the shared sizes applied during layout so peer sync knows which peers need re-layout.</summary>
  private void RecordAppliedSharedSize(bool horizontal, int tracks, int track, int applied) {
    ref var buffer = ref (horizontal ? ref _appliedColumnShared : ref _appliedRowShared);
    if (buffer is null || buffer.Length < tracks)
      buffer = new int[tracks];
    buffer[track] = applied;
  }

  private int AppliedSharedSize(bool horizontal, int track) {
    var buffer = horizontal ? _appliedColumnShared : _appliedRowShared;
    return buffer is not null && track < buffer.Length ? buffer[track] : -1;
  }

  /// <summary>The natural (unshared, own-clamped) size of an auto-sized track for shared-group measurement.</summary>
  private int NaturalTrackSize(bool horizontal, int track) {
    var buffer = horizontal ? _naturalColumnSizes : _naturalRowSizes;
    var count = horizontal ? _naturalColumnCount : _naturalRowCount;
    if (buffer is not null && track < count)
      return buffer[track];

    return this.MeasureNaturalAutoTrack(horizontal, track);
  }

  /// <summary>Computes one auto-sized track's natural size on demand before the peer has laid out in this scope.</summary>
  private int MeasureNaturalAutoTrack(bool horizontal, int track) {
    var style = this.StyleAt(horizontal, track);
    if (style is null || style.SizeType != SizeType.AutoSize)
      return 0;

    var children = this.Controls.Count;
    var wanted = 0;
    if (children > 0) {
      this.PlaceChildren(children, out _, out _);
      for (var i = 0; i < children; ++i) {
        var child = this.Controls[i];
        if (this.IsWindowsForms && (child.IsLayoutExempt || !child.IsVisibleLocal))
          continue;

        var placement = _placements[i];
        var cellTrack = horizontal ? placement.Column : placement.Row;
        var span = horizontal ? placement.ColumnSpan : placement.RowSpan;
        if (cellTrack != track || span != 1)
          continue;

        var size = this.IsWindowsForms ? MeasureChild(child, placement.Preferred, Size.Empty) : placement.Preferred;
        var margin = child.Margin;
        var extent = horizontal ? size.Width + margin.Horizontal : size.Height + margin.Vertical;
        if (extent > wanted)
          wanted = extent;
      }
    }

    return style.Clamp(wanted);
  }

  /// <summary>The largest natural size of any auto-sized track in <paramref name="group"/> across the table's scope.</summary>
  private int SharedGroupMax(string group, int selfOverride = 0) {
    var scope = SharedSizeScopeRoot(this);
    var max = selfOverride;
    Accumulate(scope, scope, group, ref max);
    return max;

    static void Accumulate(Control root, Control current, string group, ref int max) {
      if (current is TableLayoutPanel table) {
        for (var i = 0; i < table.ColumnStyles.Count; ++i)
          if (table.ColumnStyles[i] is { SizeType: SizeType.AutoSize, SharedSizeGroup: { } g } && string.Equals(g, group, StringComparison.Ordinal))
            max = Math.Max(max, table.NaturalTrackSize(horizontal: true, i));

        for (var i = 0; i < table.RowStyles.Count; ++i)
          if (table.RowStyles[i] is { SizeType: SizeType.AutoSize, SharedSizeGroup: { } g } && string.Equals(g, group, StringComparison.Ordinal))
            max = Math.Max(max, table.NaturalTrackSize(horizontal: false, i));
      }

      var children = current.Controls;
      for (var i = 0; i < children.Count; ++i) {
        var child = children[i];
        if (!ReferenceEquals(child.Parent, current) || child.IsSharedSizeScope)
          continue;
        Accumulate(root, child, group, ref max);
      }
    }
  }

  /// <summary>Re-lays out any peer table in this scope whose applied shared track size differs from the current group maximum.</summary>
  private void SyncSharedSizePeers() {
    if (_sharedRefreshDepth >= 4)
      return;

    var scope = SharedSizeScopeRoot(this);
    ++_sharedRefreshDepth;
    try {
      Sync(scope, scope);
    } finally {
      --_sharedRefreshDepth;
    }

    static void Sync(Control root, Control current) {
      if (current is TableLayoutPanel table && table.HasSharedSizeGroups() && table.NeedsSharedSizeUpdate())
        table.PerformLayout();

      var children = current.Controls;
      for (var i = 0; i < children.Count; ++i) {
        var child = children[i];
        if (!ReferenceEquals(child.Parent, current) || child.IsSharedSizeScope)
          continue;
        Sync(root, child);
      }
    }
  }

  private bool NeedsSharedSizeUpdate() {
    for (var i = 0; i < this.ColumnStyles.Count; ++i)
      if (this.ColumnStyles[i] is { SizeType: SizeType.AutoSize, SharedSizeGroup: { } group } style)
        if (this.AppliedSharedSize(horizontal: true, i) != style.Clamp(this.SharedGroupMax(group)))
          return true;

    for (var i = 0; i < this.RowStyles.Count; ++i)
      if (this.RowStyles[i] is { SizeType: SizeType.AutoSize, SharedSizeGroup: { } group } style)
        if (this.AppliedSharedSize(horizontal: false, i) != style.Clamp(this.SharedGroupMax(group)))
          return true;

    return false;
  }

  internal void OnSharedSizeStyleChanged() {
    this.PerformLayout();
    RefreshScope(SharedSizeScopeRoot(this));
  }

  internal static void RefreshSharedSizeScopeBoundary(Control boundary) {
    RefreshScope(boundary);
    if (boundary.Parent is { } parent)
      RefreshScope(SharedSizeScopeRoot(parent));
  }

  internal static void OnHierarchyChanged(Control container, Control child) {
    if (!ContainsSharedGroupTable(child))
      return;

    RefreshScope(SharedSizeScopeRoot(container));
    if (child.Parent is null)
      RefreshScope(child);
  }

  private static bool ContainsSharedGroupTable(Control root) {
    if (root is TableLayoutPanel table && table.HasSharedSizeGroups())
      return true;

    var children = root.Controls;
    for (var i = 0; i < children.Count; ++i) {
      var child = children[i];
      if (ReferenceEquals(child.Parent, root) && ContainsSharedGroupTable(child))
        return true;
    }

    return false;
  }

  private static void RefreshScope(Control scope) {
    if (_sharedRefreshDepth >= 4)
      return;

    ++_sharedRefreshDepth;
    try {
      Refresh(scope);
    } finally {
      --_sharedRefreshDepth;
    }

    static void Refresh(Control current) {
      if (current is TableLayoutPanel table && table.HasSharedSizeGroups())
        table.PerformLayout();

      var children = current.Controls;
      for (var i = 0; i < children.Count; ++i) {
        var child = children[i];
        if (!ReferenceEquals(child.Parent, current) || child.IsSharedSizeScope)
          continue;
        Refresh(child);
      }
    }
  }
}
