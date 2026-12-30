using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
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
  /// <inheritdoc/>
  private protected override Padding WindowsFormsMargin(bool status) => new(1, 0, 1, 0);

  private static readonly object _acceptsTabChangedEvent = new();
  private static readonly object _borderStyleChangedEvent = new();
  private static readonly object _hideSelectionChangedEvent = new();
  private static readonly object _modifiedChangedEvent = new();
  private static readonly object _multilineChangedEvent = new();
  private static readonly object _readOnlyChangedEvent = new();
  private static readonly object _textBoxTextAlignChangedEvent = new();

  /// <summary>Creates an item hosting a new, empty text box, 100 pixels wide like its WinForms
  /// namesake.</summary>
  public ToolStripTextBox()
      : base(new TextBox()) {
    this.HostWidth = 100;
    this.TextBox.TextChanged += this.OnTextBoxTextChanged;
  }

  /// <summary>Creates the item with a <see cref="ToolStripItem.Name"/>, as Windows Forms' <c>ToolStripTextBox(string)</c> does.</summary>
  /// <param name="name">The item's name; <see langword="null"/> for none.</param>
  public ToolStripTextBox(string? name) : this() => this.Name = name!;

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

  /// <summary>The text split at its line breaks; assigning joins the lines with <c>\n</c>.</summary>
  public string[] Lines {
    get => this.TextBox.Lines;
    set => this.TextBox.Lines = value;
  }

  /// <summary>The number of characters in the box.</summary>
  public int TextLength => this.TextBox.Text.Length;

  /// <summary>Whether the user changed the text since it was last assigned; see <see cref="TextBox.Modified"/>.</summary>
  public bool Modified {
    get => this.TextBox.Modified;
    set => this.TextBox.Modified = value;
  }

  /// <summary>Whether a multiline box wraps long lines at its right edge.</summary>
  public bool WordWrap {
    get => this.TextBox.WordWrap;
    set => this.TextBox.WordWrap = value;
  }

  /// <summary>Whether an unfocused box hides its selection; see <see cref="TextBox.HideSelection"/>.</summary>
  public bool HideSelection {
    get => this.TextBox.HideSelection;
    set => this.TextBox.HideSelection = value;
  }

  /// <summary>Whether the editing shortcuts and the editor's own context menu work; see
  /// <see cref="TextBox.ShortcutsEnabled"/>.</summary>
  public bool ShortcutsEnabled {
    get => this.TextBox.ShortcutsEnabled;
    set => this.TextBox.ShortcutsEnabled = value;
  }

  /// <summary>How typing completes against <see cref="AutoCompleteSource"/>.</summary>
  public AutoCompleteMode AutoCompleteMode {
    get => this.TextBox.AutoCompleteMode;
    set => this.TextBox.AutoCompleteMode = value;
  }

  /// <summary>Where completion finds its suggestions; see <see cref="TextBox.AutoCompleteSource"/>.</summary>
  public AutoCompleteSource AutoCompleteSource {
    get => this.TextBox.AutoCompleteSource;
    set => this.TextBox.AutoCompleteSource = value;
  }

  /// <summary>The suggestions of <see cref="AutoCompleteSource.CustomSource"/>; see <see cref="TextBox.AutoCompleteCustomSource"/>
  /// (assigning shares the collection with the box, <see langword="null"/> leaves an empty one).</summary>
  [AllowNull]
  [DesignerBrowsable(false)]
  public AutoCompleteStringCollection AutoCompleteCustomSource {
    get => this.TextBox.AutoCompleteCustomSource;
    set => this.TextBox.AutoCompleteCustomSource = value!;
  }

  /// <summary>Raised after <see cref="AcceptsTab"/> changed.</summary>
  public event EventHandler? AcceptsTabChanged {
    add {
      if (this.AddItemHandler(_acceptsTabChangedEvent, value))
        this.TextBox.AcceptsTabChanged += this.ForwardAcceptsTabChanged;
    }
    remove {
      if (this.RemoveItemHandler(_acceptsTabChangedEvent, value))
        this.TextBox.AcceptsTabChanged -= this.ForwardAcceptsTabChanged;
    }
  }

  private void ForwardAcceptsTabChanged(object? sender, EventArgs e) => (this.ItemHandler(_acceptsTabChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raised after <see cref="BorderStyle"/> changed.</summary>
  public event EventHandler? BorderStyleChanged {
    add {
      if (this.AddItemHandler(_borderStyleChangedEvent, value))
        this.TextBox.BorderStyleChanged += this.ForwardBorderStyleChanged;
    }
    remove {
      if (this.RemoveItemHandler(_borderStyleChangedEvent, value))
        this.TextBox.BorderStyleChanged -= this.ForwardBorderStyleChanged;
    }
  }

  private void ForwardBorderStyleChanged(object? sender, EventArgs e) => (this.ItemHandler(_borderStyleChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raised after <see cref="HideSelection"/> changed.</summary>
  public event EventHandler? HideSelectionChanged {
    add {
      if (this.AddItemHandler(_hideSelectionChangedEvent, value))
        this.TextBox.HideSelectionChanged += this.ForwardHideSelectionChanged;
    }
    remove {
      if (this.RemoveItemHandler(_hideSelectionChangedEvent, value))
        this.TextBox.HideSelectionChanged -= this.ForwardHideSelectionChanged;
    }
  }

  private void ForwardHideSelectionChanged(object? sender, EventArgs e) => (this.ItemHandler(_hideSelectionChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raised after <see cref="Modified"/> changed.</summary>
  public event EventHandler? ModifiedChanged {
    add {
      if (this.AddItemHandler(_modifiedChangedEvent, value))
        this.TextBox.ModifiedChanged += this.ForwardModifiedChanged;
    }
    remove {
      if (this.RemoveItemHandler(_modifiedChangedEvent, value))
        this.TextBox.ModifiedChanged -= this.ForwardModifiedChanged;
    }
  }

  private void ForwardModifiedChanged(object? sender, EventArgs e) => (this.ItemHandler(_modifiedChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raised after <see cref="Multiline"/> changed.</summary>
  public event EventHandler? MultilineChanged {
    add {
      if (this.AddItemHandler(_multilineChangedEvent, value))
        this.TextBox.MultilineChanged += this.ForwardMultilineChanged;
    }
    remove {
      if (this.RemoveItemHandler(_multilineChangedEvent, value))
        this.TextBox.MultilineChanged -= this.ForwardMultilineChanged;
    }
  }

  private void ForwardMultilineChanged(object? sender, EventArgs e) => (this.ItemHandler(_multilineChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raised after <see cref="ReadOnly"/> changed.</summary>
  public event EventHandler? ReadOnlyChanged {
    add {
      if (this.AddItemHandler(_readOnlyChangedEvent, value))
        this.TextBox.ReadOnlyChanged += this.ForwardReadOnlyChanged;
    }
    remove {
      if (this.RemoveItemHandler(_readOnlyChangedEvent, value))
        this.TextBox.ReadOnlyChanged -= this.ForwardReadOnlyChanged;
    }
  }

  private void ForwardReadOnlyChanged(object? sender, EventArgs e) => (this.ItemHandler(_readOnlyChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Raised after <see cref="TextBoxTextAlign"/> changed.</summary>
  public event EventHandler? TextBoxTextAlignChanged {
    add {
      if (this.AddItemHandler(_textBoxTextAlignChangedEvent, value))
        this.TextBox.TextAlignChanged += this.ForwardTextBoxTextAlignChanged;
    }
    remove {
      if (this.RemoveItemHandler(_textBoxTextAlignChangedEvent, value))
        this.TextBox.TextAlignChanged -= this.ForwardTextBoxTextAlignChanged;
    }
  }

  private void ForwardTextBoxTextAlignChanged(object? sender, EventArgs e) => (this.ItemHandler(_textBoxTextAlignChangedEvent) as EventHandler)?.Invoke(this, e);

  /// <summary>Selects <paramref name="length"/> characters from <paramref name="start"/>.</summary>
  public void Select(int start, int length) => this.TextBox.Select(start, length);

  /// <summary>Selects the whole text.</summary>
  public void SelectAll() => this.TextBox.SelectAll();

  /// <summary>Empties the box.</summary>
  public void Clear() => this.TextBox.Clear();

  /// <summary>Appends <paramref name="text"/> and parks the caret at the end.</summary>
  public void AppendText(string text) => this.TextBox.AppendText(text);

  /// <summary>Whether <see cref="Undo"/> has an edit to take back.</summary>
  public bool CanUndo => this.TextBox.CanUndo;

  /// <summary>Takes the last edit back.</summary>
  public void Undo() => this.TextBox.Undo();

  /// <summary>Forgets the edit <see cref="Undo"/> would take back.</summary>
  public void ClearUndo() => this.TextBox.ClearUndo();

  /// <summary>Copies the selection to the clipboard.</summary>
  public void Copy() => this.TextBox.Copy();

  /// <summary>Moves the selection to the clipboard.</summary>
  public void Cut() => this.TextBox.Cut();

  /// <summary>Replaces the selection with the clipboard's text.</summary>
  public void Paste() => this.TextBox.Paste();

  /// <summary>Collapses the selection to the caret.</summary>
  public void DeselectAll() => this.TextBox.DeselectAll();

  /// <summary>Scrolls the box so the caret is in view.</summary>
  public void ScrollToCaret() => this.TextBox.ScrollToCaret();

  /// <summary>The line, from 0, the character at <paramref name="index"/> is on (<see cref="TextBox.GetLineFromCharIndex"/>).</summary>
  public int GetLineFromCharIndex(int index) => this.TextBox.GetLineFromCharIndex(index);

  /// <summary>The index of the first character of line <paramref name="lineNumber"/>, or -1 (<see cref="TextBox.GetFirstCharIndexFromLine"/>).</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="lineNumber"/> is negative.</exception>
  public int GetFirstCharIndexFromLine(int lineNumber) => this.TextBox.GetFirstCharIndexFromLine(lineNumber);

  /// <summary>The index of the first character of the line the caret is on (<see cref="TextBox.GetFirstCharIndexOfCurrentLine"/>).</summary>
  public int GetFirstCharIndexOfCurrentLine() => this.TextBox.GetFirstCharIndexOfCurrentLine();

  /// <summary>Where the character at <paramref name="index"/> is drawn, in pixels from the box's top-left (<see cref="TextBox.GetPositionFromCharIndex"/>).</summary>
  public Point GetPositionFromCharIndex(int index) => this.TextBox.GetPositionFromCharIndex(index);

  /// <summary>The index of the character nearest <paramref name="pt"/>, in pixels from the box's top-left (<see cref="TextBox.GetCharIndexFromPosition"/>).</summary>
  public int GetCharIndexFromPosition(Point pt) => this.TextBox.GetCharIndexFromPosition(pt);

  /// <summary>The character nearest <paramref name="pt"/>, or <c>'\0'</c> (<see cref="TextBox.GetCharFromPosition"/>).</summary>
  public char GetCharFromPosition(Point pt) => this.TextBox.GetCharFromPosition(pt);

  /// <inheritdoc/>
  private protected override bool DefaultUseMnemonic => false;

  /// <summary>Copies the box's text into the item caption for the overflow row.</summary>
  private void OnTextBoxTextChanged(object? sender, EventArgs e) => base.Text = this.TextBox.Text;
}
