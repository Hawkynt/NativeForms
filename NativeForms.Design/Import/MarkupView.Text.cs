using Hawkynt.NativeForms.Text;
using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The texts of WPF (#489): a <c>TextBlock</c> is a label, one with links a <c>LinkLabel</c>, one with several formats a read-only
/// <c>RichTextBox</c>, as is a document. <c>docs/designer.md</c> has the rules.
/// </summary>
internal sealed partial class MarkupView {
  private const string OpenAddress = "OpenWebAddress";

  private readonly Dictionary<ViewElement, ViewText?> _texts = new(ReferenceEqualityComparer.Instance);
  private readonly List<(ViewElement Label, string Target)> _labelled = [];
  private bool _opensAddresses;

  private static bool IsViewer(string kind) => kind is "FlowDocumentReader" or "FlowDocumentScrollViewer" or "FlowDocumentPageViewer";

  /// <summary>The text of a <c>TextBlock</c>, or of a <c>Label</c> with a link in it; <see langword="null"/> for one without inlines.</summary>
  private ViewText? TextOf(ViewElement element) {
    if (!this.IsWpf || element.Kind is not ("TextBlock" or "Label") || element is AddedElement)
      return null;
    if (_texts.TryGetValue(element, out var known))
      return known;

    ViewText? text = null;
    if (element.Kind == "TextBlock" && !element.Has("Text"))
      text = element.Inner is { Count: > 0 } inlines ? ViewText.OfInlines(element, inlines) : null;
    else if (element.Kind == "Label" && element.Inner is [{ Kind: "Hyperlink" }] and var link)
      text = ViewText.OfInlines(element, link);
    else if (element.Kind == "Label" && element.Inner is [{ Kind: "TextBlock" } inner] && !inner.Has("Text") && inner.Inner.Any(static i => i.Kind == "Hyperlink")) {
      text = ViewText.OfInlines(inner, inner.Inner);
      inner.TakeInner();
      _converted.Add(inner);
    }

    element.IsBox = text is { Links.Count: 0, Uniform: null };
    return _texts[element] = text;
  }

  /// <summary>Reports what became of a text, and has its elements reviewed.</summary>
  private void Say(ViewText text, string target) {
    _converted.AddRange(text.Elements);
    foreach (var part in text.Elements)
      part.TakeInner();
    foreach (var note in text.Notes)
      this.Record(note.Line, note.Item, note.Detail, note.Outcome);
    foreach (var part in text.Elements)
      if (part.Get("Name") is { Length: > 0 } name)
        this.Record(part.Line, name, $"Change the code that uses {name}: it is a part of the text of {target} and no object of its own.");
    if (text.Links.Count > 0 && text.Uniform is null)
      foreach (var part in text.Formatted)
        this.Record(part.Line, part.Kind, "Its text is in the caption. Recreate its formatting: a LinkLabel has one font and one colour.");
  }

  /// <summary>Makes a box show a text as WPF shows a text: no frame, nothing to type into.</summary>
  private void Box(ViewElement element, ViewText text, string target) {
    this.Emit($"{target}.ReadOnly = true;");
    this.Emit($"{target}.TabStop = false;");
    this.Emit($"{target}.BorderStyle = BorderStyle.None;");
    this.Emit($"{target}.ScrollBars = RichTextBoxScrollBars.None;");
    if (!Wraps(element))
      this.Emit($"{target}.WordWrap = false;");
    this.Write(text, target);
  }

  private void Write(ViewText text, string target) {
    this.Emit($"{target}.DetectUrls = false;");
    this.Emit($"{target}.Rtf = {Quote(RtfSerializer.Write(text.Document))};");
  }

  /// <summary>The document of a <c>RichTextBox</c> or of one of the viewers.</summary>
  private void Flow(ViewElement element, string target, int width) {
    if (IsViewer(element.Kind)) {
      this.Emit($"{target}.ReadOnly = true;");
      this.Emit($"{target}.BorderStyle = BorderStyle.None;");
      if (element.Number("Zoom") is > 0 and var zoom)
        this.Emit(FormattableString.Invariant($"{target}.ZoomFactor = {zoom / 100f}F;"));
    }

    if (element.Inner is not [{ Kind: "FlowDocument" } document])
      return;

    var text = ViewText.OfDocument(document, IsViewer(element.Kind), width);
    this.Write(text, target);
    this.Say(text, target);
  }

  /// <summary>The ranges of a label's links, where each leads, and what answers a click.</summary>
  private void Link(ViewText text, string target) {
    var handlers = new List<(int Line, string? Method)>();
    var opens = false;
    for (var i = 0; i < text.Links.Count; ++i) {
      var (link, start, length) = text.Links[i];
      // The first one in a way the design view shows.
      this.Emit(i == 0 ? $"{target}.LinkArea = new LinkArea({start}, {length});" : $"{target}.Links.Add({start}, {length});");
      var address = link.Get("NavigateUri");
      if (address is not null)
        this.Emit($"{target}.Links[{i}].LinkData = {Quote(address)};");
      if (link.Get("Name") is { Length: > 0 } name)
        this.Emit($"{target}.Links[{i}].Name = {Quote(name)};");
      if (IsFalse(link.Get("IsEnabled")))
        this.Emit($"{target}.Links[{i}].Enabled = false;");

      var source = link.Has("RequestNavigate") ? "RequestNavigate" : "Click";
      var method = link.Get(source);
      handlers.Add((link.LineOf(source), method));
      if (method is not null || address is null)
        continue;
      if (Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "mailto")
        opens = true;
      else
        this.Record(link.LineOf("NavigateUri"), "NavigateUri", $"Show {address} when this link is clicked; pages are not navigated (#490).");
    }

    // The label has one event for all of its links.
    if (handlers.Select(static h => h.Method).Distinct().Count() > 1) {
      foreach (var (line, method) in handlers)
        if (method is not null)
          this.Record(line, method, $"Connect this handler: {target}.LinkClicked comes for each of its links, which e.Link tells apart.");
    } else if (handlers[0] is (var line, { } only))
      this.Events.Add((line, target, "LinkClicked", only));
    else if (opens) {
      _opensAddresses = true;
      this.Emit($"{target}.LinkClicked += this.{OpenAddress};");
      this.Record(text.Links[0].Element.Line, "Hyperlink", "Its address opens in the browser. In a WPF window without a handler nothing happens.", MigrationOutcome.Adjusted);
    }
  }

  /// <summary>Opens the address of a link; no part of <c>InitializeComponent</c>.</summary>
  private string LinkMethods => !_opensAddresses ? "" : $$"""

      private void {{OpenAddress}}(object sender, Hawkynt.NativeForms.LinkLabelLinkClickedEventArgs e) {
        if (e.Link != null && e.Link.LinkData is string address)
          using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(address) { UseShellExecute = true })) { }
      }

    """;

  private static bool Wraps(ViewElement element) => element.Get("TextWrapping") is "Wrap" or "WrapWithOverflow";

  private static bool Trims(ViewElement element) => element.Get("TextTrimming") is not (null or "None" or "Clip");

  /// <summary>The style of a font with the lines a text has.</summary>
  private static string Written(FontStyle style) {
    var parts = new[] { FontStyle.Bold, FontStyle.Italic, FontStyle.Underline, FontStyle.Strikeout }.Where(s => (style & s) != 0).DefaultIfEmpty(FontStyle.Regular);
    return string.Join(" | ", parts.Select(static s => "Hawkynt.NativeForms.Drawing.FontStyle." + s));
  }

  /// <summary>Names the control each label's access key goes to, once all of them exist.</summary>
  private void EmitLabelled() {
    foreach (var (label, target) in _labelled)
      if (label.ElementTarget("Target") is { } name)
        if (_elementTargets.TryGetValue(name, out var found))
          this.Emit($"{target}.MnemonicTarget = {found};");
        else
          this.Record(label.LineOf("Target"), name, $"Target '{name}' was not found; set {target}.MnemonicTarget.");
  }
}
