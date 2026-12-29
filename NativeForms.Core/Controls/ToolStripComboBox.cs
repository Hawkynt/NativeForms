using System.Diagnostics.CodeAnalysis;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A tool strip item hosting the toolkit's <see cref="NativeForms.ComboBox"/> — the filter or zoom
/// picker of a toolbar, the counterpart of WinForms <c>ToolStripComboBox</c>. It is a
/// <see cref="ToolStripControlHost"/>, so the bar places the combo in the item's slot and hides it
/// while the item sits in the overflow, where the item is listed with the combo's text.
/// </summary>
public class ToolStripComboBox : ToolStripControlHost {
  /// <inheritdoc/>
  private protected override Padding WindowsFormsMargin(bool status) => new(1, 0, 1, 0);

  private static readonly object _dropDownStyleChangedEvent = new();
  private static readonly object _textUpdateEvent = new();
  private static readonly object _selectedIndexChangedEvent = new();
  private static readonly object _dropDownEvent = new();
  private static readonly object _dropDownClosedEvent = new();
  private static readonly object _selectionChangeCommittedEvent = new();

  /// <summary>Creates an item hosting a new, empty combo box, 121 pixels wide like its WinForms
  /// namesake.</summary>
  public ToolStripComboBox()
      : base(new ComboBox()) {
    this.HostWidth = 121;
    this.ComboBox.TextChanged += this.OnComboBoxChanged;
    this.ComboBox.SelectedIndexChanged += this.OnComboBoxChanged;
    this.ComboBox.Items.ListChanged += this.OnComboBoxChanged; // clearing the list or removing the selected item raises neither
  }

  /// <summary>Creates the item with a <see cref="ToolStripItem.Name"/>, as Windows Forms' <c>ToolStripComboBox(string)</c> does.</summary>
  /// <param name="name">The item's name; <see langword="null"/> for none.</param>
  public ToolStripComboBox(string? name) : this() => this.Name = name!;

  /// <summary>The hosted combo box.</summary>
  public ComboBox ComboBox => (ComboBox)this.Control;

  /// <summary>The items in the list.</summary>
  public ObservableList<object?> Items => this.ComboBox.Items;

  /// <summary>The selected item's index, or -1 for none.</summary>
  public int SelectedIndex {
    get => this.ComboBox.SelectedIndex;
    set => this.ComboBox.SelectedIndex = value;
  }

  /// <summary>The selected item, or <see langword="null"/> for none.</summary>
  public object? SelectedItem {
    get => this.ComboBox.SelectedItem;
    set => this.ComboBox.SelectedItem = value;
  }

  /// <summary>
  /// The combo's visible text: what is typed in the editable style, the selected item's text in the
  /// closed one (assigning selects the item with that text). Hides the item caption on purpose, as
  /// in WinForms; the caption mirrors it, which is what the overflow menu lists.
  /// </summary>
  public new string Text {
    get => this.ComboBox.Text;
    set => this.ComboBox.Text = value;
  }

  /// <summary>Whether the field is editable (<see cref="ComboBoxStyle.DropDown"/>) or closed
  /// (<see cref="ComboBoxStyle.DropDownList"/>).</summary>
  public ComboBoxStyle DropDownStyle {
    get => this.ComboBox.DropDownStyle;
    set => this.ComboBox.DropDownStyle = value;
  }

  /// <summary>How many rows the open list shows before it scrolls.</summary>
  public int MaxDropDownItems {
    get => this.ComboBox.MaxDropDownItems;
    set => this.ComboBox.MaxDropDownItems = value;
  }

  /// <summary>How typing in the editable style completes against the items.</summary>
  public AutoCompleteMode AutoCompleteMode {
    get => this.ComboBox.AutoCompleteMode;
    set => this.ComboBox.AutoCompleteMode = value;
  }

  /// <summary>The greyed hint shown while nothing is selected or typed.</summary>
  public string PlaceholderText {
    get => this.ComboBox.PlaceholderText;
    set => this.ComboBox.PlaceholderText = value;
  }

  /// <summary>Whether the list is open; settable.</summary>
  public bool DroppedDown {
    get => this.ComboBox.DroppedDown;
    set => this.ComboBox.DroppedDown = value;
  }

  /// <summary>Where the editable style's completion finds its suggestions; see
  /// <see cref="ComboBox.AutoCompleteSource"/>.</summary>
  public AutoCompleteSource AutoCompleteSource {
    get => this.ComboBox.AutoCompleteSource;
    set => this.ComboBox.AutoCompleteSource = value;
  }

  /// <summary>The suggestions of <see cref="AutoCompleteSource.CustomSource"/>.</summary>
  [AllowNull]
  public AutoCompleteStringCollection AutoCompleteCustomSource {
    get => this.ComboBox.AutoCompleteCustomSource;
    set => this.ComboBox.AutoCompleteCustomSource = value;
  }

  /// <summary>The open list's height in pixels; see <see cref="ComboBox.DropDownHeight"/>.</summary>
  public int DropDownHeight {
    get => this.ComboBox.DropDownHeight;
    set => this.ComboBox.DropDownHeight = value;
  }

  /// <summary>The open list's width in pixels; never narrower than the field.</summary>
  public int DropDownWidth {
    get => this.ComboBox.DropDownWidth;
    set => this.ComboBox.DropDownWidth = value;
  }

  /// <summary>Whether the open list shows only whole rows.</summary>
  public bool IntegralHeight {
    get => this.ComboBox.IntegralHeight;
    set => this.ComboBox.IntegralHeight = value;
  }

  /// <summary>How the field is drawn; see <see cref="ComboBox.FlatStyle"/>.</summary>
  public FlatStyle FlatStyle {
    get => this.ComboBox.FlatStyle;
    set => this.ComboBox.FlatStyle = value;
  }

  /// <summary>The most characters the editable style accepts; 0 means unlimited.</summary>
  public int MaxLength {
    get => this.ComboBox.MaxLength;
    set => this.ComboBox.MaxLength = value;
  }

  /// <summary>Whether the items are kept in alphabetical order.</summary>
  public bool Sorted {
    get => this.ComboBox.Sorted;
    set => this.ComboBox.Sorted = value;
  }

  /// <summary>The first selected character of the editable field; 0 in the closed style.</summary>
  public int SelectionStart {
    get => this.ComboBox.SelectionStart;
    set => this.ComboBox.SelectionStart = value;
  }

  /// <summary>The number of selected characters of the editable field; 0 in the closed style.</summary>
  public int SelectionLength {
    get => this.ComboBox.SelectionLength;
    set => this.ComboBox.SelectionLength = value;
  }

  /// <summary>The selected text of the editable field; assigning replaces the selection.</summary>
  public string SelectedText {
    get => this.ComboBox.SelectedText;
    set => this.ComboBox.SelectedText = value;
  }

  /// <summary>Selects <paramref name="length"/> characters of the editable field from <paramref name="start"/>.</summary>
  public void Select(int start, int length) => this.ComboBox.Select(start, length);

  /// <summary>Selects the whole text of the editable field.</summary>
  public void SelectAll() => this.ComboBox.SelectAll();

  /// <summary>The index of the first item whose text starts with <paramref name="s"/>, ignoring case; -1 for none.</summary>
  public int FindString(string? s) => this.ComboBox.FindString(s);

  /// <summary>As <see cref="FindString(string?)"/>, starting after <paramref name="startIndex"/> and wrapping.</summary>
  public int FindString(string? s, int startIndex) => this.ComboBox.FindString(s, startIndex);

  /// <summary>The index of the first item whose text is <paramref name="s"/>, ignoring case; -1 for none.</summary>
  public int FindStringExact(string? s) => this.ComboBox.FindStringExact(s);

  /// <summary>As <see cref="FindStringExact(string?)"/>, starting after <paramref name="startIndex"/> and wrapping.</summary>
  public int FindStringExact(string? s, int startIndex) => this.ComboBox.FindStringExact(s, startIndex);

  /// <summary>The height of item <paramref name="index"/>'s row in the open list.</summary>
  public int GetItemHeight(int index) => this.ComboBox.GetItemHeight(index);

  /// <summary>Opens a batch of item changes; see <see cref="ComboBox.BeginUpdate"/>.</summary>
  public void BeginUpdate() => this.ComboBox.BeginUpdate();

  /// <summary>Closes a batch opened by <see cref="BeginUpdate"/>.</summary>
  public void EndUpdate() => this.ComboBox.EndUpdate();

  /// <summary>Raised when <see cref="DropDownStyle"/> changed.</summary>
  public event EventHandler? DropDownStyleChanged {
    add {
      if (this.AddItemHandler(_dropDownStyleChangedEvent, value))
        this.ComboBox.DropDownStyleChanged += this.ForwardDropDownStyleChanged;
    }
    remove {
      if (this.RemoveItemHandler(_dropDownStyleChangedEvent, value))
        this.ComboBox.DropDownStyleChanged -= this.ForwardDropDownStyleChanged;
    }
  }

  private void ForwardDropDownStyleChanged(object? sender, EventArgs e) => (this.ItemHandler(_dropDownStyleChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raised when the user edits the field's text, before <see cref="ToolStripControlHost.TextChanged"/>;
  /// never for text set in code.</summary>
  public event EventHandler? TextUpdate {
    add {
      if (this.AddItemHandler(_textUpdateEvent, value))
        this.ComboBox.TextUpdate += this.ForwardTextUpdate;
    }
    remove {
      if (this.RemoveItemHandler(_textUpdateEvent, value))
        this.ComboBox.TextUpdate -= this.ForwardTextUpdate;
    }
  }

  private void ForwardTextUpdate(object? sender, EventArgs e) => (this.ItemHandler(_textUpdateEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raised when the selection changes.</summary>
  public event EventHandler? SelectedIndexChanged {
    add {
      if (this.AddItemHandler(_selectedIndexChangedEvent, value))
        this.ComboBox.SelectedIndexChanged += this.ForwardSelectedIndexChanged;
    }
    remove {
      if (this.RemoveItemHandler(_selectedIndexChangedEvent, value))
        this.ComboBox.SelectedIndexChanged -= this.ForwardSelectedIndexChanged;
    }
  }

  private void ForwardSelectedIndexChanged(object? sender, EventArgs e) => (this.ItemHandler(_selectedIndexChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raised when the list opens.</summary>
  public event EventHandler? DropDown {
    add {
      if (this.AddItemHandler(_dropDownEvent, value))
        this.ComboBox.DropDown += this.ForwardDropDown;
    }
    remove {
      if (this.RemoveItemHandler(_dropDownEvent, value))
        this.ComboBox.DropDown -= this.ForwardDropDown;
    }
  }

  private void ForwardDropDown(object? sender, EventArgs e) => (this.ItemHandler(_dropDownEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raised when the list closes.</summary>
  public event EventHandler? DropDownClosed {
    add {
      if (this.AddItemHandler(_dropDownClosedEvent, value))
        this.ComboBox.DropDownClosed += this.ForwardDropDownClosed;
    }
    remove {
      if (this.RemoveItemHandler(_dropDownClosedEvent, value))
        this.ComboBox.DropDownClosed -= this.ForwardDropDownClosed;
    }
  }

  private void ForwardDropDownClosed(object? sender, EventArgs e) => (this.ItemHandler(_dropDownClosedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raised when the user commits a pick from the list — not for a selection set in code.</summary>
  public event EventHandler? SelectionChangeCommitted {
    add {
      if (this.AddItemHandler(_selectionChangeCommittedEvent, value))
        this.ComboBox.SelectionChangeCommitted += this.ForwardSelectionChangeCommitted;
    }
    remove {
      if (this.RemoveItemHandler(_selectionChangeCommittedEvent, value))
        this.ComboBox.SelectionChangeCommitted -= this.ForwardSelectionChangeCommitted;
    }
  }

  private void ForwardSelectionChangeCommitted(object? sender, EventArgs e) => (this.ItemHandler(_selectionChangeCommittedEvent) as EventHandler)?.Invoke(this, e);

  /// <inheritdoc/>
  private protected override bool DefaultUseMnemonic => false;

  /// <summary>Copies the combo's text into the item caption for the overflow row.</summary>
  private void OnComboBoxChanged(object? sender, EventArgs e) => base.Text = this.ComboBox.Text;
}
