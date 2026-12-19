using System.Drawing;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design;

/// <summary>The cells of the dock picker: the six dock styles and three undocked placements.</summary>
public enum DockPreset {
  /// <summary>Not docked; geometry stays.</summary>
  None,
  /// <summary><see cref="DockStyle.Top"/>.</summary>
  Top,
  /// <summary>Not docked, centered in the parent's display area with no anchors.</summary>
  Center,
  /// <summary><see cref="DockStyle.Left"/>.</summary>
  Left,
  /// <summary><see cref="DockStyle.Fill"/>.</summary>
  Fill,
  /// <summary><see cref="DockStyle.Right"/>.</summary>
  Right,
  /// <summary>Not docked, spanning the display width and anchored left, right and top.</summary>
  FillWidth,
  /// <summary><see cref="DockStyle.Bottom"/>.</summary>
  Bottom,
  /// <summary>Not docked, spanning the display height and anchored top, bottom and left.</summary>
  FillHeight,
}

/// <summary>One child as the layout preview sees it.</summary>
internal record struct LayoutChild(Rectangle Bounds, DockStyle Dock, AnchorStyles Anchor, bool Visible = true);

/// <summary>The toolkit's default Anchor/Dock engine (<c>Control.OnLayout</c>) on plain rectangles, for previews.</summary>
internal static class DesignLayoutPreview {
  /// <summary>Lays out children the way their container would after its display area moved from <paramref name="previous"/> to <paramref name="display"/>.</summary>
  public static void Arrange(Rectangle previous, Rectangle display, Span<LayoutChild> children) {
    var remaining = display;
    var fills = false;
    for (var i = children.Length - 1; i >= 0; --i) {
      ref var child = ref children[i];
      if (!child.Visible)
        continue;

      var size = child.Bounds.Size;
      switch (child.Dock) {
        case DockStyle.Top:
          child.Bounds = new(remaining.X, remaining.Y, remaining.Width, size.Height);
          remaining.Y += size.Height;
          remaining.Height = Math.Max(0, remaining.Height - size.Height);
          break;
        case DockStyle.Bottom:
          child.Bounds = new(remaining.X, remaining.Bottom - size.Height, remaining.Width, size.Height);
          remaining.Height = Math.Max(0, remaining.Height - size.Height);
          break;
        case DockStyle.Left:
          child.Bounds = new(remaining.X, remaining.Y, size.Width, remaining.Height);
          remaining.X += size.Width;
          remaining.Width = Math.Max(0, remaining.Width - size.Width);
          break;
        case DockStyle.Right:
          child.Bounds = new(remaining.Right - size.Width, remaining.Y, size.Width, remaining.Height);
          remaining.Width = Math.Max(0, remaining.Width - size.Width);
          break;
        case DockStyle.Fill:
          fills = true;
          break;
      }
    }

    if (fills)
      for (var i = 0; i < children.Length; ++i)
        if (children[i].Dock == DockStyle.Fill && children[i].Visible)
          children[i].Bounds = remaining;

    for (var i = 0; i < children.Length; ++i)
      if (children[i].Dock == DockStyle.None)
        children[i].Bounds = Anchored(children[i].Bounds, children[i].Anchor, previous, display);
  }

  /// <summary>Where an undocked control goes when its container's display area moves.</summary>
  public static Rectangle Anchored(Rectangle bounds, AnchorStyles anchor, Rectangle previous, Rectangle display) {
    var (x, width) = Axis(bounds.X, bounds.Width, display.X - previous.X, display.Right - previous.Right, (anchor & AnchorStyles.Left) != 0, (anchor & AnchorStyles.Right) != 0);
    var (y, height) = Axis(bounds.Y, bounds.Height, display.Y - previous.Y, display.Bottom - previous.Bottom, (anchor & AnchorStyles.Top) != 0, (anchor & AnchorStyles.Bottom) != 0);
    return new(x, y, width, height);
  }

  private static (int Position, int Length) Axis(int position, int length, int near, int far, bool nearAnchored, bool farAnchored)
    => nearAnchored && farAnchored ? (position + near, Math.Max(0, length + far - near))
      : farAnchored ? (position + far, length)
      : nearAnchored ? (position + near, length)
      : (position + (near + far) / 2, length);

  /// <summary>How an axis behaves when the container grows, in words.</summary>
  public static string Describe(AnchorStyles anchor, bool horizontal) {
    var near = (anchor & (horizontal ? AnchorStyles.Left : AnchorStyles.Top)) != 0;
    var far = (anchor & (horizontal ? AnchorStyles.Right : AnchorStyles.Bottom)) != 0;
    return near && far ? "Stretches"
      : far ? horizontal ? "Fixed to the right" : "Fixed to the bottom"
      : near ? horizontal ? "Fixed to the left" : "Fixed to the top"
      : "Keeps its relative position";
  }
}

/// <summary>The anchor and dock editor's state for the single selected control, shared by the inspector tab and its tests.</summary>
internal sealed class DesignAnchorDock {
  internal static readonly AnchorStyles[] Edges = [AnchorStyles.Left, AnchorStyles.Top, AnchorStyles.Right, AnchorStyles.Bottom];
  private readonly DesignInspector _inspector;
  private int _steps;

  public DesignAnchorDock(DesignInspector inspector) {
    _inspector = inspector;
    inspector.RowsChanged += (_, _) => {
      this.ParentSize = null;
      this.Hover = null;
      this.Changed?.Invoke(this, EventArgs.Empty);
    };
  }

  public event EventHandler? Changed;

  /// <summary>The single selected control (never the form) with a container that lays out by Anchor and Dock.</summary>
  public Control? Target => _inspector.Surface.Selection is { Count: 1, Primary: { } name } && name != DesignDocument.RootName
    && _inspector.Surface.Scene.Find(name) is { Parent: { } parent } control && parent is not (FlowLayoutPanel or TableLayoutPanel)
      ? control : null;

  public string? Error { get; private set; }

  /// <summary>The previewed size of the parent's display area; <see langword="null"/>: its real size.</summary>
  public Size? ParentSize {
    get;
    set {
      if (field == value)
        return;
      field = value;
      this.Changed?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>The dock cell the pointer rests on, previewed in the diagram.</summary>
  public DockPreset? Hover {
    get;
    set {
      if (field == value)
        return;
      field = value;
      this.Changed?.Invoke(this, EventArgs.Empty);
    }
  }

  public AnchorStyles Anchor => this.Target?.Anchor ?? AnchorStyles.None;
  public DockStyle Dock => this.Target?.Dock ?? DockStyle.None;

  private bool Settable(string property) => _inspector.PropertyRows.Any(row => row.Name == property && row.Set is not null);

  public bool CanAnchor => this.Target is { Dock: DockStyle.None } && this.Settable("Anchor");
  public bool CanDock => this.Target is not null && this.Settable("Dock");

  /// <summary>Whether a preset can be applied: the three placements also write the anchor and the bounds.</summary>
  public bool CanApply(DockPreset preset) => this.CanDock && (IsDockStyle(preset) || (this.Settable("Anchor") && this.Settable("Location") && this.Settable("Size")));

  private static bool IsDockStyle(DockPreset preset) => preset is not (DockPreset.Center or DockPreset.FillWidth or DockPreset.FillHeight);

  public static DockStyle DockOf(DockPreset preset) => preset switch {
    DockPreset.Top => DockStyle.Top,
    DockPreset.Bottom => DockStyle.Bottom,
    DockPreset.Left => DockStyle.Left,
    DockPreset.Right => DockStyle.Right,
    DockPreset.Fill => DockStyle.Fill,
    _ => DockStyle.None,
  };

  /// <summary>The cell that describes the control as it is now.</summary>
  public DockPreset Current {
    get {
      if (this.Target is not { } target)
        return DockPreset.None;
      switch (target.Dock) {
        case DockStyle.Top: return DockPreset.Top;
        case DockStyle.Bottom: return DockPreset.Bottom;
        case DockStyle.Left: return DockPreset.Left;
        case DockStyle.Right: return DockPreset.Right;
        case DockStyle.Fill: return DockPreset.Fill;
      }
      var display = target.Parent!.DisplayRectangle;
      var b = target.Bounds;
      var anchor = target.Anchor;
      const AnchorStyles horizontal = AnchorStyles.Left | AnchorStyles.Right;
      const AnchorStyles vertical = AnchorStyles.Top | AnchorStyles.Bottom;
      if ((anchor & horizontal) == horizontal && b.Left == display.Left && b.Width == display.Width)
        return DockPreset.FillWidth;
      if ((anchor & vertical) == vertical && b.Top == display.Top && b.Height == display.Height)
        return DockPreset.FillHeight;
      if (anchor == AnchorStyles.None && Math.Abs(b.Left + b.Width / 2 - (display.Left + display.Width / 2)) <= 1
          && Math.Abs(b.Top + b.Height / 2 - (display.Top + display.Height / 2)) <= 1)
        return DockPreset.Center;
      return DockPreset.None;
    }
  }

  /// <summary>Turns one anchored edge on or off, as one undo step.</summary>
  public bool Toggle(AnchorStyles edge) {
    if (!this.CanAnchor)
      return false;
    var anchor = this.Anchor ^ edge;
    return this.Finish(_inspector.SetValue("Anchor", DesignPropertyText.Format(anchor)), _inspector.LastError);
  }

  /// <summary>Applies a dock cell to the control, dock, anchor and bounds together as one undo step.</summary>
  public bool Apply(DockPreset preset) {
    if (this.Target is not { } target || !this.CanApply(preset))
      return false;
    if (IsDockStyle(preset))
      return this.Finish(_inspector.SetValue("Dock", DockOf(preset).ToString()), _inspector.LastError);

    var (anchor, bounds) = this.Placement(preset, target);
    var name = _inspector.Surface.Selection.Primary!;
    var key = string.Create(CultureInfo.InvariantCulture, $"dock-preset:{++_steps}");
    var commands = _inspector.Surface.Commands;
    var changed = false;
    try {
      if (target.Dock != DockStyle.None)
        changed |= commands.Execute("property.set", new() { ["component"] = name, ["property"] = "Dock", ["value"] = "None" }, key).Changed;
      changed |= commands.Execute("property.set", new() { ["component"] = name, ["property"] = "Anchor", ["value"] = DesignPropertyText.Format(anchor) }, key).Changed;
      var change = new JsonObject { ["component"] = name, ["x"] = bounds.X, ["y"] = bounds.Y, ["width"] = bounds.Width, ["height"] = bounds.Height };
      var result = commands.Execute("component.resize", new() { ["changes"] = new JsonArray(change) }, key);
      changed |= result.Changed;
      return this.Finish(changed, result.Error);
    } catch (DesignerCommandException e) {
      return this.Finish(changed, e.Reason);
    }
  }

  private (AnchorStyles Anchor, Rectangle Bounds) Placement(DockPreset preset, Control target) {
    var display = target.Parent!.DisplayRectangle;
    var b = target.Bounds;
    return preset switch {
      DockPreset.Center => (AnchorStyles.None, new(display.Left + (display.Width - b.Width) / 2, display.Top + (display.Height - b.Height) / 2, b.Width, b.Height)),
      DockPreset.FillWidth => (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, new(display.Left, b.Top, display.Width, b.Height)),
      _ => (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left, new(b.Left, display.Top, b.Width, display.Height)),
    };
  }

  private bool Finish(bool changed, string? error) {
    this.Error = changed ? null : error;
    this.Changed?.Invoke(this, EventArgs.Empty);
    return changed;
  }

  /// <summary>
  /// The parent's display area and every child's bounds as the preview shows them: the target with the
  /// hovered dock cell applied, everything laid out again for the previewed parent size.
  /// </summary>
  /// <returns>The display area, the children and the target's index; empty without a target.</returns>
  public (Rectangle Display, LayoutChild[] Children, int Target) Preview() {
    if (this.Target is not { } target)
      return default;
    var parent = target.Parent!;
    var display = parent.DisplayRectangle;
    var children = new LayoutChild[parent.Controls.Count];
    var index = -1;
    for (var i = 0; i < children.Length; ++i) {
      var c = parent.Controls[i];
      children[i] = new(c.Bounds, c.Dock, c.Anchor, c.Visible || c == target);
      if (c == target)
        index = i;
    }
    if (this.Hover is { } preset && preset != this.Current) {
      ref var t = ref children[index];
      if (IsDockStyle(preset))
        t.Dock = DockOf(preset);
      else {
        t.Dock = DockStyle.None;
        (t.Anchor, t.Bounds) = this.Placement(preset, target);
      }
    }
    var resized = this.ParentSize is { } size ? new Rectangle(display.Location, size) : display;
    DesignLayoutPreview.Arrange(display, resized, children);
    return (resized, children, index);
  }
}
