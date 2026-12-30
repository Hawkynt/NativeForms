using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// One action link of an <see cref="InfoBar"/>, such as "Reload" or "Ignore". The bar lays its actions
/// out in collection order, right-aligned before the close button; each raises its own
/// <see cref="Click"/> and may carry a hover tip.
/// </summary>
public sealed partial class InfoBarAction {
  /// <summary>Creates an action with the given link text.</summary>
  /// <param name="text">The link text; <see langword="null"/> is treated as empty.</param>
  public InfoBarAction(string text) => this.Text = text;

  /// <summary>The owning bar, or <see langword="null"/> while detached.</summary>
  internal InfoBar? Owner { get; set; }

  /// <summary>The link text. Setting it re-lays out the owning bar.</summary>
  public string Text {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Owner?.OnActionsChanged();
    }
  } = string.Empty;

  /// <summary>The tip shown while the pointer rests on the link; <see langword="null"/> or empty shows none.</summary>
  public string? ToolTipText { get; set; }

  /// <summary>Arbitrary caller data.</summary>
  public object? Tag { get; set; }

  /// <summary>Raised when the link is clicked, or activated with Enter or Space while focused.</summary>
  public event EventHandler? Click;

  /// <summary>Raises <see cref="Click"/> as if the user had clicked the link.</summary>
  public void PerformClick() => this.Click?.Invoke(this, EventArgs.Empty);
}

/// <summary>The ordered <see cref="InfoBar.Actions"/> of an <see cref="InfoBar"/>.</summary>
public sealed partial class InfoBarActionCollection : IReadOnlyList<InfoBarAction> {
  private readonly InfoBar _owner;
  private readonly List<InfoBarAction> _items = [];

  internal InfoBarActionCollection(InfoBar owner) => _owner = owner;

  /// <summary>The number of actions.</summary>
  public int Count => _items.Count;

  /// <summary>The action at the given index.</summary>
  public InfoBarAction this[int index] => _items[index];

  /// <summary>The index of the action, or -1 when it is not part of this bar.</summary>
  public int IndexOf(InfoBarAction action) => _items.IndexOf(action);

  /// <summary>Whether the action is part of this bar.</summary>
  public bool Contains(InfoBarAction action) => _items.Contains(action);

  /// <summary>Appends an action and returns it. An action on another bar moves here.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
  public InfoBarAction Add(InfoBarAction action) {
    this.Insert(_items.Count, action);
    return action;
  }

  /// <summary>Appends an action with the given link text and returns it.</summary>
  public InfoBarAction Add(string text) => this.Add(new InfoBarAction(text));

  /// <summary>Inserts an action at the given index. An action on another bar moves here.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
  public void Insert(int index, InfoBarAction action) {
    ArgumentNullException.ThrowIfNull(action);
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _items.Count);
    action.Owner?.Actions.Remove(action);
    _items.Insert(Math.Min(index, _items.Count), action);
    action.Owner = _owner;
    _owner.OnActionsChanged();
  }

  /// <summary>Removes an action; returns whether it was present.</summary>
  public bool Remove(InfoBarAction action) {
    var index = _items.IndexOf(action);
    if (index < 0)
      return false;

    this.RemoveAt(index);
    return true;
  }

  /// <summary>Removes the action at the given index.</summary>
  public void RemoveAt(int index) {
    var action = _items[index];
    _items.RemoveAt(index);
    action.Owner = null;
    _owner.OnActionsChanged();
  }

  /// <summary>Removes every action.</summary>
  public void Clear() {
    if (_items.Count == 0)
      return;

    foreach (var action in _items)
      action.Owner = null;

    _items.Clear();
    _owner.OnActionsChanged();
  }

  /// <inheritdoc/>
  public IEnumerator<InfoBarAction> GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
