using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws racks side by side on one floor, units counted from the bottom, with the devices in them.</summary>
public sealed class RackDiagramRenderer : DiagramRenderer {
  internal static readonly RackDiagramRenderer Default = new();

  private const float _Gap = 30, _Frame = 6, _Narrowest = 130, _Widest = 230;
  private const int _MostUnits = 200;

  /// <summary>The height of a unit.</summary>
  public float UnitHeight { get; init; } = 20;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.RackDiagram;

  private readonly record struct Slot(DiagramRackDevice Device, int From, int To) {
    public bool Meets(in Slot other) => this.From < other.To && other.From < this.To;
  }

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var scene = context.Scene;
    var types = Types(context.Diagram);
    var numbers = context.Measure("000", context.SmallFont).Width + 6;
    var name = context.Measure("X", context.BoldFont).Height;
    var left = 0f;
    foreach (var rack in context.Diagram.Racks) {
      var units = Math.Clamp(rack.TotalUnits, 1, _MostUnits);
      var slots = new List<Slot>();
      var width = Math.Max(_Narrowest, context.Measure(rack.Text, context.BoldFont).Width - 2 * numbers);
      foreach (var device in context.Diagram.RackDevices) {
        var from = Math.Max(0, device.StartUnit - 1L);
        var to = Math.Min(units, device.StartUnit - 1L + Math.Max(1, device.UnitHeight));
        if (device.RackId != rack.Id || from >= to)
          continue;

        slots.Add(new(device, (int)from, (int)to));
        width = Math.Max(width, Math.Min(_Widest, context.Measure(device.Text).Width + 20));
      }

      var height = units * this.UnitHeight;
      var inside = new RectangleF(left + _Frame + numbers, -height, width, height);
      var frame = RectangleF.FromLTRB(left, inside.Top - _Frame, inside.Right + numbers + _Frame, _Frame);
      scene.Element = rack;
      scene.Rectangle(frame, context.Tint(rack.Color ?? context.LineColor, 0.25), context.Visible(rack.Color ?? context.LineColor), 1.5f);
      scene.Rectangle(inside, context.Background, context.LineColor);
      scene.Text(rack.Text, context.BoldFont, context.Ink, new(frame.X, frame.Y - name - 6, frame.Width, name));
      for (var unit = 1; unit <= units; ++unit) {
        var top = -unit * this.UnitHeight;
        if (unit < units)
          scene.Line(new(inside.Left, top), new(inside.Right, top), context.FaintColor);
        var text = unit.ToString(CultureInfo.CurrentCulture);
        scene.Text(text, context.SmallFont, context.Muted, new(left + _Frame, top, numbers - 4, this.UnitHeight), ContentAlignment.MiddleRight);
        scene.Text(text, context.SmallFont, context.Muted, new(inside.Right + 4, top, numbers - 4, this.UnitHeight), ContentAlignment.MiddleLeft);
      }

      for (var i = 0; i < slots.Count; ++i) {
        var slot = slots[i];
        // Devices in the same units share the width, as half-width ones do.
        int before = 0, beside = 1;
        for (var other = 0; other < slots.Count; ++other)
          if (other != i && slot.Meets(slots[other])) {
            ++beside;
            if (other < i)
              ++before;
          }

        var part = inside.Width / beside;
        var box = new RectangleF(inside.X + before * part, -slot.To * this.UnitHeight, part, (slot.To - slot.From) * this.UnitHeight);
        box.Inflate(-1.5f, -1.5f);
        context.Inks(slot.Device.Color, ColorOf(context, types, slot.Device), out var fill, out var stroke, out var ink);
        scene.Element = slot.Device;
        scene.Rounded(box, 3, fill, stroke, 1.5f);
        scene.Text(slot.Device.Text, context.Font, ink, RectangleF.Inflate(box, -4, 0));
      }

      scene.Element = null;
      left = frame.Right + _Gap;
    }
  }

  private static Color ColorOf(DiagramLayoutContext context, List<string> types, DiagramRackDevice device)
    => IndexOf(types, device.DeviceType) is >= 0 and var type ? context.Palette(type) : context.LineColor;

  private static int IndexOf(List<string> types, string? type) => type is null ? -1 : types.FindIndex(one => string.Equals(one, type, StringComparison.OrdinalIgnoreCase));

  private static List<string> Types(DiagramControl diagram) {
    var types = new List<string>();
    foreach (var device in diagram.RackDevices)
      if (!string.IsNullOrEmpty(device.DeviceType) && IndexOf(types, device.DeviceType) < 0)
        types.Add(device.DeviceType);
    return types;
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(items);
    var types = Types(context.Diagram);
    for (var i = 0; i < types.Count; ++i)
      items.Add(new(types[i], context.Palette(i)));
  }
}
