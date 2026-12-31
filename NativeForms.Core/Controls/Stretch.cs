namespace Hawkynt.NativeForms;

/// <summary>How a <see cref="Viewbox"/> scales its content to fit its own bounds.</summary>
public enum Stretch {
  /// <summary>The content keeps its natural size.</summary>
  None,

  /// <summary>The content stretches independently along each axis to fill the container; aspect ratio is not preserved.</summary>
  Fill,

  /// <summary>The content scales uniformly to fit entirely inside the container while preserving its aspect ratio.</summary>
  Uniform,

  /// <summary>The content scales uniformly to fill the container while preserving its aspect ratio, clipping any overflow.</summary>
  UniformToFill,
}
