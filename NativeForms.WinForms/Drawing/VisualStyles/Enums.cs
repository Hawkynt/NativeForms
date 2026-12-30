namespace Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.BooleanProperty</c>: a yes-or-no property of a visual-style element (<see cref="VisualStyleRenderer.GetBoolean"/>).</summary>
public enum BooleanProperty {
  Transparent = 2201,
  AutoSize = 2202,
  BorderOnly = 2203,
  Composited = 2204,
  BackgroundFill = 2205,
  GlyphTransparent = 2206,
  GlyphOnly = 2207,
  AlwaysShowSizingBar = 2208,
  MirrorImage = 2209,
  UniformSizing = 2210,
  IntegralSizing = 2211,
  SourceGrow = 2212,
  SourceShrink = 2213,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.ColorProperty</c>: a colour of a visual-style element (<see cref="VisualStyleRenderer.GetColor"/>), answered from the theme.</summary>
public enum ColorProperty {
  BorderColor = 3801,
  FillColor = 3802,
  TextColor = 3803,
  EdgeLightColor = 3804,
  EdgeHighlightColor = 3805,
  EdgeShadowColor = 3806,
  EdgeDarkShadowColor = 3807,
  EdgeFillColor = 3808,
  TransparentColor = 3809,
  GradientColor1 = 3810,
  GradientColor2 = 3811,
  GradientColor3 = 3812,
  GradientColor4 = 3813,
  GradientColor5 = 3814,
  ShadowColor = 3815,
  GlowColor = 3816,
  TextBorderColor = 3817,
  TextShadowColor = 3818,
  GlyphTextColor = 3819,
  GlyphTransparentColor = 3820,
  FillColorHint = 3821,
  BorderColorHint = 3822,
  AccentColorHint = 3823,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.EnumProperty</c>: an enumerated property of a visual-style element (<see cref="VisualStyleRenderer.GetEnumValue"/>).</summary>
public enum EnumProperty {
  BackgroundType = 4001,
  BorderType = 4002,
  FillType = 4003,
  SizingType = 4004,
  HorizontalAlignment = 4005,
  ContentAlignment = 4006,
  VerticalAlignment = 4007,
  OffsetType = 4008,
  IconEffect = 4009,
  TextShadowType = 4010,
  ImageLayout = 4011,
  GlyphType = 4012,
  ImageSelectType = 4013,
  GlyphFontSizingType = 4014,
  TrueSizeScalingType = 4015,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.FilenameProperty</c>: an image file of a visual-style element (<see cref="VisualStyleRenderer.GetFilename"/>).</summary>
public enum FilenameProperty {
  ImageFile = 3001,
  ImageFile1 = 3002,
  ImageFile2 = 3003,
  ImageFile3 = 3004,
  ImageFile4 = 3005,
  ImageFile5 = 3006,
  StockImageFile = 3007,
  GlyphImageFile = 3008,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.FontProperty</c>: a font of a visual-style element (<see cref="VisualStyleRenderer.GetFont"/>).</summary>
public enum FontProperty {
  TextFont = 210,
  GlyphFont = 2601,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.IntegerProperty</c>: a number of a visual-style element (<see cref="VisualStyleRenderer.GetInteger"/>).</summary>
public enum IntegerProperty {
  ImageCount = 2401,
  AlphaLevel = 2402,
  BorderSize = 2403,
  RoundCornerWidth = 2404,
  RoundCornerHeight = 2405,
  GradientRatio1 = 2406,
  GradientRatio2 = 2407,
  GradientRatio3 = 2408,
  GradientRatio4 = 2409,
  GradientRatio5 = 2410,
  ProgressChunkSize = 2411,
  ProgressSpaceSize = 2412,
  Saturation = 2413,
  TextBorderSize = 2414,
  AlphaThreshold = 2415,
  Width = 2416,
  Height = 2417,
  GlyphIndex = 2418,
  TrueSizeStretchMark = 2419,
  MinDpi1 = 2420,
  MinDpi2 = 2421,
  MinDpi3 = 2422,
  MinDpi4 = 2423,
  MinDpi5 = 2424,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.MarginProperty</c>: the margins of a visual-style element (<see cref="VisualStyleRenderer.GetMargins"/>).</summary>
public enum MarginProperty {
  SizingMargins = 3601,
  ContentMargins = 3602,
  CaptionMargins = 3603,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.PointProperty</c>: a point of a visual-style element (<see cref="VisualStyleRenderer.GetPoint"/>).</summary>
public enum PointProperty {
  Offset = 3401,
  TextShadowOffset = 3402,
  MinSize = 3403,
  MinSize1 = 3404,
  MinSize2 = 3405,
  MinSize3 = 3406,
  MinSize4 = 3407,
  MinSize5 = 3408,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.StringProperty</c>: a text of a visual-style element (<see cref="VisualStyleRenderer.GetString"/>).</summary>
public enum StringProperty {
  Text = 3201,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.BackgroundType</c>: how an element's background is drawn.</summary>
public enum BackgroundType {
  ImageFile = 0,
  BorderFill = 1,
  None = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.BorderType</c>: the shape of an element's border.</summary>
public enum BorderType {
  Rectangle = 0,
  RoundedRectangle = 1,
  Ellipse = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.ContentAlignment</c>: where an element puts its content.</summary>
public enum ContentAlignment {
  Left = 0,
  Center = 1,
  Right = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.EdgeEffects</c>: extra effects of <see cref="VisualStyleRenderer.DrawEdge"/>.</summary>
[Flags]
public enum EdgeEffects {
  None = 0,
  FillInterior = 2048,
  Flat = 16384,
  Soft = 4096,
  Mono = 32768,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.Edges</c>: the sides <see cref="VisualStyleRenderer.DrawEdge"/> draws.</summary>
[Flags]
public enum Edges {
  Left = 1,
  Top = 2,
  Right = 4,
  Bottom = 8,
  Diagonal = 16,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.EdgeStyle</c>: the look of an edge <see cref="VisualStyleRenderer.DrawEdge"/> draws.</summary>
public enum EdgeStyle {
  Raised = 5,
  Sunken = 10,
  Etched = 6,
  Bump = 9,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.FillType</c>: how an element is filled.</summary>
public enum FillType {
  Solid = 0,
  VerticalGradient = 1,
  HorizontalGradient = 2,
  RadialGradient = 3,
  TileImage = 4,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.GlyphFontSizingType</c>: how a glyph font is sized.</summary>
public enum GlyphFontSizingType {
  None = 0,
  Size = 1,
  Dpi = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.GlyphType</c>: what an element's glyph is.</summary>
public enum GlyphType {
  None = 0,
  ImageGlyph = 1,
  FontGlyph = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.HitTestCode</c>: where a point lies on an element (<see cref="VisualStyleRenderer.HitTestBackground(Graphics, System.Drawing.Rectangle, System.Drawing.Point, HitTestOptions)"/>).</summary>
public enum HitTestCode {
  Nowhere = 0,
  Client = 1,
  Left = 10,
  Right = 11,
  Top = 12,
  Bottom = 15,
  TopLeft = 13,
  TopRight = 14,
  BottomLeft = 16,
  BottomRight = 17,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.HitTestOptions</c>: what a hit test tells apart.</summary>
[Flags]
public enum HitTestOptions {
  BackgroundSegment = 0,
  FixedBorder = 2,
  Caption = 4,
  ResizingBorderLeft = 16,
  ResizingBorderTop = 32,
  ResizingBorderRight = 64,
  ResizingBorderBottom = 128,
  ResizingBorder = 240,
  SizingTemplate = 256,
  SystemSizingMargins = 512,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.HorizontalAlign</c>: an element's horizontal alignment.</summary>
public enum HorizontalAlign {
  Left = 0,
  Center = 1,
  Right = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.IconEffect</c>: the effect drawn on an element's icon.</summary>
public enum IconEffect {
  None = 0,
  Glow = 1,
  Shadow = 2,
  Pulse = 3,
  Alpha = 4,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.ImageOrientation</c>: how the images of an element are laid out.</summary>
public enum ImageOrientation {
  Vertical = 0,
  Horizontal = 1,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.ImageSelectType</c>: how an element picks its image.</summary>
public enum ImageSelectType {
  None = 0,
  Size = 1,
  Dpi = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.OffsetType</c>: what an element's offset is measured from.</summary>
public enum OffsetType {
  TopLeft = 0,
  TopRight = 1,
  TopMiddle = 2,
  BottomLeft = 3,
  BottomRight = 4,
  BottomMiddle = 5,
  MiddleLeft = 6,
  MiddleRight = 7,
  LeftOfCaption = 8,
  RightOfCaption = 9,
  LeftOfLastButton = 10,
  RightOfLastButton = 11,
  AboveLastButton = 12,
  BelowLastButton = 13,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.SizingType</c>: how an element's image is sized to its bounds.</summary>
public enum SizingType {
  FixedSize = 0,
  Stretch = 1,
  Tile = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.TextShadowType</c>: the shadow under an element's text.</summary>
public enum TextShadowType {
  None = 0,
  Single = 1,
  Continuous = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.ThemeSizeType</c>: which size <see cref="VisualStyleRenderer.GetPartSize(Graphics, ThemeSizeType)"/> answers.</summary>
public enum ThemeSizeType {
  Minimum = 0,
  True = 1,
  Draw = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.TrueSizeScalingType</c>: how an element at its true size scales.</summary>
public enum TrueSizeScalingType {
  None = 0,
  Size = 1,
  Dpi = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.VerticalAlignment</c>: an element's vertical alignment.</summary>
public enum VerticalAlignment {
  Top = 0,
  Center = 1,
  Bottom = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.TextMetricsCharacterSet</c>: the character set of <see cref="TextMetrics"/>.</summary>
public enum TextMetricsCharacterSet {
  Ansi = 0,
  Baltic = 186,
  ChineseBig5 = 136,
  Default = 1,
  EastEurope = 238,
  Gb2312 = 134,
  Greek = 161,
  Hangul = 129,
  Mac = 77,
  Oem = 255,
  Russian = 204,
  ShiftJis = 128,
  Symbol = 2,
  Turkish = 162,
  Vietnamese = 163,
  Johab = 130,
  Arabic = 178,
  Hebrew = 177,
  Thai = 222,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.TextMetricsPitchAndFamilyValues</c>: the pitch and family bits of <see cref="TextMetrics"/>.</summary>
[Flags]
public enum TextMetricsPitchAndFamilyValues {
  FixedPitch = 1,
  Vector = 2,
  TrueType = 4,
  Device = 8,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.ToolBarState</c>: the state of a tool bar button element.</summary>
public enum ToolBarState {
  Normal = 1,
  Hot = 2,
  Pressed = 3,
  Disabled = 4,
  Checked = 5,
  HotChecked = 6,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.VisualStyleState</c>: where visual styles apply.</summary>
[Flags]
public enum VisualStyleState {
  NoneEnabled = 0,
  ClientAreaEnabled = 2,
  NonClientAreaEnabled = 1,
  ClientAndNonClientAreasEnabled = 3,
}
