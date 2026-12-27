namespace Hawkynt.NativeForms;

/// <summary>
/// A control or item whose text is a live region: assistive technology announces its new text when it
/// changes, as <see cref="LiveSetting"/> says. Matches <c>System.Windows.Forms.Automation.IAutomationLiveRegion</c>;
/// <see cref="Label"/> and <see cref="ToolStripStatusLabel"/> implement it, and
/// <see cref="AccessibleObject.RaiseLiveRegionChanged"/> announces a control's current text on request.
/// </summary>
public interface IAutomationLiveRegion {
  /// <summary>Whether and how changes are announced.</summary>
  AutomationLiveSetting LiveSetting { get; set; }
}
