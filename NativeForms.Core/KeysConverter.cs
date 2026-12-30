using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms;

/// <summary>
/// Converts <see cref="Keys"/> to and from the text WinForms writes for a shortcut (<c>"Ctrl+Shift+S"</c>, <c>"PgDn"</c>,
/// <c>"(none)"</c>) and to and from its terms as an <see cref="Enum"/> array, as
/// <c>System.Windows.Forms.KeysConverter</c> does. It reads and writes the invariant names WinForms uses; a name it
/// does not know is read as a <see cref="Keys"/> member name (<c>"Control"</c>, <c>"OemPeriod"</c>).
/// </summary>
public partial class KeysConverter : TypeConverter, IComparer {
  /// <summary>
  /// The names, in the order WinForms tries them: the modifiers are written in the order they appear here (Ctrl, Alt,
  /// Shift), and the first entry that names the key code wins.
  /// </summary>
  private static readonly (string Name, Keys Key)[] Names = [
    ("Enter", Keys.Return), ("F12", Keys.F12), ("F11", Keys.F11), ("F10", Keys.F10), ("End", Keys.End),
    ("Ctrl", Keys.Control), ("F8", Keys.F8), ("F9", Keys.F9), ("Alt", Keys.Alt), ("F4", Keys.F4), ("F5", Keys.F5),
    ("F6", Keys.F6), ("F7", Keys.F7), ("F1", Keys.F1), ("F2", Keys.F2), ("F3", Keys.F3), ("PgDn", Keys.PageDown),
    ("Insert", Keys.Insert), ("Home", Keys.Home), ("Del", Keys.Delete), ("Shift", Keys.Shift), ("PgUp", Keys.PageUp),
    ("Back", Keys.Back), ("(none)", Keys.None),
    ("0", Keys.D0), ("1", Keys.D1), ("2", Keys.D2), ("3", Keys.D3), ("4", Keys.D4),
    ("5", Keys.D5), ("6", Keys.D6), ("7", Keys.D7), ("8", Keys.D8), ("9", Keys.D9),
  ];

  private StandardValuesCollection? _values;

  /// <inheritdoc/>
  public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType)
      => sourceType == typeof(string) || sourceType == typeof(Enum[]) || base.CanConvertFrom(context, sourceType);

  /// <inheritdoc/>
  public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType)
      => destinationType == typeof(Enum[]) || base.CanConvertTo(context, destinationType);

  /// <summary>Compares two key values by their text, ordinally under the invariant culture.</summary>
  public int Compare(object? a, object? b) => string.Compare(this.ConvertToString(a), this.ConvertToString(b), false, CultureInfo.InvariantCulture);

  /// <summary>
  /// Reads a key from its text (<c>"Ctrl+S"</c>; the terms are joined by <c>+</c>, blanks around them ignored, names
  /// matched by case) or from an <see cref="Enum"/> array of its terms. Blank text reads as <see langword="null"/>.
  /// </summary>
  /// <exception cref="FormatException">The text names two key codes (<c>"A+B"</c>).</exception>
  /// <exception cref="ArgumentException">A term is neither a shortcut name nor a <see cref="Keys"/> member.</exception>
  public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) {
    if (value is string text) {
      if (string.IsNullOrWhiteSpace(text))
        return null;

      var key = Keys.None;
      var foundKeyCode = false;
      foreach (var token in text.Split('+', StringSplitOptions.TrimEntries)) {
        var current = Lookup(token) ?? (Enum.TryParse<Keys>(token, ignoreCase: false, out var named)
            ? named
            : throw new ArgumentException($"'{token}' is not a key.", nameof(value)));

        // One key code at most: "Ctrl+A" is a shortcut, "A+B" is not.
        if ((current & Keys.KeyCode) != 0) {
          if (foundKeyCode)
            throw new FormatException("Key combination is not valid.");

          foundKeyCode = true;
        }

        key |= current;
      }

      return key;
    }

    if (value is Enum[] terms) {
      long combined = 0;
      foreach (var term in terms)
        combined |= Convert.ToInt64(term, CultureInfo.InvariantCulture);

      return (Keys)combined;
    }

    return base.ConvertFrom(context, culture, value);
  }

  /// <summary>
  /// Writes a key (or its <see langword="int"/> value) as its text, the modifiers first in WinForms' order, or as the
  /// <see cref="Enum"/> array of its terms.
  /// </summary>
  public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) {
    ArgumentNullException.ThrowIfNull(destinationType);
    if (value is not (Keys or int))
      return base.ConvertTo(context, culture, value, destinationType);

    var key = value is Keys keys ? keys : (Keys)(int)value;
    if (destinationType == typeof(string)) {
      var text = new StringBuilder(32);
      foreach (var (name, _) in Terms(key))
        text.Append(text.Length == 0 ? "" : "+").Append(name);
      return text.ToString();
    }

    if (destinationType == typeof(Enum[])) {
      var terms = new List<Enum>();
      foreach (var (_, term) in Terms(key))
        terms.Add(term);
      return terms.ToArray();
    }

    return base.ConvertTo(context, culture, value, destinationType);
  }

  /// <summary>The key's terms in writing order: each modifier it holds, then its key code, by name where the table has one.</summary>
  private static List<(string Name, Keys Key)> Terms(Keys key) {
    var terms = new List<(string, Keys)>(4);
    var modifiers = key & Keys.Modifiers;
    if (key != Keys.None)
      foreach (var (name, value) in Names)
        if (value != Keys.None && (value & Keys.Modifiers) == value && (modifiers & value) == value)
          terms.Add((name, value));

    var code = key & Keys.KeyCode;
    foreach (var (name, value) in Names)
      if (value == code) {
        terms.Add((name, value));
        return terms;
      }

    if (Enum.IsDefined(code) && Enum.GetName(code) is { } member)
      terms.Add((member, code));
    return terms;
  }

  /// <summary>The key a shortcut name stands for, or <see langword="null"/>.</summary>
  private static Keys? Lookup(string name) {
    foreach (var (known, key) in Names)
      if (string.Equals(known, name, StringComparison.Ordinal))
        return key;

    // .NET Framework's name for it, in the shortcuts its designer saved.
    return name == "Ins" ? Keys.Insert : null;
  }

  /// <summary>Every key the table names but <see cref="Keys.None"/>, in ascending order.</summary>
  public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context) {
    if (_values is null) {
      var keys = new List<Keys>(Names.Length);
      foreach (var (_, key) in Names)
        if (key != Keys.None)
          keys.Add(key);
      keys.Sort();
      _values = new(keys.ToArray());
    }

    return _values;
  }

  /// <inheritdoc/>
  public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context) => false;

  /// <inheritdoc/>
  public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;
}
