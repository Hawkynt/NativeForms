using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// GDI+'s encoder settings, frames and property items on the toolkit's <see cref="IImage"/> (#768): <c>Save</c> with an
/// encoder and its parameters, <c>SaveAdd</c>, <c>SelectActiveFrame</c>, <c>PropertyItems</c> and <c>Flags</c>. The
/// codecs are the package's own.
/// </summary>
public static class ImageCodecCompat {
  extension(IImage image) {
    /// <summary>What the image is, as GDI+'s <c>Image.Flags</c>: a combination of <see cref="ImageFlags"/>.</summary>
    public int Flags => (int)(ImageFile.Of(image) is { IsLoaded: true } file ? file.Flags : IImage.IsAlphaPixelFormat(image.PixelFormat) ? ImageFlags.HasAlpha : ImageFlags.None);

    /// <summary>The GUID of the dimension the image's frames lie in: the time for a GIF, pages for any other.</summary>
    public Guid[] FrameDimensionsList => [ImageFile.Frames(image).Dimension.Guid];

    /// <summary>How many frames the image has in the dimension; a bitmap made in memory has one in any.</summary>
    /// <exception cref="ExternalException">The image's frames lie in another dimension.</exception>
    public int GetFrameCount(FrameDimension dimension) {
      ArgumentNullException.ThrowIfNull(dimension);
      var (own, count) = ImageFile.Frames(image);
      if (count == 1 && ImageFile.Of(image) is not { IsLoaded: true })
        return 1;
      return own.Equals(dimension) ? count : throw ImageFile.Generic();
    }

    /// <summary>
    /// Makes the frame the one the image draws, gives its pixels and property items of, and is saved with, as GDI+'s
    /// <c>Image.SelectActiveFrame</c>: a page of a TIFF, which gives the image its size too, or a frame of an animated GIF.
    /// </summary>
    /// <returns>0, as in GDI+.</returns>
    /// <exception cref="ExternalException">The image has no such frame.</exception>
    public int SelectActiveFrame(FrameDimension dimension, int frameIndex) {
      ImageFile.Select(image, dimension, frameIndex);
      return 0;
    }

    /// <summary>The settings the encoder takes, as GDI+'s <c>Image.GetEncoderParameterList</c>.</summary>
    /// <param name="encoder">The <see cref="ImageCodecInfo.Clsid"/> of an encoder.</param>
    /// <exception cref="NotImplementedException">The encoder takes none (BMP).</exception>
    /// <exception cref="FileNotFoundException">There is no such encoder, as GDI+ reports it.</exception>
    public EncoderParameters? GetEncoderParameterList(Guid encoder) {
      var format = ImageCodecInfo.Encodes(encoder) ?? throw new FileNotFoundException("File not found.");
      var items = new EncoderParameter(Encoder.ImageItems, 0, EncoderParameterValueType.ValueTypePointer, 0);
      EncoderParameter Flags() => new(Encoder.SaveFlag, (long)EncoderValue.MultiFrame);
      EncoderParameter[] list = format.Equals(ImageFormat.Jpeg)
        ? [
          new(Encoder.Transformation, [(long)EncoderValue.TransformRotate90, (long)EncoderValue.TransformRotate180, (long)EncoderValue.TransformRotate270, (long)EncoderValue.TransformFlipHorizontal, (long)EncoderValue.TransformFlipVertical]),
          new(Encoder.Quality, 0L, 100L), new(Encoder.LuminanceTable, Array.Empty<short>()), new(Encoder.ChrominanceTable, Array.Empty<short>()), items]
        : format.Equals(ImageFormat.Gif) ? [items, Flags()]
        : format.Equals(ImageFormat.Tiff) ? [
          new(Encoder.Compression, [(long)EncoderValue.CompressionLZW, (long)EncoderValue.CompressionCCITT3, (long)EncoderValue.CompressionRle, (long)EncoderValue.CompressionCCITT4, (long)EncoderValue.CompressionNone]),
          new(Encoder.ColorDepth, [1L, 4, 8, 24, 32]), Flags(), new(Encoder.SaveAsCmyk, 1L)]
        : format.Equals(ImageFormat.Png) ? [items]
        : throw new NotImplementedException("Not implemented.");
      return new(list.Length) { Param = list };
    }

    /// <summary>The ids of the image's property items.</summary>
    public int[] PropertyIdList => ImageFile.Of(image) is { } file ? [.. file.Items.Select(static i => i.Id)] : [];

    /// <summary>Copies of the image's property items: the Exif fields of a JPEG, the fields of a TIFF, the frame delays of a GIF and what else GDI+ reads from a file.</summary>
    public PropertyItem[] PropertyItems => ImageFile.Of(image) is { } file ? [.. file.Items.Select(static i => i.Copy())] : [];

    /// <summary>A copy of the property item.</summary>
    /// <exception cref="ArgumentException">The image has none of the id.</exception>
    public PropertyItem? GetPropertyItem(int propid) => ImageFile.Of(image)?.Items.Find(i => i.Id == propid)?.Copy() ?? throw NoProperty();

    /// <summary>Gives the image a copy of the item, in place of one of the same id; <c>Save</c> writes it into the formats that hold it.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="propitem"/> is <see langword="null"/>.</exception>
    public void SetPropertyItem(PropertyItem propitem) {
      ArgumentNullException.ThrowIfNull(propitem);
      var items = ImageFile.For(image).Items;
      var at = items.FindIndex(i => i.Id == propitem.Id);
      if (at < 0)
        items.Add(propitem.Copy());
      else
        items[at] = propitem.Copy();
    }

    /// <summary>Takes the property item from the image.</summary>
    /// <exception cref="ArgumentException">A loaded image has none of the id.</exception>
    /// <exception cref="ExternalException">An image made in memory has none at all.</exception>
    public void RemovePropertyItem(int propid) {
      var file = ImageFile.Of(image);
      if (file is null or { IsLoaded: false, Items.Count: 0 })
        throw ImageFile.Generic();
      if (file.Items.RemoveAll(i => i.Id == propid) == 0)
        throw NoProperty();
    }

    /// <summary>Writes the image to the file with the encoder and its settings, as GDI+'s <c>Image.Save(filename, encoder, parameters)</c>; see <c>Save(Stream, ImageCodecInfo, EncoderParameters)</c>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="filename"/> or <paramref name="encoder"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A setting is not one the encoder takes.</exception>
    public void Save(string filename, ImageCodecInfo encoder, EncoderParameters? encoderParams) {
      ArgumentNullException.ThrowIfNull(filename);
      ArgumentNullException.ThrowIfNull(encoder);
      ImageWriter.Save(image, filename, null, ImageCodecInfo.Encodes(encoder.Clsid) ?? throw ImageFile.Generic(), encoderParams);
    }

    /// <summary>
    /// Writes the image to the stream with the encoder and its settings, as GDI+'s <c>Image.Save(stream, encoder,
    /// parameters)</c>: a JPEG's quality, transformation and tables, a TIFF's compression and colour depth, and
    /// <see cref="EncoderValue.MultiFrame"/> to add further frames with <c>SaveAdd</c>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> or <paramref name="encoder"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A setting is not one the encoder takes.</exception>
    public void Save(Stream stream, ImageCodecInfo encoder, EncoderParameters? encoderParams) {
      ArgumentNullException.ThrowIfNull(stream);
      ArgumentNullException.ThrowIfNull(encoder);
      ImageWriter.Save(image, null, stream, ImageCodecInfo.Encodes(encoder.Clsid) ?? throw ImageFile.Generic(), encoderParams);
    }

    /// <summary>
    /// Adds the image's active frame to the file its <c>Save</c> with <see cref="EncoderValue.MultiFrame"/> began, or
    /// ends that file with <see cref="EncoderValue.Flush"/>, as GDI+'s <c>Image.SaveAdd(parameters)</c>.
    /// </summary>
    /// <exception cref="ExternalException">No such file was begun.</exception>
    public void SaveAdd(EncoderParameters? encoderParams) => ImageWriter.Add(image, image, encoderParams);

    /// <summary>Adds <paramref name="image1"/> to the file this image's <c>Save</c> with <see cref="EncoderValue.MultiFrame"/> began, as GDI+'s <c>Image.SaveAdd(image, parameters)</c>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="image1"/> is <see langword="null"/>.</exception>
    /// <exception cref="ExternalException">No such file was begun.</exception>
    public void SaveAdd(IImage image1, EncoderParameters? encoderParams) {
      ArgumentNullException.ThrowIfNull(image1, "image");
      ImageWriter.Add(image, image1, encoderParams);
    }
  }

  private static ArgumentException NoProperty() => new("Property cannot be found.");
}
