namespace Hawkynt.NativeForms.Design;

/// <summary>WPF <c>Popup</c> elements (#1196): collected outside their parent's layout and emitted after all named targets exist.</summary>
internal sealed partial class MarkupView {
  private readonly List<(ViewElement Element, string Parent)> _popups = [];
  private readonly Dictionary<string, string> _elementTargets = new(StringComparer.Ordinal);

  private void RememberTarget(string? sourceName, string name) {
    if (!string.IsNullOrEmpty(sourceName))
      _elementTargets.TryAdd(sourceName, "this." + name);
  }

  private bool CollectPopup(ViewElement child, string? parent) {
    if (!this.IsWpf || child.Kind != "Popup" || parent is null)
      return false;

    _popups.Add((child, parent));
    _popupScopes[child] = _scope;
    return true;
  }

  private void EmitPopups() {
    for (var i = 0; i < _popups.Count; ++i)
      this.EmitPopup(_popups[i].Element, _popups[i].Parent);
  }

  private void EmitPopup(ViewElement element, string parent) {
    _scope = _popupScopes[element];
    var name = this.Declare(element, "Popup");
    var target = "this." + name;
    this.Record(element.Line, name, "Popup → Popup", MigrationOutcome.Mapped);
    _converted.Add(element);

    var content = this.Children(element, target).ToList();
    if (content.Count > 0) {
      var childTarget = this.Add(content[0], null, "Popup", 240, 160, 0, new(true, true));
      this.Emit($"{target}.Child = {childTarget};");
      for (var i = 1; i < content.Count; ++i)
        this.Leave(content[i], "popup");
    }

    var placement = element.GetIf("Placement", static v => v != "Custom");
    if (placement is not null)
      this.Emit($"{target}.Placement = PopupPlacement.{placement};");

    if (element.ElementTarget("PlacementTarget") is { Length: > 0 } targetName) {
      if (_elementTargets.TryGetValue(targetName, out var resolved))
        this.Emit($"{target}.PlacementTarget = {resolved};");
      else
        this.Record(element.LineOf("PlacementTarget"), name, $"Target '{targetName}' was not found; set {target}.PlacementTarget.");
    } else if (!element.Has("PlacementTarget")
               && (placement ?? "Bottom") is not ("Mouse" or "MousePoint" or "Absolute" or "AbsolutePoint"))
      this.Emit($"{target}.PlacementTarget = {parent};");

    if (element.Has("HorizontalOffset"))
      this.Emit($"{target}.HorizontalOffset = {element.Number("HorizontalOffset")};");
    if (element.Has("VerticalOffset"))
      this.Emit($"{target}.VerticalOffset = {element.Number("VerticalOffset")};");

    if (IsFalse(element.Get("StaysOpen")))
      this.Emit($"{target}.StaysOpen = false;");

    this.Hook(element, "Opened", target, "Opened");
    this.Hook(element, "Closed", target, "Closed");

    if (IsTrue(element.Get("IsOpen")))
      this.Emit($"{target}.IsOpen = true;");
  }
}
