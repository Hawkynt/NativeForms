namespace Hawkynt.NativeForms;

/// <summary>
/// A value any <see cref="Control"/> can carry without a field of its own: the property is a key, and the
/// value lives in the control's lazily created appearance slot, so a control that never gets one pays
/// nothing beyond the null reference it already has. Meant for packages that add members to the toolkit's
/// controls from outside, such as C# extension properties that need state.
/// </summary>
/// <typeparam name="T">The value's type. A value type is boxed once per <see cref="Set"/>.</typeparam>
/// <param name="defaultValue">What <see cref="Get"/> returns for a control that has no value.</param>
/// <example>
/// <code>
/// private static readonly AttachedProperty&lt;bool&gt; _busy = new();
///
/// public static bool IsBusy(Control control) =&gt; _busy.Get(control);
/// public static void SetBusy(Control control, bool value) =&gt; _busy.Set(control, value);
/// </code>
/// </example>
public sealed class AttachedProperty<T>(T defaultValue = default!) {
  /// <summary>What <see cref="Get"/> returns for a control that has no value.</summary>
  public T DefaultValue { get; } = defaultValue;

  /// <summary>The control's value, or <see cref="DefaultValue"/> when it has none. Never allocates.</summary>
  public T Get(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    return control.TryGetAttached(this, out var value) ? (T)value! : this.DefaultValue;
  }

  /// <summary>Sets the control's value; setting <see cref="DefaultValue"/> keeps an explicit value (see <see cref="Clear"/>).</summary>
  public void Set(Control control, T value) {
    ArgumentNullException.ThrowIfNull(control);
    control.SetAttached(this, value);
  }

  /// <summary>Whether the control has a value of its own.</summary>
  public bool IsSet(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    return control.TryGetAttached(this, out _);
  }

  /// <summary>Removes the control's value, so <see cref="Get"/> returns <see cref="DefaultValue"/> again.</summary>
  /// <returns><see langword="true"/> when the control had a value.</returns>
  public bool Clear(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    return control.ClearAttached(this);
  }
}
