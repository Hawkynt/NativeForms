namespace Hawkynt.NativeForms.Backends;

/// <summary>
/// The peer of a platform button. The core tells it when to click for Space: after the form has previewed the release and
/// before the button's <see cref="Control.KeyUp"/>, the order of Windows Forms.
/// </summary>
internal interface ISpaceClickPeer {
  /// <summary>Clicks the widget if Space went down on it; the backend must not click for the same release again.</summary>
  void ClickOnSpaceRelease();
}
