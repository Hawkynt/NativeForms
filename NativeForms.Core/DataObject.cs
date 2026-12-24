namespace Hawkynt.NativeForms;

/// <summary>The names of the clipboard and drag-and-drop formats, as WinForms' <c>DataFormats</c>.</summary>
public static class DataFormats {
  /// <summary>Plain text.</summary>
  public const string Text = "Text";

  /// <summary>Unicode text.</summary>
  public const string UnicodeText = "UnicodeText";

  /// <summary>A bitmap image (an <see cref="Drawing.IImage"/>).</summary>
  public const string Bitmap = "Bitmap";

  /// <summary>A list of file paths.</summary>
  public const string FileDrop = "FileDrop";

  /// <summary>HTML text.</summary>
  public const string Html = "HTML Format";

  /// <summary>Rich text.</summary>
  public const string Rtf = "Rich Text Format";

  /// <summary>Comma-separated values.</summary>
  public const string CommaSeparatedValue = "Csv";

  /// <summary>Any object; the toolkit keeps it in process only.</summary>
  public const string Serializable = "WindowsForms10PersistentObject";
}

/// <summary>Data in one or more named formats, as WinForms' <c>IDataObject</c>.</summary>
public interface IDataObject {
  /// <summary>The data in <paramref name="format"/>, or <see langword="null"/>.</summary>
  object? GetData(string format);

  /// <summary>Whether data in <paramref name="format"/> is present.</summary>
  bool GetDataPresent(string format);

  /// <summary>The formats present.</summary>
  string[] GetFormats();

  /// <summary>Stores <paramref name="data"/> under <paramref name="format"/>.</summary>
  void SetData(string format, object data);
}

/// <summary>An in-memory <see cref="IDataObject"/>, as WinForms' <c>DataObject</c>; format names compare ignoring case.</summary>
public class DataObject : IDataObject {
  private readonly List<KeyValuePair<string, object>> _formats = [];

  /// <summary>Creates an empty data object.</summary>
  public DataObject() { }

  /// <summary>Creates a data object holding <paramref name="data"/> as text when it is a string, else under its type's name.</summary>
  public DataObject(object data) {
    ArgumentNullException.ThrowIfNull(data);
    if (data is string text) {
      this.SetData(DataFormats.UnicodeText, text);
      this.SetData(DataFormats.Text, text);
    } else if (data is Drawing.IImage image)
      this.SetData(DataFormats.Bitmap, image);
    else
      this.SetData(DataFormats.Serializable, data);
  }

  /// <summary>Creates a data object holding <paramref name="data"/> under <paramref name="format"/>.</summary>
  public DataObject(string format, object data) => this.SetData(format, data);

  /// <inheritdoc/>
  public virtual object? GetData(string format) {
    foreach (var (name, value) in _formats)
      if (string.Equals(name, format, StringComparison.OrdinalIgnoreCase))
        return value;
    return null;
  }

  /// <inheritdoc/>
  public virtual bool GetDataPresent(string format) => this.GetData(format) is not null;

  /// <inheritdoc/>
  public virtual string[] GetFormats() => [.. _formats.Select(f => f.Key)];

  /// <inheritdoc/>
  public virtual void SetData(string format, object data) {
    ArgumentException.ThrowIfNullOrEmpty(format);
    ArgumentNullException.ThrowIfNull(data);
    for (var i = 0; i < _formats.Count; ++i)
      if (string.Equals(_formats[i].Key, format, StringComparison.OrdinalIgnoreCase)) {
        _formats[i] = new(format, data);
        return;
      }
    _formats.Add(new(format, data));
  }

  /// <summary>Stores <paramref name="data"/> as text.</summary>
  public void SetText(string data) {
    this.SetData(DataFormats.UnicodeText, data);
    this.SetData(DataFormats.Text, data);
  }

  /// <summary>The text held, or the empty string.</summary>
  public string GetText() => this.GetData(DataFormats.UnicodeText) as string ?? this.GetData(DataFormats.Text) as string ?? string.Empty;

  /// <summary>Whether text is held.</summary>
  public bool ContainsText() => this.GetText().Length > 0;

  /// <summary>Stores <paramref name="image"/>.</summary>
  public void SetImage(Drawing.IImage image) => this.SetData(DataFormats.Bitmap, image);

  /// <summary>The image held, or <see langword="null"/>.</summary>
  public Drawing.IImage? GetImage() => this.GetData(DataFormats.Bitmap) as Drawing.IImage;

  /// <summary>Whether an image is held.</summary>
  public bool ContainsImage() => this.GetImage() is not null;
}
