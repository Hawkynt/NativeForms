using System.Collections.Specialized;
#if NET9_0_OR_GREATER
using System.Reflection.Metadata;
#endif

namespace Hawkynt.NativeForms;

/// <summary>
/// The names of the clipboard and drag-and-drop formats, as WinForms' <c>DataFormats</c>: the same strings, so data
/// another Windows Forms or NativeForms application placed under a name is found under it.
/// </summary>
public static partial class DataFormats {
  /// <summary>Plain text.</summary>
  public const string Text = "Text";

  /// <summary>Unicode text.</summary>
  public const string UnicodeText = "UnicodeText";

  /// <summary>A device-independent bitmap (Win32 <c>CF_DIB</c>).</summary>
  public const string Dib = "DeviceIndependentBitmap";

  /// <summary>A bitmap image (an <see cref="Drawing.IImage"/>).</summary>
  public const string Bitmap = "Bitmap";

  /// <summary>An enhanced metafile (Win32 <c>CF_ENHMETAFILE</c>).</summary>
  public const string EnhancedMetafile = "EnhancedMetafile";

  /// <summary>A Windows metafile picture (Win32 <c>CF_METAFILEPICT</c>).</summary>
  public const string MetafilePict = "MetaFilePict";

  /// <summary>Microsoft's Symbolic Link format (Win32 <c>CF_SYLK</c>).</summary>
  public const string SymbolicLink = "SymbolicLink";

  /// <summary>The Data Interchange Format (Win32 <c>CF_DIF</c>).</summary>
  public const string Dif = "DataInterchangeFormat";

  /// <summary>The Tagged Image File Format (Win32 <c>CF_TIFF</c>).</summary>
  public const string Tiff = "TaggedImageFileFormat";

  /// <summary>Text in the OEM code page (Win32 <c>CF_OEMTEXT</c>).</summary>
  public const string OemText = "OEMText";

  /// <summary>A colour palette (Win32 <c>CF_PALETTE</c>).</summary>
  public const string Palette = "Palette";

  /// <summary>Pen-input data (Win32 <c>CF_PENDATA</c>).</summary>
  public const string PenData = "PenData";

  /// <summary>Resource Interchange File Format audio (Win32 <c>CF_RIFF</c>).</summary>
  public const string Riff = "RiffAudio";

  /// <summary>Wave audio (Win32 <c>CF_WAVE</c>), a <see cref="Stream"/>.</summary>
  public const string WaveAudio = "WaveAudio";

  /// <summary>A list of file paths.</summary>
  public const string FileDrop = "FileDrop";

  /// <summary>The culture of text on the clipboard (Win32 <c>CF_LOCALE</c>).</summary>
  public const string Locale = "Locale";

  /// <summary>HTML text.</summary>
  public const string Html = "HTML Format";

  /// <summary>Rich text.</summary>
  public const string Rtf = "Rich Text Format";

  /// <summary>Comma-separated values.</summary>
  public const string CommaSeparatedValue = "Csv";

  /// <summary>A <see cref="string"/> object, the name Windows Forms stores strings under.</summary>
  public const string StringFormat = "System.String";

  /// <summary>Any object; the toolkit keeps it in process only.</summary>
  public const string Serializable = "WindowsForms10PersistentObject";

  /// <summary>The name of the file the shell names in Unicode (<c>CFSTR_FILENAMEW</c>), another name of <see cref="FileDrop"/>.</summary>
  internal const string FileNameUnicode = "FileNameW";

  /// <summary>The name of the file the shell names in ANSI (<c>CFSTR_FILENAMEA</c>), another name of <see cref="FileDrop"/>.</summary>
  internal const string FileNameAnsi = "FileName";

  /// <summary>The name Windows Forms keeps a <c>System.Drawing.Bitmap</c> object under, another name of <see cref="Bitmap"/>.</summary>
  internal const string BitmapObject = "System.Drawing.Bitmap";

  /// <summary>The name Windows Forms keeps a metafile object under, another name of <see cref="EnhancedMetafile"/>.</summary>
  internal const string MetafileObject = "System.Drawing.Imaging.Metafile";

  /// <summary>A clipboard format: its name and its id, as WinForms' <c>DataFormats.Format</c>.</summary>
  public partial class Format(string name, int id) {
    /// <summary>The format's name, such as <see cref="Text"/>.</summary>
    public string Name { get; } = name;

    /// <summary>The format's id: the Win32 clipboard format number of a standard format, else the one the platform registered.</summary>
    public int Id { get; } = id;
  }

  /// <summary>The standard formats with their Win32 numbers (<c>CF_TEXT</c> … <c>CF_LOCALE</c>), which every backend reports alike.</summary>
  private static readonly Format[] _predefined = [
    new(Text, 1),
    new(Bitmap, 2),
    new(MetafilePict, 3),
    new(SymbolicLink, 4),
    new(Dif, 5),
    new(Tiff, 6),
    new(OemText, 7),
    new(Dib, 8),
    new(Palette, 9),
    new(PenData, 10),
    new(Riff, 11),
    new(WaveAudio, 12),
    new(UnicodeText, 13),
    new(EnhancedMetafile, 14),
    new(FileDrop, 15),
    new(Locale, 16),
  ];

  /// <summary>The first number the toolkit gives a registered format where the platform registers none (Win32's registered range).</summary>
  private const int FirstRegistered = 0xC000;

  private static readonly Lock _gate = new();
  private static List<Format>? _registered;

  /// <summary>
  /// The format named <paramref name="format"/>: a standard one with its Win32 number, else a registered one, registered
  /// on first use — with the platform where it numbers formats (Win32's <c>RegisterClipboardFormat</c>), else with a
  /// number of the toolkit's own from <c>0xC000</c>. Names compare exactly first, then ignoring case.
  /// </summary>
  public static Format GetFormat(string format) {
    ArgumentException.ThrowIfNullOrWhiteSpace(format);
    lock (_gate) {
      if ((Find(format, StringComparison.Ordinal) ?? Find(format, StringComparison.OrdinalIgnoreCase)) is { } found)
        return found;

      var registered = _registered ??= [];
      var id = Application.Current?.RegisterClipboardFormat(format) is > 0 and var native ? native : FirstRegistered + registered.Count;
      var created = new Format(format, id);
      registered.Add(created);
      return created;
    }

    static Format? Find(string name, StringComparison comparison) {
      foreach (var known in _predefined)
        if (string.Equals(known.Name, name, comparison))
          return known;
      if (_registered is { } list)
        foreach (var known in list)
          if (string.Equals(known.Name, name, comparison))
            return known;
      return null;
    }
  }

  /// <summary>
  /// The format numbered <paramref name="id"/> (its low 16 bits, as Win32 numbers formats): a standard or registered one,
  /// else the platform's name for it, else <c>Format</c> and the number.
  /// </summary>
  public static Format GetFormat(int id) {
    var number = id & 0xFFFF;
    lock (_gate) {
      foreach (var known in _predefined)
        if (known.Id == number)
          return known;
      if (_registered is { } list)
        foreach (var known in list)
          if (known.Id == number)
            return known;

      var created = new Format(Application.Current?.GetClipboardFormatName(number) ?? $"Format{number}", number);
      (_registered ??= []).Add(created);
      return created;
    }
  }

  /// <summary>
  /// The other names data stored under <paramref name="format"/> answers to when converting is allowed: text under
  /// <see cref="Text"/>, <see cref="UnicodeText"/> and <see cref="StringFormat"/>; files under <see cref="FileDrop"/> and
  /// the shell's file names; an image under <see cref="Bitmap"/> and its object name.
  /// </summary>
  internal static void AddMapped(string format, ICollection<string> into) {
    switch (format) {
      case Text:
        into.Add(StringFormat);
        into.Add(UnicodeText);
        break;
      case UnicodeText:
        into.Add(StringFormat);
        into.Add(Text);
        break;
      case StringFormat:
        into.Add(Text);
        into.Add(UnicodeText);
        break;
      case FileDrop:
        into.Add(FileNameUnicode);
        into.Add(FileNameAnsi);
        break;
      case FileNameUnicode:
        into.Add(FileDrop);
        into.Add(FileNameAnsi);
        break;
      case FileNameAnsi:
        into.Add(FileDrop);
        into.Add(FileNameUnicode);
        break;
      case Bitmap:
        into.Add(BitmapObject);
        break;
      case BitmapObject:
        into.Add(Bitmap);
        break;
      case EnhancedMetafile:
        into.Add(MetafileObject);
        break;
      case MetafileObject:
        into.Add(EnhancedMetafile);
        break;
      default:
        // Format names are not case sensitive; "TEXT" is the likely one to arrive.
        if (string.Equals(format, Text, StringComparison.OrdinalIgnoreCase))
          AddMapped(Text, into);
        else if (string.Equals(format, UnicodeText, StringComparison.OrdinalIgnoreCase))
          AddMapped(UnicodeText, into);
        else if (string.Equals(format, StringFormat, StringComparison.OrdinalIgnoreCase))
          AddMapped(StringFormat, into);
        break;
    }
  }
}

/// <summary>The text formats <see cref="DataObject"/> and <see cref="Clipboard"/> read and write, as WinForms' <c>TextDataFormat</c>.</summary>
public enum TextDataFormat {
  /// <summary>Plain text (<see cref="DataFormats.Text"/>).</summary>
  Text = 0,

  /// <summary>Unicode text (<see cref="DataFormats.UnicodeText"/>).</summary>
  UnicodeText = 1,

  /// <summary>Rich text (<see cref="DataFormats.Rtf"/>).</summary>
  Rtf = 2,

  /// <summary>HTML text (<see cref="DataFormats.Html"/>).</summary>
  Html = 3,

  /// <summary>Comma-separated values (<see cref="DataFormats.CommaSeparatedValue"/>).</summary>
  CommaSeparatedValue = 4,
}

/// <summary>
/// Data in one or more named formats, as WinForms' <c>IDataObject</c>. Only the four string-format members must be
/// implemented; the overloads with a type or with <c>autoConvert</c> fall back to them.
/// </summary>
public interface IDataObject {
  /// <summary>The data in <paramref name="format"/>, or <see langword="null"/>.</summary>
  object? GetData(string format);

  /// <summary>Whether data in <paramref name="format"/> is present.</summary>
  bool GetDataPresent(string format);

  /// <summary>The formats present.</summary>
  string[] GetFormats();

  /// <summary>Stores <paramref name="data"/> under <paramref name="format"/>.</summary>
  void SetData(string format, object data);

  /// <summary>The data in <paramref name="format"/>, also under the format's other names when <paramref name="autoConvert"/> is set.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  object? GetData(string format, bool autoConvert) => this.GetData(format);
#else
  object? GetData(string format, bool autoConvert);
#endif

  /// <summary>The data stored under the full name of <paramref name="format"/>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  object? GetData(Type format) => format is null ? null : this.GetData(format.FullName!);
#else
  object? GetData(Type format);
#endif

  /// <summary>Whether data in <paramref name="format"/> is present, also under the format's other names when <paramref name="autoConvert"/> is set.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool GetDataPresent(string format, bool autoConvert) => this.GetDataPresent(format);
#else
  bool GetDataPresent(string format, bool autoConvert);
#endif

  /// <summary>Whether data is stored under the full name of <paramref name="format"/>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool GetDataPresent(Type format) => format is not null && this.GetDataPresent(format.FullName!);
#else
  bool GetDataPresent(Type format);
#endif

  /// <summary>The formats present, with the names they also answer to when <paramref name="autoConvert"/> is set.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  string[] GetFormats(bool autoConvert) => this.GetFormats();
#else
  string[] GetFormats(bool autoConvert);
#endif

  /// <summary>Stores <paramref name="data"/> under the full name of its type.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetData(object data) => this.SetData(data.GetType().FullName!, data);
#else
  void SetData(object data);
#endif

  /// <summary>Stores <paramref name="data"/> under <paramref name="format"/>; with <paramref name="autoConvert"/> it also answers to the format's other names.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetData(string format, bool autoConvert, object data) => this.SetData(format, data);
#else
  void SetData(string format, bool autoConvert, object data);
#endif

  /// <summary>Stores <paramref name="data"/> under the full name of <paramref name="format"/>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetData(Type format, object data) => this.SetData(format.FullName!, data);
#else
  void SetData(Type format, object data);
#endif
}

/// <summary>
/// Data whose formats are read as typed values, as WinForms' <c>ITypedDataObject</c>: <see cref="DataObject"/> implements it,
/// so code that tests a clipboard or drag-and-drop object for it reads the value without a cast.
/// </summary>
public interface ITypedDataObject {
  /// <summary>The data stored under the full name of <typeparamref name="T"/>, when it is a <typeparamref name="T"/>.</summary>
  bool TryGetData<T>(out T data);

  /// <summary>The data stored under <paramref name="format"/>, when it is a <typeparamref name="T"/>.</summary>
  bool TryGetData<T>(string format, out T data);

  /// <summary>The data stored under <paramref name="format"/> (or, with <paramref name="autoConvert"/>, its other names), when it is a <typeparamref name="T"/>.</summary>
  bool TryGetData<T>(string format, bool autoConvert, out T data);

#if NET9_0_OR_GREATER
  /// <summary>The data stored under <paramref name="format"/>, when it is a <typeparamref name="T"/>; <paramref name="resolver"/> names the types a serialized value may hold.</summary>
  bool TryGetData<T>(string format, Func<TypeName, Type?> resolver, bool autoConvert, out T data);
#endif
}

/// <summary>
/// An in-memory <see cref="IDataObject"/>, as WinForms' <c>DataObject</c>: format names compare ignoring case, and data
/// stored with <c>autoConvert</c> also answers to the format's other names (text under <see cref="DataFormats.Text"/>,
/// <see cref="DataFormats.UnicodeText"/> and <see cref="DataFormats.StringFormat"/>, files under
/// <see cref="DataFormats.FileDrop"/>, an image under <see cref="DataFormats.Bitmap"/>). Objects stay objects: nothing is
/// serialized, so data an application stores is handed back as it is.
/// </summary>
/// <remarks>
/// The store follows Windows Forms' <c>DataStore</c> (dotnet/winforms, MIT; see THIRD-PARTY-NOTICE.WinForms.txt): the
/// lookup by exact name and then by the other names, and <c>SetData(object)</c> under the type's full name.
/// </remarks>
public partial class DataObject : IDataObject, ITypedDataObject {
  private readonly List<(string Format, object Data, bool AutoConvert)> _entries = [];

  /// <summary>Creates an empty data object.</summary>
  public DataObject() { }

  /// <summary>
  /// Creates a data object holding <paramref name="data"/>: a string as text, an image as <see cref="DataFormats.Bitmap"/>,
  /// another <see cref="IDataObject"/>'s data in every one of its formats, anything else under its type's full name and as
  /// <see cref="DataFormats.Serializable"/>.
  /// </summary>
  public DataObject(object data) {
    ArgumentNullException.ThrowIfNull(data);
    switch (data) {
      case string text:
        this.SetText(text);
        break;
      case Drawing.IImage image:
        this.SetImage(image);
        break;
      case IDataObject other:
        foreach (var format in other.GetFormats(false))
          if (other.GetData(format, false) is { } value)
            this.SetData(format, false, value);
        break;
      default:
        this.SetData(DataFormats.Serializable, data);
        this.SetData(data);
        break;
    }
  }

  /// <summary>Creates a data object holding <paramref name="data"/> under <paramref name="format"/>.</summary>
  public DataObject(string format, object data) => this.SetData(format, data);

  /// <inheritdoc/>
  public virtual object? GetData(string format, bool autoConvert) {
    this.TryGetEntry(format, autoConvert, out object? data);
    return data;
  }

  /// <inheritdoc/>
  public virtual object? GetData(string format) => this.GetData(format, true);

  /// <inheritdoc/>
  public virtual object? GetData(Type format) => format is null ? null : this.GetData(format.FullName!);

  /// <inheritdoc/>
  public virtual bool GetDataPresent(string format, bool autoConvert) {
    if (string.IsNullOrWhiteSpace(format))
      return false;
    if (!autoConvert)
      return this.IndexOf(format) >= 0;

    foreach (var present in this.GetFormats(true))
      if (string.Equals(present, format, StringComparison.OrdinalIgnoreCase))
        return true;
    return false;
  }

  /// <inheritdoc/>
  public virtual bool GetDataPresent(string format) => this.GetDataPresent(format, true);

  /// <inheritdoc/>
  public virtual bool GetDataPresent(Type format) => format is not null && this.GetDataPresent(format.FullName!);

  /// <inheritdoc/>
  public virtual string[] GetFormats(bool autoConvert) {
    var formats = new List<string>(_entries.Count);
    foreach (var (format, _, entryConverts) in _entries) {
      if (!formats.Contains(format))
        formats.Add(format);
      if (autoConvert && entryConverts) {
        var mapped = new List<string>(2);
        DataFormats.AddMapped(format, mapped);
        foreach (var other in mapped)
          if (!formats.Contains(other))
            formats.Add(other);
      }
    }

    return [.. formats];
  }

  /// <inheritdoc/>
  public virtual string[] GetFormats() => this.GetFormats(true);

  /// <inheritdoc/>
  public virtual void SetData(string format, bool autoConvert, object data) {
    ArgumentException.ThrowIfNullOrWhiteSpace(format);
    ArgumentNullException.ThrowIfNull(data);
    var index = this.IndexOf(format);
    if (index >= 0)
      _entries[index] = (format, data, autoConvert);
    else
      _entries.Add((format, data, autoConvert));
  }

  /// <inheritdoc/>
  public virtual void SetData(string format, object data) => this.SetData(format, true, data);

  /// <inheritdoc/>
  public virtual void SetData(Type format, object data) {
    ArgumentNullException.ThrowIfNull(format);
    this.SetData(format.FullName!, data);
  }

  /// <inheritdoc/>
  public virtual void SetData(object data) {
    ArgumentNullException.ThrowIfNull(data);
    this.SetData(data is Drawing.IImage ? DataFormats.Bitmap : data.GetType().FullName!, data);
  }

  /// <summary>
  /// Stores <paramref name="data"/> under <paramref name="format"/> as Windows Forms' JSON variant would. The object is
  /// kept as it is, so this process reads it back unchanged; it is not serialized to JSON, which for an arbitrary
  /// <typeparamref name="T"/> needs reflection that NativeAOT does not allow.
  /// </summary>
  public void SetDataAsJson<T>(string format, T data) {
    ArgumentNullException.ThrowIfNull(data);
    this.SetData(format, false, data);
  }

  /// <summary>Stores <paramref name="data"/> under the full name of <typeparamref name="T"/>, as <see cref="SetDataAsJson{T}(string, T)"/>.</summary>
  public void SetDataAsJson<T>(T data) => this.SetDataAsJson(typeof(T).FullName!, data);

  /// <summary>The data stored under the full name of <typeparamref name="T"/>, when it is a <typeparamref name="T"/>.</summary>
  public bool TryGetData<T>(out T data) => this.TryGetData(typeof(T).FullName!, out data);

  /// <summary>The data stored under <paramref name="format"/>, when it is a <typeparamref name="T"/>.</summary>
  public bool TryGetData<T>(string format, out T data) => this.TryGetData(format, false, out data);

  /// <summary>The data stored under <paramref name="format"/> (or, with <paramref name="autoConvert"/>, its other names), when it is a <typeparamref name="T"/>.</summary>
  public bool TryGetData<T>(string format, bool autoConvert, out T data) => this.TryGetDataCore(format, null, autoConvert, out data);

#if NET9_0_OR_GREATER
  /// <summary>
  /// The data stored under <paramref name="format"/>, when it is a <typeparamref name="T"/>. The data is the object that
  /// was stored, never deserialized, so <paramref name="resolver"/> is not asked.
  /// </summary>
  public bool TryGetData<T>(string format, Func<TypeName, Type?> resolver, bool autoConvert, out T data)
      => this.TryGetDataCore(format, resolver, autoConvert, out data);
#endif

  /// <summary>The lookup behind every <c>TryGetData</c>; a derived data object may answer from elsewhere.</summary>
#if NET9_0_OR_GREATER
  protected virtual bool TryGetDataCore<T>(string format, Func<TypeName, Type?>? resolver, bool autoConvert, out T data)
#else
  protected virtual bool TryGetDataCore<T>(string format, Delegate? resolver, bool autoConvert, out T data)
#endif
      => this.TryGetEntry(format, autoConvert, out data);

  /// <summary>Whether <see cref="DataFormats.WaveAudio"/> is held.</summary>
  public virtual bool ContainsAudio() => this.GetDataPresent(DataFormats.WaveAudio, false);

  /// <summary>Whether a file list is held.</summary>
  public virtual bool ContainsFileDropList() => this.GetDataPresent(DataFormats.FileDrop, true);

  /// <summary>Whether an image is held.</summary>
  public virtual bool ContainsImage() => this.GetDataPresent(DataFormats.Bitmap, true);

  /// <summary>Whether text is held.</summary>
  public virtual bool ContainsText() => this.GetText().Length > 0;

  /// <summary>Whether text in <paramref name="format"/> is held.</summary>
  public virtual bool ContainsText(TextDataFormat format) => this.GetDataPresent(NameOf(format), false);

  /// <summary>The wave audio held, or <see langword="null"/>.</summary>
  public virtual Stream? GetAudioStream() => this.GetData(DataFormats.WaveAudio, false) as Stream;

  /// <summary>The file list held, or an empty one.</summary>
  public virtual StringCollection GetFileDropList() {
    var list = new StringCollection();
    if (this.GetData(DataFormats.FileDrop, true) is string[] paths)
      list.AddRange(paths);
    return list;
  }

  /// <summary>The image held, or <see langword="null"/>.</summary>
  public virtual Drawing.IImage? GetImage() => this.GetData(DataFormats.Bitmap, true) as Drawing.IImage;

  /// <summary>The text held, or the empty string.</summary>
  public virtual string GetText() => this.GetData(DataFormats.UnicodeText, true) as string ?? string.Empty;

  /// <summary>The text held in <paramref name="format"/>, or the empty string.</summary>
  public virtual string GetText(TextDataFormat format) => this.GetData(NameOf(format), false) as string ?? string.Empty;

  /// <summary>Stores <paramref name="audioBytes"/> as wave audio.</summary>
  public virtual void SetAudio(byte[] audioBytes) {
    ArgumentNullException.ThrowIfNull(audioBytes);
    this.SetAudio(new MemoryStream(audioBytes));
  }

  /// <summary>Stores <paramref name="audioStream"/> as wave audio.</summary>
  public virtual void SetAudio(Stream audioStream) {
    ArgumentNullException.ThrowIfNull(audioStream);
    this.SetData(DataFormats.WaveAudio, false, audioStream);
  }

  /// <summary>Stores <paramref name="filePaths"/> as a file list: the <c>string[]</c> a drop carries.</summary>
  public virtual void SetFileDropList(StringCollection filePaths) {
    ArgumentNullException.ThrowIfNull(filePaths);
    var paths = new string[filePaths.Count];
    filePaths.CopyTo(paths, 0);
    this.SetData(DataFormats.FileDrop, true, paths);
  }

  /// <summary>Stores <paramref name="image"/>.</summary>
  public virtual void SetImage(Drawing.IImage image) {
    ArgumentNullException.ThrowIfNull(image);
    this.SetData(DataFormats.Bitmap, true, image);
  }

  /// <summary>Stores <paramref name="textData"/> as text, under <see cref="DataFormats.UnicodeText"/> and <see cref="DataFormats.Text"/>.</summary>
  public virtual void SetText(string textData) {
    ArgumentNullException.ThrowIfNull(textData);
    this.SetData(DataFormats.UnicodeText, true, textData);
    this.SetData(DataFormats.Text, true, textData);
  }

  /// <summary>Stores <paramref name="textData"/> as text in <paramref name="format"/>.</summary>
  public virtual void SetText(string textData, TextDataFormat format) {
    ArgumentNullException.ThrowIfNull(textData);
    this.SetData(NameOf(format), false, textData);
  }

  /// <summary>The format name of a <see cref="TextDataFormat"/>.</summary>
  /// <exception cref="System.ComponentModel.InvalidEnumArgumentException"><paramref name="format"/> is not a defined value.</exception>
  internal static string NameOf(TextDataFormat format) => format switch {
    TextDataFormat.Text => DataFormats.Text,
    TextDataFormat.UnicodeText => DataFormats.UnicodeText,
    TextDataFormat.Rtf => DataFormats.Rtf,
    TextDataFormat.Html => DataFormats.Html,
    TextDataFormat.CommaSeparatedValue => DataFormats.CommaSeparatedValue,
    _ => throw new System.ComponentModel.InvalidEnumArgumentException(nameof(format), (int)format, typeof(TextDataFormat)),
  };

  private int IndexOf(string format) {
    for (var i = 0; i < _entries.Count; ++i)
      if (string.Equals(_entries[i].Format, format, StringComparison.OrdinalIgnoreCase))
        return i;
    return -1;
  }

  /// <summary>
  /// Windows Forms' lookup: the entry under <paramref name="format"/> when it holds a <typeparamref name="T"/>; then, when
  /// converting is allowed — asked for, or by the entry found — the entries under the format's other names.
  /// </summary>
  private bool TryGetEntry<T>(string format, bool autoConvert, out T data) {
    data = default!;
    if (string.IsNullOrWhiteSpace(format))
      return false;
    if (this.TryGetExact(format, ref autoConvert, out data))
      return true;
    if (!autoConvert)
      return false;

    var mapped = new List<string>(2);
    DataFormats.AddMapped(format, mapped);
    foreach (var other in mapped)
      if (this.TryGetExact(other, ref autoConvert, out data))
        return true;
    return false;
  }

  private bool TryGetExact<T>(string format, ref bool autoConvert, out T data) {
    var index = this.IndexOf(format);
    if (index >= 0) {
      autoConvert |= _entries[index].AutoConvert;
      if (_entries[index].Data is T value) {
        data = value;
        return true;
      }
    }

    data = default!;
    return false;
  }
}

/// <summary>Typed reads of any <see cref="IDataObject"/>, as WinForms' <c>DataObjectExtensions</c>.</summary>
public static partial class DataObjectExtensions {
  /// <summary>The data stored under the full name of <typeparamref name="T"/>, when it is a <typeparamref name="T"/>.</summary>
  public static bool TryGetData<T>(this IDataObject dataObject, out T data)
      => dataObject.TryGetData(typeof(T).FullName!, false, out data);

  /// <summary>The data stored under <paramref name="format"/>, when it is a <typeparamref name="T"/>.</summary>
  public static bool TryGetData<T>(this IDataObject dataObject, string format, out T data)
      => dataObject.TryGetData(format, false, out data);

  /// <summary>The data stored under <paramref name="format"/> (or, with <paramref name="autoConvert"/>, its other names), when it is a <typeparamref name="T"/>.</summary>
  public static bool TryGetData<T>(this IDataObject dataObject, string format, bool autoConvert, out T data) {
    ArgumentNullException.ThrowIfNull(dataObject);
    if (dataObject is DataObject known)
      return known.TryGetData(format, autoConvert, out data);

    if (dataObject.GetData(format, autoConvert) is T value) {
      data = value;
      return true;
    }

    data = default!;
    return false;
  }

#if NET9_0_OR_GREATER
  /// <summary>As <see cref="TryGetData{T}(IDataObject, string, bool, out T)"/>; the data is never deserialized, so <paramref name="resolver"/> is not asked.</summary>
  public static bool TryGetData<T>(this IDataObject dataObject, string format, Func<TypeName, Type?> resolver, bool autoConvert, out T data)
      => dataObject.TryGetData(format, autoConvert, out data);
#endif
}
