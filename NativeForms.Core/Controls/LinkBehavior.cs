namespace Hawkynt.NativeForms;

/// <summary>When a link caption is underlined.</summary>
public enum LinkBehavior {
  /// <summary>The platform's habit, which on every desktop is to underline links always.</summary>
  SystemDefault,

  /// <summary>Always underlined.</summary>
  AlwaysUnderline,

  /// <summary>Underlined only while the pointer rests on it.</summary>
  HoverUnderline,

  /// <summary>Never underlined; the colour alone marks the link.</summary>
  NeverUnderline,
}
