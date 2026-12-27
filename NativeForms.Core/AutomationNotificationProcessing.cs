namespace Hawkynt.NativeForms;

/// <summary>
/// How a screen reader treats an announcement of <see cref="AccessibleObject.RaiseAutomationNotification"/>,
/// matching <c>System.Windows.Forms.Automation.AutomationNotificationProcessing</c> (UI Automation's
/// <c>NotificationProcessing</c>). The <c>Important…</c> ones interrupt what is being said; platforms without
/// a queue of announcements (ATK, macOS) read them as assertive and the others as polite.
/// </summary>
public enum AutomationNotificationProcessing {
  /// <summary>Important: say it at once, and keep every such announcement.</summary>
  ImportantAll = 0,

  /// <summary>Important: say it at once, dropping older ones of the same activity still waiting.</summary>
  ImportantMostRecent = 1,

  /// <summary>Say it when the screen reader is free, and keep every such announcement.</summary>
  All = 2,

  /// <summary>Say it when the screen reader is free, dropping older ones of the same activity still waiting.</summary>
  MostRecent = 3,

  /// <summary>Finish what is being said, then say only the latest announcement.</summary>
  CurrentThenMostRecent = 4,
}
