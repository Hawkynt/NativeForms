using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A tool strip item hosting the toolkit's native <see cref="NativeForms.TextBox"/> — the search or
/// filter field of a toolbar, the counterpart of WinForms <c>ToolStripTextBox</c>. It is a
/// <see cref="ToolStripControlHost"/>, so the bar places the box in the item's slot, keeps that slot
/// <see cref="ToolStripControlHost.HostWidth"/> wide whatever is typed, and hides the box while the
/// item sits in the overflow, where the item is listed with the box's text.
/// </summary>
public class ToolStripTextBox : ToolStripControlHost {
  /// <summary>Creates an item hosting a new, empty text box, 100 pixels wide like its WinForms
  /// namesake.</summary>
  public ToolStripTextBox()
      : base(new TextBox()) {
    this.HostWidth = 100;
    this.TextBox.TextChanged += this.OnTextBoxTextChanged;
  }

  /// <summary>The hosted text box.</summary>
  public TextBox TextBox => (TextBox)this.Control;

  /// <summary>
  /// The content of the box. Hides the item caption on purpose: on a text box item the text
  /// <em>is</em> the box's content, as in WinForms. The caption mirrors it, which is what the
  /// overflow menu lists.
  /// </summary>
  public new string Text {
    get => this.TextBox.Text;
    set => this.TextBox.Text = value;
  }

  /// <summary>How the text sits in the box; see <see cref="TextBox.TextAlign"/>.</summary>
  public ContentAlignment TextBoxTextAlign {
    get => this.TextBox.TextAlign;
    set => this.TextBox.TextAlign = value;
  }

  /// <summary>Whether the text can be selected and copied but not edited.</summary>
  public bool ReadOnly {
    get => this.TextBox.ReadOnly;
    set => this.TextBox.ReadOnly = value;
  }

  /// <summary>The maximum number of characters the user can type; 0 means unlimited.</summary>
  public int MaxLength {
    get => this.TextBox.MaxLength;
    set => this.TextBox.MaxLength = value;
  }

  /// <summary>The greyed hint shown while the box is empty.</summary>
  public string PlaceholderText {
    get => this.TextBox.PlaceholderText;
    set => this.TextBox.PlaceholderText = value;
  }

  /// <summary>Forces the typed text to upper or lower case.</summary>
  public CharacterCasing CharacterCasing {
    get => this.TextBox.CharacterCasing;
    set => this.TextBox.CharacterCasing = value;
  }

  /// <summary>Whether the box is a multiline editor.</summary>
  public bool Multiline {
    get => this.TextBox.Multiline;
    set => this.TextBox.Multiline = value;
  }

  /// <summary>Whether a multiline box keeps Enter as a newline.</summary>
  public bool AcceptsReturn {
    get => this.TextBox.AcceptsReturn;
    set => this.TextBox.AcceptsReturn = value;
  }

  /// <summary>Whether the box keeps Tab as a character instead of moving the focus on.</summary>
  public bool AcceptsTab {
    get => this.TextBox.AcceptsTab;
    set => this.TextBox.AcceptsTab = value;
  }

  /// <summary>The frame the native editor draws; <see cref="BorderStyle.None"/> for none.</summary>
  public BorderStyle BorderStyle {
    get => this.TextBox.BorderStyle;
    set => this.TextBox.BorderStyle = value;
  }

  /// <summary>The index of the first selected character.</summary>
  public int SelectionStart {
    get => this.TextBox.SelectionStart;
    set => this.TextBox.SelectionStart = value;
  }

  /// <summary>The number of selected characters.</summary>
  public int SelectionLength {
    get => this.TextBox.SelectionLength;
    set => this.TextBox.SelectionLength = value;
  }

  /// <summary>The selected text; assigning replaces the selection.</summary>
  public string SelectedText {
    get => this.TextBox.SelectedText;
    set => this.TextBox.SelectedText = value;
  }

  /// <summary>Selects <paramref name="length"/> characters from <paramref name="start"/>.</summary>
  public void Select(int start, int length) => this.TextBox.Select(start, length);

  /// <summary>Selects the whole text.</summary>
  public void SelectAll() => this.TextBox.SelectAll();

  /// <summary>Empties the box.</summary>
  public void Clear() => this.TextBox.Clear();

  /// <summary>Appends <paramref name="text"/> and parks the caret at the end.</summary>
  public void AppendText(string text) => this.TextBox.AppendText(text);

  /// <inheritdoc/>
  private protected override bool DefaultUseMnemonic => false;

  /// <summary>Copies the box's text into the item caption for the overflow row.</summary>
  private void OnTextBoxTextChanged(object? sender, EventArgs e) => base.Text = this.TextBox.Text;
}
