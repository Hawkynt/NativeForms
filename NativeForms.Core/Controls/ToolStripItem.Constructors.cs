using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

public abstract partial class ToolStripItem {
  /// <summary>Creates an empty item.</summary>
  protected ToolStripItem() { }

  /// <summary>Creates an item with a caption, an icon and a <see cref="Click"/> handler, as Windows Forms does.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="Click"/>; <see langword="null"/> for none.</param>
  protected ToolStripItem(string? text, IImage? image, EventHandler? onClick) => this.InitializeFrom(text, image, onClick, null);

  /// <summary>Creates an item with a caption, an icon, a <see cref="Click"/> handler and a <see cref="Name"/>.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="Click"/>; <see langword="null"/> for none.</param>
  /// <param name="name">The item's <see cref="Name"/>; <see langword="null"/> for none.</param>
  protected ToolStripItem(string? text, IImage? image, EventHandler? onClick, string? name) => this.InitializeFrom(text, image, onClick, name);

  /// <summary>Applies the settings the Windows Forms constructors take; a <see langword="null"/> one stays unset.</summary>
  private protected void InitializeFrom(string? text, IImage? image, EventHandler? onClick, string? name) {
    if (text is not null)
      this.Text = text;
    if (image is not null)
      this.Image = image;
    if (onClick is not null)
      this.Click += onClick;
    if (name is not null)
      this.Name = name;
  }
}
