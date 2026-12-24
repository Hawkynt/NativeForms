namespace Hawkynt.NativeForms;

// Searching the items, the editable field's selection and the update bracket: the WinForms ComboBox
// members code reaches for at run time. None of them keeps state of its own.
public partial class ComboBox {
  /// <summary>
  /// The index of the first item whose display text starts with <paramref name="s"/>, compared without
  /// regard to case; -1 when none does or <paramref name="s"/> is <see langword="null"/>.
  /// </summary>
  public int FindString(string? s) => this.FindString(s, -1);

  /// <summary>
  /// The index of the first item after <paramref name="startIndex"/> whose display text starts with
  /// <paramref name="s"/>, compared without regard to case. The search wraps past the last item to the
  /// first and ends at <paramref name="startIndex"/>; -1 starts at the top.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The combo has items and <paramref name="startIndex"/> is below -1 or not below their count.</exception>
  public int FindString(string? s, int startIndex) => this.FindItem(s, startIndex, exact: false);

  /// <summary>
  /// The index of the first item whose display text is <paramref name="s"/>, compared without regard
  /// to case; -1 when none is or <paramref name="s"/> is <see langword="null"/>.
  /// </summary>
  public int FindStringExact(string? s) => this.FindStringExact(s, -1);

  /// <summary>
  /// The index of the first item after <paramref name="startIndex"/> whose display text is
  /// <paramref name="s"/>, compared without regard to case, wrapping like <see cref="FindString(string?, int)"/>.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The combo has items and <paramref name="startIndex"/> is below -1 or not below their count.</exception>
  public int FindStringExact(string? s, int startIndex) => this.FindItem(s, startIndex, exact: true);

  /// <summary>
  /// The height of the drop-down row of item <paramref name="index"/>: what <see cref="MeasureItem"/>
  /// reported for it in a <see cref="DrawMode.OwnerDrawVariable"/> combo (asked first when it has not
  /// been yet), <see cref="ItemHeight"/> otherwise.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A variable-height combo has items and <paramref name="index"/> is not one of them.</exception>
  public int GetItemHeight(int index) {
    if (_extras?.Heights is not { } heights)
      return this.ItemHeight;

    var count = this.Items.Count;
    if (count > 0 && (uint)index >= (uint)count)
      throw new ArgumentOutOfRangeException(nameof(index), index, null);

    this.EnsureMeasured(null);
    return heights.Get(index, this.ItemHeight);
  }

  /// <summary>The index of the first selected character of the editable field; 0 in the
  /// <see cref="ComboBoxStyle.DropDownList"/> style, which has no field to select in.</summary>
  public int SelectionStart {
    get => _editor?.SelectionStart ?? 0;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      _editor?.SelectionStart = value;
    }
  }

  /// <summary>The number of selected characters of the editable field; 0 in the
  /// <see cref="ComboBoxStyle.DropDownList"/> style.</summary>
  public int SelectionLength {
    get => _editor?.SelectionLength ?? 0;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      _editor?.SelectionLength = value;
    }
  }

  /// <summary>The selected run of the editable field's text, empty in the
  /// <see cref="ComboBoxStyle.DropDownList"/> style; assigning replaces the selection.</summary>
  public string SelectedText {
    get => _editor?.SelectedText ?? string.Empty;
    set {
      if (_editor is not { } editor)
        return;

      var extras = this.Ensure();
      var wasProgrammatic = extras.ProgrammaticText;
      extras.ProgrammaticText = true;
      try {
        editor.SelectedText = value;
      } finally {
        extras.ProgrammaticText = wasProgrammatic;
      }
    }
  }

  /// <summary>Selects <paramref name="length"/> characters of the editable field from
  /// <paramref name="start"/>; nothing in the <see cref="ComboBoxStyle.DropDownList"/> style.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> or <paramref name="length"/> is negative.</exception>
  public void Select(int start, int length) {
    ArgumentOutOfRangeException.ThrowIfNegative(start);
    ArgumentOutOfRangeException.ThrowIfNegative(length);
    _editor?.Select(start, length);
  }

  /// <summary>Selects the whole text of the editable field.</summary>
  public void SelectAll() => _editor?.SelectAll();

  /// <summary>
  /// Opens a batch of <see cref="ListControl.Items"/> changes. The combo repaints at the next frame however many
  /// items changed in between, so there is nothing to hold back; the pair is there so a batch reads
  /// the same as in WinForms.
  /// </summary>
  public void BeginUpdate() { }

  /// <summary>Closes a batch opened by <see cref="BeginUpdate"/>.</summary>
  public void EndUpdate() { }

  private int FindItem(string? s, int startIndex, bool exact) {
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
}
