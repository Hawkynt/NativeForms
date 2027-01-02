using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A spinner for a <see cref="decimal"/> value: the hosted editor shows the number formatted to
/// <see cref="DecimalPlaces"/>, the spinner buttons and Up/Down keys step by <see cref="Increment"/>,
/// and assignments clamp into [<see cref="Minimum"/>, <see cref="Maximum"/>].
/// </summary>
/// <remarks>
/// A typed edit is committed — parsed with clamping, or reverted when unparsable — at the base
/// class's commit points (before a step, on focus loss) and additionally whenever <see cref="Value"/>
/// is read while an edit is pending, mirroring the classic control's getter-side validation.
/// <see cref="Hexadecimal"/> shows and reads the value in base 16, and <see cref="Accelerations"/>
/// speeds up a held spin.
/// </remarks>
[DesignerCategory("Text input")]
public class NumericUpDown : UpDownBase {
  private decimal _minimum;
  private decimal _maximum = 100m;
  private decimal _value;
  private NumericUpDownAccelerationCollection? _accelerations;

  /// <summary>Creates the spinner showing its initial value of 0.</summary>
  public NumericUpDown() => this.UpdateEditText();

  /// <summary>The lowest value the spinner accepts. Raising it above <see cref="Maximum"/> drags
  /// the maximum along; the current value re-clamps.</summary>
  public decimal Minimum {
    get => _minimum;
    set {
      if (_minimum == value)
        return;

      _minimum = value;
      if (_maximum < _minimum && !this.Initializing)
        _maximum = _minimum;

      this.SetValue(_value);
    }
  }

  /// <summary>The highest value the spinner accepts. Lowering it below <see cref="Minimum"/> drags
  /// the minimum along; the current value re-clamps.</summary>
  public decimal Maximum {
    get => _maximum;
    set {
      if (_maximum == value)
        return;

      _maximum = value;
      if (_minimum > _maximum && !this.Initializing)
        _minimum = _maximum;

      this.SetValue(_value);
    }
  }

  /// <summary>
  /// The current value, clamped to [<see cref="Minimum"/>, <see cref="Maximum"/>]. Reading it
  /// commits a pending typed edit first, so callers always see what the user entered.
  /// </summary>
  public decimal Value {
    get {
      this.CommitEdit();
      return _value;
    }
    set => this.SetValue(value);
  }

  /// <summary>The step a spinner button or Up/Down key changes the value by. Never negative.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public decimal Increment {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      field = value;
    }
  } = 1m;

  /// <summary>The number of decimal digits the editor displays (0–28).</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative or greater than 28.</exception>
  public int DecimalPlaces {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 28);
      if (field == value)
        return;

      field = value;
      this.UpdateEditText();
    }
  }

  /// <summary>Whether the editor groups digits with the culture's thousands separator. Typed input
  /// parses with or without separators either way. Defaults to <see langword="false"/>.</summary>
  public bool ThousandsSeparator {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.UpdateEditText();
    }
  }

  /// <summary>
  /// Whether the editor shows the value in base 16 (upper-case digits, no prefix, fractions dropped)
  /// and reads typed text that way: <c>1A</c> commits 26. As in Windows Forms, typed text is a
  /// 32-bit pattern, so <c>FFFFFFFF</c> reads as -1. Defaults to <see langword="false"/>.
  /// </summary>
  public bool Hexadecimal {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.UpdateEditText();
    }
  }

  /// <summary>
  /// The acceleration table, created on first use: while a spinner button or arrow key is held, each
  /// entry takes over once the spin has lasted its <see cref="NumericUpDownAcceleration.Seconds"/>
  /// since the previous entry did, and steps by its own
  /// <see cref="NumericUpDownAcceleration.Increment"/> until the spin ends or reaches either end of the
  /// range. Empty by default, so every step uses <see cref="Increment"/>.
  /// </summary>
  public NumericUpDownAccelerationCollection Accelerations => _accelerations ??= new();

  /// <summary>Raised when <see cref="Value"/> changes, by stepping, typing or assignment.</summary>
  public event EventHandler? ValueChanged;

  /// <summary>Raises <see cref="ValueChanged"/>.</summary>
  protected virtual void OnValueChanged(EventArgs e) => this.ValueChanged?.Invoke(this, e);

  /// <inheritdoc/>
  public override void UpButton() {
    var increment = _accelerations?.Advance(this.Increment) ?? this.Increment;
    this.CommitEdit();
    this.SetValue(this.Step(increment));
  }

  /// <inheritdoc/>
  public override void DownButton() {
    var increment = _accelerations?.Advance(this.Increment) ?? this.Increment;
    this.CommitEdit();
    this.SetValue(this.Step(-increment));
  }

  /// <summary>The value one step of <paramref name="delta"/> away, clamped into the range; reaching
  /// either end, or overflowing, ends an accelerated spin, as in Windows Forms.</summary>
  private decimal Step(decimal delta) {
    decimal next;
    try {
      next = _value + delta;
    } catch (OverflowException) {
      next = delta > 0 ? _maximum : _minimum;
    }

    if (next > _maximum || next < _minimum)
      _accelerations?.Stop();

    return next;
  }

  /// <inheritdoc/>
  private protected override void OnSpinStarted() => _accelerations?.Start();

  /// <inheritdoc/>
  private protected override void OnSpinStopped() => _accelerations?.Stop();

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (this.InterceptArrowKeys && e.KeyCode is Keys.Up or Keys.Down)
      _accelerations?.KeyPressed();

    base.OnKeyDown(e);
  }

  /// <inheritdoc/>
  protected override void OnKeyUp(KeyEventArgs e) {
    if (this.InterceptArrowKeys && e.KeyCode is Keys.Up or Keys.Down)
      _accelerations?.KeyReleased();

    base.OnKeyUp(e);
  }

  /// <inheritdoc/>
  protected override void UpdateEditText()
      => this.SetEditorText(this.Hexadecimal
        ? ((long)_value).ToString("X", CultureInfo.InvariantCulture)
        : _value.ToString((this.ThousandsSeparator ? "N" : "F") + this.DecimalPlaces, CultureInfo.CurrentCulture));

  /// <inheritdoc/>
  /// <remarks>Parses the text (<see cref="ParseEditText"/>), then shows the value in the current format, so unparsable
  /// input reverts to the current value.</remarks>
  protected override void ValidateEditText() {
    this.ParseEditText();
    this.UpdateEditText();
  }

  /// <summary>
  /// Reads the editor's text into <see cref="Value"/>, clamped into the range, and ends the pending edit, as Windows Forms'
  /// <c>NumericUpDown.ParseEditText</c>; text that is no number leaves the value as it is.
  /// </summary>
  protected void ParseEditText() {
    if (this.TryParseEditText(out var parsed))
      this.SetValue(parsed);

    this.UserEdit = false;
  }

  /// <summary>
  /// Starts setting the spinner up, as Windows Forms' <c>NumericUpDown.BeginInit</c>: until <see cref="EndInit"/>,
  /// <see cref="Value"/>, <see cref="Minimum"/> and <see cref="Maximum"/> take any order without clamping each other.
  /// </summary>
  public void BeginInit() => this.Initializing = true;

  /// <summary>Ends <see cref="BeginInit"/>: the value is clamped into the range and shown.</summary>
  public void EndInit() {
    this.Initializing = false;
    if (_maximum < _minimum)
      _maximum = _minimum;

    this.SetValue(_value);
  }

  /// <summary>Reads the editor's text as a number: in base 16 as a 32-bit pattern (an optional
  /// <c>0x</c> prefix allowed, as <c>Convert.ToInt32(text, 16)</c> does) when <see cref="Hexadecimal"/>,
  /// otherwise as a culture number with or without group separators.</summary>
  private bool TryParseEditText(out decimal value) {
    var text = this.Text.AsSpan().Trim();
    if (!this.Hexadecimal)
      return decimal.TryParse(text, NumberStyles.Number | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out value);

    if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
      text = text[2..];

    var ok = int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var bits);
    value = bits;
    return ok;
  }

  /// <summary>Clamps and applies a new value, raising <see cref="ValueChanged"/> when it actually moved and refreshing the
  /// editor after it, the order of Windows Forms.</summary>
  private void SetValue(decimal value) {
    var clamped = this.Initializing ? value : Math.Clamp(value, _minimum, _maximum);
    if (_value == clamped) {
      this.UpdateEditText(); // still normalize the editor ("042", clamped input, stale format)
      return;
    }

    _value = clamped;
    this.OnValueChanged(EventArgs.Empty);
    this.UpdateEditText();
  }
}
