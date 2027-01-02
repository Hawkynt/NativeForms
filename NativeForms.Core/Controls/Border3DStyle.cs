namespace Hawkynt.NativeForms;

/// <summary>How an edge is drawn: flat, or as one of the classic raised, sunken, etched and bumped
/// bevels, built from the theme's border colour and its field background as the lit side.</summary>
public enum Border3DStyle {
  /// <summary>As <see cref="Flat"/>: the edge sits on the outside of the item rather than inside.</summary>
  Adjust,

  /// <summary>A raised outer and a sunken inner edge.</summary>
  Bump,

  /// <summary>A sunken outer and a raised inner edge.</summary>
  Etched,

  /// <summary>One line in the border colour.</summary>
  Flat,

  /// <summary>Raised: lit top and left, shaded bottom and right.</summary>
  Raised,

  /// <summary>As <see cref="Raised"/>, drawn one line wide.</summary>
  RaisedInner,

  /// <summary>As <see cref="Raised"/>, drawn one line wide.</summary>
  RaisedOuter,

  /// <summary>Sunken: shaded top and left, lit bottom and right.</summary>
  Sunken,

  /// <summary>As <see cref="Sunken"/>, drawn one line wide.</summary>
  SunkenInner,

  /// <summary>As <see cref="Sunken"/>, drawn one line wide.</summary>
  SunkenOuter,
}
