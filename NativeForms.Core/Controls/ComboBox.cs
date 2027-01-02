using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A drop-down selector: an owner-drawn field in the native theme whose list opens as a light-dismiss
/// popup (<see cref="IPopupPeer"/>) below the field. Rows are painted by the same renderer as
/// <see cref="ListBox"/> rows — icons, hover highlight, theme selection colors — so the drop-down is
/// pixel-identical to a list. <see cref="ComboBoxStyle.DropDownList"/> keeps the field closed and
/// owner-painted; <see cref="ComboBoxStyle.DropDown"/> hosts a native <see cref="TextBox"/> over the
/// field area for free-text editing. Items are arbitrary objects; text, icon and value come from
/// reflection-free selector delegates, so binding stays trim/AOT-safe.
/// </summary>
[DesignerCategory("Common controls")]
public partial class ComboBox : ListControl, ITextEditorHost {
  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.ComboBox;

  internal override string? AccessibleValueText => this.Text;

  internal override bool HasAccessiblePress => true;

  internal override void PressAccessible() => this.DroppedDown = !this.DroppedDown;

  private int _selectedIndex = -1;
  private bool _droppedDown;
  private bool _focused;

  /// <summary>Whether the character being delivered was typed into the editor, which is text and no list search.</summary>
  private bool _editorTyping;

  private IPopupPeer? _popup;

  /// <summary>The hovered <em>row</em> of the open drop-down, which is the item index only while the
  /// list is unfiltered; <see cref="ItemIndexAt"/> is what turns one into the other.</summary>
  private int _hoverRow = -1;
  private int _popupTopIndex;
  private int _popupVisibleRows;
  private Size _popupSize;

  /// <summary>
  /// The item indices a suggestion filter has left showing, or <see langword="null"/> while the list
  /// is showing everything. Never empty: no match closes the drop-down rather than opening an empty
  /// box under the field.
  /// </summary>
  private List<int>? _matches;

  private TextBox? _editor;

  /// <summary>Guards the editor write that inline completion makes, so it is not read back as typing.</summary>
  private bool _autoCompleting;

  /// <summary>
  /// What the user has actually typed, without anything completion filled in. A deletion is told from
  /// an insertion by comparing against <em>this</em> rather than against what the field shows:
  /// typing over a selected completion makes the field's text shorter, so a field-length comparison
  /// would read every second keystroke as a backspace and stop completing.
  /// </summary>
  private string _typedText = string.Empty;

  /// <summary>Creates a combo box in the closed, non-editable <see cref="ComboBoxStyle.DropDownList"/> style.</summary>
  public ComboBox() => this.Items.ListChanged += this.OnItemsListChanged;

  /// <summary>An unset <see cref="Control.BackColor"/> resolves to the theme's field background.</summary>
  private protected override Color FallbackBackColor => this.Theme.FieldBackground;

  /// <inheritdoc/>
  private protected override bool UsesFieldColors => true;

  /// <summary>Produces the display text for an item. Defaults to <c>ToString()</c>.</summary>
  public override Func<object?, string> DisplaySelector {
    get => field;
    set {
      field = value ?? (static item => item?.ToString() ?? string.Empty);
      if (_extras is { Sorted: true })
        this.SortItems(); // the order is by display text, so new text is a new order
      else if (_native is { } peer)
        this.PushNativeItems(peer); // the widget shows its own copy of the texts

      this.PushSelectionIntoEditor();
      this.Invalidate();
    }
  } = static item => item?.ToString() ?? string.Empty;

  /// <summary>Optional selector producing an icon for an item; <see langword="null"/> for none.</summary>
  public Func<object?, IImage?>? ImageSelector {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ReconsiderPromotion(); // per-item icons are what a stock combo cannot show
      this.Invalidate();
    }
  }

  /// <summary>The icon store <see cref="ImageIndexSelector"/> indexes into, or <see langword="null"/> for none.</summary>
  public ImageList? ImageList {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      this.BindImageListAnimation(field, value);
      field = value;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>Optional selector mapping an item to its <see cref="ImageList"/> index; a negative
  /// index means no icon. <see cref="ImageSelector"/> wins when both are set.</summary>
  public Func<object?, int>? ImageIndexSelector {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>
  /// How the field presents itself: closed and owner-painted (<see cref="ComboBoxStyle.DropDownList"/>,
  /// the default) or editable through a hosted native <see cref="TextBox"/>
  /// (<see cref="ComboBoxStyle.DropDown"/>).
  /// </summary>
  /// <exception cref="NotSupportedException"><see cref="ComboBoxStyle.Simple"/> is not implemented yet.</exception>
  public ComboBoxStyle DropDownStyle {
    get => field;
    set {
      if (field == value)
        return;

      if (value == ComboBoxStyle.Simple)
        throw new NotSupportedException("ComboBoxStyle.Simple is not implemented yet.");

      field = value;
      if (value == ComboBoxStyle.DropDown)
        this.CreateEditor();
      else
        this.RemoveEditor();

      this.ReconsiderPromotion();
      this.Invalidate();
      this.OnDropDownStyleChanged(EventArgs.Empty);
    }
  } = ComboBoxStyle.DropDownList;

  /// <summary>The greyed hint shown while nothing is selected (closed style) or the editor is empty.</summary>
  public string PlaceholderText {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      if (_editor is not null)
        _editor.PlaceholderText = value;

      this.ReconsiderPromotion();
      this.Invalidate();
    }
  } = string.Empty;

  /// <summary>
  /// How the editable style completes what is typed against the items: not at all (the default),
  /// by filling the rest of the first match into the field (<see cref="AutoCompleteMode.Append"/>),
  /// by narrowing the drop-down to the matches (<see cref="AutoCompleteMode.Suggest"/>), or both.
  /// </summary>
  /// <remarks>
  /// The candidates come from <see cref="AutoCompleteSource"/>: the combo's own items by default, where
  /// committing a suggestion sets <see cref="SelectedIndex"/>; a suggestion from anywhere else sets the
  /// text, and selects the item with exactly that text if there is one. A
  /// <see cref="ComboBoxStyle.DropDownList"/> combo ignores this: with no editor there is nothing to
  /// complete, and typing already cycles through the matching items.
  /// </remarks>
  public AutoCompleteMode AutoCompleteMode {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (value is AutoCompleteMode.None or AutoCompleteMode.Append)
        this.ClearSuggestions(); // whatever a previous Suggest left showing is no longer meant
    }
  }

  /// <summary>The maximum number of rows the drop-down shows before it scrolls. Defaults to 8.</summary>
  public int MaxDropDownItems {
    get => field;
    set => field = Math.Max(1, value);
  } = 8;

  /// <summary>The selected item's index, or -1 for none, which also empties an editable field. Setting it to another value
  /// raises, in the order of WinForms, <see cref="Control.TextChanged"/> where the text changed,
  /// <see cref="ListControl.SelectedValueChanged"/> and <see cref="SelectedIndexChanged"/>.</summary>
  public override int SelectedIndex {
    get => _selectedIndex;
    set {
      var clamped = value < -1 || value >= this.Items.Count ? -1 : value;
      if (_selectedIndex == clamped)
        return;

      var text = this.Text;
      _selectedIndex = clamped;
      _native?.SetSelectedIndex(clamped);
      if (clamped >= 0)
        this.PushSelectionIntoEditor();
      else
        this.WriteEditor(string.Empty);
      this.Invalidate();
      if (this.Text != text)
        this.OnTextChanged(EventArgs.Empty);
      this.OnSelectedItemChanged(EventArgs.Empty);
      this.OnSelectedIndexChanged(EventArgs.Empty);
    }
  }

  /// <summary>
  /// Called when code sets <see cref="SelectedIndex"/> (or <see cref="SelectedItem"/>) to another item, just before
  /// <see cref="OnSelectedIndexChanged"/>, as in WinForms; a choice in the list raises only the latter.
  /// </summary>
  protected virtual void OnSelectedItemChanged(EventArgs e) { }

  /// <summary>The selected item, or <see langword="null"/> for none. An object that is not in the list selects none, or with <see cref="ControlBehavior.WindowsForms"/> leaves the selection alone.</summary>
  public object? SelectedItem {
    get => _selectedIndex >= 0 ? this.Items[_selectedIndex] : null;
    set {
      var index = value is null ? -1 : this.Items.IndexOf(value);
      if (value is null || index >= 0 || !Application.FollowsWindowsForms)
        this.SelectedIndex = index;
    }
  }

  /// <summary>
  /// Replaces the items from a sequence and resolves <paramref name="displayMember"/> and
  /// <paramref name="valueMember"/> to accessors at compile time, so the Windows Forms shape —
  /// a data source plus member <em>names</em> — works without reflection.
  /// </summary>
  /// <remarks>
  /// The names go through the lookup the <c>[Bindable]</c> generator emitted on <typeparamref name="T"/>,
  /// so they are ordinary property reads by the time anything runs and survive trimming and NativeAOT.
  /// A name the type does not have throws here, at the call, rather than yielding blank rows later.
  /// Passing <see langword="null"/> for a member leaves the corresponding selector alone, so this
  /// composes with <see cref="DisplaySelector"/> and <see cref="ListControl.ValueSelector"/> rather than replacing
  /// them.
  /// </remarks>
  /// <typeparam name="T">The item type, which must carry <c>[Bindable]</c>.</typeparam>
  /// <param name="items">The items to show.</param>
  /// <param name="displayMember">The property whose value is displayed, or <see langword="null"/>.</param>
  /// <param name="valueMember">The property behind <see cref="ListControl.SelectedValue"/>, or <see langword="null"/>.</param>
  /// <exception cref="ArgumentException">A named member is not a public readable property of <typeparamref name="T"/>.</exception>
  public void SetDataSource<T>(IEnumerable<T> items, string? displayMember = null, string? valueMember = null)
      where T : IBindableMembers {
    ArgumentNullException.ThrowIfNull(items);

    if (displayMember is not null) {
      var accessor = BindableMembers.Require<T>(displayMember, nameof(displayMember));
      this.DisplaySelector = item => accessor(item)?.ToString() ?? string.Empty;
    }

    if (valueMember is not null) {
      var accessor = BindableMembers.Require<T>(valueMember, nameof(valueMember));
      this.ValueSelector = item => accessor(item);
    }

    this.Items.Clear();
    foreach (var item in items)
      this.Items.Add(item);
  }

  /// <summary>Whether the drop-down list is currently open. Settable, like its WinForms namesake.</summary>
  public bool DroppedDown {
    get => _droppedDown;
    set {
      if (value)
        this.OpenDropDown();
      else
        this.CloseDropDown();
    }
  }

  /// <summary>
  /// The visible text. In the editable style this mirrors the hosted editor; in the closed style it
  /// is the selected item's display text, and assigning selects the item with that text. With
  /// <see cref="ControlBehavior.WindowsForms"/> either style selects it, one that differs only in case if there is no other.
  /// </summary>
  public override string Text {
    get => _editor?.Text ?? (_selectedIndex >= 0 ? this.DisplaySelector(this.Items[_selectedIndex]) : string.Empty);
    set {
      value ??= string.Empty;
      var editor = _editor;
      if (editor is not null) {
        var extras = this.Ensure();
        var wasProgrammatic = extras.ProgrammaticText;
        extras.ProgrammaticText = true;
        try {
          editor.Text = value;
        } finally {
          extras.ProgrammaticText = wasProgrammatic;
        }

      }

      var windowsForms = Application.FollowsWindowsForms;
      if (editor is not null && !windowsForms || _selectedIndex >= 0 && this.DisplaySelector(this.Items[_selectedIndex]) == value)
        return;

      var match = -1;
      for (var i = 0; i < this.Items.Count; ++i) {
        var text = this.DisplaySelector(this.Items[i]);
        if (text == value) {
          match = i;
          break;
        }

        if (match < 0 && windowsForms && string.Equals(text, value, StringComparison.CurrentCultureIgnoreCase))
          match = i;
      }

      if (match >= 0)
        this.SelectedIndex = match;
    }
  }

  private IComboBoxPeer? _native;
  private bool? _nativeOffered;


  /// <summary>Whether this combo is currently rendered by a real platform widget.</summary>
  public override bool IsNativeWidget => _native is not null;

  /// <summary>
  /// Whether the current property values are all expressible by a platform drop-down list. A stock
  /// combo shows a flat list of strings and nothing else, so per-item images and a placeholder rule it
  /// out — and the editable style hosts a real <see cref="TextBox"/> child, which a native combo has
  /// nowhere to put.
  /// </summary>
  private bool IsNativeEligible
      => this.DropDownStyle == ComboBoxStyle.DropDownList
      && this.PlaceholderText.Length == 0
      && this.ImageSelector is null
      && this.ImageIndexSelector is null
      && this.ImageList is null
      && this.AppearanceIsNativeEligible;

  /// <summary>What <see cref="IsNativeWidget"/> would be if the peer were built right now.</summary>
  private bool WouldBeNative
      => (this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible && (_nativeOffered ?? true);

  /// <inheritdoc/>
  private protected override IControlPeer CreatePeer(IPlatformBackend backend) {
    if ((this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible) {
      var offered = backend.CreateComboBox();
      _nativeOffered = offered is not null;
      if (offered is { } peer) {
        _native = peer;
        this.PushNativeItems(peer);
        peer.SelectionChanged += this.OnNativeSelectionChanged;
        peer.DropDownOpened += this.OnNativeDropDownOpened;
        peer.DropDownClosed += this.OnNativeDropDownClosed;
        return peer;
      }
    }

    return base.CreatePeer(backend);
  }

  /// <summary>Re-realizes the control when a property change crossed the eligibility line.</summary>
  private void ReconsiderPromotion() {
    if (this.IsNativeWidget != this.WouldBeNative)
      this.RerealizePeer();
  }

  /// <summary>Renders every item through <see cref="DisplaySelector"/> and hands the list over whole.</summary>
  private void PushNativeItems(IComboBoxPeer peer) {
    var count = this.Items.Count;
    var texts = count == 0 ? [] : new string[count];
    for (var i = 0; i < count; ++i)
      texts[i] = this.DisplaySelector(this.Items[i]) ?? string.Empty;

    peer.SetItems(texts, _selectedIndex);
  }

  /// <summary>The widget's selection moved — always the user's doing, since pushes from the core do
  /// not report back; mirror it, which raises the public events exactly once.</summary>
  private void OnNativeSelectionChanged(object? sender, EventArgs e) {
    if (_native is { } peer)
      this.SelectByUser(peer.GetSelectedIndex());
  }

  /// <summary>The widget opened its own list; flip the flag and raise the event the popup path raises.</summary>
  private void OnNativeDropDownOpened(object? sender, EventArgs e) {
    if (_droppedDown)
      return;

    _droppedDown = true;
    this.OnDropDown(EventArgs.Empty);
  }

  /// <summary>The widget closed its own list.</summary>
  private void OnNativeDropDownClosed(object? sender, EventArgs e) {
    if (!_droppedDown)
      return;

    _droppedDown = false;
    this.OnDropDownClosed(EventArgs.Empty);
  }

  /// <summary>Raised when <see cref="SelectedIndex"/> changes, by user gesture or assignment; see
  /// <see cref="SelectionChangeCommitted"/> for the user's picks alone.</summary>
  public event EventHandler? SelectedIndexChanged;

  /// <summary>Raised when the drop-down list opens.</summary>
  public event EventHandler? DropDown;

  /// <summary>Raised when the drop-down list closes — by commit, cancel or light dismissal alike.</summary>
  public event EventHandler? DropDownClosed;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>An open list claims Enter (commit) and Escape (close) ahead of the form's dialog keys.</summary>
  protected override bool IsInputKey(Keys keyData)
      => this.DroppedDown && keyData is Keys.Enter or Keys.Escape;

  /// <summary>The width of the arrow-button zone at the right edge of the field.</summary>
  private int ButtonWidth => this.Theme.ScrollBarSize + 1;

  /// <summary>Raises <see cref="SelectedIndexChanged"/>.</summary>
  /// <remarks>After <see cref="ListControl.SelectedValueChanged"/>, as in WinForms; a bound <see cref="BindingSource"/> has moved along by then.</remarks>
  protected override void OnSelectedIndexChanged(EventArgs e) {
    base.OnSelectedIndexChanged(e);
    this.SelectedIndexChanged?.Invoke(this, e);
  }

  /// <inheritdoc/>
  internal override void ForgetSelection() => _selectedIndex = -1;

  /// <inheritdoc/>
  internal override bool ItemsSorted => this.Sorted;

  /// <summary>Raises <see cref="DropDown"/>.</summary>
  protected virtual void OnDropDown(EventArgs e) => this.DropDown?.Invoke(this, e);

  /// <summary>Raises <see cref="DropDownClosed"/>.</summary>
  protected virtual void OnDropDownClosed(EventArgs e) => this.DropDownClosed?.Invoke(this, e);

  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    if (_editor is { } editor)
      this.SyncEditorBounds(editor);
  }

  /// <summary>The Windows Forms default of 121×23.</summary>
  protected override Size DefaultSize => new(121, 23);

  /// <summary>The border and padding around the text line of the closed field.</summary>
  private const int _FieldChrome = 8;

  /// <summary>
  /// The height the closed field needs to show its text: one measured line plus the border and
  /// padding; 0 before realization, when nothing can be measured yet.
  /// </summary>
  internal int FieldHeight
      => this.Backend is { } backend ? backend.MeasureText("Ag", this.Font).Height + _FieldChrome : 0;

  /// <summary>
  /// The height the combo box wants, as WinForms': one measured line of its font plus the field's border and padding.
  /// Measured by the combo box's backend, else the running one; 0 while there is none.
  /// </summary>
  public int PreferredHeight
      => (this.Backend ?? Application.Current) is { } backend ? backend.MeasureText("Ag", this.Font).Height + _FieldChrome : 0;

  /// <summary>The closed drop-down field is as tall as its text needs, like the fixed-height
  /// Windows Forms combo.</summary>
  private protected override int MinimumContentHeight
      => this.DropDownStyle == ComboBoxStyle.Simple ? 0 : this.FieldHeight;

  private protected override void OnUnrealized() {
    if (_native is { } peer) {
      peer.SelectionChanged -= this.OnNativeSelectionChanged;
      peer.DropDownOpened -= this.OnNativeDropDownOpened;
      peer.DropDownClosed -= this.OnNativeDropDownClosed;
      _native = null;
    }

    base.OnUnrealized();
    _droppedDown = false;
    _popup?.Dispose();
    _popup = null;
  }

  // --- The closed field --------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var width = this.Width;
    var height = this.Height;
    g.FillRectangle(this.BackColor, new Rectangle(0, 0, width, height));

    var buttonWidth = this.ButtonWidth;
    if (this.DrawsFlat) {
      g.FillRectangle(theme.ControlBackground, new Rectangle(width - buttonWidth, 0, buttonWidth, height));
      g.DrawLine(theme.Border, width - buttonWidth, 0, width - buttonWidth, height - 1);
    }

    if (_editor is null && this.IsOwnerDrawn) {
      var state = DrawItemState.ComboBoxEdit | (_focused ? DrawItemState.Focus : DrawItemState.None);
      this.PaintOwnerItem(g, theme, _selectedIndex, new Rectangle(1, 1, Math.Max(0, width - buttonWidth - 1), Math.Max(0, height - 2)), state);
    } else if (_editor is null) // the editable style shows its content through the hosted editor instead
    {
      var fieldRect = new Rectangle(0, 0, width - buttonWidth, height);
      if (_selectedIndex >= 0) {
        var item = this.Items[_selectedIndex];
        var (icon, scaling) = this.IconOf(g, fieldRect, item, theme, ImageDrawState.Normal);
        ListBox.DrawRowContent(g, theme, fieldRect, this.DisplaySelector(item), icon, false, scaling: scaling);
      } else if (this.PlaceholderText.Length > 0)
        g.DrawText(this.PlaceholderText, this.Font, theme.DisabledText, new Rectangle(fieldRect.X + 2, fieldRect.Y, fieldRect.Width - 2, fieldRect.Height), ContentAlignment.MiddleLeft);
    }

    // The drop-down arrow, centered in the button zone.
    var arrowColor = this.Enabled ? this.ForeColor : theme.DisabledText;
    GlyphRenderer.DrawComboArrow(g, arrowColor, new Rectangle(width - buttonWidth, 0, buttonWidth, height), this.Enabled);

    g.DrawRectangle(_focused ? theme.Accent : theme.Border, new Rectangle(0, 0, width, height));
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    if (e.Button != MouseButtons.Left)
      return;

    if (_droppedDown)
      this.CloseDropDown();
    else
      this.OpenDropDown();
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    // Asked of a platform widget too: GTK does not open its list on F4, and AppKit on neither key.
    // Alt+F4 closes the window.
    if (e.KeyCode == Keys.F4 ? !e.Alt : e.KeyCode == Keys.Down && e.Alt) {
      if (_droppedDown && e.KeyCode == Keys.F4)
        this.CloseDropDown();
      else
        this.OpenDropDown();

      e.Handled = true;
      return;
    }

    if (e.IsWidgetKey)
      return; // the platform widget moves its own selection

    if (_droppedDown) {
      switch (e.KeyCode) {
        case Keys.Escape:
          this.CloseDropDown();
          e.Handled = true;
          break;

        case Keys.Enter:
          if (_hoverRow >= 0 && _hoverRow < this.RowCount)
            this.CommitRow(_hoverRow);
          else
            this.CloseDropDown();

          e.Handled = true;
          break;

        case Keys.Down:
          this.MoveHover(+1);
          e.Handled = true;
          break;

        case Keys.Up:
          this.MoveHover(-1);
          e.Handled = true;
          break;
      }

      return;
    }

    var count = this.Items.Count;
    if (count == 0)
      return;

    switch (e.KeyCode) {
      case Keys.Down: // closed arrows move the selection directly, like the classic control
        this.SelectByUser(Math.Min(count - 1, _selectedIndex + 1));
        e.Handled = true;
        break;

      case Keys.Up:
        this.SelectByUser(Math.Max(0, _selectedIndex - 1));
        e.Handled = true;
        break;
    }
  }

  /// <inheritdoc/>
  protected override void OnKeyPress(KeyPressEventArgs e) {
    if (e.IsWidgetKey || _editorTyping || char.IsControl(e.KeyChar) || this.Items.Count == 0)
      return;

    var match = this.FindLetter(e.KeyChar, _droppedDown ? this.ItemIndexAt(_hoverRow) : _selectedIndex);
    if (match < 0)
      return;

    e.Handled = true;
    if (!_droppedDown) {
      this.SelectByUser(match);
      return;
    }

    _hoverRow = this.RowOf(match);
    this.EnsurePopupVisible(_hoverRow);
    _popup?.InvalidateAll();
  }

  /// <inheritdoc/>
  protected override void OnGotFocus(EventArgs e) {
    base.OnGotFocus(e);
    _focused = true;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnLostFocus(EventArgs e) {
    base.OnLostFocus(e);
    _focused = false;
    this.CloseDropDown();
    this.Invalidate();
  }

  // --- The drop-down popup -----------------------------------------------------------------------

  /// <summary>
  /// Opens the drop-down below the field: field width, one row per item up to
  /// <see cref="MaxDropDownItems"/>, hover starting on the selected item. A no-op while already
  /// open or before the control is realized (only a live widget knows its screen position).
  /// </summary>
  public void OpenDropDown() {
    if (_droppedDown)
      return;

    // A promoted combo has no popup of its own: the widget owns the list, and reports back through
    // DropDownOpened, which is what flips the flag and raises the event.
    if (_native is { } native) {
      native.SetDroppedDown(true);
      return;
    }

    var backend = this.Backend;
    if (backend is null)
      return;

    var popup = _popup ??= this.CreatePopup(backend);
    this.EnsureMeasured(null);
    _popupSize = this.PopupSizeFor();
    _popupVisibleRows = this.PopupRowsFitting(0);
    _hoverRow = this.RowOf(_selectedIndex);
    _popupTopIndex = 0;
    this.EnsurePopupVisible(_hoverRow);
    _droppedDown = true;
    this.OwnsOpenPopup = true;
    popup.ShowAt(this.PointToScreen(new Point(0, this.Height)), _popupSize);
    this.Invalidate();
    this.OnDropDown(EventArgs.Empty);
  }

  /// <summary>Closes the drop-down without changing the selection. A no-op while closed.</summary>
  public void CloseDropDown() {
    if (!_droppedDown)
      return;

    if (_native is { } native) {
      native.SetDroppedDown(false);
      return;
    }

    _droppedDown = false;
    this.OwnsOpenPopup = false;
    _popup?.Hide();
    this.Invalidate();
    this.OnDropDownClosed(EventArgs.Empty);
  }

  private IPopupPeer CreatePopup(IPlatformBackend backend) {
    var popup = backend.CreatePopup(this.OwnerWindowPeer);
    popup.Paint += (_, e) => this.OnPopupPaint(e);
    popup.MouseMove += (_, e) => this.OnPopupMouseMove(e);
    popup.MouseDown += (_, e) => this.OnPopupMouseDown(e);
    popup.MouseWheel += (_, e) => this.OnPopupMouseWheel(e);
    popup.KeyDown += (_, e) => this.DispatchKeyDown(e); // backends with a keyboard grab route keys here
    popup.KeyPress += (_, e) => this.DispatchKeyPress(e);
    popup.Dismissed += (_, _) => this.OnPopupDismissed();
    return popup;
  }

  /// <summary>Paints the popup's item list exactly like <see cref="ListBox"/> rows, with the hovered
  /// row in the theme selection colors.</summary>
  private void OnPopupPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var size = _popupSize;
    g.FillRectangle(this.BackColor, new Rectangle(0, 0, size.Width, size.Height));

    this.EnsureMeasured(g);
    var texts = _extras?.TextMatches;
    var ownerDrawn = this.IsOwnerDrawn && texts is null;
    var y = 0;
    for (var row = _popupTopIndex; row < this.RowCount && y < size.Height; ++row) {
      var rowHeight = this.PopupRowHeight(row);
      var rowRect = new Rectangle(0, y, size.Width, rowHeight);
      y += rowHeight;
      var hovered = row == _hoverRow;
      if (ownerDrawn) {
        this.PaintOwnerItem(g, theme, this.ItemIndexAt(row), rowRect, hovered ? DrawItemState.Selected | DrawItemState.Focus : DrawItemState.None);
        continue;
      }

      if (hovered)
        GlyphRenderer.FillSelection(g, theme, rowRect);

      if (texts is not null) {
        ListBox.DrawRowContent(g, theme, rowRect, texts[row], null, hovered);
        continue;
      }

      var item = this.Items[this.ItemIndexAt(row)];
      var (icon, scaling) = this.IconOf(g, rowRect, item, theme, hovered ? ImageDrawState.Selected : ImageDrawState.Normal);
      ListBox.DrawRowContent(g, theme, rowRect, this.DisplaySelector(item), icon, hovered, scaling: scaling);
    }

    g.DrawRectangle(theme.Border, new Rectangle(0, 0, size.Width, size.Height));
  }

  private void OnPopupMouseMove(MouseEventArgs e) {
    if (e.Y < 0)
      return;

    var row = this.PopupRowAt(e.Y);
    if (row < 0 || row == _hoverRow)
      return;

    _hoverRow = row;
    _popup?.InvalidateAll();
  }

  private void OnPopupMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left || e.Y < 0)
      return;

    var row = this.PopupRowAt(e.Y);
    if (row < 0)
      return;

    this.CommitRow(row);
  }

  private void OnPopupMouseWheel(MouseEventArgs e) {
    var top = Math.Clamp(_popupTopIndex - Math.Sign(e.Delta) * 3, 0, this.PopupMaxTop());
    if (top == _popupTopIndex)
      return;

    _popupTopIndex = top;
    _popup?.InvalidateAll();
  }

  /// <summary>Reacts to light dismissal (click outside, grab loss, Escape): the surface is already
  /// hidden, so only the open flag and the field's arrow state need resetting.</summary>
  private void OnPopupDismissed() {
    if (!_droppedDown)
      return;

    _droppedDown = false;
    this.OwnsOpenPopup = false;
    this.Invalidate();
    this.OnDropDownClosed(EventArgs.Empty);
  }

  /// <summary>Commits the given item as the selection and closes the drop-down.</summary>
  private void CommitAndClose(int index) {
    this.CloseDropDown();
    _matches = null; // the filter belongs to the edit that is now finished
    this.SelectByUser(index);
  }

  /// <summary>Commits a drop-down row: an item, or a suggestion from another completion source.</summary>
  private void CommitRow(int row) {
    if (_extras?.TextMatches is { } texts)
      this.CommitText(texts[row]);
    else
      this.CommitAndClose(this.ItemIndexAt(row));
  }

  /// <summary>Moves the hover row by <paramref name="delta"/>, clamped, scrolling it into view.</summary>
  private void MoveHover(int delta) {
    var count = this.RowCount;
    if (count == 0)
      return;

    var target = Math.Clamp(_hoverRow + delta, 0, count - 1);
    if (target == _hoverRow)
      return;

    _hoverRow = target;
    this.EnsurePopupVisible(target);
    _popup?.InvalidateAll();
  }

  /// <summary>Scrolls the popup so the given row is visible.</summary>
  private void EnsurePopupVisible(int index) {
    if (index < 0)
      return;

    if (index < _popupTopIndex)
      _popupTopIndex = index;
    else if (index >= _popupTopIndex + this.PopupRowsFitting(_popupTopIndex)) {
      // Back up from the row until no more rows above it fit with it.
      var used = this.PopupRowHeight(index);
      var top = index;
      while (top > 0 && used + this.PopupRowHeight(top - 1) <= _popupSize.Height) {
        used += this.PopupRowHeight(top - 1);
        --top;
      }

      _popupTopIndex = top;
    }

    _popupTopIndex = Math.Clamp(_popupTopIndex, 0, this.PopupMaxTop());
    _popupVisibleRows = this.PopupRowsFitting(_popupTopIndex);
  }

  // --- The suggestion filter ---------------------------------------------------------------------

  /// <summary>How many rows the drop-down has: every item, only the ones a filter left, or the
  /// suggestions of another completion source.</summary>
  private int RowCount => _extras?.TextMatches?.Count ?? _matches?.Count ?? this.Items.Count;

  /// <summary>The item a drop-down row stands for; the two are the same only unfiltered, and a
  /// suggestion that is not an item stands for none.</summary>
  private int ItemIndexAt(int row)
      => _extras?.TextMatches is not null ? -1
      : _matches is { } matches
          ? row >= 0 && row < matches.Count ? matches[row] : -1
          : row;

  /// <summary>The row an item occupies, or -1 while a filter is hiding it.</summary>
  private int RowOf(int itemIndex)
      => _extras?.TextMatches is not null ? -1
      : _matches is { } matches ? matches.IndexOf(itemIndex) : itemIndex;

  /// <summary>Drops any suggestion filter, so the next open shows the whole list again.</summary>
  private void ClearSuggestions() {
    if (_matches is null && _extras?.TextMatches is null)
      return;

    _matches = null;
    if (_extras is { } extras)
      extras.TextMatches = null;

    _hoverRow = this.RowOf(_selectedIndex);
    _popupTopIndex = 0;
    if (_droppedDown)
      this.ResizeDropDown();
  }

  /// <summary>
  /// Re-fits an open drop-down to the rows it now has, in place. Resized rather than re-shown, which
  /// on a backend with a pointer grab would hand the grab round and dismiss the popup mid-edit —
  /// the same reason the filterable menu resizes.
  /// </summary>
  private void ResizeDropDown() {
    if (_popup is not { } popup)
      return;

    _popupSize = this.PopupSizeFor();
    _popupVisibleRows = this.PopupRowsFitting(_popupTopIndex);
    this.EnsurePopupVisible(_hoverRow);
    popup.Resize(_popupSize);
    popup.InvalidateAll();
  }

  /// <summary>
  /// Completes what has just been typed into the hosted editor: fills in the rest of the first match
  /// (<see cref="AutoCompleteMode.Append"/>) and narrows the drop-down to the matches
  /// (<see cref="AutoCompleteMode.Suggest"/>).
  /// </summary>
  /// <param name="typed">What the editor now holds.</param>
  /// <param name="deleting">Whether the edit shortened the text, which never completes.</param>
  private void ApplyAutoComplete(string typed, bool deleting) {
    var mode = this.AutoCompleteMode;
    if (mode is AutoCompleteMode.None || _editor is not { } editor || this.AutoCompleteSource == AutoCompleteSource.None)
      return;

    if (this.AutoCompleteSource != AutoCompleteSource.ListItems) {
      this.ApplyTextAutoComplete(editor, mode, typed, deleting);
      return;
    }

    if (typed.Length == 0) {
      // An empty field matches everything, which is no filter at all rather than every row.
      this.ClearSuggestions();
      if (_droppedDown && mode.HasFlag(AutoCompleteMode.Suggest))
        this.CloseDropDown();

      return;
    }

    if (mode.HasFlag(AutoCompleteMode.Suggest)) {
      var matches = this.CollectMatches(typed);
      if (matches.Count == 0) {
        _matches = null;
        if (_droppedDown)
          this.CloseDropDown();
      } else {
        _matches = matches;
        _hoverRow = -1; // nothing is chosen yet: the first arrow key picks the first match
        _popupTopIndex = 0;
        if (_droppedDown)
          this.ResizeDropDown();
        else
          this.OpenDropDown();
      }
    }

    if (deleting || !mode.HasFlag(AutoCompleteMode.Append))
      return;

    var match = this.FindCompletion(typed);
    if (match < 0)
      return;

    var completion = this.DisplaySelector(this.Items[match]);
    if (completion.Length <= typed.Length)
      return; // an exact match has nothing left to fill in

    _autoCompleting = true;
    try {
      editor.Text = completion;
      editor.Select(typed.Length, completion.Length - typed.Length);
    } finally {
      _autoCompleting = false;
    }

  }

  /// <summary>
  /// <see cref="ApplyAutoComplete"/> for a source other than the items: the drop-down lists the
  /// matching strings, and the first one completes the field.
  /// </summary>
  private void ApplyTextAutoComplete(TextBox editor, AutoCompleteMode mode, string typed, bool deleting) {
    var extras = this.Ensure();
    var matches = typed.Length == 0 ? null : this.CollectTextCandidates(typed);
    if (mode.HasFlag(AutoCompleteMode.Suggest)) {
      if (matches is not { Count: > 0 }) {
        extras.TextMatches = null;
        if (_droppedDown)
          this.CloseDropDown();
      } else {
        _matches = null;
        extras.TextMatches = matches;
        _hoverRow = -1;
        _popupTopIndex = 0;
        if (_droppedDown)
          this.ResizeDropDown();
        else
          this.OpenDropDown();
      }
    }

    if (deleting || !mode.HasFlag(AutoCompleteMode.Append) || matches is not { Count: > 0 })
      return;

    var completion = matches[0];
    if (completion.Length <= typed.Length)
      return;

    _autoCompleting = true;
    try {
      editor.Text = completion;
      editor.Select(typed.Length, completion.Length - typed.Length);
    } finally {
      _autoCompleting = false;
    }
  }

  /// <summary>The indices of the items whose display text starts with <paramref name="prefix"/>.</summary>
  private List<int> CollectMatches(string prefix) {
    var matches = new List<int>();
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.DisplaySelector(this.Items[i]).StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase))
        matches.Add(i);

    return matches;
  }

  /// <summary>The first item whose display text starts with <paramref name="prefix"/>; -1 for none.</summary>
  private int FindCompletion(string prefix) {
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.DisplaySelector(this.Items[i]).StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase))
        return i;

    return -1;
  }

  // --- Items & editor plumbing -------------------------------------------------------------------

  /// <summary>Keeps the single selection pointing at the same item across item mutations: shifted by
  /// inserts/removes before it, cleared when the selected item vanishes. Clearing the list raises no selection event, and with
  /// <see cref="ControlBehavior.WindowsForms"/> removing the selected item neither.</summary>
  private void OnItemsListChanged(object? sender, ListChangedEventArgs e) {
    var changed = false;
    var text = false;
    var silent = false;
    var windowsForms = Application.FollowsWindowsForms;
    _extras?.Heights?.Apply(e, this.Items.Count);
    switch (e.ChangeType) {
      case ListChangeType.Moved:
        _selectedIndex = ListBox.MovedIndex(_selectedIndex, e.OldIndex, e.Index);
        break;

      case ListChangeType.Added:
        if (_selectedIndex >= e.Index)
          ++_selectedIndex;
        break;

      case ListChangeType.Removed:
        if (_selectedIndex == e.Index) {
          _selectedIndex = -1;
          this.WriteEditor(string.Empty);
          text = !windowsForms || !this.IsRealized;
          changed = !windowsForms;
          silent = windowsForms;
        } else if (_selectedIndex > e.Index)
          --_selectedIndex;

        break;

      case ListChangeType.Reset:
        if (_selectedIndex >= this.Items.Count) {
          _selectedIndex = -1;
          changed = this.Items.Count > 0; // cleared: no event
          silent = !changed;
        }

        break;

      case ListChangeType.Replaced when _selectedIndex == e.Index && (windowsForms ? this.IsRealized : !Equals(e.OldItem, this.Items[e.Index])):
        text = this.GetItemText(e.OldItem) != this.GetItemText(this.Items[e.Index]);
        if (text)
          this.PushSelectionIntoEditor();
        changed = true;
        break;
    }

    if (_droppedDown) {
      _hoverRow = Math.Min(_hoverRow, this.RowCount - 1);
      _popupTopIndex = Math.Clamp(_popupTopIndex, 0, this.PopupMaxTop());
      _popup?.InvalidateAll();
    }

    // The widget holds its own copy of the list, so any structural change re-sends it whole; the item
    // counts are small and this keeps one code path instead of an incremental mirror. A whole-list
    // sort re-sends it once at the end instead.
    if (_native is { } peer && _extras is not { Sorting: true })
      this.PushNativeItems(peer);

    this.Invalidate();
    if (silent)
      this.TellBindingsOfSelection();
    if (text)
      this.OnTextChanged(EventArgs.Empty);
    if (changed)
      this.OnSelectedIndexChanged(EventArgs.Empty);

    this.PlaceSorted(e);
  }

  /// <summary>The icon for an item drawn into a row of <paramref name="row"/> on <paramref name="g"/>, and
  /// how it is scaled: <see cref="ImageSelector"/> first, a directly set icon; then
  /// <see cref="ImageList"/> + <see cref="ImageIndexSelector"/>, the list's entry at the icon box's
  /// device size (its variant or its <see cref="ImageScaling.Crisp"/> copy), under the list's
  /// <see cref="NativeForms.ImageList.Scaling"/>.</summary>
  private (IImage? Icon, ImageScaling Scaling) IconOf(IGraphics g, Rectangle row, object? item, ITheme theme, ImageDrawState state) {
    var direct = this.ImageSelector?.Invoke(item);
    if (direct is not null)
      return (direct, ImageScaling.Crisp);

    var images = this.ImageList;
    var selector = this.ImageIndexSelector;
    var backend = this.Backend;
    if (images is null || selector is null || backend is null)
      return (null, ImageScaling.Crisp);

    var index = selector(item);
    if (index < 0 || index >= images.Count)
      return (null, ImageScaling.Crisp);

    var edge = Math.Max(1, ListBox.RowIconSize(row));
    var target = IconPlacement.DeviceSize(g, new Size(edge, edge));
    return (images.GetImage(index, backend, target, theme, this.Enabled ? state : ImageDrawState.Disabled), images.Scaling);
  }

  /// <summary>Creates the hosted editor of the editable style and mirrors its text into
  /// <see cref="Text"/>; the nested-realization machinery realizes it onto the canvas.</summary>
  private void CreateEditor() {
    var editor = new TextBox { PlaceholderText = this.PlaceholderText, TabStop = false, MaxLength = this.MaxLength };
    this.SyncEditorBounds(editor);
    if (_selectedIndex >= 0)
      editor.Text = this.DisplaySelector(this.Items[_selectedIndex]);

    editor.TextChanged += this.OnEditorTextChanged;
    editor.HostKeyDown += this.OnEditorKeyDown; // Enter, F4 and the arrows while the caret lives in the editor
    _editor = editor;
    this.Controls.Add(editor);
  }

  private void RemoveEditor() {
    var editor = _editor;
    if (editor is null)
      return;

    editor.TextChanged -= this.OnEditorTextChanged;
    editor.HostKeyDown -= this.OnEditorKeyDown;
    _editor = null;
    this.Controls.Remove(editor);
  }

  private void OnEditorKeyDown(object? sender, KeyEventArgs e) => this.DispatchKeyDown(e);

  /// <summary>
  /// A character typed into the editor, raised as this control's <see cref="Control.KeyPress"/>; it is text, so
  /// <see cref="OnKeyPress"/> runs no prefix search of the list for it.
  /// </summary>
  void ITextEditorHost.OnEditorKeyPress(KeyPressEventArgs e) {
    _editorTyping = true;
    try {
      this.DispatchKeyPress(e);
    } finally {
      _editorTyping = false;
    }
  }

  /// <summary>A key released in the editor, raised as this control's <see cref="Control.KeyUp"/>.</summary>
  void ITextEditorHost.OnEditorKeyUp(KeyEventArgs e) => this.DispatchKeyUp(e);

  /// <summary>Lays the editor over the field area, leaving the arrow-button zone free.</summary>
  private void SyncEditorBounds(TextBox editor)
      => editor.Bounds = new Rectangle(0, 0, Math.Max(0, this.Width - this.ButtonWidth), this.Height);

  /// <summary>
  /// The hosted editor's text moved. Completion runs first so the public
  /// <see cref="Control.TextChanged"/> reports the finished text once, rather than once for what was
  /// typed and again for what was filled in.
  /// </summary>
  private void OnEditorTextChanged(object? sender, EventArgs e) {
    if (_autoCompleting)
      return; // completion's own write; the call that started it reports the result

    var typed = _editor?.Text ?? string.Empty;
    var deleting = typed.Length <= _typedText.Length;
    _typedText = typed;

    if (_extras is not { ProgrammaticText: true })
      this.OnTextUpdate(EventArgs.Empty);

    this.ApplyAutoComplete(typed, deleting);
    this.OnTextChanged(EventArgs.Empty);
  }

  /// <summary>Pushes the selected item's display text into the hosted editor, if any.</summary>
  private void PushSelectionIntoEditor() {
    if (_editor is not null && _selectedIndex >= 0)
      this.WriteEditor(this.DisplaySelector(this.Items[_selectedIndex]));
  }

  private void WriteEditor(string text) {
    if (_editor is not { } editor)
      return;

    // Not an edit: a selection pushed into the field must not be completed against the items or
    // re-open the drop-down that committing it just closed.
    _autoCompleting = true;
    try {
      editor.Text = text;
    } finally {
      _autoCompleting = false;
    }

    _typedText = editor.Text;
  }
}
