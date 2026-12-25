namespace Hawkynt.NativeForms;

/// <summary>What a strip item shows of itself.</summary>
public enum ToolStripItemDisplayStyle {
  /// <summary>Neither its image nor its text: an empty slot of the item's size.</summary>
  None = 0,

  /// <summary>Only its text.</summary>
  Text = 1,

  /// <summary>Only its image; with <see cref="ToolStripItem.AutoToolTip"/> the text becomes the tooltip.</summary>
  Image = 2,

  /// <summary>Its image and its text, placed by <see cref="ToolStripItem.TextImageRelation"/>.</summary>
  ImageAndText = 3,
}
