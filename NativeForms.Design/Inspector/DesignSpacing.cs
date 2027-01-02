using System.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>One spacing transaction shared by the inspector and the active design surface.</summary>
internal sealed class DesignSpacing {
  internal static readonly DockStyle[] Sides = [DockStyle.Left, DockStyle.Top, DockStyle.Right, DockStyle.Bottom];

  private readonly DesignInspector _inspector;
  private Point _origin;
  private Padding _start;
  private Padding? _preview;

  public DesignSpacing(DesignInspector inspector) {
    _inspector = inspector;
    inspector.RowsChanged += (_, _) => this.Cancel();
  }

  public event EventHandler? Changed;
  public event EventHandler? ExactValueRequested;
  public void RequestExactValue() => this.ExactValueRequested?.Invoke(this, EventArgs.Empty);

  public Control? Target => _inspector.Surface.Selection is { Count: 1, Primary: { } name } ? _inspector.Surface.Scene.Find(name) : null;
  public string Property { get; private set; } = "Padding";
  public DockStyle Side { get; private set; } = DockStyle.Top;
  public bool Linked { get; set; }
  public bool IsDragging => _preview.HasValue;
  public bool CanEdit => this.Target is not null && _inspector.PropertyRows.Any(row => row.Name == this.Property && row.Set is not null);
  public string? Error { get; private set; }
  public Padding Value => _preview ?? this.Read(this.Property);
  public Padding Read(string property) => property == this.Property && _preview is { } preview ? preview
    : property == "Padding" ? this.Target?.Padding ?? default : this.Target?.Margin ?? default;

  public static int At(Padding value, DockStyle side) => side switch {
    DockStyle.Left => value.Left,
    DockStyle.Top => value.Top,
    DockStyle.Right => value.Right,
    DockStyle.Bottom => value.Bottom,
    _ => throw new ArgumentOutOfRangeException(nameof(side)),
  };

  private Padding WithValue(Padding value, int number) => this.Linked ? new(number) : this.Side switch {
    DockStyle.Left => value with { Left = number },
    DockStyle.Top => value with { Top = number },
    DockStyle.Right => value with { Right = number },
    DockStyle.Bottom => value with { Bottom = number },
    _ => throw new InvalidOperationException(),
  };

  public void Select(string property, DockStyle side) {
    this.Property = property;
    this.Side = side;
    this.Cancel();
  }

  public void Begin(string property, DockStyle side, Point origin) {
    this.Select(property, side);
    if (!this.CanEdit)
      return;
    _origin = origin;
    _start = this.Value;
    _preview = _start;
  }

  public void Move(Point point) {
    if (!this.IsDragging)
      return;

    var delta = this.Side switch {
      DockStyle.Left => point.X - _origin.X,
      DockStyle.Top => point.Y - _origin.Y,
      DockStyle.Right => _origin.X - point.X,
      _ => _origin.Y - point.Y,
    };
    if (this.Property == "Margin")
      delta = -delta;

    var next = delta == 0 ? _start : this.WithValue(_start, Math.Max(0, At(_start, this.Side) + delta));
    if (_preview == next)
      return;
    _preview = next;
    this.Changed?.Invoke(this, EventArgs.Empty);
  }

  public void Cancel() {
    _preview = null;
    this.Error = null;
    this.Changed?.Invoke(this, EventArgs.Empty);
  }

  public void End() {
    if (_preview is not { } next)
      return;
    _preview = null;
    if (next != _start)
      this.Commit(next);
    else
      this.Cancel();
  }

  public bool Set(int number, bool all = false)
    => this.Commit(all ? new Padding(number) : this.WithValue(this.Value, number));

  private bool Commit(Padding value) {
    if (!this.CanEdit)
      return false;
    var changed = _inspector.SetValue(this.Property, DesignPropertyText.Format(value));
    this.Error = _inspector.LastError;
    this.Changed?.Invoke(this, EventArgs.Empty);
    return changed;
  }
}
