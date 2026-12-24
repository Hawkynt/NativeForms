namespace Hawkynt.NativeForms;

/// <summary>
/// How assistive technology announces a change of an element's text, matching
/// <c>System.Windows.Forms.Automation.AutomationLiveSetting</c>: a live region (UI Automation's
/// <c>LiveSetting</c>, ATK's politeness, an <c>NSAccessibility</c> announcement's priority).
/// </summary>
public enum AutomationLiveSetting {
  /// <summary>Changes are not announced.</summary>
  Off = 0,

  /// <summary>Changes are announced when the screen reader is done with what it is saying.</summary>
  Polite = 1,

  /// <summary>Changes are announced at once, interrupting what the screen reader is saying.</summary>
  Assertive = 2,
}
