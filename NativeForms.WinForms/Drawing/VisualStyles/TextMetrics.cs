namespace Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

/// <summary>
/// WinForms' <c>System.Windows.Forms.VisualStyles.TextMetrics</c>: the measurements of a font, as
/// <see cref="VisualStyleRenderer.GetTextMetrics"/> answers them from the font the backend measures.
/// </summary>
public struct TextMetrics {
  /// <summary>The height of a line.</summary>
  public int Height { get; set; }

  /// <summary>The height above the baseline.</summary>
  public int Ascent { get; set; }

  /// <summary>The depth below the baseline.</summary>
  public int Descent { get; set; }

  /// <summary>The leading inside <see cref="Height"/>.</summary>
  public int InternalLeading { get; set; }

  /// <summary>The leading the font suggests between lines.</summary>
  public int ExternalLeading { get; set; }

  /// <summary>The width of an average character.</summary>
  public int AverageCharWidth { get; set; }

  /// <summary>The width of the widest character.</summary>
  public int MaxCharWidth { get; set; }

  /// <summary>The weight: 400 regular, 700 bold.</summary>
  public int Weight { get; set; }

  /// <summary>The extra width of a synthesized style.</summary>
  public int Overhang { get; set; }

  /// <summary>The horizontal resolution the font was designed for.</summary>
  public int DigitizedAspectX { get; set; }

  /// <summary>The vertical resolution the font was designed for.</summary>
  public int DigitizedAspectY { get; set; }

  /// <summary>The first character the font defines.</summary>
  public char FirstChar { get; set; }

  /// <summary>The last character the font defines.</summary>
  public char LastChar { get; set; }

  /// <summary>The character drawn for one the font lacks.</summary>
  public char DefaultChar { get; set; }

  /// <summary>The character that breaks words.</summary>
  public char BreakChar { get; set; }

  /// <summary>Whether the font is italic.</summary>
  public bool Italic { get; set; }

  /// <summary>Whether the font is underlined.</summary>
  public bool Underlined { get; set; }

  /// <summary>Whether the font is struck out.</summary>
  public bool StruckOut { get; set; }

  /// <summary>The pitch and family bits.</summary>
  public TextMetricsPitchAndFamilyValues PitchAndFamily { get; set; }

  /// <summary>The character set.</summary>
  public TextMetricsCharacterSet CharSet { get; set; }
}
