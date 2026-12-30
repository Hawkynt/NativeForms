using System.Text;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Writes [MS-NRBF] payloads the way .NET Framework's BinaryFormatter lays out a .resx value, so the
/// importer is tested on real-shaped bytes without BinaryFormatter: a header, one library record per
/// assembly, the root class with its member types, strings inline, value types (colours, enums) nested
/// inline, objects of reference types as member references written after the record that names them,
/// <c>ClassWithId</c> for a class seen before, and the end record. Record and type codes are those of
/// [MS-NRBF] 2.1.2.1 (RecordTypeEnumeration), 2.1.2.2 (BinaryTypeEnumeration) and 2.1.2.3 (PrimitiveTypeEnumeration).
/// </summary>
internal sealed class NrbfWriter {
  internal const string Forms = "System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089";
  internal const string DrawingLibrary = "System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a";

  /// <summary>An object: its type, its assembly (<see langword="null"/> for mscorlib), whether it is a value type, and its members in order.</summary>
  internal sealed record Obj(string Type, string? Library, bool IsValue, params (string Name, object? Value)[] Members);

  /// <summary>An enum value: written as a value-type record with <c>value__</c>.</summary>
  internal static Obj Enum(string type, string library, int value) => new(type, library, true, ("value__", value));

  internal static Obj Color(string? name = null, long value = 0, short known = 0, short state = 0)
    => new("System.Drawing.Color", DrawingLibrary, true, ("name", name), ("value", value), ("knownColor", known), ("state", state));

  internal static Obj Argb(int a, int r, int g, int b) => Color(value: (uint)(a << 24 | r << 16 | g << 8 | b), state: 2);

  internal static Obj Font(string name, float size, int style = 0, int unit = 3) => new("System.Drawing.Font", DrawingLibrary, false,
    ("Name", name), ("Size", size), ("Style", Enum("System.Drawing.FontStyle", DrawingLibrary, style)), ("Unit", Enum("System.Drawing.GraphicsUnit", DrawingLibrary, unit)));

  private readonly BinaryWriter _out;
  private readonly MemoryStream _buffer = new();
  private readonly Dictionary<string, int> _libraries = [];
  private readonly Dictionary<string, int> _classes = [];
  private readonly Queue<(int Id, object Value)> _pending = new();
  private int _next = 1;

  private NrbfWriter() => _out = new BinaryWriter(_buffer, Encoding.UTF8);

  /// <summary>The payload of a root object, a string array or a string.</summary>
  internal static byte[] Write(object root) {
    var writer = new NrbfWriter();
    var w = writer._out;
    w.Write((byte)0); // SerializedStreamHeader
    w.Write(1);       // RootId
    w.Write(-1);      // HeaderId
    w.Write(1);       // MajorVersion
    w.Write(0);       // MinorVersion
    writer.Record(root, writer._next++);
    while (writer._pending.TryDequeue(out var next))
      writer.Record(next.Value, next.Id);
    w.Write((byte)11); // MessageEnd
    return writer._buffer.ToArray();
  }

  private void Record(object value, int id) {
    switch (value) {
      case Obj obj:
        this.Class(obj, id);
        break;
      case string s:
        _out.Write((byte)6); // BinaryObjectString
        _out.Write(id);
        _out.Write(s);
        break;
      case string?[] strings:
        _out.Write((byte)17); // ArraySingleString
        _out.Write(id);
        _out.Write(strings.Length);
        foreach (var s in strings)
          if (s is null)
            _out.Write((byte)10); // ObjectNull
          else
            this.Record(s, _next++);
        break;
      case byte[] bytes:
        _out.Write((byte)15); // ArraySinglePrimitive
        _out.Write(id);
        _out.Write(bytes.Length);
        _out.Write((byte)2); // Byte
        _out.Write(bytes);
        break;
      default:
        throw new ArgumentException($"No record for {value.GetType()}.");
    }
  }

  private void Class(Obj obj, int id) {
    // Metadata is shared by objects of one type with the same members (ISerializable types can vary them).
    var shape = obj.Type + "|" + string.Join("|", obj.Members.Select(m => m.Name + ":" + BinaryType(m.Value)));
    if (_classes.TryGetValue(shape, out var metadata)) {
      _out.Write((byte)1); // ClassWithId
      _out.Write(id);
      _out.Write(metadata);
    } else {
      // Every library the record names is declared before it.
      foreach (var (_, value) in obj.Members)
        if (value is Obj { Library: { } used })
          this.Library(used);
      var library = obj.Library is null ? (int?)null : this.Library(obj.Library);
      _classes[shape] = id;
      _out.Write((byte)(library is null ? 4 : 5)); // SystemClassWithMembersAndTypes : ClassWithMembersAndTypes
      _out.Write(id);
      _out.Write(obj.Type);
      _out.Write(obj.Members.Length);
      foreach (var (name, _) in obj.Members)
        _out.Write(name);
      foreach (var (_, value) in obj.Members)
        _out.Write(BinaryType(value));
      foreach (var (_, value) in obj.Members)
        this.AdditionalInfo(value);
      if (library is { } l)
        _out.Write(l);
    }

    foreach (var (_, value) in obj.Members)
      this.Member(value);
  }

  private int Library(string name) {
    if (_libraries.TryGetValue(name, out var id))
      return id;
    id = _next++;
    _libraries[name] = id;
    _out.Write((byte)12); // BinaryLibrary
    _out.Write(id);
    _out.Write(name);
    return id;
  }

  private static byte BinaryType(object? value) => value switch {
    bool or byte or char or short or int or long or float or double => 0, // Primitive
    string or null => 1,                                                  // String
    Obj { Library: null } => 3,                                           // SystemClass
    Obj => 4,                                                             // Class
    string?[] => 6,                                                       // StringArray
    byte[] => 7,                                                          // PrimitiveArray
    _ => throw new ArgumentException($"No member type for {value.GetType()}."),
  };

  private void AdditionalInfo(object? value) {
    switch (value) {
      case bool or byte or char or short or int or long or float or double:
        _out.Write(Primitive(value));
        break;
      case Obj { Library: null } system:
        _out.Write(system.Type);
        break;
      case Obj obj:
        _out.Write(obj.Type);
        _out.Write(this.Library(obj.Library!));
        break;
      case byte[]:
        _out.Write((byte)2);
        break;
    }
  }

  private static byte Primitive(object value) => value switch {
    bool => 1, byte => 2, char => 3, double => 6, short => 7, int => 8, long => 9, float => 11,
    _ => throw new ArgumentException($"No primitive type for {value.GetType()}."),
  };

  private void Member(object? value) {
    switch (value) {
      case null:
        _out.Write((byte)10); // ObjectNull
        break;
      case bool b: _out.Write(b); break;
      case byte b: _out.Write(b); break;
      case char c: _out.Write(c); break;
      case short s: _out.Write(s); break;
      case int i: _out.Write(i); break;
      case long l: _out.Write(l); break;
      case float f: _out.Write(f); break;
      case double d: _out.Write(d); break;
      case Obj { IsValue: true } inline:
        this.Class(inline, _next++);
        break;
      case string s:
        this.Record(s, _next++);
        break;
      default:
        var id = _next++;
        _out.Write((byte)9); // MemberReference
        _out.Write(id);
        _pending.Enqueue((id, value));
        break;
    }
  }
}
