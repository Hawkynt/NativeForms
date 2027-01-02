using System.Collections;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Text;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using Hawkynt.NativeForms.WinForms.Drawing;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif
using FontConverter = Hawkynt.NativeForms.WinForms.Drawing.FontConverter;
#if !NETFRAMEWORK // there for every file
using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;
#endif
using GraphicsUnit = Hawkynt.NativeForms.WinForms.Drawing.GraphicsUnit;
using ImageConverter = Hawkynt.NativeForms.WinForms.Drawing.ImageConverter;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// GDI+'s type converters (#768): what each text, byte array and property set comes to, and the messages it is refused
/// with, are those of System.Drawing.Common 10.0 on Windows Server 2025. A NativeForms font is sized in points, so a
/// size in another unit comes out as the points it is.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class WinFormsConverterTests {
  [SetUp]
  public void SetUp() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend { FontFamilies = ["Arial Black", "Gulim", "Arial"] });
  }

  [TearDown]
  public void TearDown() => BackendRegistry.Clear();

  private static CultureInfo German() {
    // Written out, as a build without culture data has only the invariant one.
    var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
    culture.TextInfo.ListSeparator = ";";
    culture.NumberFormat.NumberGroupSeparator = ".";
    culture.NumberFormat.NumberDecimalSeparator = ",";
    return culture;
  }

  private static string Show(object? font) => font is Font f ? FormattableString.Invariant($"{f.Name}|{f.Size}|{f.Style}") : "null";

  [TestCase("Arial", "Arial|8.25|Regular")]
  [TestCase("Arial, 12pt", "Arial|12|Regular")]
  [TestCase("Arial, 12", "Arial|12|Regular")]
  [TestCase("Arial, 8.25pt, style=Bold", "Arial|8.25|Bold")]
  [TestCase("Arial, 8.25pt, style=Bold, Italic", "Arial|8.25|Bold, Italic")]
  [TestCase("Arial,12px", "Arial|9|Regular")]
  [TestCase("Arial, 25.4mm", "Arial|72|Regular")]
  [TestCase("Arial, 1in", "Arial|72|Regular")]
  [TestCase("Arial, 300doc", "Arial|72|Regular")]
  [TestCase("Arial, 96world", "Arial|72|Regular")]
  [TestCase("Arial, pt", "Arial|8.25|Regular")]
  [TestCase("Arial, style=Bold", "Arial|8.25|Bold")]
  [TestCase("Arial, 10 pt", "Arial|10|Regular")]
  [TestCase("Arial, 10pt,", "Arial|10|Regular")]
  [TestCase("Arial, 10pt style=Bold", "Arial|10|Bold")]
  [TestCase("Arial, 10pt, style=3", "Arial|10|Bold, Italic")]
  [TestCase("@Arial, 10pt", "Arial|10|Regular")]
  [TestCase("Arial,", "Arial|8.25|Regular")]
  [TestCase("", "null")]
  [TestCase("  ", "null")]
  public void Given_AFontsText_When_Read_Then_ItIsTheFontGdiPlusReads(string text, string expected)
    => Assert.That(Show(new FontConverter().ConvertFromInvariantString(text)), Is.EqualTo(expected));

  [TestCase("Arial, 10pt, style=Nope", "Requested value 'Nope' was not found.")]
  [TestCase("Arial, 10pt, Bold", "Value of 'pt, Bold' is not valid for font size unit.")]
  [TestCase("Arial, abc", "Value of 'abc' is not valid for font size unit.")]
  [TestCase("Arial, 10xx", "Value of 'xx' is not valid for font size unit.")]
  [TestCase("arial, 10PT, STYLE=bold", "Value of 'PT' is not valid for font size unit.")]
  [TestCase("Arial, 1e1pt", "Value of 'e1pt' is not valid for font size unit.")]
  [TestCase("Arial, 10display", "Parameter is not valid.")]
  [TestCase("Arial, 10pt, style=", "Must specify valid information for parsing in the string.")]
  [TestCase("Arial,10pt,style=Bold,,Italic", "Must specify valid information for parsing in the string.")]
  [TestCase("Arial, , style=Bold", "Text \"Arial, , style=Bold\" cannot be parsed. The expected text format is \"name, size[units[, style=style1[, style2, ...]]]\".")]
  [TestCase("Arial, 0pt", "Value of '0' is not valid for 'emSize'. 'emSize' should be greater than 0 and less than or equal to System.Single.MaxValue.")]
  [TestCase("Arial, -5pt", "Value of '-5' is not valid for 'emSize'. 'emSize' should be greater than 0 and less than or equal to System.Single.MaxValue.")]
  public void Given_NoFontsText_When_Read_Then_ItIsRefusedAsByGdiPlus(string text, string message)
    => Assert.That(() => new FontConverter().ConvertFromInvariantString(text), Throws.ArgumentException.With.Message.StartsWith(message));

  [TestCase(16)]
  [TestCase(99)]
  public void Given_AStyleThereIsNot_When_Read_Then_ItIsRefused(int style)
    => Assert.That(() => new FontConverter().ConvertFromInvariantString($"Arial, 10pt, style={style}"), Throws.InstanceOf<InvalidEnumArgumentException>());

  [Test]
  public void Given_AFont_When_Written_Then_TheTextIsGdiPlussAndReadsBack() {
    var converter = new FontConverter();
    var font = new Font("Arial", 8.25f, FontStyle.Bold | FontStyle.Italic);
    Assert.Multiple(() => {
      Assert.That(converter.ConvertToInvariantString(new Font("Arial", 12)), Is.EqualTo("Arial, 12pt"));
      Assert.That(converter.ConvertToInvariantString(font), Is.EqualTo("Arial, 8.25pt, style=Bold, Italic"));
      Assert.That(converter.ConvertTo(null, German(), font, typeof(string)), Is.EqualTo("Arial; 8,25pt; style=Bold, Italic"));
      Assert.That(Show(converter.ConvertFrom(null, German(), "Arial; 8,25pt; style=Bold; Italic")), Is.EqualTo("Arial|8.25|Bold, Italic"));
      Assert.That(() => converter.ConvertFrom(null, German(), "Arial; 8.25pt"), Throws.ArgumentException);
      Assert.That(() => converter.ConvertFrom(null, German(), "Arial; 1.000pt"), Throws.ArgumentException);
      Assert.That(converter.ConvertFromInvariantString(converter.ConvertToInvariantString(font)!), Is.EqualTo(font));
      Assert.That(() => converter.ConvertTo(font, typeof(int)), Throws.InstanceOf<NotSupportedException>().With.Message.StartsWith("'FontConverter' is unable to convert"));
      Assert.That(() => converter.ConvertFrom(5), Throws.InstanceOf<NotSupportedException>().With.Message.EqualTo("FontConverter cannot convert from System.Int32."));
      Assert.That(converter.CanConvertFrom(typeof(string)), Is.True);
      Assert.That(converter.CanConvertFrom(typeof(int)), Is.False);
      Assert.That(converter.CanConvertTo(typeof(string)), Is.True);
      Assert.That(converter.CanConvertTo(typeof(int)), Is.False);
    });
  }

  [Test]
  public void Given_AFontsProperties_When_AFontIsMadeOfThem_Then_TheRestIsGdiPlussDefault() {
    var converter = new FontConverter();
    Assert.Multiple(() => {
      Assert.That(converter.GetCreateInstanceSupported(), Is.True);
      Assert.That(converter.GetPropertiesSupported(), Is.True);
      Assert.That(Show(converter.CreateInstance(new Hashtable { ["Name"] = "Arial", ["Size"] = 5f, ["Bold"] = true, ["Underline"] = false })), Is.EqualTo("Arial|5|Bold"));
      Assert.That(Show(converter.CreateInstance(new Hashtable { ["Name"] = "Arial", ["Size"] = 12f, ["Unit"] = GraphicsUnit.Pixel })), Is.EqualTo("Arial|9|Regular"));
      Assert.That(Show(converter.CreateInstance(new Hashtable())), Does.EndWith("|8|Regular"));
      Assert.That(() => converter.CreateInstance(null!), Throws.ArgumentNullException);
      Assert.That(() => converter.CreateInstance(new Hashtable { ["Size"] = 0f }), Throws.ArgumentException);
      Assert.That(() => converter.CreateInstance(new Hashtable { ["Size"] = 5 }), Throws.InstanceOf<InvalidCastException>());
      Assert.That(() => converter.CreateInstance(new Hashtable { ["Unit"] = GraphicsUnit.Display }), Throws.ArgumentException);
    });
  }

  private static string Names(PropertyDescriptorCollection? properties)
    => string.Join(" ", properties!.Cast<PropertyDescriptor>().Select(p => p.Name + (p.IsReadOnly ? "" : "*")));

  [Test]
  public void Given_AConverter_When_AGridAsksForProperties_Then_TheyAreGdiPlussInItsOrder() {
    var image = new HeadlessImage(3, 2);
    var font = new FontConverter().GetProperties(new Font("Arial", 9, FontStyle.Bold))!;
    var picture = new ImageConverter().GetProperties(image)!;
    picture["Tag"]!.SetValue(image, "kept");
    Assert.Multiple(() => {
      Assert.That(Names(font), Is.EqualTo("Name Size Unit Bold GdiCharSet GdiVerticalFont Italic Strikeout Underline"));
      Assert.That(font["Bold"]!.GetValue(new Font("Arial", 9, FontStyle.Bold)), Is.True);
      Assert.That(font["Size"]!.PropertyType, Is.EqualTo(typeof(float)));
      Assert.That(Names(picture), Is.EqualTo("Tag* PhysicalDimension Size HorizontalResolution VerticalResolution RawFormat PixelFormat"));
      Assert.That(picture["Size"]!.GetValue(image), Is.EqualTo(new Size(3, 2)));
      Assert.That(image.Tag, Is.EqualTo("kept"));
      Assert.That(new ImageConverter().GetProperties(null, image, null)!["Width"]!.GetValue(image), Is.EqualTo(3));
      Assert.That(Names(new IconConverter().GetProperties(image)), Is.EqualTo("Size"));
      Assert.That(() => font["Bold"]!.SetValue(null, true), Throws.InstanceOf<NotSupportedException>());
    });
  }

  [TestCase("arial", "Arial")]
  [TestCase("Ari", "Arial")]
  [TestCase("nope", "nope")]
  [TestCase("", "Gulim")]
  public void Given_PartOfAFontsName_When_Completed_Then_TheShortestLastOneCounts(string text, string expected) {
    using var converter = (IDisposable)new FontNameConverter();
    Assert.That(((FontNameConverter)converter).ConvertFrom(text), Is.EqualTo(expected));
  }

  [Test]
  public void Given_TheFontNames_When_Listed_Then_TheyAreSortedAndOthersAllowed() {
    var converter = new FontNameConverter();
    Assert.Multiple(() => {
      Assert.That(converter.GetStandardValues(), Is.EqualTo(new[] { "Arial", "Arial Black", "Gulim" }));
      Assert.That(converter.GetStandardValuesSupported(), Is.True);
      Assert.That(converter.GetStandardValuesExclusive(), Is.False);
    });
  }

  [Test]
  public void Given_AFontUnit_When_Converted_Then_DisplayIsNotOffered() {
    var converter = new FontUnitConverter();
    Assert.Multiple(() => {
      Assert.That(converter.GetStandardValues()!.Cast<GraphicsUnit>().Select(static u => u.ToString()), Is.EqualTo(new[] { "World", "Pixel", "Point", "Inch", "Document", "Millimeter" }));
      Assert.That(converter.ConvertFrom("point"), Is.EqualTo(GraphicsUnit.Point));
      Assert.That(converter.ConvertFrom("Display"), Is.EqualTo(GraphicsUnit.Display));
      Assert.That(converter.ConvertFrom("3"), Is.EqualTo(GraphicsUnit.Point));
      Assert.That(converter.ConvertTo(GraphicsUnit.Point, typeof(string)), Is.EqualTo("Point"));
      Assert.That(() => converter.ConvertFrom("nope"), Throws.InstanceOf<FormatException>().With.Message.EqualTo("nope is not a valid value for GraphicsUnit."));
      Assert.That(() => converter.ConvertFrom(""), Throws.InstanceOf<FormatException>());
      Assert.That(() => converter.ConvertTo((GraphicsUnit)77, typeof(string)), Throws.ArgumentException);
    });
  }

  [Test]
  public void Given_AnImageFormat_When_Converted_Then_ItGoesByGdiPlussNames() {
    var converter = new ImageFormatConverter();
    Assert.Multiple(() => {
      Assert.That(string.Join(",", converter.GetStandardValues()!.Cast<ImageFormat>()), Is.EqualTo("MemoryBMP,Bmp,Emf,Wmf,Gif,Jpeg,Png,Tiff,Exif,Icon,Heif,Webp"));
      Assert.That(converter.ConvertFrom("png"), Is.EqualTo(ImageFormat.Png));
      Assert.That(converter.ConvertFrom("MemoryBmp"), Is.EqualTo(ImageFormat.MemoryBmp));
      Assert.That(converter.ConvertFrom("[ImageFormat: b96b3caf-0728-11d3-9d7b-0000f81ef32e]"), Is.EqualTo(ImageFormat.Png));
      Assert.That(converter.ConvertTo(ImageFormat.Png, typeof(string)), Is.EqualTo("Png"));
      Assert.That(converter.ConvertTo(new ImageFormat(Guid.Empty), typeof(string)), Is.EqualTo("[ImageFormat: 00000000-0000-0000-0000-000000000000]"));
      Assert.That(converter.ConvertTo(null, typeof(string)), Is.EqualTo(""));
      Assert.That(() => converter.ConvertFrom("jpg"), Throws.InstanceOf<FormatException>().With.Message.EqualTo("jpg is not a valid value for ImageFormat."));
      Assert.That(() => converter.ConvertFrom("[ImageFormat: zzz"), Throws.InstanceOf<FormatException>());
      Assert.That(() => converter.ConvertFrom(" png "), Throws.InstanceOf<FormatException>());
      Assert.That(() => converter.ConvertTo(ImageFormat.Png, typeof(int)), Throws.InstanceOf<NotSupportedException>());
    });
  }

  private static IImage Picture() => BackendRegistry.Resolve().CreateImage(2, 1, [unchecked((int)0xFF102030), 0x40506070]);

  private static int[] Pixels(object? image) {
    var pixels = new int[((IImage)image!).Width * ((IImage)image).Height];
    Assert.That(((IImage)image).TryCopyPixels(pixels), Is.True);
    return pixels;
  }

  [Test]
  public void Given_AnImage_When_ConvertedToBytes_Then_TheyAreAPictureFileThatReadsBack() {
    var converter = new ImageConverter();
    var bytes = (byte[])converter.ConvertTo(Picture(), typeof(byte[]))!;
    Assert.Multiple(() => {
      Assert.That(bytes.AsSpan(0, 4).ToArray(), Is.EqualTo(new byte[] { 0x89, 0x50, 0x4E, 0x47 }));
      Assert.That(Pixels(converter.ConvertFrom(bytes)), Is.EqualTo(Pixels(Picture())));
      Assert.That(converter.ConvertTo(null, typeof(byte[])), Is.Empty);
      Assert.That(converter.ConvertTo(null, typeof(string)), Is.EqualTo("(none)"));
      Assert.That(converter.CanConvertFrom(typeof(byte[])), Is.True);
      Assert.That(converter.CanConvertFrom(typeof(string)), Is.False);
      Assert.That(converter.CanConvertTo(typeof(byte[])), Is.True);
      Assert.That(() => converter.ConvertFrom(new byte[] { 1, 2, 3 }), Throws.ArgumentException);
      Assert.That(() => converter.ConvertFrom(Array.Empty<byte>()), Throws.ArgumentException);
      Assert.That(() => converter.ConvertFrom("x"), Throws.InstanceOf<NotSupportedException>().With.Message.EqualTo("ImageConverter cannot convert from System.String."));
      Assert.That(() => converter.ConvertTo(5, typeof(byte[])), Throws.InstanceOf<NotSupportedException>().With.Message.EqualTo("ImageConverter cannot convert from System.Int32."));
      Assert.That(() => converter.ConvertTo(Picture(), typeof(int)), Throws.InstanceOf<NotSupportedException>());
    });
  }

  /// <summary>The header Access puts before a Paint picture, field by field: [MS-OLEDS] 2.2.4 and 2.2.5 after the 20 bytes and two names of its own.</summary>
  private static byte[] Wrapped(byte[] picture, string server = "PBrush") {
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream, Encoding.Latin1);
    var name = "Bitmap Image\0"u8.ToArray();
    var type = "Paint.Picture\0"u8.ToArray();
    writer.Write((ushort)0x1C15);
    writer.Write((ushort)(20 + name.Length + type.Length));
    writer.Write(2);
    writer.Write((ushort)name.Length);
    writer.Write((ushort)type.Length);
    writer.Write((ushort)20);
    writer.Write((ushort)(20 + name.Length));
    writer.Write(-1);
    writer.Write(name);
    writer.Write(type);
    writer.Write(0x501);
    writer.Write(2);
    writer.Write(server.Length + 1);
    writer.Write(Encoding.Latin1.GetBytes(server + "\0"));
    writer.Write(0);
    writer.Write(0);
    writer.Write(picture.Length);
    writer.Write(picture);
    writer.Write("checksum"u8);
    return stream.ToArray();
  }

  [Test]
  public void Given_APictureAccessStored_When_Read_Then_ItIsTheBitmapInside() {
    var converter = new ImageConverter();
    using var stream = new MemoryStream();
    Picture().Save(stream, ImageFormat.Bmp);
    var wrapped = Wrapped(stream.ToArray());
    Assert.Multiple(() => {
      Assert.That(Pixels(converter.ConvertFrom(wrapped)), Is.EqualTo(Pixels(Picture())));
      Assert.That(() => converter.ConvertFrom(Wrapped(stream.ToArray(), "Word.Document")), Throws.ArgumentException);
      for (var length = 0; length < 100; ++length) {
        var cut = length;
        Assert.That(() => converter.ConvertFrom(wrapped[..cut]), Throws.ArgumentException);
      }
    });
  }

  [Test]
  public void Given_AnIcon_When_Converted_Then_ItIsAnIconFileOrTheIconItself() {
    var converter = new IconConverter();
    var icon = Picture();
    var bytes = (byte[])converter.ConvertTo(icon, typeof(byte[]))!;
    Assert.Multiple(() => {
      Assert.That(bytes.AsSpan(0, 4).ToArray(), Is.EqualTo(new byte[] { 0, 0, 1, 0 }));
      Assert.That(Pixels(converter.ConvertFrom(bytes)), Is.EqualTo(Pixels(icon)));
      Assert.That(converter.ConvertTo(icon, typeof(string)), Is.EqualTo("(Icon)"));
      Assert.That(converter.ConvertTo(null, typeof(string)), Is.EqualTo("(none)"));
      Assert.That(converter.ConvertTo(icon, typeof(IImage)), Is.SameAs(icon));
      Assert.That(() => converter.ConvertFrom(new byte[] { 1, 2, 3 }), Throws.ArgumentException);
      Assert.That(() => converter.ConvertFrom("x"), Throws.InstanceOf<NotSupportedException>().With.Message.EqualTo("IconConverter cannot convert from System.String."));
      Assert.That(() => converter.ConvertTo(null, typeof(byte[])), Throws.InstanceOf<NotSupportedException>().With.Message.EqualTo("IconConverter cannot convert from (null)."));
      Assert.That(() => converter.ConvertTo(5, typeof(string)), Throws.InstanceOf<NotSupportedException>().With.Message.EqualTo("IconConverter cannot convert from System.Int32."));
    });
  }
}
