using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The spinner-field engine behind <see cref="NumericUpDown"/> and <see cref="DomainUpDown"/>: a
/// hosted native <see cref="TextBox"/> fills the field, and the owner-drawn surface paints the
/// themed up/down button column at the right edge. Clicking a button steps once; holding it
/// autorepeats (500 ms initial delay, then every 50 ms); the Up/Down keys step as well, unless
/// <see cref="InterceptArrowKeys"/> is off. <see cref="UpDownAlign"/> moves the button column to the
/// left edge; <see cref="ReadOnly"/>, <see cref="TextAlign"/> and <see cref="BorderStyle"/> go to the
/// native editor, so every backend shows them its own way.
/// </summary>
/// <remarks>
/// The hosted editor forwards its keys through <see cref="ITextBoxPeer.KeyDown"/>, so the spinner
/// gets first refusal on the keys that belong to it even while the caret lives in the native editor:
/// Enter commits the pending edit, and Up/Down step the value. A pending edit is also committed —
/// parsed by <see cref="ValidateEditText"/>, which clamps or reverts — at the other honest points:
/// before any step (buttons, autorepeat, exactly like the classic control validates before stepping)
/// and when the surface loses focus. Subclasses may add further commit points, as
/// <see cref="NumericUpDown"/> does on <c>Value</c> reads.
/// </remarks>
public abstract partial class UpDownBase : OwnerDrawnControl, ITextEditorHost {
  /// <summary>The Windows Forms default of 120×23 — the height in Segoe UI 9 pt.</summary>
  protected override Size DefaultSize => new(120, 23);

  private readonly TextBox _editor;
  private AutoRepeat? _autoRepeat;
  private Options _options;
  private sbyte _pressedDirection; // +1 up button held, -1 down button held, 0 none

  /// <summary>The spinner's switches, packed into one byte; every default is the clear bit.</summary>
  [Flags]
  private enum Options : byte {
    /// <summary><see cref="SetEditorText"/> is writing, so the change is no user edit.</summary>
    UpdatingEditor = 1 << 0,

    /// <summary><see cref="InterceptArrowKeys"/> is off.</summary>
    ArrowKeysPassThrough = 1 << 1,

    /// <summary><see cref="UpDownAlign"/> is <see cref="LeftRightAlignment.Left"/>.</summary>
    ButtonsLeft = 1 << 2,

    /// <summary>Between a derived spinner's <c>BeginInit</c> and <c>EndInit</c>.</summary>
    Initializing = 1 << 3,
  }

  private bool Has(Options option) => (_options & option) != 0;

  private void Set(Options option, bool on) => _options = on ? _options | option : _options & ~option;

  /// <summary>Creates the spinner shell and its hosted editor.</summary>
  protected UpDownBase() {
    this.SetAutoSizeMode(AutoSizeMode.GrowAndShrink);
    _editor = new() { TabStop = false };
    _editor.TextChanged += this.OnEditorTextChanged;
    _editor.HostKeyDown += this.OnEditorKeyDown; // Enter/Up/Down while the caret lives in the editor
    this.Controls.Add(_editor);
  }

  /// <summary>The content of the hosted editor. Assigning counts as a pending user edit, committed
  /// at the next commit point.</summary>
  public override string Text {
    get => _editor.Text;
    set => _editor.Text = value;
  }

  /// <summary>
  /// Whether the text can only change through the spinner buttons and the arrow keys: the editor
  /// still shows, selects and copies it, but typing is refused, as in Windows Forms. Defaults to
  /// <see langword="false"/>.
  /// </summary>
  public bool ReadOnly {
    get => _editor.ReadOnly;
    set => _editor.ReadOnly = value;
  }

  /// <summary>
  /// How the text sits in the field: left, centred or right (only the column of the value counts, as
  /// for <see cref="TextBox.TextAlign"/>). The counterpart of Windows Forms' <c>HorizontalAlignment</c>
  /// property. Defaults to <see cref="ContentAlignment.MiddleLeft"/>.
  /// </summary>
  public ContentAlignment TextAlign {
    get => _editor.TextAlign;
    set => _editor.TextAlign = value;
  }

  /// <summary>
  /// Which edge the spinner buttons sit at: <see cref="LeftRightAlignment.Right"/> (the default) or
  /// <see cref="LeftRightAlignment.Left"/>; the editor takes the rest of the field.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a defined <see cref="LeftRightAlignment"/>.</exception>
  public LeftRightAlignment UpDownAlign {
    get => this.Has(Options.ButtonsLeft) ? LeftRightAlignment.Left : LeftRightAlignment.Right;
    set {
      if (value is not (LeftRightAlignment.Left or LeftRightAlignment.Right))
        throw new ArgumentOutOfRangeException(nameof(value), value, null);

      if (this.UpDownAlign == value)
        return;

      this.Set(Options.ButtonsLeft, value == LeftRightAlignment.Left);
      if (this.IsRealized)
        _editor.Bounds = this.EditorBounds;

      this.Invalidate();
    }
  }

  /// <summary>
  /// Whether the Up and Down keys step the value. Off, they reach the editor like any other key.
  /// Defaults to <see langword="true"/>.
  /// </summary>
  public bool InterceptArrowKeys {
    get => !this.Has(Options.ArrowKeysPassThrough);
    set => this.Set(Options.ArrowKeysPassThrough, !value);
  }

  /// <summary>
  /// The field's frame: <see cref="BorderStyle.None"/> draws none, <see cref="BorderStyle.FixedSingle"/>
  /// and <see cref="BorderStyle.Fixed3D"/> (the default, as in Windows Forms) both draw the platform's
  /// field frame on the editor and the outline around the button column.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a defined <see cref="BorderStyle"/>.</exception>
  public BorderStyle BorderStyle {
    get => _editor.BorderStyle;
    set {
      if (_editor.BorderStyle == value)
        return;

      _editor.BorderStyle = value;
      this.Invalidate();
    }
  }

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>On, the field is as tall as one line of its text plus the field frame and its vertical padding (the Windows Forms up-down rule, <c>PreferredHeight + Padding.Vertical</c>), growing and shrinking with the font; the width stays free. Off by default, as in Windows Forms.</remarks>
  [DesignerBrowsable(true)]
  public override bool AutoSize {
    get => base.AutoSize;
    set => base.AutoSize = value;
  }

  /// <inheritdoc cref="Control.AutoSizeChanged"/>
  public new event EventHandler? AutoSizeChanged {
    add => base.AutoSizeChanged += value;
    remove => base.AutoSizeChanged -= value;
  }

  /// <summary>The field frame around the text line: the same allowance as a drop-down combo field.</summary>
  private const int _FieldChrome = 8;

  /// <summary>The height of one line of the field's text plus its frame, measured through the backend;
  /// the current height before realization.</summary>
  public int PreferredHeight
      => this.Backend is { } backend ? backend.MeasureText("Ag", this.Font).Height + _FieldChrome : this.Height;

  /// <inheritdoc/>
  /// <remarks>The current width and <see cref="PreferredHeight"/> plus the vertical padding.</remarks>
  private protected override Size GetPreferredSizeCore(Size proposedSize)
      => new(this.Width, this.PreferredHeight + this.Padding.Vertical);

  /// <summary>Keeps the hosted editor over the field, left of the spinner buttons, whenever the
  /// field is laid out — after a resize, an auto-size refit included.</summary>
  private protected override void OnLayout() {
    base.OnLayout();
    if (this.IsRealized)
      this.PlaceEditor();
  }

  /// <summary>Gives the editor the part beside the buttons, and calls <see cref="OnTextBoxResize"/> when its size changed.</summary>
  private void PlaceEditor() {
    var size = _editor.Size;
    _editor.Bounds = this.EditorBounds;
    if (_editor.Size != size)
      this.OnTextBoxResize(_editor, EventArgs.Empty);
  }

  /// <summary>
  /// Whether the editor holds a user edit that has not been committed yet, as Windows Forms' <c>UpDownBase.UserEdit</c>.
  /// A derived spinner sets it to make the next commit point parse the text, or clears it to skip that.
  /// </summary>
  protected bool UserEdit { get; set; }

  /// <summary>
  /// Whether the text is being written by code rather than typed, as Windows Forms' <c>UpDownBase.ChangingText</c>: set
  /// it before writing <see cref="Text"/> and the change is no user edit; <see cref="OnTextBoxTextChanged"/> clears it.
  /// </summary>
  protected bool ChangingText {
    get => this.Has(Options.UpdatingEditor);
    set => this.Set(Options.UpdatingEditor, value);
  }

  /// <summary>Whether a derived spinner is between its <c>BeginInit</c> and <c>EndInit</c>, holding back range checks.</summary>
  private protected bool Initializing {
    get => this.Has(Options.Initializing);
    set => this.Set(Options.Initializing, value);
  }

  /// <summary>Selects <paramref name="length"/> characters of the editor's text from <paramref name="start"/>.</summary>
  /// <param name="start">The first selected character.</param>
  /// <param name="length">How many characters.</param>
  public void Select(int start, int length) => _editor.Select(start, length);

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>Steps the value one increment up.</summary>
  public abstract void UpButton();

  /// <summary>Steps the value one increment down.</summary>
  public abstract void DownButton();

  /// <summary>Rewrites the editor from the current value, clearing any pending edit.</summary>
  protected abstract void UpdateEditText();

  /// <summary>Commits the editor's text into the value: parse and clamp, or revert when invalid.</summary>
  protected abstract void ValidateEditText();

  /// <summary>Commits a pending user edit, if any — the shared entry to every commit point.</summary>
  private protected void CommitEdit() {
    if (this.UserEdit)
      this.ValidateEditText();
  }

  /// <summary>Writes programmatic text into the editor without flagging a user edit.</summary>
  protected void SetEditorText(string text) {
    this.Set(Options.UpdatingEditor, true);
    _editor.Text = text;
    this.Set(Options.UpdatingEditor, false);
    this.UserEdit = false;
  }

  /// <summary>The width of the spinner-button column at the right edge of the field.</summary>
  private int ButtonWidth => SpinnerRenderer.ColumnWidth(this.Theme);

  /// <summary>Whether the button column sits at the left edge.</summary>
  private bool ButtonsLeft => this.Has(Options.ButtonsLeft);

  /// <summary>The upper (increment) spinner button.</summary>
  private Rectangle UpButtonRect => SpinnerRenderer.UpButton(this.Theme, this.Width, this.Height, this.ButtonsLeft);

  /// <summary>The lower (decrement) spinner button.</summary>
  private Rectangle DownButtonRect => SpinnerRenderer.DownButton(this.Theme, this.Width, this.Height, this.ButtonsLeft);

  /// <summary>The part of the field the hosted editor covers: everything beside the button column.</summary>
  private Rectangle EditorBounds {
    get {
      var buttons = this.ButtonWidth;
      return new(this.ButtonsLeft ? buttons : 0, 0, Math.Max(0, this.Width - buttons), this.Height);
    }
  }

  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    this.PlaceEditor();
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    base.OnUnrealized();
    _pressedDirection = 0;
    _autoRepeat?.Dispose();
    _autoRepeat = null;
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var width = this.Width;
    var height = this.Height;
    g.FillRectangle(theme.FieldBackground, new Rectangle(0, 0, width, height));
    SpinnerRenderer.Paint(g, theme, width, height, _pressedDirection, this.Enabled, this.ButtonsLeft, this.BorderStyle != BorderStyle.None);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;

    // The platform's summary of a double click, not a press of its own: a spinner steps once per
    // press, so counting it made a double click on an arrow move the value by three and left fast
    // clicking landing somewhere nobody could predict.
    if (e.Clicks > 1)
      return;

    if (this.UpButtonRect.Contains(e.Location))
      this.PressButton(+1);
    else if (this.DownButtonRect.Contains(e.Location))
      this.PressButton(-1);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) => this.ReleaseButton();

  /// <summary>Called when a spinner button is pressed, before its first step: the start of a spin
  /// (the Windows Forms <c>OnStartTimer</c>).</summary>
  private protected virtual void OnSpinStarted() { }

  /// <summary>Called when the held spinner button is released: the end of a spin (the Windows Forms
  /// <c>OnStopTimer</c>).</summary>
  private protected virtual void OnSpinStopped() { }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) => this.ReleaseButton();

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    switch (e.KeyCode) {
      case Keys.Up when this.InterceptArrowKeys:
        this.UpButton();
        e.Handled = true;
        break;

      case Keys.Down when this.InterceptArrowKeys:
        this.DownButton();
        e.Handled = true;
        break;

      case Keys.Enter:
        this.CommitEdit();
        e.Handled = true;
        break;
    }
  }

  /// <summary>
  /// Routes a key the hosted editor reported into the shared <see cref="OnKeyDown"/> handling, so
  /// Enter commits and Up/Down step even though the caret — and thus the key — lives in the native
  /// editor rather than on this owner-drawn surface. A handled key is consumed before the editor
  /// acts on it.
  /// </summary>
  private void OnEditorKeyDown(object? sender, KeyEventArgs e) => this.OnTextBoxKeyDown(_editor, e);

  /// <summary>A character typed into the hosted editor, raised as this control's <see cref="Control.KeyPress"/>.</summary>
  void ITextEditorHost.OnEditorKeyPress(KeyPressEventArgs e) => this.OnTextBoxKeyPress(_editor, e);

  /// <summary>The hosted editor lost the focus.</summary>
  void ITextEditorHost.OnEditorLostFocus(EventArgs e) => this.OnTextBoxLostFocus(_editor, e);

  /// <summary>
  /// A key went down in the editor: raises it as this control's <see cref="Control.KeyDown"/>, where Enter commits and
  /// Up/Down step, as Windows Forms' <c>UpDownBase.OnTextBoxKeyDown</c>. Override it to see the editor's keys first.
  /// </summary>
  /// <param name="source">The editor.</param>
  /// <param name="e">The key; handling it keeps it from the editor.</param>
  protected virtual void OnTextBoxKeyDown(object? source, KeyEventArgs e) => this.DispatchKeyDown(e);

  /// <summary>
  /// A character is about to go into the editor: raises it as this control's <see cref="Control.KeyPress"/>, as Windows
  /// Forms' <c>UpDownBase.OnTextBoxKeyPress</c>. Override it to keep characters out (handle them) or replace them.
  /// </summary>
  /// <param name="source">The editor.</param>
  /// <param name="e">The character.</param>
  protected virtual void OnTextBoxKeyPress(object? source, KeyPressEventArgs e) => this.DispatchKeyPress(e);

  /// <summary>
  /// The editor lost the focus: a pending user edit is committed through <see cref="ValidateEditText"/>, as Windows
  /// Forms' <c>UpDownBase.OnTextBoxLostFocus</c>.
  /// </summary>
  /// <param name="source">The editor.</param>
  /// <param name="e">Empty arguments.</param>
  protected virtual void OnTextBoxLostFocus(object? source, EventArgs e) => this.CommitEdit();

  /// <summary>The editor changed its size, after the spinner laid it out beside the buttons. Does nothing itself.</summary>
  /// <param name="source">The editor.</param>
  /// <param name="e">Empty arguments.</param>
  protected virtual void OnTextBoxResize(object? source, EventArgs e) { }

  /// <summary>
  /// The editor's text changed: a change code made (<see cref="ChangingText"/>) clears that flag, any other is a
  /// pending user edit; then <see cref="Control.TextChanged"/> and <see cref="OnChanged"/>, as Windows Forms'
  /// <c>UpDownBase.OnTextBoxTextChanged</c>.
  /// </summary>
  /// <param name="source">The editor.</param>
  /// <param name="e">Empty arguments.</param>
  protected virtual void OnTextBoxTextChanged(object? source, EventArgs e) {
    if (this.ChangingText)
      this.ChangingText = false;
    else
      this.UserEdit = true;

    this.OnTextChanged(e);
    this.OnChanged(source, EventArgs.Empty);
  }

  /// <summary>Called after every change of the editor's text, typed or written; does nothing itself.</summary>
  /// <param name="source">The editor.</param>
  /// <param name="e">Empty arguments.</param>
  protected virtual void OnChanged(object? source, EventArgs e) { }

  /// <summary>A key released in the hosted editor, raised as this control's <see cref="Control.KeyUp"/>.</summary>
  void ITextEditorHost.OnEditorKeyUp(KeyEventArgs e) => this.DispatchKeyUp(e);

  /// <inheritdoc/>
  protected override void OnLostFocus(EventArgs e) {
    base.OnLostFocus(e);
    this.CommitEdit();
  }

  /// <summary>Presses a spinner button: steps once and arms the autorepeat.</summary>
  private void PressButton(sbyte direction) {
    _pressedDirection = direction;
    this.OnSpinStarted();
    this.StepPressedButton();
    this.Invalidate();

    var backend = this.Backend;
    if (backend is null)
      return;

    _autoRepeat ??= new(this.StepPressedButton);
    _autoRepeat.Start(backend);
  }

  /// <summary>Releases a pressed spinner button and stops its autorepeat.</summary>
  private void ReleaseButton() {
    if (_pressedDirection == 0)
      return;

    _pressedDirection = 0;
    _autoRepeat?.Stop();
    this.OnSpinStopped();
    this.Invalidate();
  }

  /// <summary>Steps once in the pressed button's direction; the autorepeat tick action.</summary>
  private void StepPressedButton() {
    if (_pressedDirection > 0)
      this.UpButton();
    else if (_pressedDirection < 0)
      this.DownButton();
  }

  /// <summary>Tracks editor changes: everything not written by <see cref="SetEditorText"/> becomes
  /// a pending user edit awaiting the next commit point.</summary>
  private void OnEditorTextChanged(object? sender, EventArgs e) => this.OnTextBoxTextChanged(_editor, EventArgs.Empty);
}
