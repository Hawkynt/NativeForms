using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// One step of a <see cref="NumericUpDown"/> spin's acceleration: after a spinner button or arrow key
/// has been held for <see cref="Seconds"/>, each step moves the value by <see cref="Increment"/>
/// instead of <see cref="NumericUpDown.Increment"/>.
/// </summary>
public sealed partial class NumericUpDownAcceleration {
  /// <summary>Creates an acceleration step.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="seconds"/> or <paramref name="increment"/> is negative.</exception>
  public NumericUpDownAcceleration(int seconds, decimal increment) {
    this.Seconds = seconds;
    this.Increment = increment;
  }

  /// <summary>How long the spin must have lasted, since the previous step of the table took over,
  /// before this step does.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int Seconds {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      field = value;
    }
  }

  /// <summary>The amount each step changes the value by while this step is in effect.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public decimal Increment {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      field = value;
    }
  }
}

/// <summary>
/// The acceleration table of a <see cref="NumericUpDown"/>, kept sorted by
/// <see cref="NumericUpDownAcceleration.Seconds"/>; also holds the state of the spin running through it.
/// </summary>
public sealed partial class NumericUpDownAccelerationCollection : ICollection<NumericUpDownAcceleration> {
  /// <summary>How long a pause between two repeated arrow keys ends a keyboard spin. The editor reports
  /// no key release, so a gap longer than any keyboard repeat delay stands in for it.</summary>
  private const long _KeyReleaseGapMs = 600;

  private readonly List<NumericUpDownAcceleration> _items = [];
  private int _current = -1;
  private long _stepStart = -1;
  private long _lastKey = -1;

  /// <summary>The clock spins are timed by, in milliseconds; replaceable so tests can drive time.</summary>
  internal static Func<long> Clock { get; set; } = static () => Environment.TickCount64;

  /// <summary>The step at <paramref name="index"/>, in <see cref="NumericUpDownAcceleration.Seconds"/> order.</summary>
  public NumericUpDownAcceleration this[int index] => _items[index];

  /// <inheritdoc/>
  public int Count => _items.Count;

  /// <inheritdoc/>
  public bool IsReadOnly => false;

  /// <summary>Adds a step at its place in <see cref="NumericUpDownAcceleration.Seconds"/> order, after the
  /// steps with the same time.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="acceleration"/> is <see langword="null"/>.</exception>
  public void Add(NumericUpDownAcceleration acceleration) {
    ArgumentNullException.ThrowIfNull(acceleration);
    var index = 0;
    while (index < _items.Count && acceleration.Seconds >= _items[index].Seconds)
      ++index;

    _items.Insert(index, acceleration);
  }

  /// <summary>Adds every step, each at its place; nothing is added when one of them is <see langword="null"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="accelerations"/> or one of its items is <see langword="null"/>.</exception>
  public void AddRange(params NumericUpDownAcceleration[] accelerations) {
    ArgumentNullException.ThrowIfNull(accelerations);
    foreach (var acceleration in accelerations)
      ArgumentNullException.ThrowIfNull(acceleration);

    foreach (var acceleration in accelerations)
      this.Add(acceleration);
  }

  /// <inheritdoc/>
  public void Clear() {
    _items.Clear();
    this.Stop();
  }

  /// <inheritdoc/>
  public bool Contains(NumericUpDownAcceleration item) => _items.Contains(item);

  /// <inheritdoc/>
  public void CopyTo(NumericUpDownAcceleration[] array, int arrayIndex) => _items.CopyTo(array, arrayIndex);

  /// <inheritdoc/>
  public bool Remove(NumericUpDownAcceleration item) {
    var removed = _items.Remove(item);
    if (removed)
      this.Stop();

    return removed;
  }

  /// <inheritdoc/>
  public IEnumerator<NumericUpDownAcceleration> GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  /// <summary>Whether a spin is running.</summary>
  internal bool Spinning => _stepStart >= 0;

  /// <summary>Starts a spin now, with no step of the table in effect yet.</summary>
  internal void Start() {
    _current = -1;
    _stepStart = Clock();
  }

  /// <summary>Ends the spin.</summary>
  internal void Stop() {
    _current = -1;
    _stepStart = -1;
    _lastKey = -1;
  }

  /// <summary>An arrow key was pressed: starts a keyboard spin, or keeps the running one when the key
  /// repeats closely enough to still be held.</summary>
  internal void KeyPressed() {
    var now = Clock();
    if (!this.Spinning || _lastKey >= 0 && now - _lastKey > _KeyReleaseGapMs)
      this.Start();

    _lastKey = now;
  }

  /// <summary>An arrow key was released: ends a keyboard spin.</summary>
  internal void KeyReleased() {
    if (_lastKey >= 0)
      this.Stop();
  }

  /// <summary>
  /// Moves to the next step of the table once the spin has lasted longer than that step's
  /// <see cref="NumericUpDownAcceleration.Seconds"/> since the current one took over, and returns the
  /// increment now in effect: the current step's, or <paramref name="increment"/> before the first.
  /// </summary>
  internal decimal Advance(decimal increment) {
    if (!this.Spinning)
      return increment;

    if (_current < _items.Count - 1) {
      var now = Clock();
      if (now - _stepStart > 1000L * _items[_current + 1].Seconds) {
        _stepStart = now;
        ++_current;
      }
    }

    return _current >= 0 && _current < _items.Count ? _items[_current].Increment : increment;
  }
}
