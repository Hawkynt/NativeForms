using System.Drawing;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// A UI Automation provider for an owner-drawn control (PRD §8, #269): the control is a fragment root
/// whose fragments are the parts its <see cref="AccessibleObject"/> publishes — the rows and cells of a
/// grid, the nodes of a tree, the items of a list view — so a screen reader can walk into them, follow
/// the focus between them and read their state.
/// </summary>
/// <remarks>
/// <para>
/// Built without COM interop, like <see cref="Win32ComObject"/>: each element is a block of native memory
/// holding four vtable pointers (<c>IRawElementProviderSimple</c>, <c>IRawElementProviderFragment</c>,
/// <c>IRawElementProviderFragmentRoot</c>, <c>IRawElementProviderHwndOverride</c>), the <see cref="GCHandle"/> of its managed half and the
/// reference count. An interface pointer is the address of its vtable field, so a method finds the block
/// by subtracting that field's offset. Patterns (toggle, expand/collapse, selection item, invoke) are
/// separate one-interface objects built by <see cref="Win32ComObject"/>.
/// </para>
/// <para>
/// UI Automation calls a window's provider on the thread that owns the window, so the managed objects are
/// read on the UI thread. Elements are created when a client first asks for them and kept, one reference
/// owned here, until the control's content changes (<see cref="AccessibleEvent.Reorder"/>) or the canvas
/// goes; a client still holding one then gets <c>UIA_E_ELEMENTNOTAVAILABLE</c>. MSAA clients keep getting
/// the stock-control shadow of <see cref="Win32AccessibleShadow"/>.
/// </para>
/// <para>
/// UI Automation reads child windows from the topmost one down. Where a container stacks them in another order than they are
/// to be read in (<see cref="Win32SiblingOrder"/>, #1174), its root says so: <c>IRawElementProviderHwndOverride</c> answers with
/// an element for each child window, and navigating between those follows <see cref="Control.Controls"/>. Such an element
/// only has a place; all else comes from the window's own providers.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32UiaProvider {
  [StructLayout(LayoutKind.Sequential)]
  private partial struct Block {
    public void** Simple;
    public void** Fragment;
    public void** Root;
    public void** Override;
    public nint Handle;
    public int References;
  }

  private const int SimpleOffset = 0;
  private static readonly int FragmentOffset = sizeof(void*);
  private static readonly int RootOffset = 2 * sizeof(void*);
  private static readonly int OverrideOffset = 3 * sizeof(void*);

  private static readonly void** _simpleVtable = CreateSimpleVtable();
  private static readonly void** _fragmentVtable = CreateFragmentVtable();
  private static readonly void** _rootVtable = CreateRootVtable();
  private static readonly void** _overrideVtable = CreateOverrideVtable();

  private readonly nint _hwnd;
  private readonly Control _owner;
  private readonly bool _ordersOnly;
  private readonly Dictionary<AccessibleObject, Element> _elements = new(ReferenceEqualityComparer.Instance);
  private int _nextId;

  /// <summary>A provider for the canvas <paramref name="hwnd"/> showing <paramref name="owner"/>.</summary>
  /// <param name="hwnd">The window the provider answers for.</param>
  /// <param name="owner">The control that window shows.</param>
  /// <param name="ordersOnly">Whether it only says the order of the child windows, and the rest is left to Windows.</param>
  internal Win32UiaProvider(nint hwnd, Control owner, bool ordersOnly = false) {
    _hwnd = hwnd;
    _owner = owner;
    _ordersOnly = ordersOnly;
  }

  /// <summary>
  /// Whether the root says the order of its child windows. A control with parts of its own leaves them to Windows, topmost
  /// first: navigating from the root leads to the parts, and a window with a place no navigation reaches is not found at all.
  /// </summary>
  private bool OrdersWindows
      => _owner is { HasChildren: true, Peer: Win32ControlPeer { ReadsInOtherOrder: true } }
         && _owner.AccessibilityObject.Navigate(AccessibleNavigation.FirstChild) is null or { IsControlRoot: true };

  /// <summary>
  /// The next child window in reading order after the one at <paramref name="index"/>, or before it for a
  /// <paramref name="step"/> of -1; null when there is none or Windows reads them in the right order by itself.
  /// </summary>
  private Element? WindowFrom(int index, int step) {
    if (!this.OrdersWindows)
      return null;

    var children = _owner.Controls;
    for (var i = index + step; i >= 0 && i < children.Count; i += step)
      if (children[i].Peer is Win32ChildPeer { IsShown: true })
        return this.ElementOf(children[i].AccessibilityObject);

    return null;
  }

  /// <summary>The element that gives the child window <paramref name="hwnd"/> its place, or null to leave it to Windows.</summary>
  private Element? WindowOf(nint hwnd) {
    if (!this.OrdersWindows)
      return null;

    foreach (var child in _owner.Controls)
      if (child.Peer is Win32ChildPeer { IsShown: true } peer && peer.Handle == hwnd)
        return this.ElementOf(child.AccessibilityObject);

    return null;
  }

  /// <summary>The element of <paramref name="accessible"/>, created on first use; owned here.</summary>
  private Element ElementOf(AccessibleObject accessible) {
    if (!_elements.TryGetValue(accessible, out var element))
      _elements[accessible] = element = new(this, accessible, ++_nextId);

    return element;
  }

  private Element RootElement => this.ElementOf(_owner.AccessibilityObject);

  /// <summary>Answers <c>WM_GETOBJECT</c> for <see cref="NativeMethods.UiaRootObjectId"/>.</summary>
  internal nint Reply(nint wParam, nint lParam)
      => NativeMethods.UiaReturnRawElementProvider(_hwnd, wParam, lParam, this.RootElement.Native);

  /// <summary>Raises the UIA event matching <paramref name="kind"/> for <paramref name="accessible"/>.</summary>
  internal void Notify(AccessibleEvent kind, AccessibleObject accessible) {
    if (kind == AccessibleEvent.Reorder) {
      this.ReleaseParts();
      if (NativeMethods.UiaClientsAreListening())
        NativeMethods.UiaRaiseStructureChangedEvent(
            this.RootElement.Native, NativeMethods.StructureChangeType_ChildrenInvalidated, null, 0);

      return;
    }

    if (!NativeMethods.UiaClientsAreListening())
      return;

    var element = this.ElementOf(accessible);
    switch (kind) {
      case AccessibleEvent.Focus:
        NativeMethods.UiaRaiseAutomationEvent(element.Native, NativeMethods.UIA_AutomationFocusChangedEventId);
        break;

      case AccessibleEvent.Selection:
        NativeMethods.UiaRaiseAutomationEvent(element.Native, NativeMethods.UIA_SelectionItem_ElementSelectedEventId);
        RaiseChange(element, NativeMethods.UIA_SelectionItemIsSelectedPropertyId);
        break;

      case AccessibleEvent.StateChange:
        RaiseChange(element, NativeMethods.UIA_ToggleToggleStatePropertyId);
        RaiseChange(element, NativeMethods.UIA_ExpandCollapseExpandCollapseStatePropertyId);
        RaiseChange(element, NativeMethods.UIA_SelectionItemIsSelectedPropertyId);
        break;

      case AccessibleEvent.NameChange:
        RaiseChange(element, NativeMethods.UIA_NamePropertyId);
        break;

      case AccessibleEvent.SelectionAdd or AccessibleEvent.SelectionRemove:
        NativeMethods.UiaRaiseAutomationEvent(element.Native, kind == AccessibleEvent.SelectionAdd
            ? NativeMethods.UIA_SelectionItem_ElementAddedToSelectionEventId
            : NativeMethods.UIA_SelectionItem_ElementRemovedFromSelectionEventId);
        RaiseChange(element, NativeMethods.UIA_SelectionItemIsSelectedPropertyId);
        break;

      case AccessibleEvent.SelectionWithin:
        NativeMethods.UiaRaiseAutomationEvent(element.Native, NativeMethods.UIA_Selection_InvalidatedEventId);
        break;

      case AccessibleEvent.DescriptionChange or AccessibleEvent.HelpChange:
        RaiseChange(element, NativeMethods.UIA_HelpTextPropertyId);
        break;

      case AccessibleEvent.ValueChange:
        RaiseChange(element, NativeMethods.UIA_ValueValuePropertyId);
        break;

      case AccessibleEvent.AcceleratorChange:
        RaiseChange(element, NativeMethods.UIA_AccessKeyPropertyId);
        break;
    }
  }

  /// <summary>Whether <see cref="Notify"/> raises <paramref name="kind"/> as UI Automation's own event; the others go out as WinEvents.</summary>
  internal static bool RaisesAsUia(AccessibleEvent kind) => kind is AccessibleEvent.Reorder or AccessibleEvent.Focus or AccessibleEvent.Selection
      or AccessibleEvent.StateChange or AccessibleEvent.NameChange or AccessibleEvent.SelectionAdd or AccessibleEvent.SelectionRemove
      or AccessibleEvent.SelectionWithin or AccessibleEvent.DescriptionChange or AccessibleEvent.HelpChange or AccessibleEvent.ValueChange
      or AccessibleEvent.AcceleratorChange;

  /// <summary>
  /// Announces <paramref name="text"/> as the new content of a live region on the control: a UIA
  /// notification (Windows 10 1709 and later; earlier systems have none to raise).
  /// </summary>
  internal void Announce(string text, AutomationLiveSetting setting)
      => this.Announce(this.RootElement, text, NativeMethods.NotificationKind_Other,
          setting == AutomationLiveSetting.Assertive ? NativeMethods.NotificationProcessing_ImportantMostRecent : NativeMethods.NotificationProcessing_MostRecent);

  /// <summary>
  /// Raises <see cref="AccessibleObject.RaiseAutomationNotification"/> for <paramref name="accessible"/> as the UIA
  /// notification it is (the enums carry UIA's own numbers); false when nobody listens or the system has none.
  /// </summary>
  internal bool Announce(AccessibleObject accessible, string text, AutomationNotificationKind kind, AutomationNotificationProcessing processing)
      => this.Announce(this.ElementOf(accessible), text, (int)kind, (int)processing);

  private bool Announce(Element element, string text, int kind, int processing) {
    if (!NativeMethods.UiaClientsAreListening())
      return false;

    return RaiseNotification(element.Native, text, kind, processing);
  }

  /// <summary>Raises a UIA notification from <paramref name="provider"/> (Windows 10 1709 and later; earlier systems have none to raise).</summary>
  internal static bool RaiseNotification(nint provider, string text, int kind, int processing) {
    var display = NativeMethods.AllocBstr(text);
    var activity = NativeMethods.AllocBstr("Hawkynt.NativeForms.LiveRegion");
    try {
      return NativeMethods.UiaRaiseNotificationEvent(provider, kind, processing, display, activity) >= 0;
    } catch (EntryPointNotFoundException) {
      return false;
    } finally {
      NativeMethods.SysFreeString(display);
      NativeMethods.SysFreeString(activity);
    }
  }

  private static void RaiseChange(Element element, int property) {
    NativeMethods.VARIANT before = default, after = default;
    if (!element.Fill(property, &after))
      return;

    NativeMethods.UiaRaiseAutomationPropertyChangedEvent(element.Native, property, &before, &after);
    if (after.vt == NativeMethods.VT_BSTR)
      NativeMethods.SysFreeString((nint)after.value);
  }

  /// <summary>Drops every element but the root: the control's parts changed.</summary>
  private void ReleaseParts() {
    var root = _owner.HasAccessibilityObject ? _owner.AccessibilityObject : null;
    foreach (var (accessible, element) in _elements.ToArray())
      if (!ReferenceEquals(accessible, root)) {
        _elements.Remove(accessible);
        element.Disconnect();
      }
  }

  /// <summary>Lets go of the child window of <paramref name="child"/>, which leaves the container.</summary>
  internal void Forget(Control? child) {
    if (child is { HasAccessibilityObject: true } && _elements.Remove(child.AccessibilityObject, out var element))
      element.Disconnect();
  }

  /// <summary>Drops every element, the root included: the canvas is going.</summary>
  internal void Dispose() {
    foreach (var element in _elements.Values)
      element.Disconnect();

    _elements.Clear();
    NativeMethods.UiaReturnRawElementProvider(_hwnd, 0, 0, 0);
  }

  /// <summary>Whether <paramref name="accessible"/> still belongs to the control's tree.</summary>
  private bool Holds(AccessibleObject accessible) => _elements.TryGetValue(accessible, out _);

  /// <summary>One element: the managed half of a provider block.</summary>
  private sealed partial class Element : IDisposable {
    private readonly Win32UiaProvider _provider;
    private readonly int _id;
    private bool _connected = true;

    internal Element(Win32UiaProvider provider, AccessibleObject accessible, int id) {
      _provider = provider;
      this.Accessible = accessible;
      _id = id;
      var block = (Block*)NativeMemory.AllocZeroed((nuint)sizeof(Block));
      block->Simple = _simpleVtable;
      block->Fragment = _fragmentVtable;
      block->Root = _rootVtable;
      block->Override = _overrideVtable;
      block->Handle = GCHandle.ToIntPtr(GCHandle.Alloc(this));
      block->References = 1;
      this.Native = (nint)block;
    }

    internal AccessibleObject Accessible { get; }

    /// <summary>The <c>IRawElementProviderSimple</c> pointer, which is also the block's address and its identity.</summary>
    internal nint Native { get; }

    internal nint FragmentPointer => this.Native + FragmentOffset;

    internal bool IsRoot => ReferenceEquals(this.Accessible, _provider._owner.HasAccessibilityObject ? _provider._owner.AccessibilityObject : null);

    /// <summary>The control of a child window the element only gives a place (#1174), or null for the control itself and its parts.</summary>
    internal Control? Window => this.IsRoot ? null : this.Accessible.RootOf;

    /// <summary>Whether Windows and the window's own providers say what the element is.</summary>
    private bool IsPlaceOnly => this.Window is not null || this.IsRoot && _provider._ordersOnly;

    internal bool Alive => _connected && _provider.Holds(this.Accessible);

    internal Win32UiaProvider Provider => _provider;

    /// <summary>Lets go of this element: clients are told it is gone, and our reference is released.</summary>
    internal void Disconnect() {
      if (!_connected)
        return;

      _connected = false;
      NativeMethods.UiaDisconnectProvider(this.Native);
      ReleaseBlock(this.Native);
    }

    public void Dispose() { }

    // --- what the element answers ---

    internal int ControlType => ControlTypeOf(this.Accessible.Role, this.IsRoot);

    internal bool HasPattern(int pattern) {
      if (this.IsPlaceOnly)
        return false;

      var state = this.Accessible.State;
      var role = this.Accessible.Role;
      return pattern switch {
        NativeMethods.UIA_TogglePatternId => role == AccessibleRole.CheckButton,
        NativeMethods.UIA_ExpandCollapsePatternId => (state & (AccessibleStates.Expanded | AccessibleStates.Collapsed)) != 0,
        NativeMethods.UIA_SelectionItemPatternId => role == AccessibleRole.RadioButton || (state & AccessibleStates.Selectable) != 0,
        NativeMethods.UIA_InvokePatternId => role is AccessibleRole.PushButton or AccessibleRole.Link or AccessibleRole.MenuItem,
        // A part with a value (a cell's text): read through the pattern, and set through it into Value.
        NativeMethods.UIA_ValuePatternId => !this.IsRoot && this.Accessible.Value is not null,
        _ => false,
      };
    }

    /// <summary>Writes the value of <paramref name="property"/>; false leaves it to UIA's default (or the host).</summary>
    internal bool Fill(int property, NativeMethods.VARIANT* value) {
      if (this.IsPlaceOnly)
        return false;

      var accessible = this.Accessible;
      var state = accessible.State;
      switch (property) {
        case NativeMethods.UIA_ControlTypePropertyId:
          if (accessible.Role == AccessibleRole.Default)
            return false;

          return SetInt(value, this.ControlType);

        case NativeMethods.UIA_NamePropertyId:
          return accessible.Name is { Length: > 0 } name && SetString(value, name);

        // Windows Forms answers the access key with the element's keyboard shortcut ("Alt+S").
        case NativeMethods.UIA_AccessKeyPropertyId:
          return accessible.KeyboardShortcut is { Length: > 0 } shortcut && SetString(value, shortcut);

        case NativeMethods.UIA_ValueValuePropertyId:
          return this.HasPattern(NativeMethods.UIA_ValuePatternId) && SetString(value, accessible.Value ?? "");

        case NativeMethods.UIA_ValueIsReadOnlyPropertyId:
          return this.HasPattern(NativeMethods.UIA_ValuePatternId) && SetBool(value, (state & AccessibleStates.ReadOnly) != 0);

        // The element's help (Control.QueryAccessibilityHelp), as Windows Forms answers it; the
        // description stands in where there is none, so a described element keeps saying it.
        case NativeMethods.UIA_HelpTextPropertyId: {
          var help = accessible.Help;
          if (string.IsNullOrEmpty(help))
            help = accessible.Description;

          return !string.IsNullOrEmpty(help) && SetString(value, help);
        }

        case NativeMethods.UIA_IsEnabledPropertyId:
          return SetBool(value, (state & AccessibleStates.Unavailable) == 0);

        case NativeMethods.UIA_IsKeyboardFocusablePropertyId:
          return SetBool(value, (state & AccessibleStates.Focusable) != 0);

        case NativeMethods.UIA_HasKeyboardFocusPropertyId:
          return SetBool(value, (state & AccessibleStates.Focused) != 0 && _provider._owner.Focused);

        case NativeMethods.UIA_IsOffscreenPropertyId:
          return SetBool(value, (state & (AccessibleStates.Offscreen | AccessibleStates.Invisible)) != 0);

        case NativeMethods.UIA_ToggleToggleStatePropertyId:
          return this.HasPattern(NativeMethods.UIA_TogglePatternId) && SetInt(value, ToggleStateOf(state));

        case NativeMethods.UIA_ExpandCollapseExpandCollapseStatePropertyId:
          return this.HasPattern(NativeMethods.UIA_ExpandCollapsePatternId) && SetInt(value, ExpandStateOf(state));

        case NativeMethods.UIA_SelectionItemIsSelectedPropertyId:
          return this.HasPattern(NativeMethods.UIA_SelectionItemPatternId) && SetBool(value, this.IsSelected);

        default:
          return false;
      }
    }

    internal bool IsSelected {
      get {
        var state = this.Accessible.State;
        return this.Accessible.Role == AccessibleRole.RadioButton
            ? (state & AccessibleStates.Checked) != 0
            : (state & AccessibleStates.Selected) != 0;
      }
    }

    /// <summary>Where the element is on screen; empty for the root, whose window the host describes.</summary>
    internal NativeMethods.UiaRect ScreenBounds {
      get {
        if (this.IsRoot || this.Window is not null)
          return default;

        var bounds = this.Accessible.Bounds;
        return new() { left = bounds.X, top = bounds.Y, width = bounds.Width, height = bounds.Height };
      }
    }

    /// <summary>
    /// The element <paramref name="direction"/> leads to (UIA's <c>NavigateDirection</c>), or null: the parent,
    /// and the siblings and children as the element's <see cref="AccessibleObject.Navigate"/> answers.
    /// </summary>
    internal Element? Navigate(int direction) {
      var accessible = this.Accessible;
      if (this.Window is { } window) {
        var index = _provider._owner.Controls.IndexOf(window);
        return direction switch {
          0 => _provider.RootElement,
          1 when index >= 0 => _provider.WindowFrom(index, 1),
          2 when index >= 0 => _provider.WindowFrom(index, -1),
          _ => null, // its children are the window's
        };
      }

      if (direction == 0) // parent
        return this.IsRoot || accessible.Parent is not { } parent ? null : _provider.ElementOf(parent);

      // A sibling of the root is another window, which the host provider knows.
      if (this.IsRoot && direction is 1 or 2)
        return null;

      var navigation = direction switch {
        1 => AccessibleNavigation.Next,
        2 => AccessibleNavigation.Previous,
        3 => AccessibleNavigation.FirstChild,
        4 => AccessibleNavigation.LastChild,
        _ => (AccessibleNavigation)0,
      };
      var target = navigation == 0 ? null : accessible.Navigate(navigation);
      if (target is null || target.IsControlRoot)
        // A container of windows has no parts of its own.
        return this.IsRoot && direction is 3 or 4 ? direction == 3 ? _provider.WindowFrom(-1, 1) : _provider.WindowFrom(_provider._owner.Controls.Count, -1) : null;

      return _provider.ElementOf(target);
    }

    /// <summary>
    /// The deepest part under the screen point, or the root itself: the element's
    /// <see cref="AccessibleObject.HitTest"/>, asked again of each part it answers with.
    /// </summary>
    internal Element FromPoint(double x, double y) {
      var current = this.Accessible;
      for (var depth = 0; depth < 64; ++depth) {
        if (current.HitTest((int)x, (int)y) is not { } hit || ReferenceEquals(hit, current) || hit.IsControlRoot)
          break;

        current = hit;
      }

      return _provider.ElementOf(current);
    }

    internal Element? Focused
        => this.Accessible.GetFocused() is { } focused && !ReferenceEquals(focused, this.Accessible)
            ? _provider.ElementOf(focused)
            : null;

    internal Element Root => _provider.RootElement;

    internal int Id => _id;

    internal nint Hwnd => this.Window is { } window ? (window.Peer as Win32ChildPeer)?.Handle ?? 0 : _provider._hwnd;

    internal Element? WindowOf(nint hwnd) => _provider.WindowOf(hwnd);
  }

  // --- VARIANT helpers ---

  private static bool SetInt(NativeMethods.VARIANT* value, int number) {
    value->vt = NativeMethods.VT_I4;
    value->value = number;
    return true;
  }

  private static bool SetBool(NativeMethods.VARIANT* value, bool flag) {
    value->vt = NativeMethods.VT_BOOL;
    value->value = flag ? 0xFFFF : 0;
    return true;
  }

  private static bool SetString(NativeMethods.VARIANT* value, string text) {
    value->vt = NativeMethods.VT_BSTR;
    value->value = NativeMethods.AllocBstr(text);
    return true;
  }

  private static int ToggleStateOf(AccessibleStates state)
      => (state & AccessibleStates.Mixed) != 0 ? 2 : (state & AccessibleStates.Checked) != 0 ? 1 : 0;

  private static int ExpandStateOf(AccessibleStates state)
      => (state & AccessibleStates.Expanded) != 0 ? 1 : (state & AccessibleStates.Collapsed) != 0 ? 0 : 3;

  /// <summary>The UIA control type id (<c>UIA_*ControlTypeId</c>) announcing <paramref name="role"/>.</summary>
  internal static int ControlTypeOf(AccessibleRole role, bool isRoot) => role switch {
    AccessibleRole.StaticText => 50020,   // Text
    AccessibleRole.PushButton => 50000,   // Button
    AccessibleRole.CheckButton => 50002,  // CheckBox
    AccessibleRole.RadioButton => 50013,  // RadioButton
    AccessibleRole.Text => 50004,         // Edit
    AccessibleRole.ComboBox => 50003,     // ComboBox
    AccessibleRole.List => 50008,         // List
    AccessibleRole.ListItem => 50007,     // ListItem
    AccessibleRole.Tree => 50023,         // Tree
    AccessibleRole.TreeItem => 50024,     // TreeItem
    AccessibleRole.Table => 50028,        // DataGrid
    AccessibleRole.Row => 50029,          // DataItem
    AccessibleRole.Cell => 50029,         // DataItem
    AccessibleRole.ColumnHeader => 50035, // HeaderItem
    AccessibleRole.RowHeader => 50035,    // HeaderItem
    AccessibleRole.Slider => 50015,       // Slider
    AccessibleRole.ProgressBar => 50012,  // ProgressBar
    AccessibleRole.ScrollBar => 50014,    // ScrollBar
    AccessibleRole.Link => 50005,         // Hyperlink
    AccessibleRole.Grouping => 50026,     // Group
    AccessibleRole.PageTabList => 50018,  // Tab
    AccessibleRole.PageTab => 50019,      // TabItem
    AccessibleRole.MenuBar => 50010,      // MenuBar
    AccessibleRole.MenuItem => 50011,     // MenuItem
    AccessibleRole.ToolBar => 50021,      // ToolBar
    AccessibleRole.Window => 50032,       // Window
    AccessibleRole.Graphic or AccessibleRole.Animation or AccessibleRole.Chart or AccessibleRole.Diagram
      or AccessibleRole.Equation or AccessibleRole.Indicator or AccessibleRole.Character => 50006, // Image
    AccessibleRole.Application or AccessibleRole.Dialog => 50032, // Window
    AccessibleRole.Client or AccessibleRole.PropertyPage => 50033, // Pane
    AccessibleRole.Dial => 50015,         // Slider
    AccessibleRole.Document => 50030,     // Document
    AccessibleRole.Grip => 50027,         // Thumb
    AccessibleRole.HelpBalloon or AccessibleRole.ToolTip => 50022, // ToolTip
    AccessibleRole.HotkeyField or AccessibleRole.IpAddress => 50004, // Edit
    AccessibleRole.MenuPopup => 50009,    // Menu
    AccessibleRole.OutlineButton => 50000, // Button
    AccessibleRole.Separator => 50038,    // Separator
    AccessibleRole.SpinButton => 50016,   // Spinner
    AccessibleRole.StatusBar => 50017,    // StatusBar
    AccessibleRole.TitleBar => 50037,     // TitleBar
    AccessibleRole.Clock => 50020,        // Text
    _ => isRoot ? 50033 : 50025,          // Pane for a control, Custom for a part
  };

  // --- the native side ---

  private static Element? From(nint self, int offset) {
    if (self == 0)
      return null;

    var block = (Block*)(self - offset);
    return GCHandle.FromIntPtr(block->Handle).Target as Element;
  }

  private static void AddRefBlock(nint block) => Interlocked.Increment(ref ((Block*)block)->References);

  private static void ReleaseBlock(nint block) {
    if (Interlocked.Decrement(ref ((Block*)block)->References) != 0)
      return;

    GCHandle.FromIntPtr(((Block*)block)->Handle).Free();
    NativeMemory.Free((void*)block);
  }

  /// <summary>An interface pointer of <paramref name="element"/>, with a reference for the caller.</summary>
  private static nint Hand(Element? element, int offset) {
    if (element is null)
      return 0;

    AddRefBlock(element.Native);
    return element.Native + offset;
  }

  private static int QueryInterface(nint self, int offset, Guid* iid, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    if (iid == null)
      return NativeMethods.E_INVALIDARG;

    var block = self - offset;
    var element = From(self, offset);
    int target;
    if (*iid == NativeMethods.IID_IUnknown || *iid == NativeMethods.IID_IRawElementProviderSimple)
      target = SimpleOffset;
    else if (*iid == NativeMethods.IID_IRawElementProviderFragment)
      target = FragmentOffset;
    else if (*iid == NativeMethods.IID_IRawElementProviderFragmentRoot && element is { IsRoot: true })
      target = RootOffset;
    else if (*iid == NativeMethods.IID_IRawElementProviderHwndOverride && element is { IsRoot: true })
      target = OverrideOffset;
    else
      return NativeMethods.E_NOINTERFACE;

    AddRefBlock(block);
    *result = block + target;
    return NativeMethods.S_OK;
  }

  private static uint AddRef(nint self, int offset) => (uint)Interlocked.Increment(ref ((Block*)(self - offset))->References);

  private static uint Release(nint self, int offset) {
    var block = self - offset;
    var left = Interlocked.Decrement(ref ((Block*)block)->References);
    if (left != 0)
      return (uint)left;

    GCHandle.FromIntPtr(((Block*)block)->Handle).Free();
    NativeMemory.Free((void*)block);
    return 0;
  }

  private static void** CreateUnknown(int slots,
      nint query,
      nint addRef,
      nint release) {
    var vtable = (void**)NativeMemory.AllocZeroed((nuint)slots, (nuint)sizeof(void*));
    vtable[0] = (void*)query;
    vtable[1] = (void*)addRef;
    vtable[2] = (void*)release;
    return vtable;
  }

  private static void** CreateSimpleVtable() {
    var vtable = CreateUnknown(7, SimpleQueryPointer, SimpleAddRefPointer, SimpleReleasePointer);
    vtable[3] = (delegate* unmanaged[Stdcall]<nint, int*, int>)GetProviderOptionsPointer;
    vtable[4] = (delegate* unmanaged[Stdcall]<nint, int, nint*, int>)GetPatternProviderPointer;
    vtable[5] = (delegate* unmanaged[Stdcall]<nint, int, NativeMethods.VARIANT*, int>)GetPropertyValuePointer;
    vtable[6] = (delegate* unmanaged[Stdcall]<nint, nint*, int>)GetHostRawElementProviderPointer;
    return vtable;
  }

  private static void** CreateFragmentVtable() {
    var vtable = CreateUnknown(9, FragmentQueryPointer, FragmentAddRefPointer, FragmentReleasePointer);
    vtable[3] = (delegate* unmanaged[Stdcall]<nint, int, nint*, int>)NavigatePointer;
    vtable[4] = (delegate* unmanaged[Stdcall]<nint, nint*, int>)GetRuntimeIdPointer;
    vtable[5] = (delegate* unmanaged[Stdcall]<nint, NativeMethods.UiaRect*, int>)GetBoundingRectanglePointer;
    vtable[6] = (delegate* unmanaged[Stdcall]<nint, nint*, int>)GetEmbeddedFragmentRootsPointer;
    vtable[7] = (delegate* unmanaged[Stdcall]<nint, int>)SetFocusPointer;
    vtable[8] = (delegate* unmanaged[Stdcall]<nint, nint*, int>)GetFragmentRootPointer;
    return vtable;
  }

  private static void** CreateRootVtable() {
    var vtable = CreateUnknown(5, RootQueryPointer, RootAddRefPointer, RootReleasePointer);
    vtable[3] = (delegate* unmanaged[Stdcall]<nint, double, double, nint*, int>)ElementProviderFromPointPointer;
    vtable[4] = (delegate* unmanaged[Stdcall]<nint, nint*, int>)GetFocusPointer;
    return vtable;
  }

  private static void** CreateOverrideVtable() {
    var vtable = CreateUnknown(4, OverrideQueryPointer, OverrideAddRefPointer, OverrideReleasePointer);
    vtable[3] = (delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)GetOverrideProviderForHwndPointer;
    return vtable;
  }

  [UnmanagedCallersOnly] private static int OverrideQuery(nint self, Guid* iid, nint* result) => QueryInterface(self, OverrideOffset, iid, result);
  [UnmanagedCallersOnly] private static uint OverrideAddRef(nint self) => AddRef(self, OverrideOffset);
  [UnmanagedCallersOnly] private static uint OverrideRelease(nint self) => Release(self, OverrideOffset);
  [UnmanagedCallersOnly] private static int SimpleQuery(nint self, Guid* iid, nint* result) => QueryInterface(self, SimpleOffset, iid, result);
  [UnmanagedCallersOnly] private static uint SimpleAddRef(nint self) => AddRef(self, SimpleOffset);
  [UnmanagedCallersOnly] private static uint SimpleRelease(nint self) => Release(self, SimpleOffset);
  [UnmanagedCallersOnly] private static int FragmentQuery(nint self, Guid* iid, nint* result) => QueryInterface(self, FragmentOffset, iid, result);
  [UnmanagedCallersOnly] private static uint FragmentAddRef(nint self) => AddRef(self, FragmentOffset);
  [UnmanagedCallersOnly] private static uint FragmentRelease(nint self) => Release(self, FragmentOffset);
  [UnmanagedCallersOnly] private static int RootQuery(nint self, Guid* iid, nint* result) => QueryInterface(self, RootOffset, iid, result);
  [UnmanagedCallersOnly] private static uint RootAddRef(nint self) => AddRef(self, RootOffset);
  [UnmanagedCallersOnly] private static uint RootRelease(nint self) => Release(self, RootOffset);

  /// <summary>Runs <paramref name="body"/> for a live element; an exception must not unwind into native frames.</summary>
  private static int Guard(nint self, int offset, Func<Element, int> body) {
    try {
      return From(self, offset) is { Alive: true } element ? body(element) : NativeMethods.UIA_E_ELEMENTNOTAVAILABLE;
    } catch {
      return NativeMethods.E_FAIL;
    }
  }

  // --- IRawElementProviderSimple ---

  [UnmanagedCallersOnly]
  private static int GetProviderOptions(nint self, int* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = NativeMethods.ProviderOptions_ServerSideProvider;
    if (From(self, SimpleOffset) is { Window: not null })
      *result |= NativeMethods.ProviderOptions_OverrideProvider;

    return NativeMethods.S_OK;
  }

  [UnmanagedCallersOnly]
  private static int GetPatternProvider(nint self, int pattern, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    return Guard(self, SimpleOffset, element => {
      if (element.HasPattern(pattern))
        *result = Win32UiaPattern.Create(element.Accessible, pattern, element.Root.Native);

      return NativeMethods.S_OK;
    });
  }

  [UnmanagedCallersOnly]
  private static int GetPropertyValue(nint self, int property, NativeMethods.VARIANT* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = default;
    return Guard(self, SimpleOffset, element => {
      if (!element.Fill(property, result))
        *result = default;

      return NativeMethods.S_OK;
    });
  }

  [UnmanagedCallersOnly]
  private static int GetHostRawElementProvider(nint self, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    return Guard(self, SimpleOffset, element => (element.IsRoot || element.Window is not null) && element.Hwnd != 0
        ? NativeMethods.UiaHostProviderFromHwnd(element.Hwnd, out *result)
        : NativeMethods.S_OK);
  }

  // --- IRawElementProviderFragment ---

  [UnmanagedCallersOnly]
  private static int Navigate(nint self, int direction, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    return Guard(self, FragmentOffset, element => {
      *result = Hand(element.Navigate(direction), FragmentOffset);
      return NativeMethods.S_OK;
    });
  }

  [UnmanagedCallersOnly]
  private static int GetRuntimeId(nint self, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    return Guard(self, FragmentOffset, element => {
      // The id of the root and of a child window is the window's, which the host provider supplies.
      if (element.IsRoot || element.Window is not null)
        return NativeMethods.S_OK;

      var array = NativeMethods.SafeArrayCreateVector(NativeMethods.VT_I4, 0, 2);
      if (array == 0)
        return NativeMethods.E_OUTOFMEMORY;

      NativeMethods.SafeArrayAccessData(array, out var data);
      ((int*)data)[0] = NativeMethods.UiaAppendRuntimeId;
      ((int*)data)[1] = element.Id;
      NativeMethods.SafeArrayUnaccessData(array);
      *result = array;
      return NativeMethods.S_OK;
    });
  }

  [UnmanagedCallersOnly]
  private static int GetBoundingRectangle(nint self, NativeMethods.UiaRect* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = default;
    return Guard(self, FragmentOffset, element => {
      *result = element.ScreenBounds;
      return NativeMethods.S_OK;
    });
  }

  [UnmanagedCallersOnly]
  private static int GetEmbeddedFragmentRoots(nint self, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    return NativeMethods.S_OK;
  }

  [UnmanagedCallersOnly]
  private static int SetFocus(nint self) => Guard(self, FragmentOffset, element => {
    element.Accessible.Focus();
    return NativeMethods.S_OK;
  });

  [UnmanagedCallersOnly]
  private static int GetFragmentRoot(nint self, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    return Guard(self, FragmentOffset, element => {
      *result = Hand(element.Root, RootOffset);
      return NativeMethods.S_OK;
    });
  }

  // --- IRawElementProviderHwndOverride ---

  [UnmanagedCallersOnly]
  private static int GetOverrideProviderForHwnd(nint self, nint hwnd, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    return Guard(self, OverrideOffset, element => {
      *result = Hand(element.WindowOf(hwnd), SimpleOffset);
      return NativeMethods.S_OK;
    });
  }

  // --- IRawElementProviderFragmentRoot ---

  [UnmanagedCallersOnly]
  private static int ElementProviderFromPoint(nint self, double x, double y, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    return Guard(self, RootOffset, element => {
      *result = Hand(element.FromPoint(x, y), FragmentOffset);
      return NativeMethods.S_OK;
    });
  }

  [UnmanagedCallersOnly]
  private static int GetFocus(nint self, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    return Guard(self, RootOffset, element => {
      *result = Hand(element.Focused, FragmentOffset);
      return NativeMethods.S_OK;
    });
  }
}

/// <summary>
/// One control pattern of an element — toggle, expand/collapse, selection item or invoke — as a
/// one-interface COM object built by <see cref="Win32ComObject"/>; it acts on the managed element.
/// </summary>
internal sealed unsafe partial class Win32UiaPattern : IWin32ComCallable, IDisposable {
  private static readonly void** _toggle = CreateToggle();
  private static readonly void** _expandCollapse = CreateExpandCollapse();
  private static readonly void** _selectionItem = CreateSelectionItem();
  private static readonly void** _invoke = CreateInvoke();
  private static readonly void** _value = CreateValue();

  private readonly AccessibleObject _element;
  private readonly Guid _iid;
  private readonly nint _container;

  private Win32UiaPattern(AccessibleObject element, Guid iid, nint container) {
    _element = element;
    _iid = iid;
    _container = container;
    NativeMethods.AddRef(container);
  }

  /// <summary>A pattern object for <paramref name="pattern"/> with one reference for the caller, or 0.</summary>
  internal static nint Create(AccessibleObject element, int pattern, nint container) => pattern switch {
    NativeMethods.UIA_TogglePatternId => Win32ComObject.Create(_toggle, new Win32UiaPattern(element, NativeMethods.IID_IToggleProvider, container)),
    NativeMethods.UIA_ExpandCollapsePatternId => Win32ComObject.Create(_expandCollapse, new Win32UiaPattern(element, NativeMethods.IID_IExpandCollapseProvider, container)),
    NativeMethods.UIA_SelectionItemPatternId => Win32ComObject.Create(_selectionItem, new Win32UiaPattern(element, NativeMethods.IID_ISelectionItemProvider, container)),
    NativeMethods.UIA_InvokePatternId => Win32ComObject.Create(_invoke, new Win32UiaPattern(element, NativeMethods.IID_IInvokeProvider, container)),
    NativeMethods.UIA_ValuePatternId => Win32ComObject.Create(_value, new Win32UiaPattern(element, NativeMethods.IID_IValueProvider, container)),
    _ => 0,
  };

  public bool Supports(in Guid iid) => iid == _iid;

  public void Dispose() => NativeMethods.Release(_container);

  private static int Run(nint self, Func<AccessibleObject, int> body) {
    try {
      return Win32ComObject.Target<Win32UiaPattern>(self) is { } pattern ? body(pattern._element) : NativeMethods.E_FAIL;
    } catch {
      return NativeMethods.E_FAIL;
    }
  }

  private static void** CreateToggle() {
    var vtable = Win32ComObject.CreateVtable(5);
    vtable[3] = (delegate* unmanaged[Stdcall]<nint, int>)TogglePointer;
    vtable[4] = (delegate* unmanaged[Stdcall]<nint, int*, int>)GetToggleStatePointer;
    return vtable;
  }

  private static void** CreateExpandCollapse() {
    var vtable = Win32ComObject.CreateVtable(6);
    vtable[3] = (delegate* unmanaged[Stdcall]<nint, int>)ExpandPointer;
    vtable[4] = (delegate* unmanaged[Stdcall]<nint, int>)CollapsePointer;
    vtable[5] = (delegate* unmanaged[Stdcall]<nint, int*, int>)GetExpandCollapseStatePointer;
    return vtable;
  }

  private static void** CreateSelectionItem() {
    var vtable = Win32ComObject.CreateVtable(8);
    vtable[3] = (delegate* unmanaged[Stdcall]<nint, int>)SelectPointer;
    vtable[4] = (delegate* unmanaged[Stdcall]<nint, int>)AddToSelectionPointer;
    vtable[5] = (delegate* unmanaged[Stdcall]<nint, int>)RemoveFromSelectionPointer;
    vtable[6] = (delegate* unmanaged[Stdcall]<nint, int*, int>)GetIsSelectedPointer;
    vtable[7] = (delegate* unmanaged[Stdcall]<nint, nint*, int>)GetSelectionContainerPointer;
    return vtable;
  }

  private static void** CreateValue() {
    var vtable = Win32ComObject.CreateVtable(6);
    vtable[3] = (delegate* unmanaged[Stdcall]<nint, char*, int>)SetValuePointer;
    vtable[4] = (delegate* unmanaged[Stdcall]<nint, nint*, int>)GetValuePointer;
    vtable[5] = (delegate* unmanaged[Stdcall]<nint, int*, int>)GetIsReadOnlyPointer;
    return vtable;
  }

  private static void** CreateInvoke() {
    var vtable = Win32ComObject.CreateVtable(4);
    vtable[3] = (delegate* unmanaged[Stdcall]<nint, int>)InvokePointer;
    return vtable;
  }

  private static int Act(nint self) => Run(self, element => {
    element.DoDefaultAction();
    return NativeMethods.S_OK;
  });

  [UnmanagedCallersOnly] private static int Toggle(nint self) => Act(self);
  [UnmanagedCallersOnly] private static int Invoke(nint self) => Act(self);

  [UnmanagedCallersOnly]
  private static int GetToggleState(nint self, int* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    return Run(self, element => {
      var state = element.State;
      *result = (state & AccessibleStates.Mixed) != 0 ? 2 : (state & AccessibleStates.Checked) != 0 ? 1 : 0;
      return NativeMethods.S_OK;
    });
  }

  [UnmanagedCallersOnly]
  private static int Expand(nint self) => Run(self, element => {
    if ((element.State & AccessibleStates.Collapsed) != 0)
      element.DoDefaultAction();

    return NativeMethods.S_OK;
  });

  [UnmanagedCallersOnly]
  private static int Collapse(nint self) => Run(self, element => {
    if ((element.State & AccessibleStates.Expanded) != 0)
      element.DoDefaultAction();

    return NativeMethods.S_OK;
  });

  [UnmanagedCallersOnly]
  private static int GetExpandCollapseState(nint self, int* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    return Run(self, element => {
      var state = element.State;
      *result = (state & AccessibleStates.Expanded) != 0 ? 1 : (state & AccessibleStates.Collapsed) != 0 ? 0 : 3;
      return NativeMethods.S_OK;
    });
  }

  private static int Select(nint self, AccessibleSelection flags) => Run(self, element => {
    element.Select(flags);
    return NativeMethods.S_OK;
  });

  [UnmanagedCallersOnly]
  private static int Select(nint self) => Select(self, AccessibleSelection.TakeSelection | AccessibleSelection.TakeFocus);

  [UnmanagedCallersOnly]
  private static int AddToSelection(nint self) => Select(self, AccessibleSelection.AddSelection);

  [UnmanagedCallersOnly]
  private static int RemoveFromSelection(nint self) => Select(self, AccessibleSelection.RemoveSelection);

  [UnmanagedCallersOnly]
  private static int SetValue(nint self, char* text) => Run(self, element => {
    element.Value = text == null ? null : new string(text);
    return NativeMethods.S_OK;
  });

  [UnmanagedCallersOnly]
  private static int GetValue(nint self, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    return Run(self, element => {
      *result = NativeMethods.AllocBstr(element.Value ?? "");
      return NativeMethods.S_OK;
    });
  }

  [UnmanagedCallersOnly]
  private static int GetIsReadOnly(nint self, int* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    return Run(self, element => {
      *result = (element.State & AccessibleStates.ReadOnly) != 0 ? 1 : 0;
      return NativeMethods.S_OK;
    });
  }

  [UnmanagedCallersOnly]
  private static int GetIsSelected(nint self, int* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    return Run(self, element => {
      var state = element.State;
      var selected = element.Role == AccessibleRole.RadioButton
          ? (state & AccessibleStates.Checked) != 0
          : (state & AccessibleStates.Selected) != 0;
      *result = selected ? 1 : 0;
      return NativeMethods.S_OK;
    });
  }

  [UnmanagedCallersOnly]
  private static int GetSelectionContainer(nint self, nint* result) {
    if (result == null)
      return NativeMethods.E_POINTER;

    *result = 0;
    return Run(self, element => {
      if (element.Role == AccessibleRole.RadioButton)
        return NativeMethods.S_OK;

      var pattern = Win32ComObject.Target<Win32UiaPattern>(self)!;
      NativeMethods.AddRef(pattern._container);
      *result = pattern._container;
      return NativeMethods.S_OK;
    });
  }
}
