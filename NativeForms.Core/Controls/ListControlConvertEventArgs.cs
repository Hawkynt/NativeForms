namespace Hawkynt.NativeForms;

/// <summary>
/// A value on its way to another type — what a <see cref="ListControl.Format"/> handler receives, and
/// what the formatting and parsing of bindings hand around. The handler sets <see cref="Value"/> to the
/// converted value.
/// </summary>
public class ConvertEventArgs : EventArgs {
  /// <summary>Describes a conversion of <paramref name="value"/> to <paramref name="desiredType"/>.</summary>
  public ConvertEventArgs(object? value, Type? desiredType) {
    this.Value = value;
    this.DesiredType = desiredType;
  }

  /// <summary>The value; a handler replaces it with the converted one.</summary>
  public object? Value { get; set; }

  /// <summary>The type the value is wanted in.</summary>
  public Type? DesiredType { get; private protected set; }
}

/// <summary>
/// An item's display value on its way to the text a list control shows (<see cref="ListControl.Format"/>):
/// <see cref="ConvertEventArgs.Value"/> starts as the <see cref="ListControl.DisplayMember"/> value, and a
/// handler that replaces it with a string decides the text.
/// </summary>
public class ListControlConvertEventArgs : ConvertEventArgs {
  /// <summary>Describes the formatting of <paramref name="listItem"/>'s display value <paramref name="value"/>.</summary>
  public ListControlConvertEventArgs(object? value, Type? desiredType, object? listItem)
      : base(value, desiredType) => this.ListItem = listItem;

  /// <summary>The item whose text is being made.</summary>
  public object? ListItem { get; private set; }

  /// <summary>Reuses the arguments for the next item, so formatting a list on the paint path allocates nothing.</summary>
  internal void Reset(object? value, object? listItem) {
    this.Value = value;
    this.DesiredType = typeof(string);
    this.ListItem = listItem;
  }
}
