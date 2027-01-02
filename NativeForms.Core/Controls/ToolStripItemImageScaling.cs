namespace Hawkynt.NativeForms;

/// <summary>How a strip item sizes its image.</summary>
public enum ToolStripItemImageScaling {
  /// <summary>The image keeps its own pixel size.</summary>
  None = 0,

  /// <summary>The image is scaled to the hosting strip's <see cref="ToolStripBase.ImageScalingSize"/>.</summary>
  SizeToFit = 1,
}
