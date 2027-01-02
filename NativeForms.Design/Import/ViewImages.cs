using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>A picture the views show.</summary>
/// <param name="Name">Its name in the class of the pictures.</param>
/// <param name="Path">Its path in the project, with slashes, as the views address it.</param>
/// <param name="File">Where the file is.</param>
/// <param name="Width">Its width in pixels.</param>
/// <param name="Height">Its height in pixels.</param>
/// <param name="Resolution">Its pixels per inch; 96 of them are an inch in XAML.</param>
internal sealed record ViewImage(string Name, string Path, string File, int Width, int Height, (double X, double Y) Resolution) {
  /// <summary>The size a view gives it without one of its own.</summary>
  internal (double Width, double Height) Natural => (this.Width * 96 / this.Resolution.X, this.Height * 96 / this.Resolution.Y);

  /// <summary>Whether one pixel is one unit of XAML.</summary>
  internal bool IsPixelForPixel => Math.Abs(this.Natural.Width - this.Width) < 0.5 && Math.Abs(this.Natural.Height - this.Height) < 0.5;
}

/// <summary>
/// The pictures of a converted project (#492). The files stay where they are and go into the program as they are; one class
/// reads them, so that a picture many elements show is one file and one object.
/// </summary>
/// <param name="ns">The namespace of the class.</param>
/// <param name="name">Its name.</param>
/// <param name="files">The files of the project by the path a view can name, with slashes, from where the import starts; each with its path in the project.</param>
internal sealed class ViewImages(string ns, string name, IReadOnlyDictionary<string, (string Path, string File)> files) {
  private const int _maxBytes = 64 * 1024 * 1024;

  /// <summary>Names of members every class has, and of the one that reads the files.</summary>
  private static readonly string[] _taken = ["Read", "Equals", "ReferenceEquals", "GetHashCode", "GetType", "ToString", "MemberwiseClone", "Finalize"];

  private readonly List<ViewImage> _images = [];
  private readonly Dictionary<string, string> _refused = new(StringComparer.OrdinalIgnoreCase);

  internal string Name => name;
  internal IReadOnlyList<ViewImage> All => _images;

  /// <summary>The picture at a path.</summary>
  /// <param name="path">The path, as <see cref="XamlResources.PathOf"/> gives it.</param>
  /// <param name="why">Why there is none.</param>
  internal ViewImage? Find(string path, out string why) {
    if (_refused.TryGetValue(path, out why!))
      return null;

    why = "";
    if (!files.TryGetValue(path, out var found)) {
      _refused[path] = why = $"The project has no file {path}.";
      return null;
    }
    var file = found.File;
    if (_images.Find(i => i.File == file) is { } known)
      return known;

    try {
      if (new FileInfo(file).Length > _maxBytes)
        throw new FormatException("The file is too large.");
      var bytes = File.ReadAllBytes(file);
      var decoded = ImageDecoder.Decode(bytes);
      var image = new ViewImage(this.Unique(Path.GetFileNameWithoutExtension(file)), found.Path, file, decoded.Width, decoded.Height, ResolutionOf(bytes));
      _images.Add(image);
      return image;
    } catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or ArgumentException or OverflowException or IndexOutOfRangeException or NotSupportedException) {
      _refused[path] = why = $"The toolkit cannot show {path}; save it as PNG. {e.Message}";
      return null;
    }
  }

  private string Unique(string file) {
    var own = file.Any(char.IsLetterOrDigit) ? ViewConstants.NameOf(file) : "Picture";
    var unique = own;
    for (var i = 2; unique == name || _taken.Contains(unique) || _images.Exists(x => x.Name == unique); ++i)
      unique = own + i.ToString(CultureInfo.InvariantCulture);
    return unique;
  }

  /// <summary>How a view in a namespace writes a picture.</summary>
  internal string Use(ViewImage image, string view)
    => $"{(view == ns || view.StartsWith(ns + ".", StringComparison.Ordinal) ? "" : $"global::{ns}.")}{name}.{image.Name}";

  /// <summary>The files as the project takes them into the program.</summary>
  /// <param name="folder">The folder of the project.</param>
  internal IEnumerable<XElement> Items(string folder)
    => _images.Select(i => new XElement("EmbeddedResource", new XAttribute("Include", Escaped(Path.GetRelativePath(folder, i.File))), new XAttribute("LogicalName", Escaped(i.Path))));

  /// <summary>A path without the characters that mean something to MSBuild.</summary>
  private static string Escaped(string path) {
    var result = new StringBuilder(path.Length);
    foreach (var c in path)
      if (c is '%' or '$' or '@' or '\'' or ';' or '(' or ')')
        result.Append('%').Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
      else
        result.Append(c);
    return result.ToString();
  }

  internal string Source() {
    var members = new StringBuilder();
    foreach (var image in _images)
      members.Append(CultureInfo.InvariantCulture, $"  /// <summary><c>{System.Security.SecurityElement.Escape(image.Path)}</c>, {image.Width} x {image.Height} pixels.</summary>\n")
        .Append(CultureInfo.InvariantCulture, $"  internal static global::Hawkynt.NativeForms.Drawing.AnimatedImage {image.Name} => field ??= Read({Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(image.Path, true)});\n\n");

    return $$"""
      namespace {{ns}};

      /// <summary>The pictures the views show. Each is a file of the project, read when it is first needed and shared by all that show it.</summary>
      internal static class {{name}} {
      {{members.ToString().TrimEnd()}}

        /// <summary>Reads a picture. Of an animation it shows the first one only, as WPF does.</summary>
        private static global::Hawkynt.NativeForms.Drawing.AnimatedImage Read(string file) {
          using var stream = typeof({{name}}).Assembly.GetManifestResourceStream(file);
          var bytes = new byte[stream.Length];
          stream.ReadExactly(bytes);
          var image = global::Hawkynt.NativeForms.Drawing.AnimatedImage.Decode(bytes);
          image.HeldFrame = 0;
          return image;
        }
      }

      """;
  }

  /// <summary>The pixels per inch a file says it has; 96 where it says nothing.</summary>
  private static (double X, double Y) ResolutionOf(ReadOnlySpan<byte> data) {
    const double inch = 0.0254;
    var (x, y) = (0d, 0d);
    if (data.Length > 46 && data[..2].SequenceEqual("BM"u8))
      (x, y) = (BinaryPrimitives.ReadInt32LittleEndian(data[38..]) * inch, BinaryPrimitives.ReadInt32LittleEndian(data[42..]) * inch);
    else if (data.Length > 18 && data[..2].SequenceEqual((ReadOnlySpan<byte>)[0xFF, 0xD8]) && data.Slice(6, 5).SequenceEqual("JFIF\0"u8)) {
      var unit = data[13] switch { 1 => 1, 2 => 2.54, _ => 0 };
      (x, y) = (BinaryPrimitives.ReadUInt16BigEndian(data[14..]) * unit, BinaryPrimitives.ReadUInt16BigEndian(data[16..]) * unit);
    } else if (data.Length > 8 && data[1..4].SequenceEqual("PNG"u8))
      // The chunk comes before the pixels: length, name, data, checksum.
      for (var at = 8; at + 21 <= data.Length && !data.Slice(at + 4, 4).SequenceEqual("IDAT"u8);) {
        if (data.Slice(at + 4, 4).SequenceEqual("pHYs"u8) && data[at + 16] == 1)
          (x, y) = (BinaryPrimitives.ReadUInt32BigEndian(data[(at + 8)..]) * inch, BinaryPrimitives.ReadUInt32BigEndian(data[(at + 12)..]) * inch);
        var length = BinaryPrimitives.ReadUInt32BigEndian(data[at..]);
        if (length > data.Length)
          break;
        at += (int)length + 12;
      }

    return x >= 1 && y >= 1 ? (x, y) : (96, 96);
  }
}
