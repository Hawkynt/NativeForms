using System.Collections;
using System.Collections.Specialized;
using System.Data;
using Microsoft.VisualBasic.CompilerServices;

namespace Hawkynt.NativeForms.WinForms.VisualBasic;

public static partial class LateBound {
  /// <summary>Visual Basic's <c>target(i, …)</c> on an <c>Object</c>: an array's element, or the default property of the value.</summary>
  /// <remarks>
  /// Arrays, strings, lists, dictionaries, name-value collections and data records and rows are known. The Visual Basic runtime
  /// (<c>NewLateBinding.LateIndexGet</c>) finds the default property of any type through reflection, which does not survive trimming.
  /// </remarks>
  /// <param name="target">The value that is indexed.</param>
  /// <param name="indices">The indices or the key; an array converts them to <see cref="int"/>.</param>
  /// <exception cref="NullReferenceException"><paramref name="target"/> is <see langword="null"/>, as in Visual Basic.</exception>
  /// <exception cref="MissingMemberException">The type of <paramref name="target"/> has no default property known here.</exception>
  public static object? Index(object? target, params object?[] indices) {
    switch (target) {
      case null:
        throw new NullReferenceException();
      case Array array:
        return array.GetValue(Positions(array, indices));
      case string text when indices.Length == 1:
        return text[Conversions.ToInteger(indices[0])];
      case DataRow row when indices.Length == 1:
        return indices[0] switch { string column => row[column], DataColumn column => row[column], var i => row[Conversions.ToInteger(i)] };
      case DataRowView view when indices.Length == 1:
        return indices[0] is string field ? view[field] : view[Conversions.ToInteger(indices[0])];
      case IDataRecord record when indices.Length == 1:
        return indices[0] is string item ? record[item] : record[Conversions.ToInteger(indices[0])];
      case NameValueCollection values when indices.Length == 1:
        return indices[0] is string name ? values[name] : values[Conversions.ToInteger(indices[0])];
      case IDictionary map when indices is [{ } key]:
        return map is Hashtable or ListDictionary or HybridDictionary or SortedList || map.Contains(key) ? map[key] : throw new KeyNotFoundException();
      case IList list when indices.Length == 1:
        return list[Conversions.ToInteger(indices[0])];
      default:
        throw NoDefaultProperty(target);
    }
  }

  /// <summary>Visual Basic's <c>target(i, …) = value</c> on an <c>Object</c>; the value converts to the element type of an array.</summary>
  /// <param name="target">The value that is indexed.</param>
  /// <param name="indices">The indices or the key.</param>
  /// <param name="value">The value to store.</param>
  /// <inheritdoc cref="Index" path="/exception"/>
  public static void SetIndex(object? target, object?[] indices, object? value) {
    switch (target) {
      case null:
        throw new NullReferenceException();
      case Array array:
        array.SetValue(Element(value, array.GetType().GetElementType()!), Positions(array, indices));
        break;
      case DataRow row when indices.Length == 1:
        if (indices[0] is string column)
          row[column] = value;
        else
          row[Conversions.ToInteger(indices[0])] = value;
        break;
      case DataRowView view when indices.Length == 1:
        if (indices[0] is string field)
          view[field] = value!;
        else
          view[Conversions.ToInteger(indices[0])] = value!;
        break;
      case NameValueCollection values when indices is [string name]:
        values[name] = Conversions.ToString(value);
        break;
      case IDictionary map when indices is [{ } key]:
        try {
          map[key] = value;
        } catch (ArgumentException) when (Sample(map.Values, value) is { } sample) {
          map[key] = Element(value, sample.GetType());
        }
        break;
      case IList list when indices.Length == 1:
        var position = Conversions.ToInteger(indices[0]);
        try {
          list[position] = value;
        } catch (ArgumentException exception) when (exception is not ArgumentOutOfRangeException && Sample(list, value) is { } sample) {
          list[position] = Element(value, sample.GetType());
        }
        break;
      default:
        throw NoDefaultProperty(target);
    }
  }

  // A typed collection refuses a value of another type; what it holds shows the type to convert to.
  private static object? Sample(IEnumerable held, object? value) => held.Cast<object?>().FirstOrDefault(h => h is not null && h.GetType() != value?.GetType());

  private static MissingMemberException NoDefaultProperty(object target) => new($"No default member found for type '{target.GetType().Name}'.");

  private static int[] Positions(Array array, object?[] indices) {
    if (indices.Length != array.Rank)
      throw new RankException();
    var positions = new int[indices.Length];
    for (var i = 0; i < positions.Length; ++i)
      positions[i] = Conversions.ToInteger(indices[i]);
    return positions;
  }

  // What Visual Basic stores in an element of the type: the value converted as an assignment converts it.
  private static object? Element(object? value, Type type) {
    if (value is null || type.IsInstanceOfType(value))
      return value;
    if (type.IsEnum)
      return Enum.ToObject(type, Conversions.ToLong(value));
    return Type.GetTypeCode(type) switch {
      TypeCode.Boolean => Conversions.ToBoolean(value),
      TypeCode.Byte => Conversions.ToByte(value),
      TypeCode.SByte => Conversions.ToSByte(value),
      TypeCode.Int16 => Conversions.ToShort(value),
      TypeCode.UInt16 => Conversions.ToUShort(value),
      TypeCode.Int32 => Conversions.ToInteger(value),
      TypeCode.UInt32 => Conversions.ToUInteger(value),
      TypeCode.Int64 => Conversions.ToLong(value),
      TypeCode.UInt64 => Conversions.ToULong(value),
      TypeCode.Single => Conversions.ToSingle(value),
      TypeCode.Double => Conversions.ToDouble(value),
      TypeCode.Decimal => Conversions.ToDecimal(value),
      TypeCode.Char => Conversions.ToChar(value),
      TypeCode.String => Conversions.ToString(value),
      TypeCode.DateTime => Conversions.ToDate(value),
      _ => value,
    };
  }
}
