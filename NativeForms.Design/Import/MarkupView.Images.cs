using System.Globalization;

namespace Hawkynt.NativeForms.Design;

/// <summary>The pictures of a view (#492): of an <c>Image</c>, on a button, beside an item, in the caption of a window. <c>docs/designer.md</c> has the rules.</summary>
internal sealed partial class MarkupView {
  /// <summary>The pictures of the project; without them a view is converted on its own and shows none.</summary>
  internal ViewImages? Images { get; init; }

  /// <summary>What an element has as its picture: the file, or an address in the web.</summary>
  /// <param name="Image">The file.</param>
  /// <param name="Address">The address, without a file.</param>
  private sealed record Shown(ViewImage? Image, string? Address = null);

  /// <summary>What was found for each element, and for those without a picture that the report says why.</summary>
  private readonly Dictionary<ViewElement, Shown?> _shown = new(ReferenceEqualityComparer.Instance);

  /// <summary>The picture of an element; <see langword="null"/> where its member is not set or is something else, such as a drawing or a binding.</summary>
  /// <param name="element">The element.</param>
  /// <param name="member">The member that has it.</param>
  private Shown? PictureOf(ViewElement element, string member) {
    if (!this.Arranges || this.Images is null)
      return null;
    if (_shown.TryGetValue(element, out var known))
      return known;

    return _shown[element] = this.Find(element, member);
  }

  private Shown? Find(ViewElement element, string member) {
    // <BitmapImage UriSource="…"/>, written here or a resource, else the address itself.
    var (bitmap, isOwn) = element.Bitmap(member) ?? default;
    var source = bitmap ?? element;
    var name = bitmap is null ? member : "UriSource";
    if (isOwn)
      _converted.Add(bitmap!);
    if (source.Address(name) is not (var address, var file) || address.Length == 0)
      return null;

    if (bitmap is not null && !isOwn && (bitmap.Has("Rotation") || bitmap.Has("SourceRect")))
      this.Record(element.LineOf(member), member, $"Recreate the rotation and the part of {address}: the whole picture is shown as the file has it.");

    if (Uri.TryCreate(address, UriKind.Absolute, out var web) && web.Scheme is "http" or "https" && element.Kind == "Image")
      return new(null, address);

    var why = "";
    if (_own!.PathOf(address, file) is not { } path)
      why = "It is not in this project.";
    else if (this.Images!.Find(path, out why) is { } image) {
      this.Record(element.LineOf(member), member, $"{address} → {this.Images.Name}.{image.Name}", MigrationOutcome.Mapped);
      element.Natural = image.Natural;
      return new(image);
    }

    this.Record(element.LineOf(member), member, $"Recreate the picture {address}. {why}");
    return new(null);
  }

  /// <summary>Whether a picture has the shape and the size WPF gives it in a room.</summary>
  /// <param name="element">The <c>Image</c>.</param>
  /// <param name="image">Its picture.</param>
  /// <param name="width">The width it can have; infinite where it has as much as it wants.</param>
  /// <param name="height">The same for its height.</param>
  /// <remarks>The rule is the one of <c>Viewbox.ComputeScaleFactor</c> in dotnet/wpf (MIT), which <c>Image</c> uses.</remarks>
  private static (double Width, double Height) Fit(ViewElement element, ViewImage image, double width, double height) {
    var natural = image.Natural;
    var stretch = element.Peek("Stretch") ?? "Uniform";
    var (across, down) = (1d, 1d);
    if (stretch != "None" && (double.IsFinite(width) || double.IsFinite(height))) {
      (across, down) = (width / natural.Width, height / natural.Height);
      if (!double.IsFinite(width))
        across = down;
      else if (!double.IsFinite(height))
        down = across;
      else if (stretch is "Uniform" or "UniformToFill")
        across = down = stretch == "Uniform" ? Math.Min(across, down) : Math.Max(across, down);
      var (least, most) = element.Peek("StretchDirection") switch { "UpOnly" => (1d, double.PositiveInfinity), "DownOnly" => (0d, 1d), _ => (0d, double.PositiveInfinity) };
      (across, down) = (Math.Clamp(across, least, most), Math.Clamp(down, least, most));
    }

    return (natural.Width * across, natural.Height * down);
  }

  /// <summary>The room an <c>Image</c> has along an axis: its own size, else what is there without its margin.</summary>
  private static double RoomOf(ViewElement element, bool horizontal, double available) {
    var axis = horizontal ? "Width" : "Height";
    if (element.Has(axis) && element.Number(axis) is > 0 and var own)
      return own;
    var around = element.Spacing("Margin") ?? default;
    var room = Math.Max(1, available - (horizontal ? around.Left + around.Right : around.Top + around.Bottom));
    return element.Has("Max" + axis) && element.Number("Max" + axis) is > 0 and var most ? Math.Min(room, most) : room;
  }

  /// <summary>Gives the box of an <c>Image</c> its picture, fitted as WPF does.</summary>
  /// <param name="element">The <c>Image</c>.</param>
  /// <param name="target">The box.</param>
  /// <param name="width">The width of the box.</param>
  /// <param name="height">Its height.</param>
  private void Show(ViewElement element, string target, int width, int height) {
    var shown = this.PictureOf(element, "Source");
    var image = shown?.Image;
    // The report has the one that cuts; the nearest here shows all of it.
    var stretch = element.GetIf("Stretch", static s => s != "UniformToFill") ?? "Uniform";
    element.GetIf("StretchDirection", static d => d == "Both");
    var mode = stretch switch { "Fill" => "StretchImage", "None" => "CenterImage", _ => "Zoom" };
    if (stretch == "None" && image is not null) {
      var fills = Fills(element, true) || Fills(element, false);
      if (!image.IsPixelForPixel && !fills)
        mode = "Zoom";
      else if (!image.IsPixelForPixel)
        this.Record(element.LineOf("Stretch"), "Stretch", string.Create(CultureInfo.InvariantCulture, $"{image.Path} is shown pixel for pixel. WPF goes by its {image.Resolution.X:0} dpi and shows it at {image.Natural.Width:0} x {image.Natural.Height:0}."), MigrationOutcome.Adjusted);
      else if (image.Width > width || image.Height > height)
        mode = "Normal"; // what does not fit is cut at the right and the bottom
    }

    this.Emit($"{target}.SizeMode = PictureBoxSizeMode.{mode};");
    if (image is not null)
      this.Emit($"{target}.Image = {this.Images!.Use(image, this.Namespace)};");
    else if (shown?.Address is { } address)
      this.Emit($"{target}.ImageLocation = {Quote(address)};");
  }

  /// <summary>What a button, a label or an item shows: a picture, with or without a text beside it.</summary>
  /// <param name="Image">The picture; <see langword="null"/> when it cannot come along.</param>
  /// <param name="Text">The element with the text.</param>
  /// <param name="Caption">The text; <see langword="null"/> without one, or when it is bound.</param>
  /// <param name="Relation">Where the picture is beside the text.</param>
  private sealed record Face(ViewImage? Image, ViewElement? Text, string? Caption, string Relation);

  /// <summary>Whether the content of an element can be a <see cref="Face"/>. It looks at the file only: an element that is made counts for its style.</summary>
  private static bool HoldsImage(ViewElement element) {
    return Content(element.Written) is [XamlObject only] && (IsImage(only) || Content(only) is [var first, var second] && (IsImage(first) || IsImage(second)));

    static bool IsImage(XamlValue value) => value is XamlObject { Form: XamlForm.Element, Type.Name: "Image" };
    static List<XamlValue>? Content(XamlObject? node) => (node?.Content ?? node?["Content"] ?? node?["Children"])?.Values;
  }

  /// <summary>Reads the content of an element as a picture with or without a text; <see langword="null"/> when it is something else.</summary>
  /// <param name="element">The element.</param>
  /// <param name="content">What is in it.</param>
  /// <param name="isScaled">Whether the control fits the picture into a size of its own, as a bar does.</param>
  private Face? FaceOf(ViewElement element, IReadOnlyList<ViewElement> content, bool isScaled) {
    if (!this.Arranges || content is not [var only])
      return null;

    ViewElement? panel = null, words = null;
    var picture = only;
    var relation = "ImageBeforeText";
    if (only.Kind is "StackPanel" or "WrapPanel" or "DockPanel" && only.Inner is [var first, var second]) {
      (panel, picture, words) = (only, first, second);
      if (first.Kind != "Image")
        (picture, words) = (second, first);
      var isFirst = picture == first;
      var edge = panel.Kind == "DockPanel" ? first.Peek("DockPanel.Dock") ?? "Left" : (panel.Peek("Orientation") ?? (panel.Kind == "WrapPanel" ? "Horizontal" : "Vertical")) == "Horizontal" ? "Left" : "Top";
      relation = (edge, isFirst) switch {
        ("Left", true) or ("Right", false) => "ImageBeforeText",
        ("Right", true) or ("Left", false) => "TextBeforeImage",
        ("Top", true) or ("Bottom", false) => "ImageAboveText",
        _ => "TextAboveImage",
      };
    }

    if (picture.Kind != "Image" || words is { Kind: not ("TextBlock" or "Label" or "AccessText") })
      return null;
    var shown = this.PictureOf(picture, "Source");
    if (shown is null && words is null)
      return null;

    element.TakeInner();
    panel?.TakeInner();
    foreach (var part in new[] { panel, picture, words }.OfType<ViewElement>()) {
      // The middle is where it goes here too.
      foreach (var side in (string[])["HorizontalAlignment", "VerticalAlignment"])
        part.GetIf(side, static a => a == "Center");
      _converted.Add(part);
    }

    panel?.Get("Orientation");
    picture.Get("DockPanel.Dock");
    words?.Get("DockPanel.Dock");
    picture.Get("Stretch");
    if (shown?.Image is { } image) {
      // A bar fits every picture into the size of its icons, as most menus of WPF are written to.
      var (width, height) = (RoomOf(picture, true, element.Has("Width") ? element.Number("Width") : double.PositiveInfinity), RoomOf(picture, false, element.Has("Height") ? element.Number("Height") : double.PositiveInfinity));
      var wanted = isScaled && double.IsInfinity(width) && double.IsInfinity(height) ? (16, 16) : Fit(picture, image, width, height) is var fit ? ((int)Math.Round(fit.Width), (int)Math.Round(fit.Height)) : default;
      var has = isScaled ? (16, 16) : (image.Width, image.Height);
      if (isScaled ? Math.Max(wanted.Item1, wanted.Item2) != 16 : wanted != has)
        this.Record(picture.Line, "Image", string.Create(CultureInfo.InvariantCulture, $"Review the size of {image.Path}: it is shown at {has.Item1} x {has.Item2}, in the original at {wanted.Item1} x {wanted.Item2}. {(isScaled ? "ImageScalingSize of the bar sets it." : "Save it in that size, or use an ImageList, which scales.")}"));
    } else if (shown?.Address is { } address)
      this.Record(picture.LineOf("Source"), "Source", $"Recreate the picture {address}. Only an Image loads one from the web.");

    return new(shown?.Image, words, words?.Caption("Text", "Content"), relation);
  }

  /// <summary>Writes the picture of a <see cref="Face"/>.</summary>
  private void EmitFace(Face face, string target) {
    if (face.Image is null)
      return;

    this.Emit($"{target}.Image = {this.Images!.Use(face.Image, this.Namespace)};");
    if (face.Text is not null && face.Relation != "ImageBeforeText")
      this.Emit($"{target}.TextImageRelation = Hawkynt.NativeForms.Drawing.TextImageRelation.{face.Relation};");
  }

  /// <summary>The text of a <see cref="Face"/> as a caption has it: a <c>TextBlock</c> knows no access key.</summary>
  private string WordsOf(Face face)
    => this.Words(face.Text!, face.Caption!, face.Text!.Kind == "TextBlock" ? face.Caption!.Replace("&", "&&", StringComparison.Ordinal) : AccessKey(face.Caption!), "Text", "Content");
}
