using System.ComponentModel;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>What GDI+'s type converters share: their properties are listed by name, never looked up by reflection.</summary>
internal static class ConverterProperties {
  /// <summary>Why <c>GetProperties</c> carries the base's trim warning although these converters need none of it.</summary>
  internal const string Reflects = "The Type of value cannot be statically discovered. The public parameterless constructor or the 'Default' static field may be trimmed from the Attribute's Type.";

  /// <summary>A property of <typeparamref name="TOwner"/>, read-only without <paramref name="write"/>.</summary>
  internal static PropertyDescriptor Of<TOwner, TValue>(string name, Func<TOwner, TValue> read, Action<TOwner, TValue>? write = null, bool browsable = true)
    => new Property<TOwner, TValue>(name, read, write, browsable ? null : [BrowsableAttribute.No]);

  /// <summary>Those of the properties that carry all of the attributes a grid asks for.</summary>
  internal static PropertyDescriptorCollection With(ReadOnlySpan<PropertyDescriptor> properties, Attribute[]? attributes) {
    var result = new List<PropertyDescriptor>(properties.Length);
    foreach (var property in properties)
      if (attributes is null || Array.TrueForAll(attributes, attribute => attribute is BrowsableAttribute asked ? asked.Browsable == property.IsBrowsable : attribute.IsDefaultAttribute()))
        result.Add(property);
    return new([.. result], readOnly: true);
  }

  private sealed class Property<TOwner, TValue>(string name, Func<TOwner, TValue> read, Action<TOwner, TValue>? write, Attribute[]? attributes) : PropertyDescriptor(name, attributes) {
    public override Type ComponentType => typeof(TOwner);

    public override Type PropertyType => typeof(TValue);

    public override bool IsReadOnly => write is null;

    public override bool CanResetValue(object component) => false;

    public override object? GetValue(object? component) => component is TOwner owner ? read(owner) : null;

    public override void ResetValue(object component) { }

    public override void SetValue(object? component, object? value) {
      if (write is null)
        throw new NotSupportedException($"'{this.Name}' is read-only.");
      if (component is TOwner owner)
        write(owner, (TValue)value!);
    }

    public override bool ShouldSerializeValue(object component) => false;
  }
}
