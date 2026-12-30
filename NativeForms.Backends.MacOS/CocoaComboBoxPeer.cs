using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// A drop-down list: a real <c>NSPopUpButton</c>, which is what AppKit has where Win32 has a
/// <c>COMBOBOX</c> with <c>CBS_DROPDOWNLIST</c> and GTK a <c>GtkComboBoxText</c>.
/// </summary>
/// <remarks>
/// <para>
/// The items are added as <c>NSMenuItem</c>s straight into the button's menu rather than through
/// <c>addItemWithTitle:</c>. That looks like the obvious call and quietly loses data: it removes any
/// existing item with the same title first, so a list holding the same string twice — two files called
/// <c>index.html</c>, two people called Chris — arrives one item short and every index after it is
/// wrong. A menu does no such thing.
/// </para>
/// <para>
/// Opening the list is where this widget and the seam disagree, and the disagreement is the platform's.
/// AppKit tracks a menu in a nested event loop, so <c>performClick:</c> does not return until the menu
/// closes; there is no "show the list and carry on". So a caller setting <c>DroppedDown</c> here blocks
/// where the same line on Windows returns at once. It is served that way rather than ignored, because
/// what the property asks for — the user sees the list — does happen.
/// </para>
/// </remarks>
internal sealed partial class CocoaComboBoxPeer : CocoaControlPeer, IComboBoxPeer {
  /// <summary>The names AppKit posts when a menu starts and stops tracking.</summary>
  private static readonly nint _BeganTracking = CocoaRuntime.Constant("NSMenuDidBeginTrackingNotification");
  private static readonly nint _EndedTracking = CocoaRuntime.Constant("NSMenuDidEndTrackingNotification");

  /// <summary>The button's menu while its opening and closing are observed, or zero.</summary>
  private readonly nint _observed;

  /// <inheritdoc/>
  private protected override bool ActsOnCharacters => true;

  /// <inheritdoc/>
  /// <remarks>A closed pop-up button looks nothing up by itself.</remarks>
  private protected override bool Type(char character, bool changed) {
    var index = TypeAhead.Next(_items, this.GetSelectedIndex(), character);
    if (index < 0 || index == this.GetSelectedIndex())
      return true;

    this.SetSelectedIndex(index);
    this.OnAction(); // AppKit's action is for its own clicks
    return true;
  }

  private string[] _items = [];

  public CocoaComboBoxPeer()
      : base(Create()) {
    CocoaAction.Attach(this);

    // The open and close events have no target/action of their own; the menu announces them, so
    // the shared target listens for exactly this menu's announcements and finds the peer by the menu.
    var centre = CocoaRuntime.SendToClass("NSNotificationCenter", "defaultCenter");
    var observer = CocoaAction.Shared;
    var menu = this.Menu();
    if (centre == 0 || observer == 0 || menu == 0)
      return;

    _observed = menu;
    CocoaFocus.Watch(menu, this);
    Observe(centre, observer, CocoaAction.MenuOpenedSelector, _BeganTracking, menu);
    Observe(centre, observer, CocoaAction.MenuClosedSelector, _EndedTracking, menu);
  }

  /// <inheritdoc/>
  public event EventHandler? SelectionChanged;

  /// <inheritdoc/>
  public event EventHandler? DropDownOpened;

  /// <inheritdoc/>
  public event EventHandler? DropDownClosed;

  private static nint Create() {
    var allocated = CocoaRuntime.Allocate("NSPopUpButton");
    return allocated == 0
        ? 0
        : CocoaRuntime.SendRectInit(
            allocated,
            CocoaRuntime.sel_registerName("initWithFrame:pullsDown:"),
            new(0, 0, 1, 1),
            false); // a pop-up shows the selection; a pull-down is a menu button, which this is not
  }

  /// <summary>The button's menu, or zero.</summary>
  private nint Menu()
      => this.Handle == 0 ? 0 : CocoaRuntime.SendPointer(this.Handle, CocoaRuntime.sel_registerName("menu"));

  /// <summary>Has <paramref name="observer"/> hear one notification from this button's own menu.</summary>
  private static void Observe(nint centre, nint observer, nint selector, nint name, nint menu) {
    if (name != 0)
      CocoaRuntime.SendVoid(centre, CocoaRuntime.sel_registerName("addObserver:selector:name:object:"), observer, selector, name, menu);
  }

  /// <inheritdoc/>
  /// <remarks>A pop-up carries its caption as the selected item; it has no title of its own to set.</remarks>
  public override void SetText(string text) { }

  /// <inheritdoc/>
  public void SetItems(ReadOnlySpan<string> items, int selectedIndex) {
    _items = items.ToArray();
    if (this.Handle == 0)
      return;

    CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("removeAllItems"));
    var menu = this.Menu();
    if (menu != 0)
      foreach (var item in items)
        AddItem(menu, item);

    this.SetSelectedIndex(selectedIndex);
  }

  /// <summary>Appends one item to a menu, keeping a title that is already there.</summary>
  private static void AddItem(nint menu, string text) {
    var allocated = CocoaRuntime.Allocate("NSMenuItem");
    var item = allocated == 0 ? 0 : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("init"));
    if (item == 0)
      return;

    var title = CocoaRuntime.NSString(text);
    if (title != 0) {
      CocoaRuntime.SendVoid(item, CocoaRuntime.sel_registerName("setTitle:"), title);
      CocoaNative.CFRelease(title);
    }

    CocoaRuntime.SendVoid(menu, CocoaRuntime.sel_registerName("addItem:"), item);
    CocoaRuntime.SendVoid(item, CocoaRuntime.sel_registerName("release")); // the menu owns it now
  }

  /// <inheritdoc/>
  /// <remarks>
  /// No echo to suppress: AppKit sends the action only when the user works the control, so a
  /// programmatic selection is silent here in a way the table view's is not.
  /// </remarks>
  public void SetSelectedIndex(int index) {
    if (this.Handle == 0)
      return;

    if (index < 0) {
      CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("selectItem:"), 0);
      return;
    }

    CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("selectItemAtIndex:"), index);
  }

  /// <inheritdoc/>
  public int GetSelectedIndex()
      => this.Handle == 0
          ? -1
          : (int)CocoaRuntime.SendInteger(this.Handle, CocoaRuntime.sel_registerName("indexOfSelectedItem"));

  /// <inheritdoc/>
  /// <inheritdoc cref="CocoaComboBoxPeer"/>
  public void SetDroppedDown(bool droppedDown) {
    if (this.Handle == 0)
      return;

    if (!droppedDown) {
      if (this.Menu() is var menu && menu != 0)
        CocoaRuntime.SendVoid(menu, CocoaRuntime.sel_registerName("cancelTracking"));

      return;
    }

    CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("performClick:"), 0);
  }

  internal override void OnAction() => SelectionChanged?.Invoke(this, EventArgs.Empty);

  internal void OnDropDownOpened() => DropDownOpened?.Invoke(this, EventArgs.Empty);

  internal void OnDropDownClosed() => DropDownClosed?.Invoke(this, EventArgs.Empty);

  /// <inheritdoc/>
  public override void Dispose() {
    if (_observed != 0) {
      // Every notification of this menu, and only of it: the observer is shared with the other combo boxes.
      if (CocoaRuntime.SendToClass("NSNotificationCenter", "defaultCenter") is var centre and not 0)
        CocoaRuntime.SendVoid(centre, CocoaRuntime.sel_registerName("removeObserver:name:object:"), CocoaAction.Shared, 0, _observed);

      CocoaFocus.Forget(_observed, this);
    }

    base.Dispose();
  }
}
