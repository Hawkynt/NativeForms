using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A tool strip item hosting the toolkit's <see cref="NativeForms.ComboBox"/> — the filter or zoom
/// picker of a toolbar, the counterpart of WinForms <c>ToolStripComboBox</c>. It is a
/// <see cref="ToolStripControlHost"/>, so the bar places the combo in the item's slot and hides it
/// while the item sits in the overflow, where the item is listed with the combo's text.
/// </summary>
public class ToolStripComboBox : ToolStripControlHost {
  /// <summary>Creates an item hosting a new, empty combo box, 121 pixels wide like its WinForms
  /// namesake.</summary>
  public ToolStripComboBox()
      : base(new ComboBox()) {
    this.HostWidth = 121;
    this.ComboBox.TextChanged += this.OnComboBoxChanged;
    this.ComboBox.SelectedIndexChanged += this.OnComboBoxChanged;
  }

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

  /// <summary>Raised when the selection changes.</summary>
  public event EventHandler? SelectedIndexChanged {
    add => this.ComboBox.SelectedIndexChanged += value;
    remove => this.ComboBox.SelectedIndexChanged -= value;
  }

  /// <summary>Raised when the list opens.</summary>
  public event EventHandler? DropDown {
    add => this.ComboBox.DropDown += value;
    remove => this.ComboBox.DropDown -= value;
  }

  /// <summary>Raised when the list closes.</summary>
  public event EventHandler? DropDownClosed {
    add => this.ComboBox.DropDownClosed += value;
    remove => this.ComboBox.DropDownClosed -= value;
  }

  /// <inheritdoc/>
  private protected override bool DefaultUseMnemonic => false;

  /// <summary>Copies the combo's text into the item caption for the overflow row.</summary>
  private void OnComboBoxChanged(object? sender, EventArgs e) => base.Text = this.ComboBox.Text;
}
