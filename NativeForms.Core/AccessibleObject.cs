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
/// Shaped as Windows Forms' <c>AccessibleObject</c>. The backends publish the tree in their platform's
/// terms: a UI Automation provider on Windows, ATK objects on GTK (which AT-SPI carries to Orca), and
/// <c>NSAccessibilityElement</c>s on macOS. <see cref="Bounds"/> is in the owning control's client
/// coordinates; the backend converts it to the screen.
/// </para>
/// </remarks>
public class AccessibleObject {
  /// <summary>What the element is called, the first thing a screen reader says.</summary>
  public virtual string? Name => null;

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

  /// <summary>The element's value as text: a cell's content, a slider's position.</summary>
  public virtual string? Value => null;

  /// <summary>What the element is.</summary>
  public virtual AccessibleRole Role => AccessibleRole.Default;

  /// <summary>The element's states.</summary>
  public virtual AccessibleStates State => AccessibleStates.None;

  /// <summary>Where the element is, in its owning control's client coordinates; empty when it has no area.</summary>
  public virtual Rectangle Bounds => Rectangle.Empty;

  /// <summary>What <see cref="DoDefaultAction"/> does, in a word ("Press", "Expand", "Edit"), or null for nothing.</summary>
  public virtual string? DefaultAction => null;

  /// <summary>
  /// The element this one is a child of, or <see langword="null"/> for a control's own element, whose
  /// parent the platform knows from the control hierarchy.
  /// </summary>
  public virtual AccessibleObject? Parent => null;

  /// <summary>The control whose surface this element belongs to.</summary>
  public virtual Control? Owner => this.Parent?.Owner;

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

  /// <summary>Performs <see cref="DefaultAction"/>.</summary>
  public virtual void DoDefaultAction() { }

  /// <summary>Moves the keyboard focus (and, for an item, the selection) to this element.</summary>
  public virtual void Focus() { }

  /// <summary>The backend's native twin of this element (an ATK object, a UIA provider, an NSAccessibilityElement).</summary>
  internal object? PlatformData;
}

/// <summary>
/// The <see cref="AccessibleObject"/> of a control itself: name, description and role as the control's
/// <see cref="Control.AccessibleName"/>, <see cref="Control.AccessibleDescription"/> and
/// <see cref="Control.AccessibleRole"/> say, states from its enabled, visible and focus state plus what the
/// control adds (a check box's mark), bounds its client area.
/// </summary>
public class ControlAccessibleObject : AccessibleObject {
  /// <summary>Creates the element of <paramref name="owner"/>.</summary>
  public ControlAccessibleObject(Control owner) => this.Owner = owner;

  /// <inheritdoc/>
  public override Control Owner { get; }

  /// <inheritdoc/>
  public override string? Name => this.Owner.EffectiveAccessibleName;

  /// <inheritdoc/>
  public override string? Description => this.Owner.EffectiveAccessibleDescription;

  /// <inheritdoc/>
  public override AccessibleRole Role => this.Owner.EffectiveAccessibleRole;

  /// <inheritdoc/>
  /// <remarks>The owner's <see cref="Control.AccessibleDefaultActionDescription"/>.</remarks>
  public override string? DefaultAction => this.Owner.AccessibleDefaultActionDescription;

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
  public override Rectangle Bounds => new(0, 0, this.Owner.Width, this.Owner.Height);

  /// <inheritdoc/>
  public override void Focus() => this.Owner.Focus();
}
