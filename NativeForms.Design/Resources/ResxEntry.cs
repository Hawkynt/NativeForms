namespace Hawkynt.NativeForms.Design;

/// <summary>What a <see cref="ResxEntry"/>'s value is, as far as the designer can tell without loading a type.</summary>
public enum ResxValueKind {
  /// <summary>A string: no <c>type</c> and no <c>mimetype</c>.</summary>
  String,

  /// <summary>A primitive (<c>System.Int32</c>, <c>System.Boolean</c>, …) as its invariant text.</summary>
  Primitive,

  /// <summary>
  /// Another type's converter text (<c>System.Drawing.Size</c> as <c>75, 23</c>, an enum member name). The
  /// text is kept and can be edited as text; the type is never loaded.
  /// </summary>
  Typed,

  /// <summary>A byte array in base64 (<c>application/x-microsoft.net.object.bytearray.base64</c>): an image, an icon, a file.</summary>
  ByteArray,

  /// <summary>A link to a file next to the <c>.resx</c> (<c>System.Resources.ResXFileRef</c>).</summary>
  FileReference,

  /// <summary>A binary- or SOAP-serialized object. It is kept byte for byte and never deserialized.</summary>
  Serialized,
}

/// <summary>
/// One <c>&lt;data&gt;</c> or <c>&lt;metadata&gt;</c> row of a <c>.resx</c> file. Immutable: change an entry
/// through <see cref="ResxDocument"/>, which rewrites only that row.
/// </summary>
/// <param name="Name">The resource key.</param>
/// <param name="Value">The text of <c>&lt;value&gt;</c>, or <see langword="null"/> when the row has none.</param>
/// <param name="Comment">The text of <c>&lt;comment&gt;</c>, or <see langword="null"/>.</param>
/// <param name="TypeName">The <c>type</c> attribute as written (<c>System.Int32, mscorlib</c>), or <see langword="null"/>.</param>
/// <param name="MimeType">The <c>mimetype</c> attribute, or <see langword="null"/>.</param>
/// <param name="PreserveSpace">Whether the row carries <c>xml:space="preserve"</c>.</param>
/// <param name="IsMetadata">Whether the row is <c>&lt;metadata&gt;</c> (designer state) rather than <c>&lt;data&gt;</c>.</param>
public sealed record ResxEntry(
  string Name,
  string? Value,
  string? Comment = null,
  string? TypeName = null,
  string? MimeType = null,
  bool PreserveSpace = true,
  bool IsMetadata = false) {
  /// <summary>The <c>type</c> of a file link.</summary>
  public const string FileRefTypeName = "System.Resources.ResXFileRef, System.Windows.Forms";

  /// <summary>The <c>mimetype</c> of a base64 byte array.</summary>
  public const string ByteArrayMimeType = "application/x-microsoft.net.object.bytearray.base64";

  /// <summary>The <c>type</c> of a plain byte array.</summary>
  public const string ByteArrayTypeName = "System.Byte[], mscorlib";

  private static readonly HashSet<string> _Primitives = new(StringComparer.Ordinal) {
    "System.Boolean", "System.Byte", "System.SByte", "System.Char", "System.Int16", "System.UInt16",
    "System.Int32", "System.UInt32", "System.Int64", "System.UInt64", "System.Single", "System.Double",
    "System.Decimal", "System.DateTime", "System.TimeSpan", "System.String", "System.Guid",
  };

  /// <summary>Creates a string entry.</summary>
  public static ResxEntry String(string name, string value, string? comment = null) => new(name, value, comment);

  /// <summary>Creates a byte-array entry; <paramref name="typeName"/> says what the bytes are (<c>System.Drawing.Bitmap, System.Drawing</c>).</summary>
  public static ResxEntry Bytes(string name, ReadOnlySpan<byte> data, string? typeName = null, string? comment = null)
    => new(name, Convert.ToBase64String(data), comment, typeName ?? ByteArrayTypeName, ByteArrayMimeType, false);

  /// <summary>Creates a file link.</summary>
  public static ResxEntry File(string name, ResxFileRef reference, string? comment = null)
    => new(name, reference.ToString(), comment, FileRefTypeName, null, false);

  /// <summary>The full name of <see cref="TypeName"/> without its assembly (<c>System.Int32</c>), or <see langword="null"/>.</summary>
  public string? TypeFullName {
    get {
      if (this.TypeName is null)
        return null;

      var comma = TopLevelComma(this.TypeName);
      return (comma < 0 ? this.TypeName : this.TypeName[..comma]).Trim();
    }
  }

  /// <summary>The assembly part of <see cref="TypeName"/> (<c>mscorlib</c>), or <see langword="null"/>.</summary>
  public string? TypeAssembly {
    get {
      if (this.TypeName is null)
        return null;

      var comma = TopLevelComma(this.TypeName);
      return comma < 0 ? null : this.TypeName[(comma + 1)..].Trim();
    }
  }

  /// <summary>What the value is.</summary>
  public ResxValueKind Kind {
    get {
      var mime = this.MimeType;
      if (mime is not null) {
        if (mime.Contains("bytearray", StringComparison.OrdinalIgnoreCase))
          return ResxValueKind.ByteArray;

        return ResxValueKind.Serialized;
      }

      var type = this.TypeFullName;
      if (type is null)
        return ResxValueKind.String;

      if (type == "System.Resources.ResXFileRef")
        return ResxValueKind.FileReference;

      if (type == "System.String")
        return ResxValueKind.String;

      if (type == "System.Byte[]")
        return ResxValueKind.ByteArray;

      return _Primitives.Contains(type) ? ResxValueKind.Primitive : ResxValueKind.Typed;
    }
  }

  /// <summary>Whether the designer may change the value; see <see cref="ReadOnlyReason"/>.</summary>
  public bool IsEditable => this.ReadOnlyReason is null;

  /// <summary>Why the value cannot be edited, or <see langword="null"/> when it can.</summary>
  public string? ReadOnlyReason => this.Kind == ResxValueKind.Serialized
    ? $"The value is a serialized object ({this.MimeType}). It is kept as it is and never deserialized."
    : null;

  /// <summary>The bytes of a <see cref="ResxValueKind.ByteArray"/> entry, or <see langword="null"/> for any other kind or a malformed value.</summary>
  public byte[]? GetBytes() {
    if (this.Kind != ResxValueKind.ByteArray || this.Value is null)
      return null;

    try {
      return Convert.FromBase64String(this.Value);
    } catch (FormatException) {
      return null;
    }
  }

  /// <summary>The link of a <see cref="ResxValueKind.FileReference"/> entry, or <see langword="null"/>.</summary>
  public ResxFileRef? FileReference
    => this.Kind == ResxValueKind.FileReference && this.Value is not null ? ResxFileRef.Parse(this.Value) : null;

  /// <summary>Finds the comma that separates a type name from its assembly, skipping generic arguments in brackets.</summary>
  internal static int TopLevelComma(string typeName) {
    var depth = 0;
    for (var i = 0; i < typeName.Length; ++i)
      switch (typeName[i]) {
        case '[': ++depth; break;
        case ']': --depth; break;
        case ',' when depth == 0: return i;
      }

    return -1;
  }
}

/// <summary>
/// The value of a <c>System.Resources.ResXFileRef</c> entry: <c>path;type[;encoding]</c>, where a path that
/// contains a semicolon is quoted.
/// </summary>
/// <param name="Path">The file, relative to the <c>.resx</c> file as written.</param>
/// <param name="TypeName">The type the file is read as (<c>System.Drawing.Bitmap, System.Drawing</c>, <c>System.String, mscorlib</c>).</param>
/// <param name="Encoding">The text encoding of a text file (<c>utf-8</c>), or <see langword="null"/>.</param>
public sealed record ResxFileRef(string Path, string TypeName, string? Encoding = null) {
  /// <summary>Reads the value text of a file link.</summary>
  /// <exception cref="FormatException">The text has no type part.</exception>
  public static ResxFileRef Parse(string text) {
    ArgumentNullException.ThrowIfNull(text);
    text = text.Trim();
    string path;
    string rest;
    if (text.StartsWith('"')) {
      var close = text.IndexOf('"', 1);
      if (close < 0)
        throw new FormatException("The quoted file path is not closed.");

      path = text[1..close];
      rest = text[(close + 1)..].TrimStart();
      if (rest.StartsWith(';'))
        rest = rest[1..];
    } else {
      var semi = text.IndexOf(';');
      if (semi < 0)
        throw new FormatException("A file link needs 'path;type'.");

      path = text[..semi];
      rest = text[(semi + 1)..];
    }

    var parts = rest.Split(';');
    if (parts[0].Length == 0)
      throw new FormatException("A file link needs 'path;type'.");

    return new(path, parts[0], parts.Length > 1 ? parts[1] : null);
  }

  /// <summary>The value text, as <see cref="Parse"/> reads it.</summary>
  public override string ToString() {
    var path = this.Path.Contains(';') ? "\"" + this.Path + "\"" : this.Path;
    return this.Encoding is null ? $"{path};{this.TypeName}" : $"{path};{this.TypeName};{this.Encoding}";
  }
}
