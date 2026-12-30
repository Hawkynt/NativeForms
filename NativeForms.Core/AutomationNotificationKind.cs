namespace Hawkynt.NativeForms;

/// <summary>
/// What kind of change <see cref="AccessibleObject.RaiseAutomationNotification"/> announces, matching
/// <c>System.Windows.Forms.Automation.AutomationNotificationKind</c> (UI Automation's <c>NotificationKind</c>).
/// </summary>
public enum AutomationNotificationKind {
  /// <summary>Something was added.</summary>
  ItemAdded = 0,

  /// <summary>Something was removed.</summary>
  ItemRemoved = 1,

  /// <summary>An action finished.</summary>
  ActionCompleted = 2,

  /// <summary>An action was cancelled or failed.</summary>
  ActionAborted = 3,

  /// <summary>Anything else.</summary>
  Other = 4,
}
