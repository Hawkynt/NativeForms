using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// One element of the accessibility tree: what assistive technology is told about a control or about a
/// part of one — a grid's row or cell, a tree's node, a list's item.
/// </summary>
/// <remarks>
/// <para>
/// Every control has one (<see cref="Control.AccessibilityObject"/>), created on the first request, so an
/// application no assistive technology reads never allocates it. Item-based controls answer with
/// <em>virtual</em> children: a grid of a million rows creates the object for row 7 when a screen reader
/// asks for row 7, and keeps it (so the platform sees the same element on every request) until its items
/// change.
/// </para>
/// <para>
/// Shaped as Windows Forms' <c>AccessibleObject</c>, so a port's own subclasses (a custom control's
/// <c>CreateAccessibilityInstance</c>) carry over: the backends publish the tree in their platform's
/// terms — a UI Automation provider on Windows, ATK objects on GTK (which AT-SPI carries to Orca), and
/// <c>NSAccessibilityElement</c>s on macOS — and ask the overridable members (<see cref="HitTest"/>,
/// <see cref="Navigate"/>, <see cref="Select"/>, …) where the platform asks the same question. As in
/// Windows Forms, <see cref="Bounds"/> and <see cref="HitTest"/> are in screen coordinates.
/// </para>
/// </remarks>
public class AccessibleObject {
  /// <summary>
  /// What the element is called, the first thing a screen reader says. Setting it does nothing unless a
  /// subclass stores it: <see cref="ControlAccessibleObject"/> sets the control's <see cref="Control.AccessibleName"/>.
  /// </summary>
  public virtual string? Name {
    get => null;
    set { }
  }

  /// <summary>A longer description, announced after the name.</summary>
  public virtual string? Description => null;

  /// <summary>
  /// What the element is for, read when the user asks a screen reader for help on it (UI Automation's
  /// help text, <c>accessibilityHelp</c> on macOS); <see langword="null"/> for none.
  /// </summary>
  public virtual string? Help => null;

  /// <summary>
  /// The help topic about the element: its id within the help file <paramref name="fileName"/> names, or
  /// -1 (and a <see langword="null"/> file) when there is none.
  /// </summary>
  public virtual int GetHelpTopic(out string? fileName) {
    fileName = null;
    return -1;
  }

  /// <summary>
  /// The element's value as text: a cell's content, a slider's position. Setting it does nothing unless a
  /// subclass takes it, as an editable element does; assistive technology sets it through the platform
  /// (UI Automation's value pattern, ATK's editable text).
  /// </summary>
  public virtual string? Value {
    get => null;
    set { }
  }

  /// <summary>The key that acts on the element, as a screen reader announces it ("Alt+F"), or <see langword="null"/>.</summary>
  public virtual string? KeyboardShortcut => null;

  /// <summary>What the element is.</summary>
  public virtual AccessibleRole Role => AccessibleRole.Default;

  /// <summary>The element's states.</summary>
  public virtual AccessibleStates State => AccessibleStates.None;

  /// <summary>Where the element is, in screen coordinates; empty when it has no area or is not on screen.</summary>
  public virtual Rectangle Bounds => Rectangle.Empty;

  /// <summary>What <see cref="DoDefaultAction"/> does, in a word ("Press", "Expand", "Edit"), or null for nothing.</summary>
  public virtual string? DefaultAction => null;

  /// <summary>
  /// The element this one is a child of, or <see langword="null"/> for a control's own element, whose
  /// parent the platform knows from the control hierarchy.
  /// </summary>
  public virtual AccessibleObject? Parent => null;

  /// <summary>The control whose surface this element belongs to.</summary>
  public virtual Control? Owner => this.RootOf ?? this.Parent?.Owner;

  /// <summary>The control this is the <see cref="Control.AccessibilityObject"/> of, or <see langword="null"/> for a part.</summary>
  internal Control? RootOf;

  /// <summary>Whether this is a control's own element rather than one of its parts.</summary>
  internal bool IsControlRoot => this.RootOf is not null;

  /// <summary>How many children the element has.</summary>
  public virtual int GetChildCount() => 0;

  /// <summary>The child at <paramref name="index"/>, or <see langword="null"/> when out of range.</summary>
  public virtual AccessibleObject? GetChild(int index) => null;

  /// <summary>Where this element sits among its parent's children, or -1 when it has no parent.</summary>
  public virtual int IndexInParent {
    get {
      if (this.Parent is not { } parent)
        return -1;

      var count = parent.GetChildCount();
      for (var i = 0; i < count; ++i)
        if (ReferenceEquals(parent.GetChild(i), this))
          return i;

      return -1;
    }
  }

  /// <summary>The descendant that has the focus within this element, or <see langword="null"/>.</summary>
  public virtual AccessibleObject? GetFocused() => null;

  /// <summary>The selected child, or <see langword="null"/> when none is (or the element keeps no selection).</summary>
  public virtual AccessibleObject? GetSelected() => null;

  /// <summary>
  /// The child at the screen point (<paramref name="x"/>, <paramref name="y"/>), this element when the point is
  /// on it but on none of its children, or <see langword="null"/> when it is outside. Children hidden or
  /// scrolled out of view are passed over. The platform asks it to find the element under the pointer,
  /// descending from the control's own element child by child.
  /// </summary>
  public virtual AccessibleObject? HitTest(int x, int y) {
    var count = this.GetChildCount();
    for (var i = 0; i < count; ++i)
      if (this.GetChild(i) is { } child && (child.State & (AccessibleStates.Invisible | AccessibleStates.Offscreen)) == 0
          && child.Bounds.Contains(x, y))
        return child;

    return this.Bounds.Contains(x, y) ? this : null;
  }

  /// <summary>
  /// The element <paramref name="navdir"/> leads to, or <see langword="null"/>: the first or last child, the
  /// next or previous sibling in the parent's order, or the nearest sibling up, down, left or right by
  /// <see cref="Bounds"/>. The platform asks it to walk the tree.
  /// </summary>
  public virtual AccessibleObject? Navigate(AccessibleNavigation navdir) {
    switch (navdir) {
      case AccessibleNavigation.FirstChild:
        return this.GetChildCount() > 0 ? this.GetChild(0) : null;
      case AccessibleNavigation.LastChild:
        var count = this.GetChildCount();
        return count > 0 ? this.GetChild(count - 1) : null;
    }

    if (this.Parent is not { } parent)
      return null;

    var index = this.IndexInParent;
    if (index < 0)
      return null;

    var siblings = parent.GetChildCount();
    return navdir switch {
      AccessibleNavigation.Next => index + 1 < siblings ? parent.GetChild(index + 1) : null,
      AccessibleNavigation.Previous => index > 0 ? parent.GetChild(index - 1) : null,
      _ => this.Nearest(parent, siblings, index, navdir),
    };
  }

  /// <summary>The sibling nearest in a spatial direction: in it, and closest to this element's centre.</summary>
  private AccessibleObject? Nearest(AccessibleObject parent, int siblings, int index, AccessibleNavigation navdir) {
    var from = this.Bounds;
    if (from.IsEmpty)
      return null;

    var (cx, cy) = (from.X + from.Width / 2, from.Y + from.Height / 2);
    AccessibleObject? best = null;
    var bestDistance = long.MaxValue;
    for (var i = 0; i < siblings; ++i) {
      if (i == index || parent.GetChild(i) is not { } sibling)
        continue;

      var to = sibling.Bounds;
      if (to.IsEmpty)
        continue;

      var inDirection = navdir switch {
        AccessibleNavigation.Up => to.Bottom <= from.Top,
        AccessibleNavigation.Down => to.Top >= from.Bottom,
        AccessibleNavigation.Left => to.Right <= from.Left,
        AccessibleNavigation.Right => to.Left >= from.Right,
        _ => false,
      };
      if (!inDirection)
        continue;

      long dx = to.X + to.Width / 2 - cx, dy = to.Y + to.Height / 2 - cy;
      var distance = dx * dx + dy * dy;
      if (distance < bestDistance)
        (best, bestDistance) = (sibling, distance);
    }

    return best;
  }

  /// <summary>Performs <see cref="DefaultAction"/>.</summary>
  public virtual void DoDefaultAction() { }

  /// <summary>Moves the keyboard focus (and, for an item, the selection) to this element.</summary>
  public virtual void Focus() { }

  /// <summary>
  /// Changes the focus or selection as <paramref name="flags"/> says. Taking the focus or the selection moves
  /// the focus (and, for an item, the selection) here through <see cref="Focus"/>; an item that can be one
  /// of several selected handles adding and removing itself. UI Automation's selection-item pattern and ATK's
  /// selection call it.
  /// </summary>
  public virtual void Select(AccessibleSelection flags) {
    if ((flags & (AccessibleSelection.TakeFocus | AccessibleSelection.TakeSelection)) != 0)
      this.Focus();
  }

  /// <summary>
  /// Announces this element's <see cref="Name"/> as the new content of a live region, as
  /// <see cref="IAutomationLiveRegion.LiveSetting"/> says; true when it was announced. Only an element
  /// that is a live region can raise it.
  /// </summary>
  /// <exception cref="InvalidOperationException">This element is not an <see cref="IAutomationLiveRegion"/>.</exception>
  public virtual bool RaiseLiveRegionChanged() {
    if (this is not IAutomationLiveRegion region)
      throw new InvalidOperationException("The element is not a live region: it does not implement IAutomationLiveRegion.");

    return this.Owner is { } owner && owner.NotifyLiveRegion(this.Name ?? "", region.LiveSetting);
  }

  /// <summary>
  /// Has a screen reader announce <paramref name="notificationText"/>: what happened (<paramref name="notificationKind"/>)
  /// and how urgently (<paramref name="notificationProcessing"/>). UI Automation raises it as a notification
  /// (Windows 10 1709 and later), ATK as its <c>notification</c> or <c>announcement</c>, macOS as an
  /// announcement. True when the platform was told; false before the control is shown.
  /// </summary>
  public bool RaiseAutomationNotification(AutomationNotificationKind notificationKind, AutomationNotificationProcessing notificationProcessing, string notificationText)
      => this.Owner is { } owner && owner.NotifyAutomation(this, notificationKind, notificationProcessing, notificationText ?? "");

  /// <summary>The backend's native twin of this element (an ATK object, a UIA provider, an NSAccessibilityElement).</summary>
  internal object? PlatformData;
}

/// <summary>
/// The <see cref="AccessibleObject"/> of a control itself: name, description and role as the control's
/// <see cref="Control.AccessibleName"/>, <see cref="Control.AccessibleDescription"/> and
/// <see cref="Control.AccessibleRole"/> say, states from its enabled, visible and focus state plus what the
/// control adds (a check box's mark), bounds the control on screen, parent the element of the control's parent.
/// </summary>
/// <remarks>
/// Windows Forms nests it as <c>Control.ControlAccessibleObject</c> and derives one per control
/// (<c>ButtonBase.ButtonBaseAccessibleObject</c>, <c>CheckBox.CheckBoxAccessibleObject</c>, …); the importer
/// writes this class for every one of them.
/// </remarks>
public class ControlAccessibleObject : AccessibleObject {
  /// <summary>Creates the element of <paramref name="owner"/>.</summary>
  public ControlAccessibleObject(Control owner) => this.Owner = owner;

  /// <inheritdoc/>
  public override Control Owner { get; }

  /// <inheritdoc/>
  /// <remarks>Setting it sets the owner's <see cref="Control.AccessibleName"/>.</remarks>
  public override string? Name {
    get => this.Owner.EffectiveAccessibleName;
    set => this.Owner.AccessibleName = value;
  }

  private nint _handle;

  /// <summary>
  /// The native handle of the owner (<see cref="Control.Handle"/>); 0 before it is shown. Setting it changes
  /// what this property reports, for code that keeps its own handle here; the platform still publishes the
  /// element on the owner's native widget.
  /// </summary>
  public nint Handle {
    get => _handle != 0 ? _handle : this.Owner.Handle;
    set => _handle = value;
  }

  /// <inheritdoc/>
  /// <remarks>The element of the owner's parent control; <see langword="null"/> for a form.</remarks>
  public override AccessibleObject? Parent => this.Owner.Parent?.AccessibilityObject;

  /// <inheritdoc/>
  /// <remarks>
  /// Alt and the mnemonic a button, label or group box marks in its text (<c>&amp;Save</c> is "Alt+S"), else the one of the label
  /// in front of it in the tab order, which is how a text box takes its shortcut from its caption.
  /// </remarks>
  public override string? KeyboardShortcut {
    get {
      var owner = this.Owner;
      var caption = owner is ButtonBase or Label or GroupBox ? owner.Text : PreviousLabel(owner)?.Text;
      var mnemonic = caption is null ? '\0' : Drawing.Mnemonics.CharOf(caption);

      return mnemonic == '\0' ? null : "Alt+" + mnemonic;
    }
  }

  /// <summary>The label just before <paramref name="control"/> in its parent's tab order, or <see langword="null"/>.</summary>
  private static Label? PreviousLabel(Control control) {
    if (control.Parent is not { } parent)
      return null;

    Control? previous = null;
    var siblings = parent.Controls;
    for (var i = 0; i < siblings.Count; ++i) {
      var sibling = siblings[i];
      if (!ReferenceEquals(sibling, control) && sibling.TabIndex <= control.TabIndex
          && (previous is null || sibling.TabIndex >= previous.TabIndex))
        previous = sibling;
    }

    return previous as Label;
  }

  /// <inheritdoc/>
  public override string? Description => this.Owner.EffectiveAccessibleDescription;

  /// <inheritdoc/>
  public override AccessibleRole Role => this.Owner.EffectiveAccessibleRole;

  /// <inheritdoc/>
  /// <remarks>The owner's <see cref="Control.AccessibleDefaultActionDescription"/>.</remarks>
  public override string? DefaultAction => this.Owner.AccessibleDefaultActionDescription;

  /// <inheritdoc/>
  /// <remarks>
  /// Clicks a button, check box, radio button or toggle switch as <see cref="Control.PerformClick"/> does, activates the
  /// focused (else the first) link of a link label and opens or closes the list of a combo box; a disabled or hidden
  /// control does nothing.
  /// </remarks>
  public override void DoDefaultAction() {
    if (this.Owner is { HasAccessiblePress: true, Enabled: true, Visible: true } owner)
      owner.PressAccessible();
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Asks the owner's <see cref="Control.QueryAccessibilityHelp"/> on every request, as Windows Forms
  /// does, so a <see cref="HelpProvider"/> or a handler answers with what is current; without a handler
  /// there is no help.
  /// </remarks>
  public override string? Help
      => this.Owner.QueryAccessibilityHelpArgs() is { } e ? e.HelpString : base.Help;

  /// <inheritdoc/>
  /// <remarks>
  /// Asks <see cref="Control.QueryAccessibilityHelp"/>: the file is its <see cref="QueryAccessibilityHelpEventArgs.HelpNamespace"/>,
  /// the topic its <see cref="QueryAccessibilityHelpEventArgs.HelpKeyword"/> read as a number (0 when it is none).
  /// </remarks>
  public override int GetHelpTopic(out string? fileName) {
    if (this.Owner.QueryAccessibilityHelpArgs() is not { } e)
      return base.GetHelpTopic(out fileName);

    fileName = e.HelpNamespace;
    return int.TryParse(e.HelpKeyword, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var topic) ? topic : 0;
  }

  /// <inheritdoc/>
  public override AccessibleStates State {
    get {
      var owner = this.Owner;
      var state = owner.AccessibleStateFlags;
      if (!owner.Enabled)
        state |= AccessibleStates.Unavailable;

      if (!owner.Visible)
        state |= AccessibleStates.Invisible;

      if (owner.CanFocus)
        state |= AccessibleStates.Focusable;

      if (owner.Focused)
        state |= AccessibleStates.Focused;

      return state;
    }
  }

  /// <inheritdoc/>
  public override Rectangle Bounds => this.Owner.AccessibleScreenBounds(new(0, 0, this.Owner.Width, this.Owner.Height));

  /// <inheritdoc/>
  /// <remarks>Past the control's own parts, a point on a child control answers with that child's element.</remarks>
  public override AccessibleObject? HitTest(int x, int y) {
    var hit = base.HitTest(x, y);
    if (!ReferenceEquals(hit, this) || !this.Owner.IsHandleCreated)
      return hit;

    var owner = this.Owner;
    return owner.GetChildAtPoint(owner.PointToClient(new(x, y)), GetChildAtPointSkip.Invisible) is { } child ? child.AccessibilityObject : this;
  }

  /// <inheritdoc/>
  /// <remarks>
  /// A control's element has the control's siblings for siblings and, when it has no parts of its own, its
  /// child controls for children, in the order of their <see cref="Control.Controls"/>.
  /// </remarks>
  public override AccessibleObject? Navigate(AccessibleNavigation navdir) {
    var owner = this.Owner;
    switch (navdir) {
      case AccessibleNavigation.FirstChild or AccessibleNavigation.LastChild when this.GetChildCount() == 0:
        var children = owner.Controls;
        return children.Count == 0 ? null : children[navdir == AccessibleNavigation.FirstChild ? 0 : children.Count - 1].AccessibilityObject;
      case AccessibleNavigation.Next or AccessibleNavigation.Previous when owner.Parent is { } parent:
        var index = parent.Controls.IndexOf(owner) + (navdir == AccessibleNavigation.Next ? 1 : -1);
        return index >= 0 && index < parent.Controls.Count ? parent.Controls[index].AccessibilityObject : null;
      case AccessibleNavigation.Up or AccessibleNavigation.Down or AccessibleNavigation.Left or AccessibleNavigation.Right when owner.Parent is { } parent:
        return NearestSibling(owner, parent, navdir);
      default:
        return base.Navigate(navdir);
    }
  }

  private static AccessibleObject? NearestSibling(Control owner, Control parent, AccessibleNavigation navdir) {
    var from = owner.Bounds;
    var (cx, cy) = (from.X + from.Width / 2, from.Y + from.Height / 2);
    Control? best = null;
    var bestDistance = long.MaxValue;
    foreach (Control sibling in parent.Controls) {
      if (ReferenceEquals(sibling, owner) || !sibling.Visible)
        continue;

      var to = sibling.Bounds;
      var inDirection = navdir switch {
        AccessibleNavigation.Up => to.Bottom <= from.Top,
        AccessibleNavigation.Down => to.Top >= from.Bottom,
        AccessibleNavigation.Left => to.Right <= from.Left,
        _ => to.Left >= from.Right,
      };
      if (!inDirection)
        continue;

      long dx = to.X + to.Width / 2 - cx, dy = to.Y + to.Height / 2 - cy;
      if (dx * dx + dy * dy < bestDistance)
        (best, bestDistance) = (sibling, dx * dx + dy * dy);
    }

    return best?.AccessibilityObject;
  }

  /// <inheritdoc/>
  public override void Focus() => this.Owner.Focus();

  /// <inheritdoc/>
  /// <remarks>The owner must be the live region: a <see cref="Label"/>, or a control of the application's that implements <see cref="IAutomationLiveRegion"/>.</remarks>
  /// <exception cref="InvalidOperationException">The owner is not an <see cref="IAutomationLiveRegion"/>.</exception>
  public override bool RaiseLiveRegionChanged() {
    if (this.Owner is not IAutomationLiveRegion region)
      throw new InvalidOperationException("The owner is not a live region: it does not implement IAutomationLiveRegion.");

    return this.Owner.NotifyLiveRegion(this.Name ?? "", region.LiveSetting);
  }

  /// <summary>Tells assistive technology that <paramref name="accEvent"/> happened to this element.</summary>
  public void NotifyClients(AccessibleEvent accEvent) => this.Owner.NotifyAccessible(accEvent, this);

  /// <summary>
  /// Tells assistive technology that <paramref name="accEvent"/> happened to the child at
  /// <paramref name="childID"/> (<see cref="AccessibleObject.GetChild"/>), or to this element for a negative id.
  /// </summary>
  public void NotifyClients(AccessibleEvent accEvent, int childID)
      => this.Owner.NotifyAccessible(accEvent, childID >= 0 && this.GetChild(childID) is { } child ? child : this);

  /// <summary>
  /// <see cref="NotifyClients(AccessibleEvent, int)"/> for the Win32 object id <paramref name="objectID"/>: the
  /// client area's (<c>OBJID_CLIENT</c>, -4) children by <paramref name="childID"/>; any other object, such as a
  /// scroll bar's, is the control's own.
  /// </summary>
  public void NotifyClients(AccessibleEvent accEvent, int objectID, int childID)
      => this.NotifyClients(accEvent, objectID == Control.ClientObjectId ? childID : -1);
}

/// <summary>The range of a slider, scroll bar or progress bar and where it stands.</summary>
/// <param name="Minimum">The least value.</param>
/// <param name="Maximum">The greatest value.</param>
/// <param name="Value">Where it stands.</param>
/// <param name="CanStep">Whether the user moves it, so a client may too (<see cref="Control.StepAccessible"/>).</param>
internal readonly record struct AccessibleRange(int Minimum, int Maximum, int Value, bool CanStep);
