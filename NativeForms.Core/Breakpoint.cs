using System.Collections.ObjectModel;

namespace Hawkynt.NativeForms;

/// <summary>Which window shape a <see cref="Breakpoint"/> is limited to.</summary>
public enum BreakpointOrientation {
  /// <summary>Any shape.</summary>
  Any,

  /// <summary>Only while the client area is at least as wide as it is tall.</summary>
  Landscape,

  /// <summary>Only while the client area is taller than it is wide.</summary>
  Portrait,
}

/// <summary>
/// A named layout of a <see cref="Form"/> that holds from a minimum client width on, in logical (96-DPI)
/// pixels — "Narrow" from 0, "Wide" from 800 — optionally only at a minimum DPI scale or in one
/// orientation. Of the breakpoints whose conditions hold, the one with the largest
/// <see cref="MinWidth"/> the width reaches is active; see <see cref="Form.Breakpoints"/>.
/// </summary>
public sealed class Breakpoint {
  /// <summary>Creates a breakpoint.</summary>
  /// <param name="name">The name overrides refer to it by.</param>
  /// <param name="minWidth">The client width, in logical pixels, from which it holds.</param>
  /// <exception cref="ArgumentException"><paramref name="name"/> is null or empty.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="minWidth"/> is negative.</exception>
  public Breakpoint(string name, int minWidth) {
    ArgumentException.ThrowIfNullOrEmpty(name);
    ArgumentOutOfRangeException.ThrowIfNegative(minWidth);
    this.Name = name;
    this.MinWidth = minWidth;
  }

  /// <summary>The name overrides refer to it by.</summary>
  public string Name { get; }

  /// <summary>The client width, in logical (96-DPI) pixels, from which the breakpoint holds.</summary>
  public int MinWidth { get; }

  /// <summary>The smallest DPI scale (1.0 = 96 DPI) at which the breakpoint holds; 0, the default, for any.</summary>
  public double MinDpiScale { get; init; }

  /// <summary>The window shape the breakpoint is limited to. Defaults to <see cref="BreakpointOrientation.Any"/>.</summary>
  public BreakpointOrientation Orientation { get; init; }

  /// <summary>Whether the DPI and orientation conditions hold for a client area and scale.</summary>
  internal bool ConditionsHold(int width, int height, double dpiScale)
      => dpiScale >= this.MinDpiScale
         && this.Orientation switch {
           BreakpointOrientation.Landscape => width >= height,
           BreakpointOrientation.Portrait => height > width,
           _ => true,
         };

  /// <inheritdoc/>
  public override string ToString() => $"{this.Name} (≥ {this.MinWidth})";
}

/// <summary>The breakpoints of a <see cref="Form"/>; any change re-evaluates the active one.</summary>
public sealed class BreakpointCollection : Collection<Breakpoint> {
  private readonly Form _owner;

  internal BreakpointCollection(Form owner) => _owner = owner;

  /// <summary>The breakpoint with the given name, or <see langword="null"/>.</summary>
  public Breakpoint? this[string name] {
    get {
      for (var i = 0; i < this.Count; ++i)
        if (string.Equals(this[i].Name, name, StringComparison.Ordinal))
          return this[i];

      return null;
    }
  }

  /// <inheritdoc/>
  protected override void InsertItem(int index, Breakpoint item) {
    ArgumentNullException.ThrowIfNull(item);
    if (this[item.Name] is not null)
      throw new ArgumentException($"A breakpoint named \"{item.Name}\" already exists.", nameof(item));

    base.InsertItem(index, item);
    _owner.UpdateBreakpoint(fresh: true);
  }

  /// <inheritdoc/>
  protected override void SetItem(int index, Breakpoint item) {
    ArgumentNullException.ThrowIfNull(item);
    base.SetItem(index, item);
    _owner.UpdateBreakpoint(fresh: true);
  }

  /// <inheritdoc/>
  protected override void RemoveItem(int index) {
    base.RemoveItem(index);
    _owner.UpdateBreakpoint(fresh: true);
  }

  /// <inheritdoc/>
  protected override void ClearItems() {
    base.ClearItems();
    _owner.UpdateBreakpoint(fresh: true);
  }
}

/// <summary>The breakpoints a <see cref="Form.BreakpointChanged"/> event is about.</summary>
public sealed class BreakpointChangedEventArgs(Breakpoint? previous, Breakpoint? current) : EventArgs {
  /// <summary>The breakpoint that was active, or <see langword="null"/>.</summary>
  public Breakpoint? Previous { get; } = previous;

  /// <summary>The breakpoint now active, or <see langword="null"/> when none holds.</summary>
  public Breakpoint? Current { get; } = current;
}
