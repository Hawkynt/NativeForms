using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

public sealed partial class ImageList {
  private ImageCollection? _images;

  /// <summary>
  /// The list's entries as Windows Forms' <c>ImageList.Images</c>: added, replaced, read back and removed as
  /// <see cref="IImage"/>s, by index or by key. Created on first access; the list's own members
  /// (<see cref="Add(ReadOnlySpan{int})"/>, <see cref="AddPng(ReadOnlySpan{byte})"/>, …) work on the same entries.
  /// </summary>
  public ImageCollection Images => _images ??= new(this);

  /// <summary>Removes entry <paramref name="index"/> with what it realized; the entries after it move up.</summary>
  private void RemoveEntry(int index) {
    if (_animated[index] is { } animated)
      AnimationClock.Instance.Unregister(animated);

    _realized[index]?.Dispose();
    if (_variants[index] is { } variants)
      foreach (var variant in variants)
        variant.Realized?.Dispose();

    this.DropRescaled(index);
    _pixels.RemoveAt(index);
    _realized.RemoveAt(index);
    _keys.RemoveAt(index);
    _animated.RemoveAt(index);
    _variants.RemoveAt(index);
    _templates.RemoveAt(index);
    _rescaled.RemoveAt(index);
    this.DropTints(); // the tint cache is keyed by index
    this.RaiseFrameChanged();
  }

  /// <summary>Replaces the pixels of entry <paramref name="index"/>, keeping its key.</summary>
  private void ReplaceEntry(int index, int width, int height, int[] argb) {
    if (_animated[index] is { } animated) {
      AnimationClock.Instance.Unregister(animated);
      _animated[index] = null;
    }

    _pixels[index] = width == this.ImageSize.Width && height == this.ImageSize.Height
        ? argb
        : Resample(argb, width, height, this.ImageSize.Width, this.ImageSize.Height);
    _realized[index]?.Dispose();
    _realized[index] = null;
    if (_variants[index] is { } variants)
      foreach (var variant in variants)
        variant.Realized?.Dispose();

    _variants[index] = null;
    this.DropRescaled(index);
    this.DropTints();
    this.RaiseFrameChanged();
  }

  /// <summary>A new image of entry <paramref name="index"/> that the caller owns, as WinForms hands out a new bitmap.</summary>
  private IImage Snapshot(int index) {
    if (_animated[index] is { } animated)
      return animated;

    var backend = Application.Current ?? _backend ?? BackendRegistry.TryResolve()
        ?? throw new InvalidOperationException("Reading an image back needs a platform backend; none is running or registered.");
    return this.Realize(backend, this.ImageSize.Width, this.ImageSize.Height, _pixels[index]);
  }

  /// <summary>
  /// The entries of an <see cref="ImageList"/>, as Windows Forms' <c>ImageList.ImageCollection</c>. An image is
  /// added from its pixels (<see cref="IImage.TryCopyPixels"/>; an <see cref="AnimatedImage"/> is kept as it is)
  /// and resampled to the list's <see cref="ImageSize"/>; reading one back makes a new image of the running
  /// backend. Keys are matched without case.
  /// </summary>
  public sealed partial class ImageCollection : IEnumerable<IImage> {
    private readonly ImageList _owner;

    internal ImageCollection(ImageList owner) => _owner = owner;

    /// <summary>The number of entries.</summary>
    public int Count => _owner.Count;

    /// <summary>Whether the list holds no entry.</summary>
    public bool Empty => _owner.Count == 0;

    /// <summary>Always <see langword="false"/>: the entries can be changed.</summary>
    public bool IsReadOnly => false;

    /// <summary>The keys of the entries in order, an empty string for an entry without one: a copy.</summary>
    public IList<string> Keys {
      get {
        var keys = new List<string>(_owner._keys.Count);
        foreach (var key in _owner._keys)
          keys.Add(key ?? string.Empty);

        return keys;
      }
    }

    /// <summary>
    /// A new image of entry <paramref name="index"/> that the caller owns; assigning one replaces the entry's
    /// pixels and keeps its key.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">No entry has that index.</exception>
    /// <exception cref="ArgumentException">The assigned image has no pixels to give.</exception>
    /// <exception cref="InvalidOperationException">Reading needs a backend and none is running or registered.</exception>
    public IImage this[int index] {
      get {
        this.Check(index);
        return _owner.Snapshot(index);
      }
      set {
        this.Check(index);
        var (width, height, pixels) = Pixels(value);
        _owner.ReplaceEntry(index, width, height, pixels);
      }
    }

    /// <summary>A new image of the entry stored under <paramref name="key"/>, or <see langword="null"/> when none is.</summary>
    public IImage? this[string? key] => _owner.IndexOfKey(key) is var index and >= 0 ? _owner.Snapshot(index) : null;

    /// <summary>Adds <paramref name="image"/> and returns its index.</summary>
    /// <exception cref="ArgumentException">The image has no pixels to give.</exception>
    public int Add(IImage image) {
      ArgumentNullException.ThrowIfNull(image);
      if (image is AnimatedImage animated)
        return _owner.Add(animated);

      var (width, height, pixels) = Pixels(image);
      return _owner.AddScaled(width, height, pixels);
    }

    /// <summary>Adds <paramref name="image"/> with the pixels of <paramref name="transparentColor"/> made transparent and returns its index.</summary>
    /// <exception cref="ArgumentException">The image has no pixels to give.</exception>
    public int Add(IImage image, Color transparentColor) {
      ArgumentNullException.ThrowIfNull(image);
      var (width, height, pixels) = Pixels(image);
      if (transparentColor.A > 0) {
        var key = transparentColor.ToArgb();
        for (var i = 0; i < pixels.Length; ++i)
          if (pixels[i] == key)
            pixels[i] = 0;
      }

      return _owner.AddScaled(width, height, pixels);
    }

    /// <summary>Adds <paramref name="image"/> under <paramref name="key"/> and returns its index.</summary>
    /// <exception cref="ArgumentException">The image has no pixels to give.</exception>
    public int Add(string? key, IImage image) => _owner.SetKey(this.Add(image), key);

    /// <summary>Adds every image in order.</summary>
    /// <exception cref="ArgumentException">An image has no pixels to give.</exception>
    public void AddRange(params IImage[] images) {
      ArgumentNullException.ThrowIfNull(images);
      foreach (var image in images)
        this.Add(image);
    }

    /// <summary>
    /// Adds the images of a strip, side by side in <paramref name="image"/> at the list's
    /// <see cref="ImageSize"/>, and returns the index of the first.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The strip's width is not a multiple of the image width, its height is not the image height, or it has no pixels to give.
    /// </exception>
    public int AddStrip(IImage image) {
      ArgumentNullException.ThrowIfNull(image);
      var size = _owner.ImageSize;
      if (image.Width == 0 || image.Width % size.Width != 0)
        throw new ArgumentException("The strip's width must be a positive multiple of the image width.", nameof(image));
      if (image.Height != size.Height)
        throw new ArgumentException("The strip must be as high as the images.", nameof(image));

      var (width, _, pixels) = Pixels(image);
      var first = _owner.Count;
      var tile = new int[size.Width * size.Height];
      for (var left = 0; left < width; left += size.Width) {
        for (var y = 0; y < size.Height; ++y)
          Array.Copy(pixels, (y * width) + left, tile, y * size.Width, size.Width);

        _owner.Add(tile);
      }

      return first;
    }

    /// <summary>Removes every entry.</summary>
    public void Clear() => _owner.Clear();

    /// <summary>Not supported, as in Windows Forms: an entry is a copy and never the same image.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public bool Contains(IImage image) => throw new NotSupportedException("An image list holds copies; look entries up by key.");

    /// <summary>Not supported, as in Windows Forms: an entry is a copy and never the same image.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public int IndexOf(IImage image) => throw new NotSupportedException("An image list holds copies; look entries up by key.");

    /// <summary>Not supported, as in Windows Forms: an entry is a copy and never the same image.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Remove(IImage image) => throw new NotSupportedException("An image list holds copies; remove entries by index or key.");

    /// <summary>Whether an entry is stored under <paramref name="key"/>.</summary>
    public bool ContainsKey(string? key) => _owner.ContainsKey(key);

    /// <summary>The index of the entry stored under <paramref name="key"/>, or -1.</summary>
    public int IndexOfKey(string? key) => _owner.IndexOfKey(key);

    /// <summary>Removes entry <paramref name="index"/>; the ones after it move up.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No entry has that index.</exception>
    public void RemoveAt(int index) {
      this.Check(index);
      _owner.RemoveEntry(index);
    }

    /// <summary>Removes the entry stored under <paramref name="key"/>; an unknown key does nothing.</summary>
    public void RemoveByKey(string? key) {
      var index = _owner.IndexOfKey(key);
      if (index >= 0)
        _owner.RemoveEntry(index);
    }

    /// <summary>Names entry <paramref name="index"/>; see <see cref="ImageList.SetKeyName"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No entry has that index.</exception>
    public void SetKeyName(int index, string? name) => _owner.SetKeyName(index, name);

    /// <summary>A new image of every entry in turn; see <see cref="this[int]"/>.</summary>
    public IEnumerator<IImage> GetEnumerator() {
      for (var i = 0; i < _owner.Count; ++i)
        yield return _owner.Snapshot(i);
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

    private void Check(int index) {
      ArgumentOutOfRangeException.ThrowIfNegative(index);
      ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _owner.Count);
    }

    private static (int Width, int Height, int[] Pixels) Pixels(IImage image) {
      ArgumentNullException.ThrowIfNull(image);
      var pixels = new int[image.Width * image.Height];
      if (pixels.Length == 0 || !image.TryCopyPixels(pixels))
        throw new ArgumentException("The image has no pixels to copy into the list.", nameof(image));

      return (image.Width, image.Height, pixels);
    }
  }
}
