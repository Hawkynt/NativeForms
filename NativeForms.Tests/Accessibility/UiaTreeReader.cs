using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Demo;

namespace Hawkynt.NativeForms.Tests.Accessibility;

/// <summary>
/// Reads a window's accessibility tree through UI Automation's client API, as Narrator and NVDA do:
/// <c>IUIAutomation::ElementFromHandle</c> and the control-view tree walker.
/// </summary>
/// <remarks>
/// The COM calls go through the interfaces' vtables with function pointers (slot numbers from
/// <c>UIAutomationClient.idl</c>), the same way the toolkit's own Win32 code talks to COM, so nothing is
/// marshalled by reflection. Call it from an MTA thread other than the form's while the form's message
/// loop runs: UI Automation sends <c>WM_GETOBJECT</c> to the window and needs that loop to answer.
/// </remarks>
internal static unsafe partial class UiaTreeReader {
  private static readonly Guid _clsidCuiAutomation = new("ff48dba4-60ef-4201-aa87-54103eef594e");
  private static readonly Guid _iidIuiAutomation = new("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee");

  // IUIAutomation
  private const int ElementFromHandleSlot = 6;
  private const int ControlViewWalkerSlot = 14;

  // IUIAutomationTreeWalker
  private const int GetFirstChildSlot = 4;
  private const int GetNextSiblingSlot = 6;

  // IUIAutomationElement
  private const int GetCurrentPropertyValueSlot = 10;
  private const int CurrentControlTypeSlot = 21;
  private const int CurrentNameSlot = 23;
  private const int CurrentIsKeyboardFocusableSlot = 27;
  private const int CurrentIsEnabledSlot = 28;
  private const int CurrentIsOffscreenSlot = 38;

  // A pattern's property reads as its default value (ToggleState_Indeterminate for a toggle) on an
  // element that does not support the pattern, so each is read only when its pattern is there.
  private const int IsTogglePatternAvailableProperty = 30041;
  private const int IsExpandCollapsePatternAvailableProperty = 30028;
  private const int IsSelectionItemPatternAvailableProperty = 30036;
  private const int ToggleStateProperty = 30086;
  private const int ExpandCollapseStateProperty = 30070;
  private const int SelectionItemIsSelectedProperty = 30079;

  private const int TitleBarControlType = 50037;
  private const int MaxNodes = 20000;

  /// <summary>Reads the tree under the window <paramref name="hwnd"/>, the window itself as the root.</summary>
  public static AccessibleNode? ReadWindow(nint hwnd) {
    var initialized = CoInitializeEx(0, 0 /* COINIT_MULTITHREADED */);
    try {
      var clsid = _clsidCuiAutomation;
      var iid = _iidIuiAutomation;
      var hr = CoCreateInstance(&clsid, 0, 1 /* CLSCTX_INPROC_SERVER */, &iid, out var automation);
      if (hr < 0 || automation == 0)
        throw new InvalidOperationException($"CoCreateInstance(CUIAutomation) failed: 0x{hr:X8}");

      nint walker = 0, root = 0;
      try {
        Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(automation, ControlViewWalkerSlot))(automation, &walker), "ControlViewWalker");
        Check(((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Slot(automation, ElementFromHandleSlot))(automation, hwnd, &root), "ElementFromHandle");
        var budget = MaxNodes;
        return Read(walker, root, ref budget);
      } finally {
        Release(root);
        Release(walker);
        Release(automation);
      }
    } finally {
      if (initialized >= 0)
        CoUninitialize();
    }
  }

  private static AccessibleNode Read(nint walker, nint element, ref int budget) {
    var controlType = 0;
    ((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(element, CurrentControlTypeSlot))(element, &controlType);

    nint bstr = 0;
    ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(element, CurrentNameSlot))(element, &bstr);
    var name = bstr == 0 ? null : Marshal.PtrToStringBSTR(bstr);
    if (bstr != 0)
      SysFreeString(bstr);

    var states = new List<string>();
    var enabled = 1;
    ((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(element, CurrentIsEnabledSlot))(element, &enabled);
    if (enabled == 0)
      states.Add("disabled");

    switch (IntProperty(element, IsTogglePatternAvailableProperty) is 1 ? IntProperty(element, ToggleStateProperty) : null) {
      case 1:
        states.Add("checked");
        break;
      case 2:
        states.Add("mixed");
        break;
    }

    switch (IntProperty(element, IsExpandCollapsePatternAvailableProperty) is 1 ? IntProperty(element, ExpandCollapseStateProperty) : null) {
      case 0:
        states.Add("collapsed");
        break;
      case 1:
      case 2:
        states.Add("expanded");
        break;
    }

    var focusable = 0;
    ((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(element, CurrentIsKeyboardFocusableSlot))(element, &focusable);
    if (focusable != 0)
      states.Add("focusable");

    if (IntProperty(element, IsSelectionItemPatternAvailableProperty) is 1 && IntProperty(element, SelectionItemIsSelectedProperty) is 1)
      states.Add("selected");

    var children = new List<AccessibleNode>();
    nint child = 0;
    ((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Slot(walker, GetFirstChildSlot))(walker, element, &child);
    while (child != 0 && --budget > 0) {
      var childType = 0;
      ((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(child, CurrentControlTypeSlot))(child, &childType);

      // The caption bar and its buttons are the system's, not the form's; an element scrolled or paged
      // out of view is left out, as the other readers leave it out.
      var offscreen = 0;
      ((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(child, CurrentIsOffscreenSlot))(child, &offscreen);
      if (childType != TitleBarControlType && offscreen == 0)
        children.Add(Read(walker, child, ref budget));

      nint next = 0;
      ((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Slot(walker, GetNextSiblingSlot))(walker, child, &next);
      Release(child);
      child = next;
    }

    Release(child);
    return new(ControlTypeName(controlType), string.IsNullOrEmpty(name) ? null : name, states, children);
  }

  /// <summary>An <c>VT_I4</c> or <c>VT_BOOL</c> property as an integer, or null when the element does not support it.</summary>
  private static int? IntProperty(nint element, int property) {
    var variant = stackalloc byte[24];
    new Span<byte>(variant, 24).Clear();
    if (((delegate* unmanaged[Stdcall]<nint, int, byte*, int>)Slot(element, GetCurrentPropertyValueSlot))(element, property, variant) < 0)
      return null;

    try {
      var type = *(ushort*)variant;
      return type switch {
        3 /* VT_I4 */ => *(int*)(variant + 8),
        11 /* VT_BOOL */ => *(short*)(variant + 8) != 0 ? 1 : 0,
        _ => null,
      };
    } finally {
      VariantClear(variant);
    }
  }

  /// <summary>The programmatic name of a <c>UIA_*ControlTypeId</c>.</summary>
  private static string ControlTypeName(int id)
      => (id - 50000) switch {
        0 => "Button",
        1 => "Calendar",
        2 => "CheckBox",
        3 => "ComboBox",
        4 => "Edit",
        5 => "Hyperlink",
        6 => "Image",
        7 => "ListItem",
        8 => "List",
        9 => "Menu",
        10 => "MenuBar",
        11 => "MenuItem",
        12 => "ProgressBar",
        13 => "RadioButton",
        14 => "ScrollBar",
        15 => "Slider",
        16 => "Spinner",
        17 => "StatusBar",
        18 => "Tab",
        19 => "TabItem",
        20 => "Text",
        21 => "ToolBar",
        22 => "ToolTip",
        23 => "Tree",
        24 => "TreeItem",
        25 => "Custom",
        26 => "Group",
        27 => "Thumb",
        28 => "DataGrid",
        29 => "DataItem",
        30 => "Document",
        31 => "SplitButton",
        32 => "Window",
        33 => "Pane",
        34 => "Header",
        35 => "HeaderItem",
        36 => "Table",
        37 => "TitleBar",
        38 => "Separator",
        39 => "SemanticZoom",
        40 => "AppBar",
        _ => "ControlType" + id,
      };

  private static nint Slot(nint instance, int slot) => (*(nint**)instance)[slot];

  private static void Release(nint instance) {
    if (instance != 0)
      ((delegate* unmanaged[Stdcall]<nint, uint>)Slot(instance, 2))(instance);
  }

  private static void Check(int hr, string what) {
    if (hr < 0)
      throw new InvalidOperationException($"{what} failed: 0x{hr:X8}");
  }

  [LibraryImport("ole32.dll")]
  private static partial int CoInitializeEx(nint reserved, uint coInit);

  [LibraryImport("ole32.dll")]
  private static partial void CoUninitialize();

  [LibraryImport("ole32.dll")]
  private static partial int CoCreateInstance(Guid* clsid, nint outer, uint context, Guid* iid, out nint instance);

  [LibraryImport("oleaut32.dll")]
  private static partial void SysFreeString(nint bstr);

  [LibraryImport("oleaut32.dll")]
  private static partial int VariantClear(byte* variant);
}
