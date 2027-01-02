using System.Collections;
using System.ComponentModel;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// The choices of a combo box, domain or list column as Windows Forms names them: Items, DataSource, DisplayMember
// and ValueMember, and how the list shows (Sorted, MaxDropDownItems,
// DropDownWidth, DisplayStyle). They live in a part made on first use, so a column that never offers choices carries one null.
public sealed partial class DataGridViewColumn {
  private ChoiceSource? _choiceSource;

  private ChoiceSource Source => _choiceSource ??= new();

  /// <summary>
  /// The choices a <see cref="DataGridViewColumnKind.ComboBox"/>, <see cref="DataGridViewColumnKind.DomainUpDown"/>
  /// or <see cref="DataGridViewColumnKind.ListBox"/> cell offers when neither <see cref="ItemsSelector"/> nor
  /// <see cref="DataSource"/> is set, as WinForms' <c>DataGridViewComboBoxColumn.Items</c>.
  /// </summary>
  public ObservableList<object?> Items {
    get {
      var source = this.Source;
      if (source.Items is null) {
        source.Items = [];
        source.Items.ListChanged += (_, _) => source.SortedItems = null;
      }

      return source.Items;
    }
  }

  /// <summary>
  /// Whether the <see cref="Items"/> choices are offered sorted by their display text, as WinForms'
  /// <c>DataGridViewComboBoxColumn.Sorted</c>; choices from <see cref="DataSource"/> or <see cref="ItemsSelector"/> keep
  /// their order (WinForms refuses <c>Sorted</c> with a data source).
  /// </summary>
  public bool Sorted {
    get => _choiceSource?.Sorted ?? false;
    set {
      var source = this.Source;
      source.Sorted = value;
      source.SortedItems = null;
      this.DisplayTextCache = null;
    }
  }

  /// <summary>Whether typing while the choice popup is open moves to the first choice whose display text starts with
  /// the typed text, ignoring case; a keystroke that matches nothing any more starts a new search. <see langword="true"/>
  /// by default, as in WinForms.</summary>
  public bool AutoComplete {
    get => !(_choiceSource?.NoAutoComplete ?? false);
    set {
      if (value != this.AutoComplete)
        this.Source.NoAutoComplete = !value;
    }
  }

  /// <summary>The most choices the popup shows before it scrolls; <c>8</c> by default, as in WinForms; at least 1.</summary>
  public int MaxDropDownItems {
    get => _choiceSource?.MaxDropDownItems ?? 8;
    set => this.Source.MaxDropDownItems = Math.Max(1, value);
  }

  /// <summary>The width of the choice popup; it is never narrower than the cell, so the default (<c>1</c>, as in WinForms) is the cell's width.</summary>
  public int DropDownWidth {
    get => _choiceSource?.DropDownWidth ?? 1;
    set => this.Source.DropDownWidth = Math.Max(1, value);
  }

  /// <summary>
  /// How the cell shows that a list opens there: a drop-down arrow (<see cref="DataGridViewComboBoxDisplayStyle.DropDownButton"/>,
  /// the default, and <see cref="DataGridViewComboBoxDisplayStyle.ComboBox"/>) or nothing but its text
  /// (<see cref="DataGridViewComboBoxDisplayStyle.Nothing"/>).
  /// </summary>
  public DataGridViewComboBoxDisplayStyle DisplayStyle {
    get => _choiceSource?.DisplayStyle ?? DataGridViewComboBoxDisplayStyle.DropDownButton;
    set => this.Source.DisplayStyle = value;
  }

  /// <summary>Whether <see cref="DisplayStyle"/> applies to the current cell only, every other cell showing just its text.</summary>
  public bool DisplayStyleForCurrentCellOnly {
    get => _choiceSource?.ForCurrentCellOnly ?? false;
    set => this.Source.ForCurrentCellOnly = value;
  }

  /// <summary>Whether a cell of the column, current or not, draws the drop-down arrow.</summary>
  internal bool ShowsDropDownArrow(bool current)
    => _choiceSource is not { } source || source.DisplayStyle != DataGridViewComboBoxDisplayStyle.Nothing && (current || !source.ForCurrentCellOnly);

  /// <summary>
  /// The list whose items are the choices when no <see cref="ItemsSelector"/> is set: a list (read live), an
  /// <see cref="IListSource"/> such as a <c>DataTable</c>, or any other sequence (read when set). Pair it with
  /// <see cref="ItemDisplaySelector"/>/<see cref="ItemValueSelector"/>, or name the members with
  /// <see cref="DisplayMember"/>/<see cref="ValueMember"/>.
  /// </summary>
  public object? DataSource {
    get => _choiceSource?.DataSource;
    set {
      var source = this.Source;
      source.DataSource = value;
      source.Choices = value switch {
        null => null,
        IListSource listSource => Wrap(listSource.GetList()),
        string text => [text],
        IEnumerable sequence => Wrap(sequence),
        var single => [single],
      };
      this.DisplayTextCache = null;
    }
  }

  private static IReadOnlyList<object?> Wrap(IEnumerable sequence) => sequence switch {
    IReadOnlyList<object?> list => list,
    IList list => new LiveList(list),
    _ => [.. sequence.Cast<object?>()],
  };

  /// <summary>
  /// Maps a choice to the value a cell holds and a pick stores, as WinForms' <c>ValueMember</c>; <see langword="null"/>
  /// (the default) stores the choice itself. With it, the closed cell shows the display text of the choice whose value
  /// it holds, and editing starts on that choice.
  /// </summary>
  public Func<object?, object?>? ItemValueSelector {
    get => field;
    set {
      field = value;
      this.DisplayTextCache = null;
    }
  }

  /// <summary>
  /// The member of each choice shown as its text, by name, through the choices' <c>[Bindable]</c> lookup; <c>""</c>
  /// (the default) for none. Sets <see cref="ItemDisplaySelector"/> and, while <see cref="ValueMember"/> is empty,
  /// <see cref="ItemValueSelector"/> too, as WinForms takes either member for the other.
  /// </summary>
  public string DisplayMember {
    get => _choiceSource?.DisplayMember ?? string.Empty;
    set => this.SetMembers(value ?? string.Empty, this.ValueMember);
  }

  /// <summary>
  /// The member of each choice the cell holds, by name, through the choices' <c>[Bindable]</c> lookup; <c>""</c> (the
  /// default) for none. Sets <see cref="ItemValueSelector"/> and, while <see cref="DisplayMember"/> is empty,
  /// <see cref="ItemDisplaySelector"/> too.
  /// </summary>
  public string ValueMember {
    get => _choiceSource?.ValueMember ?? string.Empty;
    set => this.SetMembers(this.DisplayMember, value ?? string.Empty);
  }

  private void SetMembers(string display, string value) {
    var source = this.Source;
    var hadDisplay = source.DisplayMember.Length > 0 || source.ValueMember.Length > 0;
    source.DisplayMember = display;
    source.ValueMember = value;
    source.Display = default;
    source.Value = default;
    var any = display.Length > 0 || value.Length > 0;
    if (any) {
      this.ItemDisplaySelector = this.ReadDisplayMember;
      this.ItemValueSelector = this.ReadValueMember;
    } else if (hadDisplay) {
      this.ItemDisplaySelector = null;
      this.ItemValueSelector = null;
    }
  }

  private string ReadDisplayMember(object? choice) {
    var source = _choiceSource!;
    var name = source.DisplayMember.Length > 0 ? source.DisplayMember : source.ValueMember;
    return Convert.ToString(Read(choice, name, ref source.Display), System.Globalization.CultureInfo.CurrentCulture) ?? string.Empty;
  }

  private object? ReadValueMember(object? choice) {
    var source = _choiceSource!;
    return Read(choice, source.ValueMember.Length > 0 ? source.ValueMember : source.DisplayMember, ref source.Value);
  }

  /// <summary>A choice's member by name, resolved once per choice type; the choice itself when it has no such member.</summary>
  private static object? Read(object? choice, string name, ref MemberCache cache) {
    if (choice is null)
      return null;

    var type = choice.GetType();
    if (cache.Type != type)
      cache = new(type, BindableMembers.Find(choice, name));

    return cache.Accessor is { } accessor ? accessor(choice) : choice;
  }

  /// <summary>Whether the column offers choices: an <see cref="ItemsSelector"/>, a <see cref="DataSource"/> or <see cref="Items"/>.</summary>
  /// <summary>Whether a cell of the column was given choices of its own (<see cref="DataGridViewComboBoxCell.Items"/>).</summary>
  internal bool HasCellChoices { get; set; }

  internal bool HasChoices => this.ItemsSelector is not null || _choiceSource is { } source && (source.Choices is not null || source.Items is { Count: > 0 });

  /// <summary>The choices a cell of <paramref name="item"/> offers.</summary>
  internal IReadOnlyList<object?> Choices(object? item)
    => this.ItemsSelector is { } selector ? selector(item)
      : _choiceSource is not { } source ? []
      : source.Choices ?? (source.Sorted && source.Items is { } items ? source.SortedItems ??= this.SortByText(items) : source.Items) ?? [];

  private object?[] SortByText(ObservableList<object?> items) {
    var sorted = items.ToArray();
    var display = this.ItemDisplaySelector;
    Array.Sort(sorted, (a, b) => string.Compare(display?.Invoke(a) ?? a?.ToString(), display?.Invoke(b) ?? b?.ToString(), StringComparison.CurrentCulture));
    return sorted;
  }

  /// <summary>The value a cell holds for <paramref name="choice"/>.</summary>
  internal object? ChoiceValue(object? choice) => this.ItemValueSelector is { } value ? value(choice) : choice;

  private readonly record struct MemberCache(Type? Type, Func<object?, object?>? Accessor);

  private sealed partial class ChoiceSource {
    public ObservableList<object?>? Items;
    public object? DataSource;
    public IReadOnlyList<object?>? Choices;
    public string DisplayMember = string.Empty;
    public string ValueMember = string.Empty;
    public MemberCache Display;
    public MemberCache Value;
    public bool Sorted;
    public IReadOnlyList<object?>? SortedItems;
    public int MaxDropDownItems = 8;
    public int DropDownWidth = 1;
    public DataGridViewComboBoxDisplayStyle DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton;
    public bool ForCurrentCellOnly;
    public bool NoAutoComplete;
  }

  /// <summary>A non-generic list read as it is now.</summary>
  private sealed partial class LiveList(IList list) : IReadOnlyList<object?> {
    public object? this[int index] => list[index];

    public int Count => list.Count;

    public IEnumerator<object?> GetEnumerator() {
      foreach (var item in list)
        yield return item;
    }

    IEnumerator IEnumerable.GetEnumerator() => list.GetEnumerator();
  }
}
