using System.Globalization;
using System.Text;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>Why a candidate value was rejected by a <see cref="MaskedTextBox"/> mask; the member
/// names match their <c>System.ComponentModel.MaskedTextResultHint</c> namesakes.</summary>
public enum MaskedTextResultHint {
  /// <summary>A character did not fit the mask slot at the reported position.</summary>
  InvalidInput,

  /// <summary>Input remained after the last mask position, or an insertion had no room to move the text after it.</summary>
  UnavailableEditPosition,

  /// <summary>The prompt character was typed while <see cref="MaskedTextBox.AllowPromptAsInput"/> is off.</summary>
  PromptCharNotAllowed,

  /// <summary>A character outside printable ASCII was typed while <see cref="MaskedTextBox.AsciiOnly"/> is on.</summary>
  AsciiCharacterExpected,
}

/// <summary>Describes a rejected <see cref="MaskedTextBox"/> input; see <see cref="MaskedTextBox.MaskInputRejected"/>.</summary>
public sealed class MaskInputRejectedEventArgs(int position, MaskedTextResultHint rejectionHint) : EventArgs {
  /// <summary>The mask position the rejection happened at.</summary>
  public int Position { get; } = position;

  /// <summary>Why the input was rejected.</summary>
  public MaskedTextResultHint RejectionHint { get; } = rejectionHint;
}

/// <summary>The outcome of parsing a <see cref="MaskedTextBox"/>'s text as its <see cref="MaskedTextBox.ValidatingType"/>;
/// see <see cref="MaskedTextBox.TypeValidationCompleted"/>.</summary>
public sealed class TypeValidationEventArgs(Type? validatingType, bool isValidInput, object? returnValue, string message) : EventArgs {
  /// <summary>The type the text was parsed as.</summary>
  public Type? ValidatingType { get; } = validatingType;

  /// <summary>Whether the text parsed.</summary>
  public bool IsValidInput { get; } = isValidInput;

  /// <summary>The parsed value, or <see langword="null"/> when the text did not parse.</summary>
  public object? ReturnValue { get; } = returnValue;

  /// <summary>Why the text did not parse; empty when it did.</summary>
  public string Message { get; } = message;

  /// <summary>Set by a handler that rejects the value: <see cref="Control.Validating"/> then arrives cancelled, so the box
  /// keeps the focus where <see cref="Form.AutoValidate"/> prevents the change, and the form does not close.</summary>
  public bool Cancel { get; set; }
}

/// <summary>
/// A <see cref="TextBox"/> whose content is forced through an input mask — phone numbers, dates,
/// license keys. The mask engine lives entirely in the core: the control uses the plain native text
/// widget of every backend, maps every candidate value into the mask's slots and pushes the rendered
/// result — and the caret that belongs with it — back to the widget.
/// </summary>
/// <remarks>
/// <para>
/// The mask language is the Windows Forms one: <c>0</c> required digit, <c>9</c> optional digit (or a
/// space), <c>#</c> optional digit, space, <c>+</c> or <c>-</c>, <c>L</c> required letter, <c>?</c>
/// optional letter, <c>A</c> required alphanumeric, <c>a</c> optional alphanumeric, <c>&amp;</c> any
/// required character, <c>C</c> any optional character; <c>.</c>, <c>,</c>, <c>:</c>, <c>/</c> and
/// <c>$</c> are the decimal, thousands, time and date separators and the currency symbol of
/// <see cref="Culture"/>; <c>&gt;</c> upper-cases the slots after it, <c>&lt;</c> lower-cases them and
/// <c>|</c> stops either; every other character is a literal, and <c>\</c> escapes the next character
/// into a literal. Unfilled slots render as <see cref="PromptChar"/>.
/// </para>
/// <para>
/// Peers report text changes as whole values, so the engine works in two modes. A programmatic
/// assignment to <see cref="Text"/> is transactional over the whole string: a value that maps
/// cleanly into the mask becomes the new content, one that does not is rejected outright and the last
/// valid rendering stands. A <em>user</em> edit cannot be read that way — every keystroke makes the
/// widget's text longer than the mask — so the edit is reconstructed first: the previous rendering,
/// the candidate and the caret the widget left behind identify an insertion, a deletion or a replaced
/// selection, and only that edit is pushed through the mask, following <c>MaskedTextProvider</c>: a typed
/// character lands in the first editable slot at or after the caret and, in insert mode, moves the
/// characters after it one slot on; a deleted one pulls them back. The corrected rendering and the caret
/// that belongs with it are written back to the widget, the same corrective push
/// <see cref="TextBox.CharacterCasing"/> uses.
/// </para>
/// <para>
/// A caret parked past the last slot (End on a partly filled mask) falls back to the first still-empty
/// slot rather than being refused. A prompt character typed into a slot reads as an empty slot; with
/// <see cref="ResetOnPrompt"/> off it is accepted only by a slot that takes any character, and still reads
/// as empty there.
/// </para>
/// </remarks>
[DesignerCategory("Text input")]
public class MaskedTextBox : TextBox {
  /// <summary>What a single mask position accepts.</summary>
  private enum SlotKind : byte {
    /// <summary>A literal character that is rendered as-is and never edited.</summary>
    Literal,

    /// <summary>A digit that must be filled (<c>0</c>).</summary>
    RequiredDigit,

    /// <summary>A digit that may stay empty (<c>9</c>).</summary>
    OptionalDigit,

    /// <summary>A digit, a sign or a space that may stay empty (<c>#</c>).</summary>
    OptionalDigitOrSign,

    /// <summary>A letter that must be filled (<c>L</c>).</summary>
    RequiredLetter,

    /// <summary>A letter that may stay empty (<c>?</c>).</summary>
    OptionalLetter,

    /// <summary>A letter or digit that must be filled (<c>A</c>).</summary>
    RequiredAlphanumeric,

    /// <summary>A letter or digit that may stay empty (<c>a</c>).</summary>
    OptionalAlphanumeric,

    /// <summary>Any character, must be filled (<c>&amp;</c>).</summary>
    RequiredAny,

    /// <summary>Any character, may stay empty (<c>C</c>).</summary>
    OptionalAny,
  }

  /// <summary>How the slots after a <c>&gt;</c> or <c>&lt;</c> case what is typed into them.</summary>
  private enum SlotCase : byte {
    None,
    Upper,
    Lower,
  }

  /// <summary>One parsed mask position: a literal character or an input slot.</summary>
  private readonly struct MaskSlot(SlotKind kind, char literal, SlotCase casing = SlotCase.None) {
    /// <summary>The slot's acceptance class.</summary>
    public SlotKind Kind { get; } = kind;

    /// <summary>The literal character rendered at this position (literal slots only).</summary>
    public char Literal { get; } = literal;

    /// <summary>How the slot cases what is typed into it.</summary>
    public SlotCase Case { get; } = casing;

    /// <summary>Whether this position is a pass-through literal.</summary>
    public bool IsLiteral => this.Kind == SlotKind.Literal;

    /// <summary>Whether this slot must be filled for the mask to be complete.</summary>
    public bool IsRequired => this.Kind
        is SlotKind.RequiredDigit
        or SlotKind.RequiredLetter
        or SlotKind.RequiredAlphanumeric
        or SlotKind.RequiredAny;

    /// <summary>Whether <paramref name="c"/> is a legal value for this slot.</summary>
    public bool Accepts(char c) => this.Kind switch {
      SlotKind.RequiredDigit => char.IsDigit(c),
      SlotKind.OptionalDigit => char.IsDigit(c) || c == ' ',
      SlotKind.OptionalDigitOrSign => char.IsDigit(c) || c is ' ' or '+' or '-',
      SlotKind.RequiredLetter => char.IsLetter(c),
      SlotKind.OptionalLetter => char.IsLetter(c) || c == ' ',
      SlotKind.RequiredAlphanumeric => char.IsLetterOrDigit(c),
      SlotKind.OptionalAlphanumeric => char.IsLetterOrDigit(c) || c == ' ',
      SlotKind.RequiredAny or SlotKind.OptionalAny => true,
      _ => false,
    };

    /// <summary><paramref name="c"/> in the slot's case.</summary>
    public char Cased(char c, CultureInfo culture) => this.Case switch {
      SlotCase.Upper => char.ToUpper(c, culture),
      SlotCase.Lower => char.ToLower(c, culture),
      _ => c,
    };
  }

  /// <summary>The option bits; set means the non-default value, so a fresh box is all zero.</summary>
  [Flags]
  private enum Options : ushort {
    None = 0,
    PromptNotAllowed = 1 << 0,
    AsciiOnly = 1 << 1,
    BeepOnError = 1 << 2,
    HidePromptOnLeave = 1 << 3,
    RejectOnFirstFailure = 1 << 4,
    NoResetOnPrompt = 1 << 5,
    NoResetOnSpace = 1 << 6,
    NoSkipLiterals = 1 << 7,
    OverwriteToggled = 1 << 8,
    PromptHidden = 1 << 9,
  }

  private MaskSlot[] _slots = [];
  private Options _options;

  /// <summary>The most recent rendering that passed the mask — the revert target for rejected edits.</summary>
  private string _lastValid = string.Empty;

  /// <summary>The culture of the separators, or <see langword="null"/> for the current culture.</summary>
  private CultureInfo? _culture;

  /// <summary>What <see cref="ValidatingType"/> parses with in place of <see cref="Culture"/>, or <see langword="null"/>.</summary>
  private IFormatProvider? _formatProvider;

  /// <summary>The type <see cref="_parse"/> parses as.</summary>
  private Type? _validatingType;

  /// <summary>How <see cref="ValidatingType"/> parses the text, or <see langword="null"/> for no validation.</summary>
  private Func<string, IFormatProvider, (bool Valid, object? Value)>? _parse;

  /// <summary>Always 0: a masked box holds one line.</summary>
  public override int GetLineFromCharIndex(int index) => 0;

  /// <summary>Always 0: a masked box holds one line, which starts at 0, whatever line is asked for.</summary>
  public new int GetFirstCharIndexFromLine(int lineNumber) => 0;

  /// <summary>Always 0: a masked box holds one line, which starts at 0.</summary>
  public new int GetFirstCharIndexOfCurrentLine() => 0;

  /// <summary>Creates a box without a mask; it behaves like a plain <see cref="TextBox"/> until <see cref="Mask"/> is set.</summary>
  public MaskedTextBox() { }

  /// <summary>Creates a box with the given <paramref name="mask"/>.</summary>
  public MaskedTextBox(string mask) => this.Mask = mask;

  /// <summary>Raised after a candidate value was successfully applied through the mask and changed the text.</summary>
  public event EventHandler? MaskedTextChanged;

  /// <summary>Raised when a candidate value does not fit the mask and the transactional revert
  /// restores the last valid rendering, carrying the offending position and a reason.</summary>
  public event EventHandler<MaskInputRejectedEventArgs>? MaskInputRejected;

  /// <summary>Raised after <see cref="Mask"/> changed.</summary>
  public event EventHandler? MaskChanged;

  /// <summary>Raised after <see cref="IsOverwriteMode"/> changed: the Insert key, or a new <see cref="InsertKeyMode"/>.</summary>
  public event EventHandler? IsOverwriteModeChanged;

  /// <summary>Raised when the box has parsed its text as <see cref="ValidatingType"/>: when it is validated, before
  /// <see cref="Control.Validating"/> (the focus moves to a control that causes validation, the form validates or
  /// closes), and on <see cref="ValidateText"/>. Text that does not complete the <see cref="Mask"/> is not valid.</summary>
  public event EventHandler<TypeValidationEventArgs>? TypeValidationCompleted;

  /// <summary>
  /// The input mask. Setting it re-maps the current content into the new mask; content that no
  /// longer fits is discarded and the box falls back to the empty rendering (all prompts). An
  /// empty mask turns the box back into a plain <see cref="TextBox"/>. Each change raises <see cref="MaskChanged"/>.
  /// </summary>
  public string Mask {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      var display = base.Text;
      _slots = this.ParseMask(value);
      _lastValid = this.RenderEmpty();
      base.Text = display;
      MaskChanged?.Invoke(this, EventArgs.Empty);
    }
  } = string.Empty;

  /// <summary>
  /// The content. Reading follows <see cref="TextMaskFormat"/>: by default what the user entered and the
  /// literals, with spaces for the empty slots and the trailing empty ones left out (<c>12/__/____</c> reads
  /// <c>12/  /</c>). Assigning maps the value into the mask, transactionally; prompt characters and, while
  /// <see cref="ResetOnSpace"/> is on, spaces leave their slots empty.
  /// </summary>
  public override string Text {
    get => _slots.Length == 0 ? base.Text : this.Format(base.Text, this.TextMaskFormat, 0, _slots.Length);
    set => base.Text = value;
  }

  /// <summary>What <see cref="Text"/> reads: the literals and the prompt characters, or not.
  /// Defaults to <see cref="MaskFormat.IncludeLiterals"/>.</summary>
  public MaskFormat TextMaskFormat { get; set; } = MaskFormat.IncludeLiterals;

  /// <summary>What Ctrl+C and Ctrl+X put on the clipboard: the literals and the prompt characters of the
  /// selection, or not. Defaults to <see cref="MaskFormat.IncludeLiterals"/>.</summary>
  public MaskFormat CutCopyMaskFormat { get; set; } = MaskFormat.IncludeLiterals;

  /// <summary>
  /// The character rendered in unfilled slots. Changing it re-renders the current content; slot
  /// values equal to the old prompt read as empty and therefore adopt the new prompt.
  /// </summary>
  public char PromptChar {
    get => field;
    set {
      if (field == value)
        return;

      var previous = field;
      field = value;
      if (_slots.Length == 0)
        return;

      var chars = base.Text.ToCharArray();
      for (var i = 0; i < chars.Length && i < _slots.Length; ++i)
        if (!_slots[i].IsLiteral && chars[i] == previous)
          chars[i] = value;

      _lastValid = new string(chars);
      base.Text = _lastValid;
    }
  } = '_';

  /// <summary>Whether the prompt character may be typed (the default): it empties the slot it lands in. Off,
  /// typing it is rejected with <see cref="MaskedTextResultHint.PromptCharNotAllowed"/>.</summary>
  public bool AllowPromptAsInput {
    get => !this.Has(Options.PromptNotAllowed);
    set => this.Set(Options.PromptNotAllowed, !value);
  }

  /// <summary>Whether only printable ASCII is accepted: <c>a</c>–<c>z</c>, <c>A</c>–<c>Z</c>, <c>0</c>–<c>9</c>
  /// and the ASCII punctuation. Off by default.</summary>
  public bool AsciiOnly {
    get => this.Has(Options.AsciiOnly);
    set => this.Set(Options.AsciiOnly, value);
  }

  /// <summary>Whether the platform's alert sound plays when input is rejected. Off by default.</summary>
  public bool BeepOnError {
    get => this.Has(Options.BeepOnError);
    set => this.Set(Options.BeepOnError, value);
  }

  /// <summary>Whether the empty slots show as spaces while the box does not have the focus. Off by default.</summary>
  public bool HidePromptOnLeave {
    get => this.Has(Options.HidePromptOnLeave);
    set {
      this.Set(Options.HidePromptOnLeave, value);
      if (!value && this.Has(Options.PromptHidden)) {
        this.Set(Options.PromptHidden, false);
        this.PushText(base.Text);
      }
    }
  }

  /// <summary>
  /// Whether a pasted run of characters is refused as a whole at its first character that does not fit. Off
  /// (the default), the characters that fit are applied and each one that does not raises
  /// <see cref="MaskInputRejected"/>. A programmatic <see cref="Text"/> assignment is always all or nothing.
  /// </summary>
  public bool RejectInputOnFirstFailure {
    get => this.Has(Options.RejectOnFirstFailure);
    set => this.Set(Options.RejectOnFirstFailure, value);
  }

  /// <summary>Whether a typed prompt character empties its slot (the default). Off, it is input like any other
  /// character, accepted only by a slot that takes any character.</summary>
  public bool ResetOnPrompt {
    get => !this.Has(Options.NoResetOnPrompt);
    set => this.Set(Options.NoResetOnPrompt, !value);
  }

  /// <summary>Whether a typed space empties its slot (the default). Off, it is input like any other character,
  /// accepted by the optional slots and by those that take any character.</summary>
  public bool ResetOnSpace {
    get => !this.Has(Options.NoResetOnSpace);
    set => this.Set(Options.NoResetOnSpace, !value);
  }

  /// <summary>Whether typing a mask literal where the caret is, or just before it, steps over it (the default).
  /// Off, a typed literal is input for the next slot.</summary>
  public bool SkipLiterals {
    get => !this.Has(Options.NoSkipLiterals);
    set => this.Set(Options.NoSkipLiterals, !value);
  }

  /// <summary>
  /// The culture whose separators and currency symbol the mask's <c>.</c>, <c>,</c>, <c>:</c>, <c>/</c> and
  /// <c>$</c> stand for, and that <see cref="ValidatingType"/> parses with. Defaults to the current culture;
  /// changing it re-renders the mask and keeps what was entered.
  /// </summary>
  public CultureInfo Culture {
    get => _culture ?? CultureInfo.CurrentCulture;
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (ReferenceEquals(value, this.Culture))
        return;

      var entered = this.EditCharacters(base.Text);
      _culture = value;
      if (this.Mask.Length == 0)
        return;

      _slots = this.ParseMask(this.Mask);
      _lastValid = this.Lay(entered);
      base.Text = _lastValid;
    }
  }

  /// <summary>
  /// The formats <see cref="ValidatingType"/> parses the text with, in place of <see cref="Culture"/>; <see langword="null"/>
  /// (the default) parses with <see cref="Culture"/>. The mask's separators and currency symbol still follow
  /// <see cref="Culture"/>, as in WinForms.
  /// </summary>
  public IFormatProvider? FormatProvider {
    get => _formatProvider;
    set => _formatProvider = value;
  }

  /// <summary>
  /// A copy of the box's mask state as the .NET <see cref="System.ComponentModel.MaskedTextProvider"/>: the mask, the
  /// culture, the prompt and password characters, <see cref="AsciiOnly"/>, <see cref="AllowPromptAsInput"/> and what
  /// was entered so far. Changing the copy leaves the box alone. <see langword="null"/> while there is no mask.
  /// </summary>
  public System.ComponentModel.MaskedTextProvider? MaskedTextProvider {
    get {
      if (_slots.Length == 0)
        return null;

      var provider = new System.ComponentModel.MaskedTextProvider(this.Mask, this.Culture, this.AllowPromptAsInput, this.PromptChar, this.PasswordChar, this.AsciiOnly) {
        ResetOnPrompt = this.ResetOnPrompt,
        ResetOnSpace = this.ResetOnSpace,
        SkipLiterals = this.SkipLiterals,
      };
      var rendering = base.Text;
      if (provider.Length == rendering.Length) {
        for (var i = 0; i < rendering.Length; ++i)
          if (provider.IsEditPosition(i) && rendering[i] != this.PromptChar)
            provider.Replace(rendering[i], i);
      } else {
        provider.Set(this.GetTextWithoutPromptOrLiterals());
      }

      return provider;
    }
  }

  /// <summary>
  /// Whether typing inserts (the characters after the caret move one slot on) or overwrites. With
  /// <see cref="InsertKeyMode.Default"/> it inserts until the Insert key is pressed, and pressing it again
  /// switches back; each switch raises <see cref="IsOverwriteModeChanged"/>.
  /// </summary>
  public InsertKeyMode InsertKeyMode {
    get => field;
    set {
      if (field == value)
        return;

      var before = this.IsOverwriteMode;
      field = value;
      if (this.IsOverwriteMode != before)
        IsOverwriteModeChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>Whether typing overwrites the character at the caret rather than inserting one.</summary>
  public bool IsOverwriteMode => this.InsertKeyMode switch {
    InsertKeyMode.Overwrite => true,
    InsertKeyMode.Insert => false,
    _ => this.Has(Options.OverwriteToggled),
  };

  /// <summary>Whether every required slot of the mask is filled (always <see langword="true"/> without a mask).</summary>
  public bool MaskCompleted {
    get {
      var text = base.Text;
      for (var i = 0; i < _slots.Length; ++i)
        if (_slots[i].IsRequired && (i >= text.Length || text[i] == this.PromptChar))
          return false;

      return true;
    }
  }

  /// <summary>Whether every slot of the mask is filled, required or not (always <see langword="true"/> without a mask).</summary>
  public bool MaskFull {
    get {
      var text = base.Text;
      for (var i = 0; i < _slots.Length; ++i)
        if (!_slots[i].IsLiteral && (i >= text.Length || text[i] == this.PromptChar))
          return false;

      return true;
    }
  }

  /// <summary>
  /// The type the text is parsed as when the box is validated, raising <see cref="TypeValidationCompleted"/>;
  /// <see langword="null"/> (the default) validates nothing. The common types are known by name — every
  /// <see cref="IParsable{TSelf}"/> numeric type, <see cref="DateTime"/>, <see cref="DateTimeOffset"/>,
  /// <see cref="DateOnly"/>, <see cref="TimeOnly"/>, <see cref="TimeSpan"/>, <see cref="Guid"/>,
  /// <see cref="char"/> and <see cref="string"/>; any other <see cref="IParsable{TSelf}"/> type is set through
  /// <see cref="SetValidatingType{T}"/>, which needs no reflection for it either.
  /// </summary>
  /// <exception cref="ArgumentException">The type is not one of the known ones; use <see cref="SetValidatingType{T}"/>.</exception>
  public Type? ValidatingType {
    get => _validatingType;
    set {
      if (value is null) {
        _validatingType = null;
        _parse = null;
        return;
      }

#if NET8_0_OR_GREATER
      if (value == typeof(DateTime)) this.SetValidatingType<DateTime>();
      else if (value == typeof(int)) this.SetValidatingType<int>();
      else if (value == typeof(long)) this.SetValidatingType<long>();
      else if (value == typeof(short)) this.SetValidatingType<short>();
      else if (value == typeof(byte)) this.SetValidatingType<byte>();
      else if (value == typeof(sbyte)) this.SetValidatingType<sbyte>();
      else if (value == typeof(uint)) this.SetValidatingType<uint>();
      else if (value == typeof(ulong)) this.SetValidatingType<ulong>();
      else if (value == typeof(ushort)) this.SetValidatingType<ushort>();
      else if (value == typeof(decimal)) this.SetValidatingType<decimal>();
      else if (value == typeof(double)) this.SetValidatingType<double>();
      else if (value == typeof(float)) this.SetValidatingType<float>();
      else if (value == typeof(DateTimeOffset)) this.SetValidatingType<DateTimeOffset>();
      else if (value == typeof(DateOnly)) this.SetValidatingType<DateOnly>();
      else if (value == typeof(TimeOnly)) this.SetValidatingType<TimeOnly>();
      else if (value == typeof(TimeSpan)) this.SetValidatingType<TimeSpan>();
      else if (value == typeof(Guid)) this.SetValidatingType<Guid>();
      else if (value == typeof(char)) this.SetValidatingType<char>();
      else if (value == typeof(string)) this.SetValidatingType<string>();
      else
        throw new ArgumentException($"{value} is not a type the box knows by name; set it with SetValidatingType<T>().", nameof(value));
#else
      if (!_parsers.TryGetValue(value, out var parse))
        throw new ArgumentException($"{value} is not a type the box knows by name.", nameof(value));

      _validatingType = value;
      _parse = parse;
#endif
    }
  }

#if NET8_0_OR_GREATER
  /// <summary>Validates the text as <typeparamref name="T"/> from now on, parsed by its own
  /// <see cref="IParsable{TSelf}.TryParse(string, IFormatProvider, out TSelf)"/>; <see cref="ValidatingType"/>
  /// reads <c>typeof(T)</c>.</summary>
  /// <typeparam name="T">The type to parse the text as.</typeparam>
  public void SetValidatingType<T>() where T : IParsable<T> {
    _validatingType = typeof(T);
    _parse = static (text, provider) => T.TryParse(text, provider, out var value) ? (true, value) : (false, null);
  }
#else
  /// <summary>How the known types read text, as their <c>IParsable</c> implementations do from .NET 8 on.</summary>
  private static readonly Dictionary<Type, Func<string, IFormatProvider, (bool Valid, object? Value)>> _parsers = new() {
    [typeof(int)] = static (text, provider) => int.TryParse(text, NumberStyles.Integer, provider, out var value) ? (true, value) : (false, null),
    [typeof(long)] = static (text, provider) => long.TryParse(text, NumberStyles.Integer, provider, out var value) ? (true, value) : (false, null),
    [typeof(short)] = static (text, provider) => short.TryParse(text, NumberStyles.Integer, provider, out var value) ? (true, value) : (false, null),
    [typeof(byte)] = static (text, provider) => byte.TryParse(text, NumberStyles.Integer, provider, out var value) ? (true, value) : (false, null),
    [typeof(sbyte)] = static (text, provider) => sbyte.TryParse(text, NumberStyles.Integer, provider, out var value) ? (true, value) : (false, null),
    [typeof(uint)] = static (text, provider) => uint.TryParse(text, NumberStyles.Integer, provider, out var value) ? (true, value) : (false, null),
    [typeof(ulong)] = static (text, provider) => ulong.TryParse(text, NumberStyles.Integer, provider, out var value) ? (true, value) : (false, null),
    [typeof(ushort)] = static (text, provider) => ushort.TryParse(text, NumberStyles.Integer, provider, out var value) ? (true, value) : (false, null),
    [typeof(decimal)] = static (text, provider) => decimal.TryParse(text, NumberStyles.Number, provider, out var value) ? (true, value) : (false, null),
    [typeof(double)] = static (text, provider) => double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, provider, out var value) ? (true, value) : (false, null),
    [typeof(float)] = static (text, provider) => float.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, provider, out var value) ? (true, value) : (false, null),
    [typeof(DateTime)] = static (text, provider) => DateTime.TryParse(text, provider, DateTimeStyles.None, out var value) ? (true, value) : (false, null),
    [typeof(DateTimeOffset)] = static (text, provider) => DateTimeOffset.TryParse(text, provider, DateTimeStyles.None, out var value) ? (true, value) : (false, null),
    [typeof(DateOnly)] = static (text, provider) => DateOnly.TryParse(text, provider, DateTimeStyles.None, out var value) ? (true, value) : (false, null),
    [typeof(TimeOnly)] = static (text, provider) => TimeOnly.TryParse(text, provider, DateTimeStyles.None, out var value) ? (true, value) : (false, null),
    [typeof(TimeSpan)] = static (text, provider) => TimeSpan.TryParse(text, provider, out var value) ? (true, value) : (false, null),
    [typeof(Guid)] = static (text, _) => Guid.TryParse(text, out var value) ? (true, value) : (false, null),
    [typeof(char)] = static (text, _) => char.TryParse(text, out var value) ? (true, value) : (false, null),
    [typeof(string)] = static (text, _) => (true, text),
  };

  /// <summary>Validates the text as <typeparamref name="T"/> from now on, one of the types <see cref="ValidatingType"/>
  /// knows; <c>IParsable</c>, which opens this to any type, came with .NET 7 and covers every one of them since .NET 8.</summary>
  /// <typeparam name="T">The type to parse the text as.</typeparam>
  public void SetValidatingType<T>() => this.ValidatingType = typeof(T);
#endif

  /// <summary>
  /// Parses the text as <see cref="ValidatingType"/> with <see cref="Culture"/>, raises
  /// <see cref="TypeValidationCompleted"/> and returns the value, or <see langword="null"/> when there is no
  /// type or the text does not parse.
  /// </summary>
  public object? ValidateText() => this.PerformTypeValidation()?.ReturnValue;

  /// <summary>Returns only the characters the user actually entered — mask literals and prompt characters
  /// stripped. Without a mask this is simply <see cref="Text"/>.</summary>
  public string GetTextWithoutPromptOrLiterals()
      => _slots.Length == 0 ? base.Text : this.Format(base.Text, MaskFormat.ExcludePromptAndLiterals, 0, _slots.Length);

  /// <summary>Raises <see cref="MaskInputRejected"/>.</summary>
  protected virtual void OnMaskInputRejected(MaskInputRejectedEventArgs e) => this.MaskInputRejected?.Invoke(this, e);

  /// <summary>Raises <see cref="TypeValidationCompleted"/>.</summary>
  protected virtual void OnTypeValidationCompleted(TypeValidationEventArgs e) => this.TypeValidationCompleted?.Invoke(this, e);

  /// <summary>Raises <see cref="Control.TextChanged"/> and, while a mask is active, <see cref="MaskedTextChanged"/>.</summary>
  protected override void OnTextChanged(EventArgs e) {
    base.OnTextChanged(e);
    if (_slots.Length != 0)
      MaskedTextChanged?.Invoke(this, e);
  }

  /// <inheritdoc/>
  /// <remarks>Shows the prompts again when <see cref="HidePromptOnLeave"/> hid them.</remarks>
  protected override void OnEnter(EventArgs e) {
    if (this.Has(Options.PromptHidden)) {
      this.Set(Options.PromptHidden, false);
      this.PushText(base.Text);
    }

    base.OnEnter(e);
  }

  /// <inheritdoc/>
  /// <remarks>Parses the text as <see cref="ValidatingType"/> first, as Windows Forms does.</remarks>
  protected override void OnValidating(System.ComponentModel.CancelEventArgs e) {
    if (this.PerformTypeValidation() is { } result)
      e.Cancel = result.Cancel;

    base.OnValidating(e);
  }

  /// <inheritdoc/>
  /// <remarks>Hides the prompts while <see cref="HidePromptOnLeave"/> asks for it.</remarks>
  protected override void OnLeave(EventArgs e) {
    base.OnLeave(e);
    if (this.HidePromptOnLeave && _slots.Length != 0) {
      this.Set(Options.PromptHidden, true);
      this.PushText(base.Text);
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The Insert key switches between inserting and overwriting while <see cref="InsertKeyMode"/> is
  /// <see cref="InsertKeyMode.Default"/>; copying and cutting a masked selection put it on the clipboard as
  /// <see cref="CutCopyMaskFormat"/> says, and a cut pulls the text after it back.
  /// </remarks>
  protected override void OnKeyDown(KeyEventArgs e) {
    base.OnKeyDown(e);
    if (e.Handled || _slots.Length == 0)
      return;

    var keys = e.KeyData;
    switch (keys) {
      case Keys.Insert when this.InsertKeyMode == InsertKeyMode.Default:
        this.Set(Options.OverwriteToggled, !this.Has(Options.OverwriteToggled));
        IsOverwriteModeChanged?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
        return;

      case Keys.Control | Keys.C or Keys.Control | Keys.Insert:
        this.CopySelection(cut: false);
        e.Handled = true;
        return;

      case Keys.Control | Keys.X or Keys.Shift | Keys.Delete:
        this.CopySelection(cut: !this.ReadOnly);
        e.Handled = true;
        return;
    }
  }

  /// <inheritdoc/>
  /// <remarks>Copies the selection in <see cref="CutCopyMaskFormat"/> while a mask is set.</remarks>
  public override void Copy() {
    if (_slots.Length == 0)
      base.Copy();
    else
      this.CopySelection(cut: false);
  }

  /// <inheritdoc/>
  /// <remarks>Copies the selection in <see cref="CutCopyMaskFormat"/> while a mask is set, and pulls the text after
  /// it back, the literals staying where they are.</remarks>
  public override void Cut() {
    if (_slots.Length == 0)
      base.Cut();
    else
      this.CopySelection(cut: !this.ReadOnly);
  }

  /// <inheritdoc/>
  /// <remarks>A masked box keeps no undo buffer, as in WinForms: <see cref="TextBox.CanUndo"/> stays
  /// <see langword="false"/> and <see cref="TextBox.Undo"/> does nothing.</remarks>
  private protected override bool SupportsUndo => false;

  /// <summary>Puts the selection on the clipboard in <see cref="CutCopyMaskFormat"/>, and removes it for a cut.</summary>
  private void CopySelection(bool cut) {
    if (this.IsPasswordMasked)
      return; // a masked password is not the user's to copy out

    var display = base.Text;
    var start = Math.Clamp(this.SelectionStart, 0, display.Length);
    var length = Math.Clamp(this.SelectionLength, 0, display.Length - start);
    if (length == 0)
      return;

    var copied = this.Format(display, this.CutCopyMaskFormat, start, start + length);
    if (copied.Length != 0)
      this.ClipboardBackend?.SetClipboardText(copied);

    if (!cut)
      return;

    var result = display.ToCharArray();
    if (!this.TryRemove(result, start, start + length, out var position)) {
      this.Reject(position, MaskedTextResultHint.InvalidInput);
      return;
    }

    _lastValid = new string(result);
    this.ReplaceText(_lastValid);
    this.Modified = true;
    this.Select(start, 0);
  }

  /// <summary>Parses the text as <see cref="ValidatingType"/> and raises <see cref="TypeValidationCompleted"/>;
  /// <see langword="null"/> without a type.</summary>
  private TypeValidationEventArgs? PerformTypeValidation() {
    if (_parse is not { } parse)
      return null;

    var text = this.Text;
    var complete = this.MaskCompleted;
    var (valid, value) = complete ? parse(text, this.FormatProvider ?? this.Culture) : (false, null);
    var args = new TypeValidationEventArgs(
        this.ValidatingType,
        valid,
        valid ? value : null,
        valid ? string.Empty : !complete ? $"'{text}' does not complete the mask {this.Mask}." : $"'{text}' is not a valid {this.ValidatingType?.Name}.");
    this.OnTypeValidationCompleted(args);
    return args;
  }

  /// <inheritdoc/>
  private protected override string WidgetText(string text) {
    if (!this.Has(Options.PromptHidden) || _slots.Length == 0)
      return text;

    var chars = text.ToCharArray();
    for (var i = 0; i < chars.Length && i < _slots.Length; ++i)
      if (!_slots[i].IsLiteral && chars[i] == this.PromptChar)
        chars[i] = ' ';

    return new string(chars);
  }

  /// <summary>
  /// Routes every candidate value through the mask, after the base casing normalization. A value
  /// that maps cleanly becomes (and is remembered as) the new valid rendering; anything else is
  /// rejected by returning the last valid rendering, which the corrective push writes back to the
  /// widget.
  /// </summary>
  private protected override string NormalizeText(string value) {
    value = base.NormalizeText(value);
    if (_slots.Length == 0)
      return value;

    if (!this.TryApply(value, out var display, out var position, out var hint)) {
      this.Reject(position, hint);
      return _lastValid;
    }

    _lastValid = display;
    return display;
  }

  /// <summary>
  /// Applies a <em>user</em> edit through the mask. The candidate the widget reports is never a
  /// mask rendering — an insertion makes it one character too long, a deletion one too short — so
  /// the edit itself is derived first (see <see cref="DeriveEdit"/>) and replayed slot by slot onto
  /// the last valid rendering. A character that no slot accepts, or one with nowhere left to go,
  /// rejects the whole edit and restores that rendering, exactly like a rejected assignment does.
  /// </summary>
  private protected override string NormalizeUserEdit(string value, int caret, out int correctedCaret) {
    if (_slots.Length == 0)
      return base.NormalizeUserEdit(value, caret, out correctedCaret);

    correctedCaret = -1;
    value = base.NormalizeText(value);

    var previous = _lastValid.Length == _slots.Length ? _lastValid : this.RenderEmpty();
    DeriveEdit(previous, value, caret, out var start, out var removedLength, out var insertedLength);
    if (!this.TryEdit(previous, value, start, removedLength, insertedLength, out var display, out var position, out var hint)) {
      this.Reject(position, hint);
      correctedCaret = Math.Min(start, _lastValid.Length);
      return _lastValid;
    }

    correctedCaret = position;
    _lastValid = display;
    return display;
  }

  /// <summary>Reports a rejection: <see cref="MaskInputRejected"/>, and the alert sound under <see cref="BeepOnError"/>.</summary>
  private void Reject(int position, MaskedTextResultHint hint) {
    if (this.MaskInputRejected is not null)
      this.OnMaskInputRejected(new(position, hint));

    if (this.BeepOnError)
      this.Backend?.Beep();
  }

  /// <summary>
  /// Reconstructs the edit that turned <paramref name="previous"/> into <paramref name="candidate"/>
  /// as one replaced run: the characters <c>[start, start + removedLength)</c> of the previous value
  /// gave way to <c>[start, start + insertedLength)</c> of the candidate.
  /// </summary>
  /// <remarks>
  /// The common prefix may not run past <paramref name="caret"/> and the common suffix may not run
  /// back before it, which is what makes the reconstruction unambiguous: typing a character equal to
  /// the ones around it (a <c>5</c> into <c>555</c>) is a tie the caret — and only the caret —
  /// breaks. Everything outside the two common runs is the edit.
  /// </remarks>
  private static void DeriveEdit(
      string previous,
      string candidate,
      int caret,
      out int start,
      out int removedLength,
      out int insertedLength) {
    caret = Math.Clamp(caret, 0, candidate.Length);

    start = 0;
    while (start < caret && start < previous.Length && previous[start] == candidate[start])
      ++start;

    var suffix = 0;
    var maximum = Math.Min(previous.Length - start, candidate.Length - caret);
    while (suffix < maximum && previous[previous.Length - 1 - suffix] == candidate[candidate.Length - 1 - suffix])
      ++suffix;

    removedLength = previous.Length - suffix - start;
    insertedLength = candidate.Length - suffix - start;
  }

  /// <summary>
  /// Replays one derived edit onto a rendering, the way <c>MaskedTextProvider</c> does: the removed run
  /// pulls the characters after it back (literals stay where they are, they are not the user's to delete),
  /// then each inserted character goes into the first editable slot at or after the running position —
  /// moving the characters after it one slot on in insert mode, replacing the one there in overwrite mode. A
  /// caret that sat past the last slot has no slot to write into, so it falls back to the first still-empty
  /// one — that is what makes typing after End fill the mask from the front instead of being refused.
  /// </summary>
  private bool TryEdit(
      string previous,
      string candidate,
      int start,
      int removedLength,
      int insertedLength,
      out string display,
      out int position,
      out MaskedTextResultHint rejectHint) {
    var slots = _slots;
    var result = previous.ToCharArray();
    rejectHint = MaskedTextResultHint.InvalidInput;
    display = string.Empty;

    start = Math.Max(0, start);
    if (removedLength > 0 && !this.TryRemove(result, start, Math.Min(result.Length, start + removedLength), out position))
      return false;

    position = start;
    var overwrite = this.IsOverwriteMode;
    var pasted = insertedLength > 1 && !this.RejectInputOnFirstFailure;
    var placed = 0;
    for (var i = 0; i < insertedLength; ++i) {
      var c = candidate[start + i];

      // A literal the user typed themselves is absorbed by the matching mask position rather
      // than stored in a slot — the same consumption a whole-value mapping does, which is what
      // lets "87-65" be pasted or retyped over "12-34".
      if (this.SkipLiterals) {
        var scan = position;
        while (scan < slots.Length && slots[scan].IsLiteral && slots[scan].Literal != c)
          ++scan;

        if (scan < slots.Length && slots[scan].IsLiteral) {
          position = scan + 1;
          continue;
        }
      }

      var slot = NextEditable(slots, position);
      if (slot < 0)
        slot = FirstEmptyEditable(slots, result, this.PromptChar);

      if (slot < 0) {
        position = slots.Length;
        rejectHint = MaskedTextResultHint.UnavailableEditPosition;
        if (pasted) {
          this.Reject(position, rejectHint);
          break;
        }

        return false;
      }

      if (!this.TryPlace(result, slot, c, overwrite, out var hint)) {
        position = slot;
        rejectHint = hint;
        if (pasted) {
          this.Reject(slot, hint);
          continue;
        }

        return false;
      }

      position = slot + 1;
      ++placed;
    }

    // A paste of which nothing fit is no edit at all: the text it would have replaced stays.
    if (pasted && placed == 0 && insertedLength > 0) {
      position = start;
      return false;
    }

    var next = NextEditable(slots, position);
    position = next < 0 ? result.Length : next;
    display = new string(result);
    return true;
  }

  /// <summary>
  /// Writes one typed character into <paramref name="slot"/>: a reset character (the prompt, a space) empties
  /// it, anything else must fit it — and, in insert mode, the characters from there on must still fit once
  /// they have moved one slot on.
  /// </summary>
  private bool TryPlace(char[] result, int slot, char c, bool overwrite, out MaskedTextResultHint hint) {
    hint = MaskedTextResultHint.InvalidInput;
    var prompt = this.PromptChar;
    if (c == prompt && !this.AllowPromptAsInput) {
      hint = MaskedTextResultHint.PromptCharNotAllowed;
      return false;
    }

    if ((c == prompt && this.ResetOnPrompt) || (c == ' ' && this.ResetOnSpace)) {
      result[slot] = prompt;
      return true;
    }

    if (!this.Accepts(slot, c, out hint))
      return false;

    if (!overwrite && !this.TryShiftRight(result, slot)) {
      hint = MaskedTextResultHint.UnavailableEditPosition;
      return false;
    }

    result[slot] = _slots[slot].Cased(c, this.Culture);
    return true;
  }

  /// <summary>Whether slot <paramref name="slot"/> takes <paramref name="c"/>, honouring <see cref="AsciiOnly"/>.</summary>
  private bool Accepts(int slot, char c, out MaskedTextResultHint hint) {
    if (this.AsciiOnly && c is < '!' or > '~' && c != ' ') {
      hint = MaskedTextResultHint.AsciiCharacterExpected;
      return false;
    }

    hint = MaskedTextResultHint.InvalidInput;
    return _slots[slot].Accepts(c);
  }

  /// <summary>
  /// Makes room at <paramref name="slot"/>: every character from there to the last filled slot moves one
  /// editable slot on. Fails, changing nothing, when there is no slot left to move into or a character does
  /// not fit the slot it would move to.
  /// </summary>
  private bool TryShiftRight(char[] result, int slot) {
    var slots = _slots;
    var prompt = this.PromptChar;
    var last = -1;
    for (var i = slot; i < slots.Length; ++i)
      if (!slots[i].IsLiteral && result[i] != prompt)
        last = i;

    if (last < 0)
      return true;

    if (NextEditable(slots, last + 1) < 0)
      return false;

    var moved = (char[])result.Clone();
    for (var from = last; from >= slot; from = PreviousEditable(slots, from - 1)) {
      var to = NextEditable(slots, from + 1);
      var c = result[from];
      if (c != prompt && !slots[to].Accepts(c))
        return false;

      moved[to] = c;
      moved[from] = prompt;
      if (from == slot)
        break;
    }

    moved.CopyTo(result, 0);
    return true;
  }

  /// <summary>
  /// Removes the slots of <c>[from, to)</c> and pulls the characters after them back into the gap, as
  /// Delete and Backspace do. Fails, changing nothing, when a character would land in a slot that refuses it.
  /// </summary>
  private bool TryRemove(char[] result, int from, int to, out int position) {
    var slots = _slots;
    var prompt = this.PromptChar;
    var moved = (char[])result.Clone();
    position = from;
    var write = NextEditable(slots, from);
    if (write < 0 || write >= to)
      return true; // only literals were removed, and literals stay

    for (var read = NextEditable(slots, to); read >= 0; read = NextEditable(slots, read + 1)) {
      var c = result[read];
      if (c != prompt && !slots[write].Accepts(c)) {
        position = write;
        return false;
      }

      moved[write] = c;
      write = NextEditable(slots, write + 1);
    }

    for (; write >= 0; write = NextEditable(slots, write + 1))
      moved[write] = prompt;

    moved.CopyTo(result, 0);
    return true;
  }

  /// <summary>The first non-literal slot at or after <paramref name="from"/>, or -1 when none is left.</summary>
  private static int NextEditable(MaskSlot[] slots, int from) {
    for (var i = Math.Max(0, from); i < slots.Length; ++i)
      if (!slots[i].IsLiteral)
        return i;

    return -1;
  }

  /// <summary>The last non-literal slot at or before <paramref name="from"/>, or -1 when there is none.</summary>
  private static int PreviousEditable(MaskSlot[] slots, int from) {
    for (var i = Math.Min(from, slots.Length - 1); i >= 0; --i)
      if (!slots[i].IsLiteral)
        return i;

    return -1;
  }

  /// <summary>The first slot that is editable and still empty, or -1 when the mask is full.</summary>
  private static int FirstEmptyEditable(MaskSlot[] slots, char[] rendering, char prompt) {
    for (var i = 0; i < slots.Length; ++i)
      if (!slots[i].IsLiteral && rendering[i] == prompt)
        return i;

    return -1;
  }

  /// <summary>
  /// Maps <paramref name="input"/> into the mask. Literal positions render themselves and consume
  /// a matching input character when one is next; slot positions consume the next input character
  /// (the prompt char and, under <see cref="ResetOnSpace"/>, a space leave the slot empty), rejecting the
  /// whole candidate when it does not fit or when input remains after the last mask position — the rejected
  /// mask position and reason come back through <paramref name="rejectPosition"/>/<paramref name="rejectHint"/>.
  /// </summary>
  private bool TryApply(string input, out string display, out int rejectPosition, out MaskedTextResultHint rejectHint) {
    var slots = _slots;
    var prompt = this.PromptChar;
    var result = new char[slots.Length];
    var next = 0;
    rejectPosition = -1;
    rejectHint = MaskedTextResultHint.InvalidInput;
    display = string.Empty;
    for (var i = 0; i < slots.Length; ++i) {
      var slot = slots[i];
      if (slot.IsLiteral) {
        if (next < input.Length && input[next] == slot.Literal)
          ++next;

        result[i] = slot.Literal;
        continue;
      }

      if (next >= input.Length) {
        result[i] = prompt;
        continue;
      }

      var c = input[next++];
      if (c == prompt && !this.AllowPromptAsInput) {
        rejectPosition = i;
        rejectHint = MaskedTextResultHint.PromptCharNotAllowed;
        return false;
      }

      if (c == prompt || (c == ' ' && this.ResetOnSpace)) {
        result[i] = prompt;
        continue;
      }

      if (!this.Accepts(i, c, out rejectHint)) {
        rejectPosition = i;
        return false;
      }

      result[i] = slot.Cased(c, this.Culture);
    }

    if (next < input.Length) {
      rejectPosition = slots.Length;
      rejectHint = MaskedTextResultHint.UnavailableEditPosition;
      return false;
    }

    display = new string(result);
    return true;
  }

  /// <summary>The rendering of a mask with every slot empty: literals plus prompt characters.</summary>
  private string RenderEmpty() => this.Lay([]);

  /// <summary>The characters of a rendering's editable slots, in order, with the prompt for an empty one.</summary>
  private List<char> EditCharacters(string display) {
    var entered = new List<char>(display.Length);
    for (var i = 0; i < display.Length && i < _slots.Length; ++i)
      if (!_slots[i].IsLiteral)
        entered.Add(display[i]);

    return entered;
  }

  /// <summary>Lays <paramref name="entered"/> into the editable slots in order; the rest are prompts.</summary>
  private string Lay(List<char> entered) {
    var slots = _slots;
    var result = new char[slots.Length];
    var next = 0;
    for (var i = 0; i < slots.Length; ++i)
      result[i] = slots[i].IsLiteral ? slots[i].Literal
          : next < entered.Count && (entered[next] == this.PromptChar || slots[i].Accepts(entered[next])) ? entered[next++]
          : this.PromptChar;

    return new string(result);
  }

  /// <summary>
  /// Formats the rendering's positions <c>[from, to)</c> as <paramref name="format"/> says. Without the prompt,
  /// an empty slot reads as a space where literals are kept and as nothing where they are not, and the empty
  /// slots after the last kept character are left out.
  /// </summary>
  private string Format(string display, MaskFormat format, int from, int to) {
    var includePrompt = (format & MaskFormat.IncludePrompt) != 0;
    var includeLiterals = (format & MaskFormat.IncludeLiterals) != 0;
    var prompt = this.PromptChar;
    var result = new StringBuilder(to - from);
    var kept = 0;
    for (var i = from; i < to && i < display.Length && i < _slots.Length; ++i) {
      var c = display[i];
      if (_slots[i].IsLiteral) {
        if (!includeLiterals)
          continue;

        result.Append(c);
        kept = result.Length;
        continue;
      }

      if (c != prompt) {
        result.Append(c);
        kept = result.Length;
      } else if (includePrompt) {
        result.Append(prompt);
        kept = result.Length;
      } else if (includeLiterals)
        result.Append(' ');
    }

    result.Length = kept;
    return result.ToString();
  }

  private bool Has(Options option) => (_options & option) != 0;

  private void Set(Options option, bool on) => _options = on ? _options | option : _options & ~option;

  /// <summary>
  /// Parses the mask language into slots: <c>\</c> escapes the following character into a literal, the
  /// culture placeholders expand to the separators of <see cref="Culture"/>, and <c>&gt;</c>, <c>&lt;</c> and
  /// <c>|</c> set the case of the slots after them without taking a position.
  /// </summary>
  private MaskSlot[] ParseMask(string mask) {
    if (mask.Length == 0)
      return [];

    var culture = this.Culture;
    var slots = new List<MaskSlot>(mask.Length);
    var casing = SlotCase.None;
    for (var i = 0; i < mask.Length; ++i) {
      var c = mask[i];
      if (c == '\\' && i + 1 < mask.Length) {
        slots.Add(new(SlotKind.Literal, mask[++i]));
        continue;
      }

      var separator = c switch {
        '.' => culture.NumberFormat.NumberDecimalSeparator,
        ',' => culture.NumberFormat.NumberGroupSeparator,
        ':' => culture.DateTimeFormat.TimeSeparator,
        '/' => culture.DateTimeFormat.DateSeparator,
        '$' => culture.NumberFormat.CurrencySymbol,
        _ => null,
      };
      if (separator is not null) {
        foreach (var literal in separator)
          slots.Add(new(SlotKind.Literal, literal));
        continue;
      }

      switch (c) {
        case '>':
          casing = SlotCase.Upper;
          continue;
        case '<':
          casing = SlotCase.Lower;
          continue;
        case '|':
          casing = SlotCase.None;
          continue;
      }

      slots.Add(c switch {
        '0' => new MaskSlot(SlotKind.RequiredDigit, c, casing),
        '9' => new MaskSlot(SlotKind.OptionalDigit, c, casing),
        '#' => new MaskSlot(SlotKind.OptionalDigitOrSign, c, casing),
        'L' => new MaskSlot(SlotKind.RequiredLetter, c, casing),
        '?' => new MaskSlot(SlotKind.OptionalLetter, c, casing),
        'A' => new MaskSlot(SlotKind.RequiredAlphanumeric, c, casing),
        'a' => new MaskSlot(SlotKind.OptionalAlphanumeric, c, casing),
        '&' => new MaskSlot(SlotKind.RequiredAny, c, casing),
        'C' => new MaskSlot(SlotKind.OptionalAny, c, casing),
        _ => new MaskSlot(SlotKind.Literal, c),
      });
    }

    return [.. slots];
  }
}
