using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// What <see cref="ListBox"/>, <see cref="CheckedListBox"/> and <see cref="ComboBox"/> share: the items, how
/// an item becomes text and a value, and the data binding of Windows Forms' <c>ListControl</c> —
/// <see cref="DataSource"/>, <see cref="DisplayMember"/>, <see cref="ValueMember"/>,
/// <see cref="SelectedValue"/> and the formatting members — without reflection.
/// </summary>
/// <remarks>
/// <para>
/// A member <em>name</em> resolves through the item's <see cref="IBindableItem"/> lookup, which the
/// <c>[Bindable]</c> generator writes; an item without one shows itself, as Windows Forms does with a name it
/// cannot find. The typed <see cref="SetDisplayMember{T}"/> and <see cref="SetValueMember{T}"/> need no
/// lookup at all, and are what the WinForms importer writes whenever it knows the item type.
/// </para>
/// <para>
/// All of it lives in one part that is created the first time a binding member is used, so a list that
/// never binds pays one reference for it.
/// </para>
/// </remarks>
public abstract partial class ListControl : OwnerDrawnControl {
  private ListControlBinding? _binding;

  /// <summary>Creates the list with an empty <see cref="Items"/> collection.</summary>
  private protected ListControl() { }

  /// <summary>The items shown. Mutating this collection repaints the control.</summary>
  public ObservableList<object?> Items { get; } = new();

  /// <summary>
  /// Produces the text of an item. Defaults to <c>ToString()</c>; setting <see cref="DisplayMember"/> or a
  /// formatting member installs the binding's own text, and setting this afterwards replaces it entirely.
  /// </summary>
  public abstract Func<object?, string> DisplaySelector { get; set; }

  /// <summary>The selected item's index, or -1 for none.</summary>
  public abstract int SelectedIndex { get; set; }

  /// <summary>Whether the items are kept in order by their text, so the list cannot mirror a data source index by index.</summary>
  internal abstract bool ItemsSorted { get; }

  private ListControlBinding Part => _binding ??= new(this);

  /// <summary>
  /// Produces the value of an item, the reflection-free stand-in for <see cref="ValueMember"/>;
  /// <see langword="null"/> makes the item its own value. Setting <see cref="ValueMember"/> installs the
  /// binding's own selector.
  /// </summary>
  public Func<object?, object?>? ValueSelector {
    get => _binding?.ValueSelector;
    set => this.Part.ValueSelector = value;
  }

  /// <summary>
  /// The selected item's value — <see cref="ValueSelector"/> applied to the selected item, or the item itself
  /// without a selector. Assigning selects the first item whose value equals the given one, and clears the
  /// selection when none does.
  /// </summary>
  public object? SelectedValue {
    get {
      var index = this.SelectedIndex;
      if (index < 0 || index >= this.Items.Count)
        return null;

      var item = this.Items[index];
      return this.ValueSelector is { } selector ? selector(item) : item;
    }
    set {
      var selector = this.ValueSelector;
      for (var i = 0; i < this.Items.Count; ++i) {
        var item = this.Items[i];
        if (Equals(selector is null ? item : selector(item), value)) {
          this.SelectedIndex = i;
          return;
        }
      }

      this.SelectedIndex = -1;
    }
  }

  /// <summary>
  /// Where the items come from: an <see cref="System.Collections.IList"/>, an
  /// <see cref="System.ComponentModel.IListSource"/>, an <see cref="ObservableList{T}"/>, a
  /// <see cref="BindingSource"/> or any other sequence. A list that reports its changes — the observable
  /// list, a binding source, an <see cref="System.ComponentModel.IBindingList"/>, an
  /// <see cref="System.Collections.Specialized.INotifyCollectionChanged"/> collection — is followed, so an
  /// item added there shows up here; any other sequence is read once. Bound to a binding source, the
  /// selection and the source's <see cref="BindingSource.Position"/> move together. <see langword="null"/>
  /// unbinds and empties the list.
  /// </summary>
  public object? DataSource {
    get => _binding?.DataSource;
    set {
      if (value is null && _binding is null)
        return;

      this.Part.SetDataSource(value);
    }
  }

  /// <summary>
  /// Sets <see cref="DataSource"/> and says whether its first item is selected, as assigning the property does. Without that,
  /// the selected item stays selected where the new source has it, and nothing is selected otherwise. A
  /// <see cref="BindingSource"/> always decides by its position.
  /// </summary>
  public void SetDataSource(object? source, bool selectFirst) {
    if (source is not null || _binding is not null)
      this.Part.SetDataSource(source, selectFirst);
  }

  /// <summary>
  /// The name of the item property shown as its text, or empty for the item itself. The name resolves through
  /// the item's <see cref="IBindableItem"/> lookup (the <c>[Bindable]</c> generator); an item without the
  /// member shows itself. <see cref="SetDisplayMember{T}"/> binds the same thing through a typed selector.
  /// </summary>
  public string DisplayMember {
    get => _binding?.DisplayMember ?? string.Empty;
    set => this.Part.SetDisplayMember(value ?? string.Empty, null);
  }

  /// <summary>
  /// The name of the item property behind <see cref="SelectedValue"/>, or empty for the item itself. It
  /// resolves like <see cref="DisplayMember"/>; <see cref="SetValueMember{T}"/> is the typed form.
  /// </summary>
  public string ValueMember {
    get => _binding?.ValueMember ?? string.Empty;
    set => this.Part.SetValueMember(value ?? string.Empty, null);
  }

  /// <summary>
  /// The format an item's display value is written with when <see cref="FormattingEnabled"/> is on — any
  /// .NET format string the value understands (<c>C2</c> for currency, <c>d</c> for a short date).
  /// </summary>
  public string FormatString {
    get => _binding?.FormatString ?? string.Empty;
    set => this.Part.SetFormatString(value ?? string.Empty);
  }

  /// <summary>
  /// Whether an item's text goes through formatting: the <see cref="Format"/> event, then
  /// <see cref="FormatString"/> with <see cref="FormatInfo"/>. Off by default, as in Windows Forms, where
  /// the item's display value is written in the current culture.
  /// </summary>
  public bool FormattingEnabled {
    get => _binding?.FormattingEnabled ?? false;
    set {
      if (value == this.FormattingEnabled)
        return;

      this.Part.SetFormattingEnabled(value);
    }
  }

  /// <summary>The culture-specific formatting <see cref="FormatString"/> is applied with; <see langword="null"/> for the current culture.</summary>
  public IFormatProvider? FormatInfo {
    get => _binding?.FormatInfo;
    set {
      if (ReferenceEquals(value, this.FormatInfo))
        return;

      this.Part.SetFormatInfo(value);
    }
  }

  /// <summary>The search behind the lists' <c>FindString</c> and <c>FindStringExact</c>: the first item after
  /// <paramref name="startIndex"/>, wrapping, whose display text starts with or is <paramref name="s"/>, ignoring case.</summary>
  private protected int FindItem(string? s, int startIndex, bool exact) {
    var count = this.Items.Count;
    if (s is null || count == 0)
      return -1;

    if (startIndex < -1 || startIndex >= count)
      throw new ArgumentOutOfRangeException(nameof(startIndex), startIndex, null);

    for (var step = 1; step <= count; ++step) {
      var i = (startIndex + step) % count;
      var text = this.DisplaySelector(this.Items[i]);
      if (exact ? string.Equals(text, s, StringComparison.CurrentCultureIgnoreCase) : text.StartsWith(s, StringComparison.CurrentCultureIgnoreCase))
        return i;
    }

    return -1;
  }

  /// <summary>The search by a typed letter: the next item after <paramref name="after"/> (-1 for none), wrapping, whose display
  /// text starts with <paramref name="letter"/>, ignoring case, or -1. Every letter searches on its own, as in the native lists.</summary>
  private protected int FindLetter(char letter, int after) {
    var count = this.Items.Count;
    var upper = char.ToUpperInvariant(letter);
    for (var step = 1; step <= count; ++step) {
      var i = (after + step) % count;
      if (this.DisplaySelector(this.Items[i]) is { Length: > 0 } text && char.ToUpperInvariant(text[0]) == upper)
        return i;
    }

    return -1;
  }

  /// <summary>The text the list shows for <paramref name="item"/>: <see cref="DisplaySelector"/> applied to it, empty for <see langword="null"/>.</summary>
  public string GetItemText(object? item) => item is null ? string.Empty : this.DisplaySelector(item) ?? string.Empty;

  /// <summary>
  /// Shows each item through a typed selector instead of a member name — no lookup, checked by the compiler,
  /// and what the WinForms importer writes for <c>DisplayMember = "Name"</c> once it knows the item type. An
  /// item that is not a <typeparamref name="T"/> shows as empty. Formatting applies to the selected value as
  /// it does to a named member.
  /// </summary>
  /// <typeparam name="T">The item type.</typeparam>
  /// <param name="member">Reads the display value off an item.</param>
  /// <param name="name">What <see cref="DisplayMember"/> reports, usually the property's name; empty when omitted.</param>
  /// <exception cref="ArgumentNullException"><paramref name="member"/> is <see langword="null"/>.</exception>
  public void SetDisplayMember<T>(Func<T, object?> member, string? name = null) {
    ArgumentNullException.ThrowIfNull(member);
    this.Part.SetDisplayMember(name ?? string.Empty, item => item is T typed ? member(typed) : null);
  }

  /// <summary>The typed form of <see cref="ValueMember"/>: each item's value through a selector instead of a name.</summary>
  /// <typeparam name="T">The item type.</typeparam>
  /// <param name="member">Reads the value off an item.</param>
  /// <param name="name">What <see cref="ValueMember"/> reports, usually the property's name; empty when omitted.</param>
  /// <exception cref="ArgumentNullException"><paramref name="member"/> is <see langword="null"/>.</exception>
  public void SetValueMember<T>(Func<T, object?> member, string? name = null) {
    ArgumentNullException.ThrowIfNull(member);
    this.Part.SetValueMember(name ?? string.Empty, item => item is T typed ? member(typed) : null);
  }

  /// <summary>Raised when <see cref="DataSource"/> changes.</summary>
  public event EventHandler? DataSourceChanged {
    add => this.Part.DataSourceChanged += value;
    remove => _binding?.DataSourceChanged -= value;
  }

  /// <summary>Raised when <see cref="DisplayMember"/> changes.</summary>
  public event EventHandler? DisplayMemberChanged {
    add => this.Part.DisplayMemberChanged += value;
    remove => _binding?.DisplayMemberChanged -= value;
  }

  /// <summary>Raised when <see cref="ValueMember"/> changes.</summary>
  public event EventHandler? ValueMemberChanged {
    add => this.Part.ValueMemberChanged += value;
    remove => _binding?.ValueMemberChanged -= value;
  }

  /// <summary>Raised when <see cref="FormatString"/> changes.</summary>
  public event EventHandler? FormatStringChanged {
    add => this.Part.FormatStringChanged += value;
    remove => _binding?.FormatStringChanged -= value;
  }

  /// <summary>Raised when <see cref="FormattingEnabled"/> changes.</summary>
  public event EventHandler? FormattingEnabledChanged {
    add => this.Part.FormattingEnabledChanged += value;
    remove => _binding?.FormattingEnabledChanged -= value;
  }

  /// <summary>Raised when <see cref="FormatInfo"/> changes.</summary>
  public event EventHandler? FormatInfoChanged {
    add => this.Part.FormatInfoChanged += value;
    remove => _binding?.FormatInfoChanged -= value;
  }

  /// <summary>Raised when <see cref="SelectedValue"/> may have changed: with every selection change, and when <see cref="ValueMember"/> changes.</summary>
  public event EventHandler? SelectedValueChanged {
    add => this.Part.SelectedValueChanged += value;
    remove => _binding?.SelectedValueChanged -= value;
  }

  /// <summary>
  /// Raised for each item's text while <see cref="FormattingEnabled"/> is on, before
  /// <see cref="FormatString"/> applies: a handler that sets <see cref="ConvertEventArgs.Value"/> to a string
  /// decides the text. The arguments are reused from item to item, so do not keep them.
  /// </summary>
  public event EventHandler<ListControlConvertEventArgs>? Format {
    add => this.Part.Format += value;
    remove => _binding?.Format -= value;
  }

  /// <summary>
  /// Called when <see cref="SelectedIndex"/> changed, as WinForms' <c>ListControl.OnSelectedIndexChanged</c>: moves a bound
  /// <see cref="BindingSource"/> along and raises <see cref="SelectedValueChanged"/>. <see cref="ListBox"/> and
  /// <see cref="ComboBox"/> raise their <c>SelectedIndexChanged</c> after it; an override calls the base.
  /// </summary>
  protected virtual void OnSelectedIndexChanged(EventArgs e) => this.OnListSelectionChanged();

  /// <summary>The selection changed without an event: the bindings follow it.</summary>
  internal void TellBindingsOfSelection() => this.TellBindings(nameof(this.SelectedIndex), "SelectedItem", nameof(this.SelectedValue), nameof(this.Text));

  /// <summary>Drops the selection without an event, before a new set of items gets its own.</summary>
  internal abstract void ForgetSelection();

  /// <summary>The selection moved; the subclasses call this from their selection-changed path.</summary>
  private protected void OnListSelectionChanged() => _binding?.OnSelectionChanged();
}
