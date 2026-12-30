using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The provider side of UI Automation (<c>UIAutomationCore.h</c>, <c>UIAutomationCoreApi.h</c>,
/// <c>UIAutomationClient.h</c> of the Windows SDK): the identifiers a provider answers with and the
/// handful of <c>uiautomationcore.dll</c> and <c>oleaut32.dll</c> entry points it needs.
/// </summary>
internal static unsafe partial class NativeMethods {
  /// <summary><c>UiaRootObjectId</c>: the object id of a <c>WM_GETOBJECT</c> asking for a UIA provider.</summary>
  internal const int UiaRootObjectId = -25;

  /// <summary><c>UiaAppendRuntimeId</c>: first part of a fragment's runtime id, which UIA prefixes with the host's.</summary>
  internal const int UiaAppendRuntimeId = 3;

  /// <summary><c>UIA_E_ELEMENTNOTAVAILABLE</c>: the element is gone (its control changed or was disposed).</summary>
  internal const int UIA_E_ELEMENTNOTAVAILABLE = unchecked((int)0x80040201);

  /// <summary><c>ProviderOptions_ServerSideProvider</c>.</summary>
  internal const int ProviderOptions_ServerSideProvider = 2;

  /// <summary><c>ProviderOptions_OverrideProvider</c>: it goes before the providers a child window has itself.</summary>
  internal const int ProviderOptions_OverrideProvider = 8;

  internal static readonly Guid IID_IRawElementProviderSimple = new("d6dd68d1-86fd-4332-8666-9abedea2d24c");
  internal static readonly Guid IID_IRawElementProviderFragment = new("f7063da8-8359-439c-9297-bbc5299a7d87");
  internal static readonly Guid IID_IRawElementProviderFragmentRoot = new("620ce2a5-ab8f-40a9-86cb-de3c75599b58");
  internal static readonly Guid IID_IRawElementProviderHwndOverride = new("1d5df27c-8947-4425-b8d9-79787bb460b8");
  internal static readonly Guid IID_IInvokeProvider = new("54fcb24b-e18e-47a2-b4d3-eccbe77599a2");
  internal static readonly Guid IID_IToggleProvider = new("56d00bd0-c4f4-433c-a836-1a52a57e0892");
  internal static readonly Guid IID_IExpandCollapseProvider = new("d847d3a5-cab0-4a98-8c32-ecb45c59ad24");
  internal static readonly Guid IID_ISelectionItemProvider = new("2acad808-b2d4-452d-a407-91ff1ad167b2");
  internal static readonly Guid IID_IValueProvider = new("c7935180-6fb3-4201-b174-7df73adbf64a");

  // --- pattern ids ---
  internal const int UIA_InvokePatternId = 10000;
  internal const int UIA_ValuePatternId = 10002;
  internal const int UIA_ExpandCollapsePatternId = 10005;
  internal const int UIA_SelectionItemPatternId = 10010;
  internal const int UIA_TogglePatternId = 10015;

  // --- property ids ---
  internal const int UIA_ControlTypePropertyId = 30003;
  internal const int UIA_NamePropertyId = 30005;
  internal const int UIA_AccessKeyPropertyId = 30007;
  internal const int UIA_HasKeyboardFocusPropertyId = 30008;
  internal const int UIA_IsKeyboardFocusablePropertyId = 30009;
  internal const int UIA_IsEnabledPropertyId = 30010;
  internal const int UIA_HelpTextPropertyId = 30013;
  internal const int UIA_IsOffscreenPropertyId = 30022;
  internal const int UIA_ValueValuePropertyId = 30045;
  internal const int UIA_ValueIsReadOnlyPropertyId = 30046;
  internal const int UIA_ExpandCollapseExpandCollapseStatePropertyId = 30070;
  internal const int UIA_SelectionItemIsSelectedPropertyId = 30079;
  internal const int UIA_ToggleToggleStatePropertyId = 30086;

  // --- event ids ---
  internal const int UIA_AutomationFocusChangedEventId = 20005;
  internal const int UIA_SelectionItem_ElementAddedToSelectionEventId = 20010;
  internal const int UIA_SelectionItem_ElementRemovedFromSelectionEventId = 20011;
  internal const int UIA_SelectionItem_ElementSelectedEventId = 20012;
  internal const int UIA_Selection_InvalidatedEventId = 20013;

  /// <summary><c>StructureChangeType_ChildrenInvalidated</c>.</summary>
  internal const int StructureChangeType_ChildrenInvalidated = 2;

  /// <summary><c>VT_I4</c>, <c>VT_BSTR</c>, <c>VT_BOOL</c>, <c>VT_EMPTY</c>.</summary>
  internal const ushort VT_EMPTY = 0, VT_I4 = 3, VT_BSTR = 8, VT_BOOL = 11;

  /// <summary><c>UiaRect</c>: left, top, width and height in screen pixels.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct UiaRect {
    internal double left;
    internal double top;
    internal double width;
    internal double height;
  }

  /// <summary>Packs a provider into the reply to a <c>WM_GETOBJECT</c> for <see cref="UiaRootObjectId"/>; with no provider, tells UIA the window is going.</summary>
  [LibraryImport("uiautomationcore.dll")]
  internal static partial nint UiaReturnRawElementProvider(nint hwnd, nint wParam, nint lParam, nint provider);

  /// <summary>The default provider of a window, which supplies what a fragment root leaves out (bounds, process, parent).</summary>
  [LibraryImport("uiautomationcore.dll")]
  internal static partial int UiaHostProviderFromHwnd(nint hwnd, out nint provider);

  /// <summary>Whether any client listens for events, so nothing is raised into the void.</summary>
  [LibraryImport("uiautomationcore.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool UiaClientsAreListening();

  [LibraryImport("uiautomationcore.dll")]
  internal static partial int UiaRaiseAutomationEvent(nint provider, int eventId);

  /// <summary><c>NotificationKind_Other</c> and the <c>NotificationProcessing</c> values a live region uses.</summary>
  internal const int NotificationKind_Other = 4, NotificationProcessing_ImportantMostRecent = 1, NotificationProcessing_MostRecent = 3;

  /// <summary>Raises a notification a screen reader speaks (Windows 10 1709 and later).</summary>
  [LibraryImport("uiautomationcore.dll")]
  internal static partial int UiaRaiseNotificationEvent(nint provider, int notificationKind, int notificationProcessing, nint displayString, nint activityId);

  /// <summary>The two <c>VARIANT</c>s are passed by value, which on x64 means by reference to a copy.</summary>
  [LibraryImport("uiautomationcore.dll")]
  internal static partial int UiaRaiseAutomationPropertyChangedEvent(nint provider, int propertyId, VARIANT* oldValue, VARIANT* newValue);

  [LibraryImport("uiautomationcore.dll")]
  internal static partial int UiaRaiseStructureChangedEvent(nint provider, int structureChangeType, int* runtimeId, int runtimeIdLength);

  /// <summary>Raises a WinEvent (<c>EVENT_SYSTEM_*</c>, <c>EVENT_OBJECT_*</c>) for an object of a window, which MSAA clients and UIA's MSAA proxy hear.</summary>
  [LibraryImport("user32.dll")]
  internal static partial void NotifyWinEvent(uint winEvent, nint hwnd, int idObject, int idChild);

  /// <summary>Tells UIA a provider is gone, so clients holding it get <see cref="UIA_E_ELEMENTNOTAVAILABLE"/>.</summary>
  [LibraryImport("uiautomationcore.dll")]
  internal static partial int UiaDisconnectProvider(nint provider);

  [LibraryImport("oleaut32.dll")]
  internal static partial nint SysAllocStringLen(char* text, uint length);

  [LibraryImport("oleaut32.dll")]
  internal static partial void SysFreeString(nint bstr);

  [LibraryImport("oleaut32.dll")]
  internal static partial nint SafeArrayCreateVector(ushort vt, int lowerBound, uint count);

  [LibraryImport("oleaut32.dll")]
  internal static partial int SafeArrayAccessData(nint array, out void* data);

  [LibraryImport("oleaut32.dll")]
  internal static partial int SafeArrayUnaccessData(nint array);

  /// <summary>A <c>BSTR</c> copy of <paramref name="text"/>, owned by whoever receives it.</summary>
  internal static nint AllocBstr(string text) {
    fixed (char* chars = text)
      return SysAllocStringLen(chars, (uint)text.Length);
  }
}
