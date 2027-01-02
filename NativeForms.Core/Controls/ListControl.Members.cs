using System.Collections;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// WinForms' protected ListControl members (#765), for subclasses of ListBox and ComboBox: what may be selected, the
// bound currency manager, reading an item's member, and refreshing or replacing items.
public abstract partial class ListControl {
  /// <summary>Whether the list lets the user select items, as WinForms; a <see cref="ListBox"/> with <see cref="SelectionMode.None"/> does not.</summary>
  protected virtual bool AllowSelection => true;

  /// <summary>The currency manager of the <see cref="BindingSource"/> the list is bound to, or <see langword="null"/> for any other <see cref="DataSource"/>.</summary>
  protected CurrencyManager? DataManager => _binding?.Manager;

  /// <summary>The value <see cref="DisplayMember"/> (or <see cref="SetDisplayMember{T}"/>) reads off <paramref name="item"/>, unformatted; the item itself without one.</summary>
  protected object? FilterItemOnProperty(object? item) => item is null ? null : _binding is { } binding ? binding.DisplayValue(item) : item;

  /// <summary>
  /// The value of the member <paramref name="field"/> of <paramref name="item"/>, as WinForms: the last part of a dotted
  /// path, resolved through the item's <c>[Bindable]</c> lookup; the item itself when it has no such member or
  /// <paramref name="field"/> is empty.
  /// </summary>
  protected object? FilterItemOnProperty(object? item, string? field) => ListControlBinding.Member(item, field);

  /// <summary>Shows the item at <paramref name="index"/> afresh after it changed, as WinForms: its text is read again (a sorted list puts it in place).</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not an item's.</exception>
  protected virtual void RefreshItem(int index) {
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Items.Count);
    this.Items[index] = this.Items[index];
  }

  /// <summary>Shows every item afresh, as <see cref="RefreshItem"/> does one.</summary>
  protected virtual void RefreshItems() {
    for (var i = 0; i < this.Items.Count; ++i)
      this.Items[i] = this.Items[i];
  }

  /// <summary>Puts <paramref name="value"/> in place of the item at <paramref name="index"/>, as WinForms' <c>SetItemCore</c>.</summary>
  protected virtual void SetItemCore(int index, object value) => this.Items[index] = value;

  /// <summary>Replaces every item with those of <paramref name="items"/>, as WinForms' <c>SetItemsCore</c>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
  protected virtual void SetItemsCore(IList items) {
    ArgumentNullException.ThrowIfNull(items);
    var copy = new object?[items.Count];
    items.CopyTo(copy, 0);
    this.Items.ReplaceAll(copy);
  }
}
