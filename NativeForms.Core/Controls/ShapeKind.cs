namespace Hawkynt.NativeForms;

/// <summary>What a <see cref="ShapeBox"/> shows.</summary>
public enum ShapeKind {
  /// <summary>A rectangle, with round corners where it has radii. The default.</summary>
  Rectangle,

  /// <summary>An ellipse.</summary>
  Ellipse,

  /// <summary>The path in <see cref="ShapeBox.Data"/>.</summary>
  Path,
}

/// <summary>The ends of an open line of a <see cref="ShapeBox"/>.</summary>
public enum StrokeCap {
  /// <summary>It ends at its last point. The default.</summary>
  Flat,

  /// <summary>It goes on by half its thickness.</summary>
  Square,

  /// <summary>Half a circle.</summary>
  Round,

  /// <summary>A tip as long as half its thickness.</summary>
  Triangle,
}

/// <summary>The corners of an outline of a <see cref="ShapeBox"/>.</summary>
public enum StrokeJoin {
  /// <summary>A tip, which is cut off where it is further out than five times the thickness. The default.</summary>
  Miter,

  /// <summary>Cut off.</summary>
  Bevel,

  /// <summary>Round.</summary>
  Round,
}
