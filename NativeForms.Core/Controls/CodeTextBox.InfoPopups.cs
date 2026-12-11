using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Signature help (parameter info above the caret line while typing arguments) and quick info (rich hover
// content), both from asynchronous language-service sources, drawn in passive popups that never take the
// focus or the pointer grab. One layout engine word-wraps the styled runs of both.
public partial class CodeTextBox {
  // Popup geometry in 96-dpi logical pixels.
  private const int _InfoMaxWidth = 500, _InfoPad = 6, _InfoGap = 2;

  /// <summary>One drawn piece of an info popup: text at an x in a font and colour.</summary>
  private readonly record struct InfoPiece(string Text, int X, Font Font, Color Color);

  /// <summary>One laid-out row of an info popup.</summary>
  private sealed record InfoRow(int Y, int Height, QuickInfoBlockKind Kind, List<InfoPiece> Pieces);

  /// <summary>Both popups' state, created on first use.</summary>
  private sealed class InfoState {
    public IPopupPeer? SignaturePopup, QuickInfoPopup;
    public CancellationTokenSource? Signature, QuickInfo;
    public SignatureHelp? Help;
    public int Overload, Parameter;
    public bool SignatureShown, QuickInfoShown, QuickInfoChord;
    public int SignatureStart;                 // the caret offset the session started at; moving before it closes
    public List<InfoRow> SignatureRows = [], QuickInfoRows = [];
    public Size SignatureSize, QuickInfoSize;
  }

  private InfoState? _infoState;

  private InfoState Info_ => _infoState ??= new();

  /// <summary>
  /// An asynchronous provider of parameter info: asked when <c>(</c> or <c>,</c> is typed, on
  /// Ctrl+Shift+Space, and again as the caret moves or the text changes while the popup is open. Its
  /// answer's overloads show above the caret line with the current parameter bold; Up/Down cycle the
  /// overloads, <c>)</c>, Escape, an empty answer or moving the caret before where the session started
  /// close it. A newer request cancels the older one; a stale answer is dropped.
  /// </summary>
  public Func<SignatureHelpRequest, CancellationToken, ValueTask<SignatureHelp?>>? SignatureHelpSource { get; set; }

  /// <summary>
  /// An asynchronous provider of rich hover content (paragraphs of styled runs, code blocks, rules) for
  /// the character the pointer rests on, or the caret's on Ctrl+K,I. Shown in a word-wrapped popup below
  /// the pointer instead of the plain tooltip; it closes when the pointer moves on or leaves, or a key is pressed.
  /// </summary>
  public Func<QuickInfoRequest, CancellationToken, ValueTask<IReadOnlyList<QuickInfoBlock>?>>? QuickInfoSource { get; set; }

  /// <summary>Whether the signature-help popup is open.</summary>
  public bool SignatureHelpVisible => _infoState?.SignatureShown == true;

  /// <summary>Whether the quick-info popup is open.</summary>
  public bool QuickInfoVisible => _infoState?.QuickInfoShown == true;

  /// <summary>The shown overload, its count and the bold parameter — for headless tests.</summary>
  internal (int Overload, int Count, int Parameter)? SignatureStateForTest
      => _infoState is { SignatureShown: true, Help: { } help } state ? (state.Overload, help.Signatures.Count, state.Parameter) : null;

  /// <summary>Asks <see cref="SignatureHelpSource"/> for parameter info at the caret, as Ctrl+Shift+Space does.</summary>
  public void ShowSignatureHelp() => this.RequestSignatureHelp(SignatureHelpTriggerKind.Invoked, '\0');

  /// <summary>Closes the signature-help popup.</summary>
  public void HideSignatureHelp() {
    if (_infoState is not { } state)
      return;

    Cancel(ref state.Signature);
    if (!state.SignatureShown)
      return;

    state.SignatureShown = false;
    state.Help = null;
    state.SignaturePopup?.Hide();
  }

  /// <summary>Asks <see cref="QuickInfoSource"/> for the content at the caret and shows it below the caret, as Ctrl+K,I does.</summary>
  public void ShowQuickInfo() {
    var caret = this.CaretBounds;
    this.RequestQuickInfo(this.OffsetOf(_caretLine, _caretCol), new Point(caret.X, caret.Bottom), null);
  }

  /// <summary>Closes the quick-info popup.</summary>
  public void HideQuickInfo() {
    if (_infoState is not { } state)
      return;

    Cancel(ref state.QuickInfo);
    if (!state.QuickInfoShown)
      return;

    state.QuickInfoShown = false;
    state.QuickInfoPopup?.Hide();
  }

  // --- Signature help ----------------------------------------------------------------------------

  private void RequestSignatureHelp(SignatureHelpTriggerKind kind, char trigger) {
    if (this.SignatureHelpSource is not { } source)
      return;

    var state = this.Info_;
    var caret = this.OffsetOf(_caretLine, _caretCol);
    if (kind != SignatureHelpTriggerKind.Update)
      state.SignatureStart = caret;

    var token = Renew(ref state.Signature).Token;
    var request = new SignatureHelpRequest(this.CurrentSnapshot, caret, kind, trigger);
    this.Await(Invoke(source, request, token), token, help => {
      if (request.Snapshot.Version != _version || this.OffsetOf(_caretLine, _caretCol) != caret)
        return; // stale: a newer request follows

      if (help is not { Signatures.Count: > 0 }) {
        this.HideSignatureHelp();
        return;
      }

      // An update keeps the overload the user cycled to while the set of overloads is the same.
      var keep = kind == SignatureHelpTriggerKind.Update && state.SignatureShown && state.Help?.Signatures.Count == help.Signatures.Count;
      state.Overload = keep ? state.Overload : Math.Clamp(help.ActiveSignature, 0, help.Signatures.Count - 1);
      state.Parameter = help.ActiveParameter;
      state.Help = help;
      this.PresentSignatureHelp();
    });
  }

  /// <summary>Re-asks while the popup is open, after the caret moved or the text changed; closes it when
  /// the caret went before where the session started.</summary>
  private void UpdateSignatureHelp() {
    if (_infoState is not { SignatureShown: true } state)
      return;

    if (this.OffsetOf(_caretLine, _caretCol) < state.SignatureStart) {
      this.HideSignatureHelp();
      return;
    }

    this.RequestSignatureHelp(SignatureHelpTriggerKind.Update, '\0');
  }

  /// <summary>The blocks of the shown overload: "1 of 2" and the label with the current parameter bold,
  /// then the parameter's and the overload's documentation.</summary>
  private List<QuickInfoBlock> SignatureBlocks(InfoState state) {
    var help = state.Help!;
    var signature = help.Signatures[state.Overload];
    var dim = this.Theme.DisabledText;
    var runs = new List<QuickInfoRun>();
    if (help.Signatures.Count > 1)
      runs.Add(new(string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.SignatureOverloadCount, state.Overload + 1, help.Signatures.Count) + "  ", dim));

    // Find the current parameter's label in the signature, after the earlier parameters'.
    var label = signature.Label;
    var searchFrom = 0;
    int start = -1, length = 0;
    for (var i = 0; i < signature.Parameters.Count && i <= state.Parameter; ++i) {
      var at = label.IndexOf(signature.Parameters[i].Label, searchFrom, StringComparison.Ordinal);
      if (at < 0)
        break;

      if (i == state.Parameter)
        (start, length) = (at, signature.Parameters[i].Label.Length);

      searchFrom = at + signature.Parameters[i].Label.Length;
    }

    if (start < 0)
      runs.Add(new(label));
    else {
      runs.Add(new(label[..start]));
      runs.Add(new(label.Substring(start, length), Bold: true));
      runs.Add(new(label[(start + length)..]));
    }

    var blocks = new List<QuickInfoBlock> { new(QuickInfoBlockKind.Paragraph, runs) };
    if (state.Parameter >= 0 && state.Parameter < signature.Parameters.Count && signature.Parameters[state.Parameter] is { Documentation: { Length: > 0 } parameterDoc } parameter)
      blocks.Add(QuickInfoBlock.Paragraph(new(parameter.Label + ": ", Bold: true), new(parameterDoc)));

    if (signature.Documentation is { Length: > 0 } doc)
      blocks.Add(QuickInfoBlock.Paragraph(new QuickInfoRun(doc, dim)));

    return blocks;
  }

  /// <summary>Lays the shown overload out and shows it above the caret line (below it when there is no room above).</summary>
  private void PresentSignatureHelp() {
    if (this.Backend is not { } backend || _infoState is not { Help: not null } state)
      return;

    (state.SignatureRows, state.SignatureSize) = this.LayoutInfo(this.SignatureBlocks(state), backend);
    var popup = state.SignaturePopup ??= this.CreateInfoPopup(backend, quickInfo: false);
    var caret = this.CaretBounds;
    var gap = this.LogicalToDevice(_InfoGap);
    var above = this.PointToScreen(new Point(caret.X, caret.Top - gap - state.SignatureSize.Height));
    var location = above.Y >= 0 ? above : this.PointToScreen(new Point(caret.X, caret.Bottom + gap));
    if (state.SignatureShown)
      popup.Resize(state.SignatureSize);

    popup.ShowAt(location, state.SignatureSize);
    state.SignatureShown = true;
    popup.InvalidateAll();
  }

  /// <summary>Up/Down cycle the overloads, Escape closes; <see langword="true"/> when the key was the popup's.</summary>
  private bool HandleSignatureKeys(KeyEventArgs e) {
    if (_infoState is not { SignatureShown: true, Help: { } help } state)
      return false;

    switch (e.KeyCode) {
      case Keys.Escape:
        this.HideSignatureHelp();
        return true;
      case Keys.Up or Keys.Down when help.Signatures.Count > 1 && !e.Control && !e.Alt && !e.Shift:
        var count = help.Signatures.Count;
        state.Overload = (state.Overload + (e.KeyCode == Keys.Down ? 1 : count - 1)) % count;
        this.PresentSignatureHelp();
        return true;
    }

    return false;
  }

  /// <summary>A typed character: <c>(</c> and <c>,</c> ask, <c>)</c> closes, anything else updates an open popup.</summary>
  private void SignatureHelpAfterTyping(char c) {
    if (this.SignatureHelpSource is null)
      return;

    if (c is '(' or ',')
      this.RequestSignatureHelp(SignatureHelpTriggerKind.TriggerCharacter, c);
    else if (c == ')')
      this.HideSignatureHelp();
    else
      this.UpdateSignatureHelp();
  }

  // --- Quick info --------------------------------------------------------------------------------

  /// <summary>Asks <see cref="QuickInfoSource"/> for the content at an offset and shows it at a client
  /// point; with nothing to show, <paramref name="fallbackTips"/> (the markers' tooltips) show instead.
  /// <see langword="false"/> when there is no source.</summary>
  private bool RequestQuickInfo(int offset, Point anchor, string? fallbackTips) {
    if (this.QuickInfoSource is not { } source)
      return false;

    var state = this.Info_;
    var token = Renew(ref state.QuickInfo).Token;
    var request = new QuickInfoRequest(this.CurrentSnapshot, offset);
    var hovering = _markerState is { Hovering: true } hover ? hover.HoverPoint : (Point?)null;
    this.Await(Invoke(source, request, token), token, blocks => {
      if (request.Snapshot.Version != _version)
        return;

      if (hovering is { } point && (_markerState is not { Hovering: true } now || now.HoverPoint != point))
        return; // the pointer moved on

      if (blocks is not { Count: > 0 }) {
        if (fallbackTips is not null)
          this.ShowToolTip(fallbackTips);

        return;
      }

      this.PresentQuickInfo(blocks, anchor);
    });
    return true;
  }

  private void PresentQuickInfo(IReadOnlyList<QuickInfoBlock> blocks, Point anchor) {
    if (this.Backend is not { } backend)
      return;

    var state = this.Info_;
    this.HideToolTip();
    (state.QuickInfoRows, state.QuickInfoSize) = this.LayoutInfo(blocks, backend);
    var popup = state.QuickInfoPopup ??= this.CreateInfoPopup(backend, quickInfo: true);
    popup.ShowAt(this.PointToScreen(new Point(anchor.X, anchor.Y + this.LogicalToDevice(ToolTip.CursorOffset))), state.QuickInfoSize);
    state.QuickInfoShown = true;
    popup.InvalidateAll();
  }

  /// <summary>Ctrl+K then I (with or without Ctrl) shows quick info at the caret; <see langword="true"/> when the key was part of it.</summary>
  private bool HandleQuickInfoChord(KeyEventArgs e) {
    if (this.QuickInfoSource is null)
      return false;

    var state = this.Info_;
    if (state.QuickInfoChord) {
      state.QuickInfoChord = false;
      if (e.KeyCode == Keys.ControlKey) {
        state.QuickInfoChord = true;
        return true;
      }

      if (e.KeyCode == Keys.I) {
        this.ShowQuickInfo();
        return true;
      }

      return false;
    }

    if (e.KeyCode == Keys.K && e.Control && !e.Shift && !e.Alt) {
      state.QuickInfoChord = true;
      return true;
    }

    return false;
  }

  // --- Shared popup ------------------------------------------------------------------------------

  private IPopupPeer CreateInfoPopup(IPlatformBackend backend, bool quickInfo) {
    var popup = backend.CreatePopup(this.OwnerWindowPeer);
    popup.LightDismiss = false; // passive: typing and clicks stay with the editor
    popup.Paint += (_, e) => {
      if (_infoState is { } state)
        this.PaintInfo(e.Graphics, quickInfo ? state.QuickInfoRows : state.SignatureRows, quickInfo ? state.QuickInfoSize : state.SignatureSize);
    };
    popup.Dismissed += (_, _) => {
      if (_infoState is not { } state)
        return;

      if (quickInfo)
        state.QuickInfoShown = false;
      else
        state.SignatureShown = false;
    };
    return popup;
  }

  /// <summary>
  /// Lays blocks out into rows: a paragraph's runs word-wrap at the maximum width (breaking at spaces,
  /// and at line breaks), a code block keeps its lines, a separator is a thin row. Returns the rows and
  /// the popup size, both in device pixels.
  /// </summary>
  private (List<InfoRow> Rows, Size Size) LayoutInfo(IReadOnlyList<QuickInfoBlock> blocks, IPlatformBackend backend) {
    var pad = this.LogicalToDevice(_InfoPad);
    var maxWidth = this.LogicalToDevice(_InfoMaxWidth) - (2 * pad);
    var lineHeight = this.LineHeight;
    var rows = new List<InfoRow>();
    var y = pad;
    var widest = 0;
    var font = this.Font;
    var bold = font.WithStyle(FontStyle.Bold);
    var text = this.Theme.ControlText;

    for (var b = 0; b < blocks.Count; ++b) {
      var block = blocks[b];
      if (b > 0)
        y += pad / 2;

      switch (block.Kind) {
        case QuickInfoBlockKind.Separator:
          rows.Add(new(y, pad, block.Kind, []));
          y += pad;
          continue;
        case QuickInfoBlockKind.Code:
          foreach (var run in block.Runs)
            foreach (var codeLine in run.Text.Replace("\r\n", "\n").Split('\n')) {
              var width = Math.Min(maxWidth, backend.MeasureText(codeLine, font).Width);
              widest = Math.Max(widest, width);
              rows.Add(new(y, lineHeight, block.Kind, [new(codeLine, pad, font, run.Color.IsEmpty ? text : run.Color)]));
              y += lineHeight;
            }

          continue;
      }

      // A paragraph: words placed left to right, wrapping before a word that would cross the width.
      var pieces = new List<InfoPiece>();
      var x = 0;
      foreach (var run in block.Runs) {
        var runFont = run.Bold ? bold : font;
        var color = run.Color.IsEmpty ? text : run.Color;
        var parts = run.Text.Replace("\r\n", "\n").Split('\n');
        for (var p = 0; p < parts.Length; ++p) {
          if (p > 0) {
            rows.Add(new(y, lineHeight, block.Kind, pieces));
            y += lineHeight;
            pieces = [];
            x = 0;
          }

          var part = parts[p];
          var i = 0;
          while (i < part.Length) {
            // A word with its trailing spaces.
            var end = i;
            while (end < part.Length && part[end] != ' ')
              ++end;
            while (end < part.Length && part[end] == ' ')
              ++end;

            var word = part[i..end];
            var width = backend.MeasureText(word, runFont).Width;
            if (x > 0 && x + backend.MeasureText(word.TrimEnd(), runFont).Width > maxWidth) {
              rows.Add(new(y, lineHeight, block.Kind, pieces));
              y += lineHeight;
              pieces = [];
              x = 0;
            }

            pieces.Add(new(word, pad + x, runFont, color));
            x += width;
            widest = Math.Max(widest, Math.Min(maxWidth, x));
            i = end;
          }
        }
      }

      rows.Add(new(y, lineHeight, block.Kind, pieces));
      y += lineHeight;
    }

    return (rows, new Size(widest + (2 * pad), y + pad));
  }

  private void PaintInfo(IGraphics g, List<InfoRow> rows, Size size) {
    var theme = this.Theme;
    var pad = this.LogicalToDevice(_InfoPad);
    g.FillRectangle(theme.ControlBackground, new Rectangle(Point.Empty, size));
    foreach (var row in rows) {
      switch (row.Kind) {
        case QuickInfoBlockKind.Separator:
          g.DrawLine(theme.Border, pad, row.Y + (row.Height / 2), size.Width - pad, row.Y + (row.Height / 2));
          continue;
        case QuickInfoBlockKind.Code:
          g.FillRectangle(Blend(theme.HeaderBackground, theme.ControlBackground, 0.7), new Rectangle(pad / 2, row.Y, size.Width - pad, row.Height));
          break;
      }

      foreach (var piece in row.Pieces)
        g.DrawText(piece.Text, piece.Font, piece.Color, new Rectangle(piece.X, row.Y, Math.Max(1, size.Width - pad - piece.X), row.Height), ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
    }

    g.DrawRectangle(theme.Border, new Rectangle(0, 0, size.Width - 1, size.Height - 1));
  }

  private void DisposeInfoState() {
    if (_infoState is not { } state)
      return;

    Cancel(ref state.Signature);
    Cancel(ref state.QuickInfo);
    state.SignaturePopup?.Hide();
    state.QuickInfoPopup?.Hide();
    state.SignaturePopup = state.QuickInfoPopup = null;
    state.SignatureShown = state.QuickInfoShown = false;
  }
}
