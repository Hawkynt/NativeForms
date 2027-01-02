using System.Runtime.CompilerServices;

namespace Hawkynt.NativeForms;

/// <summary>
/// The active control of the containers Windows Forms derives from <c>ContainerControl</c> below the form — a
/// <see cref="UserControl"/> and a <see cref="SplitContainer"/>: the control inside one that has, or last had, the
/// focus. The record lives in a side table keyed by the container, written when the focus first lands inside it,
/// so a container the focus never enters costs nothing and <see cref="Control"/> carries no field for it.
/// </summary>
internal static class ContainerActivation {
  private static readonly ConditionalWeakTable<Control, Control> _active = new();

  /// <summary>Whether <paramref name="control"/> keeps an active control of its own, as a Windows Forms <c>ContainerControl</c> does.</summary>
  internal static bool IsContainer(Control control) => control is UserControl or SplitContainer;

  /// <summary>The control inside <paramref name="container"/> that has or last had the focus, or <see langword="null"/>; one removed from it since reads <see langword="null"/>.</summary>
  internal static Control? Get(Control container)
    => _active.TryGetValue(container, out var active) && container.IsAncestorOf(active) ? active : null;

  /// <summary>
  /// Makes <paramref name="value"/> the active control of <paramref name="container"/>, as Windows Forms'
  /// <c>ContainerControl.ActiveControl</c> setter: while the focus is inside the container it moves there now
  /// (to the container itself for <see langword="null"/>, where it can take it); otherwise the container only
  /// remembers it, and the focus goes there when the container is focused.
  /// </summary>
  /// <exception cref="ArgumentException"><paramref name="value"/> is not inside <paramref name="container"/>.</exception>
  internal static void Set(Control container, Control? value) {
    if (value is not null && !container.IsAncestorOf(value))
      throw new ArgumentException("The control is not inside this container, so it cannot be its active control.", nameof(value));

    var hadFocus = container.ContainsFocus;
    if (value is null)
      _active.Remove(container);
    else
      _active.AddOrUpdate(container, value);

    if (!hadFocus)
      return;

    if (value is null) {
      if (container.CanFocus)
        container.Focus();
    } else
      value.Focus();
  }

  /// <summary>
  /// Records <paramref name="gained"/> as the active control of every container between it and <paramref name="form"/>
  /// and lets each of them, innermost first, and then the form update its default button.
  /// </summary>
  internal static void FocusChanged(Form form, Control gained) {
    for (var parent = gained.Parent; parent is not null && !ReferenceEquals(parent, form); parent = parent.Parent)
      if (IsContainer(parent)) {
        _active.AddOrUpdate(parent, gained);
        if (parent is UserControl user)
          user.ActiveControlChanged();
        else if (parent is SplitContainer split)
          split.ActiveControlChanged();
      }

    form.ActiveControlChanged();
  }
}
