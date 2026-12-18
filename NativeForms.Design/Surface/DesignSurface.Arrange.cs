using System.Drawing;
using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design;

/// <summary>The reference rectangle for an alignment command.</summary>
public enum AlignmentTarget {
  /// <summary>The primary control stays fixed.</summary>
  Primary,
  /// <summary>The combined bounds of the movable selected siblings.</summary>
  Selection,
  /// <summary>The parent's padded display area.</summary>
  Parent,
}

/// <summary>Transform the selected rectangles while leaving their content upright.</summary>
public enum LayoutTransform {
  /// <summary>Exchange left and right.</summary>
  FlipHorizontal,
  /// <summary>Exchange top and bottom.</summary>
  FlipVertical,
  /// <summary>Turn the arrangement 90 degrees, keeping the group's top left corner.</summary>
  RotateClockwise,
}

public sealed partial class DesignSurface {
  private Control? PrimaryControl => this.Selection.Primary is { } name && name != DesignDocument.RootName ? this.Scene.Find(name) : null;

  // Arrange in visual coordinates, then reflect each result back to its logical Location once.
  private IEnumerable<(string Name, Rectangle Bounds)> ArrangeTargets(bool includePrimary = true) {
    if (this.PrimaryControl?.Parent is not { } parent || parent is FlowLayoutPanel or TableLayoutPanel)
      yield break;

    foreach (var name in this.Selection.Names)
      if ((includePrimary || name != this.Selection.Primary) && this.Scene.Find(name) is { Dock: DockStyle.None } control && control.Parent == parent)
        yield return (name, DesignScene.VisualBounds(control));
  }

  /// <summary>How many selected controls can move together in the primary control's container.</summary>
  public int ArrangementCount => this.ArrangeTargets().Count();

  /// <summary>Whether the current selection can align to the given reference.</summary>
  public bool CanAlign(AlignmentTarget target) => target switch {
    AlignmentTarget.Primary => this.ArrangeTargets(includePrimary: false).Any(),
    AlignmentTarget.Selection => this.ArrangeTargets().Skip(1).Any(),
    AlignmentTarget.Parent => this.ArrangeTargets().Any(),
    _ => false,
  };

  /// <summary>Aligns the selected siblings in one undo step. Parent alignment also works on one control.</summary>
  public bool Align(DesignAlignment alignment, AlignmentTarget target) {
    if (!this.CanAlign(target) || this.PrimaryControl is not { } primary)
      return false;

    var items = this.ArrangeTargets(target != AlignmentTarget.Primary).ToList();
    var reference = target switch {
      AlignmentTarget.Primary => DesignScene.VisualBounds(primary),
      AlignmentTarget.Selection => items.Select(item => item.Bounds).Aggregate(Rectangle.Union),
      AlignmentTarget.Parent => primary.Parent!.DisplayRectangle,
      _ => throw new ArgumentOutOfRangeException(nameof(target)),
    };
    return this.ApplyArrangement(items.Select(item => {
      var (name, b) = item;
      b.Location = alignment switch {
        DesignAlignment.Lefts => new(reference.Left, b.Y),
        DesignAlignment.Centers => new(reference.Left + (reference.Width - b.Width) / 2, b.Y),
        DesignAlignment.Rights => new(reference.Right - b.Width, b.Y),
        DesignAlignment.Tops => new(b.X, reference.Top),
        DesignAlignment.Middles => new(b.X, reference.Top + (reference.Height - b.Height) / 2),
        DesignAlignment.Bottoms => new(b.X, reference.Bottom - b.Height),
        _ => throw new ArgumentOutOfRangeException(nameof(alignment)),
      };
      return (name, b);
    }));
  }

  /// <summary>Spaces siblings at equal centre intervals or equal clear gaps with fixed endpoints.</summary>
  public bool Distribute(bool horizontal, bool equalGaps) {
    int Start(Rectangle b) => horizontal ? b.Left : b.Top;
    int Length(Rectangle b) => horizontal ? b.Width : b.Height;
    double Center(Rectangle b) => Start(b) + Length(b) / 2d;
    var items = this.ArrangeTargets().OrderBy(item => equalGaps ? Start(item.Bounds) : Center(item.Bounds)).ToArray();
    if (items.Length < 3)
      return false;

    var first = items[0].Bounds;
    var last = items[^1].Bounds;
    var span = equalGaps
      ? Start(last) + Length(last) - Start(first) - items.Sum(item => Length(item.Bounds))
      : Center(last) - Center(first);
    var interval = span / (items.Length - 1);
    var cursor = Start(first) + Length(first);
    for (var i = 1; i < items.Length - 1; ++i) {
      var bounds = items[i].Bounds;
      var origin = equalGaps ? cursor : Center(first) - Length(bounds) / 2d;
      var position = (int)Math.Round(origin + interval * i, MidpointRounding.AwayFromZero);
      if (horizontal)
        bounds.X = position;
      else
        bounds.Y = position;
      items[i].Bounds = bounds;
      cursor += Length(bounds);
    }

    return this.ApplyArrangement(items);
  }

  /// <summary>Flips or rotates the layout of movable siblings as one command.</summary>
  public bool Transform(LayoutTransform transform) {
    var items = this.ArrangeTargets().ToList();
    if (items.Count == 0 || (items.Count == 1 && transform != LayoutTransform.RotateClockwise))
      return false;

    var group = items.Select(item => item.Bounds).Aggregate(Rectangle.Union);
    return this.ApplyArrangement(items.Select(item => {
      var (name, b) = item;
      return (name, transform switch {
        LayoutTransform.FlipHorizontal => new Rectangle(group.Left + group.Right - b.Right, b.Y, b.Width, b.Height),
        LayoutTransform.FlipVertical => new Rectangle(b.X, group.Top + group.Bottom - b.Bottom, b.Width, b.Height),
        LayoutTransform.RotateClockwise => new Rectangle(group.Left + group.Bottom - b.Bottom, group.Top + b.Left - group.Left, b.Height, b.Width),
        _ => throw new ArgumentOutOfRangeException(nameof(transform)),
      });
    }));
  }

  private bool ApplyArrangement(IEnumerable<(string Name, Rectangle Bounds)> items) {
    var changes = new JsonArray();
    var resized = false;
    foreach (var (name, visual) in items) {
      var control = this.Scene.Find(name)!;
      var bounds = DesignScene.Reflect(control, visual);
      if (control.Bounds == bounds)
        continue;

      var change = new JsonObject { ["component"] = name };
      if (control.Location != bounds.Location) {
        change["x"] = bounds.X;
        change["y"] = bounds.Y;
      }
      if (control.Size != bounds.Size) {
        change["width"] = bounds.Width;
        change["height"] = bounds.Height;
        resized = true;
      }
      changes.Add(change);
    }
    return changes.Count > 0 && this.Run(resized ? "component.resize" : "component.move",
      new() { [resized ? "changes" : "moves"] = changes }) is { Changed: true };
  }
}
