namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// A task of a <see cref="ChartType.Gantt"/> chart: from its start (the point's X value) to its end (its Y value, both
/// OLE automation dates), how much of it is done and what it waits for. One that ends when it starts is a milestone.
/// </summary>
public class GanttTask : ChartPoint {
  /// <summary>A task named <paramref name="name"/> that waits for the tasks with the ids <paramref name="dependencies"/>.</summary>
  public GanttTask(string id, string name, DateTime start, DateTime end, params string[] dependencies) : base(start.ToOADate(), end.ToOADate()) {
    ArgumentNullException.ThrowIfNull(id);
    ArgumentNullException.ThrowIfNull(dependencies);
    this.Id = id;
    this.AxisLabel = name;
    _dependencies = dependencies;
    this.IsMilestone = end == start;
  }

  private string[] _dependencies;

  /// <summary>What other tasks refer to it by.</summary>
  public string Id {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = string.Empty;

  /// <summary>When it starts.</summary>
  public DateTime Start {
    get => DateTime.FromOADate(this.XValue);
    set => this.XValue = value.ToOADate();
  }

  /// <summary>When it ends.</summary>
  public DateTime End {
    get => DateTime.FromOADate(this.Y);
    set => this.Y = value.ToOADate();
  }

  /// <summary>How much of it is done, 0 to 100 percent.</summary>
  public double Progress {
    get => field;
    set {
      value = double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 100);
      if (field.Equals(value))
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Whether it is a moment, drawn as a diamond at its end, and not a stretch of time.</summary>
  public bool IsMilestone {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The <see cref="Id"/>s of the tasks it waits for.</summary>
  public string[] Dependencies {
    get => _dependencies;
    set {
      ArgumentNullException.ThrowIfNull(value);
      _dependencies = value;
      this.Changed();
    }
  }
}
