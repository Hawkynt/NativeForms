using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design;

// What one binding becomes: where its path starts, the names on it, and the conversions between the two values.
internal sealed partial class ViewBindings {
  /// <summary>Finds the source of a binding and every name of its path.</summary>
  /// <param name="scope">The element with the binding.</param>
  /// <param name="node">The binding.</param>
  /// <param name="isContext">Whether it is that of the element's own data context, which starts at the one around it.</param>
  private Found Find(MarkupScope scope, XamlObject node, bool isContext = false) {
    if (node["XPath"] is not null)
      throw new UnresolvedException("It reads XML.");

    var path = node["Path"]?.Text?.Trim() ?? (node["Path"] is null ? "" : throw new UnresolvedException("Its path is no text."));
    if (path.IndexOfAny(['(', '[', '/']) >= 0)
      throw new UnresolvedException("Its path has an index, an attached property or a current item.");

    var names = path is "" or "." ? [] : path.Split('.');
    var start = this.StartOf(scope, node, names, isContext);
    var (type, value, owners, canWrite) = (start.Type, "s", new List<string>(), false);
    var full = names[^start.Names.Length..];
    var source = type.ToDisplayString(_full);
    if (start is { Control: { } control, Member: { } member }) {
      source = ControlType(control);
      value = $"s.{member.Property}";
      canWrite = member.Event is not null && member.Value is not BoundValue.Content;
      full = [member.Name, .. full];
      if (start.Names.Length > 0) {
        owners.Add("s => " + value);
        value = $"(({type.ToDisplayString(_full)}){value})";
      }
    }

    for (var i = 0; i < start.Names.Length; ++i) {
      var name = start.Names[i];
      if (Members(type, name).OfType<IPropertySymbol>().FirstOrDefault() is not { } property)
        throw new UnresolvedException($"{type.ToDisplayString()} has no property {name}{(names.Length > 1 ? $", which {path} needs" : "")}."
          + (ItemOf(type) is { } item && Members(item, name).Any() ? " WPF takes that of the current item of the collection: bind to the item that is selected." : ""));

      if (i > 0)
        owners.Add("s => " + value);
      // A part of a value that is a copy cannot be written.
      canWrite = property.SetMethod is { IsInitOnly: false, DeclaredAccessibility: Accessibility.Public or Accessibility.Internal } && (type.IsReferenceType || type.TypeKind == TypeKind.Interface);
      value += "." + CodeNames.Escape(name);
      type = property.Type;
    }

    return new(source, full.Length == 0 ? "." : string.Join('.', full), [.. owners], value, type, canWrite, start.Arguments);
  }

  private Start StartOf(MarkupScope scope, XamlObject node, string[] names, bool isContext) {
    if (node["Source"] is { } given) {
      if (given.Value is not XamlObject written)
        throw new UnresolvedException("Its source is a text.");

      var (type, code) = this.ObjectOf(scope, written);
      return new(type, ["source: " + code], names);
    }

    if (node["ElementName"]?.Text is { } name)
      return this.From(scope, _view.Scopes.FirstOrDefault(s => s.Element.Get("Name") == name) ?? throw new UnresolvedException($"The view has no converted element {name}."), names);

    if (node["RelativeSource"] is { } relative) {
      var how = relative.Value as XamlObject;
      var mode = how is null ? (relative.Text ?? "").Split('.')[^1] : how["Mode"] is { Value: XamlObject { Type.Name: "Static" } constant } ? (constant["Member"]?.Text ?? "").Split('.')[^1] : how.Text("Mode") ?? (how["AncestorType"] is null ? "" : "FindAncestor");
      if (mode == "Self")
        return this.From(scope, scope, names);
      if (mode != "FindAncestor" || how is null)
        throw new UnresolvedException($"The import has no source for the mode {(mode.Length == 0 ? "of its RelativeSource" : mode)}.");

      var wanted = how["AncestorType"]?.Value switch { XamlObject { Type.Name: "Type" } t => t.Text("TypeName"), XamlText text => text.Text, _ => null };
      var bare = wanted?.Split(':')[^1] ?? throw new UnresolvedException("Its ancestor has no type.");
      var left = int.TryParse(how.Text("AncestorLevel"), out var level) ? level : 1;
      for (var around = scope.Outer; around is not null; around = around.Outer)
        if ((around.Element.Kind == bare || XamlDialect.Wpf.Find(around.Element.Kind)?.Bases.Any(b => b.Name == bare) == true || around.Outer is null && bare == _view.ClassName) && --left == 0)
          return this.From(scope, around, names);
      throw new UnresolvedException($"No converted element around it is a {bare}.");
    }

    var at = isContext ? scope.Outer ?? throw new UnresolvedException("A view has no data context around it.") : scope;
    var context = this.ContextOf(at);
    this.Bridge(at);
    return new(context.Type ?? throw new UnresolvedException(context.Why), isContext ? ["context: " + at.Target] : [], names);
  }

  /// <summary>A path that starts at another element: in its data context, at a member of its control, or at a property the project gives the view.</summary>
  private Start From(MarkupScope scope, MarkupScope element, string[] names) {
    if (names is ["DataContext", ..]) {
      var context = this.ContextOf(element);
      this.Bridge(element);
      return new(context.Type ?? throw new UnresolvedException(context.Why), scope == element ? [] : ["context: " + element.Target], names[1..]);
    }

    if (element.Outer is null && _compilation.GetTypeByMetadataName($"{_view.Namespace}.{_view.ClassName}") is { } view && (names.Length == 0 || Members(view, names[0]).Any()))
      return new(view, ["source: this"], names);

    if (element.Item is not null || names.Length == 0 || MarkupView.FindBound(element.Type, names[0]) is not { Value: not BoundValue.Visible and not BoundValue.Items } member)
      throw new UnresolvedException($"The import has no source for {(names.Length == 0 ? "the element itself" : $"{element.Element.Kind}.{names[0]}")}.");

    var arguments = new List<string> { "source: " + element.Target };
    if (member.Event is { } changed) {
      arguments.Add($"subscribeSource: (s, h) => s.{changed} += h");
      arguments.Add($"unsubscribeSource: (s, h) => s.{changed} -= h");
    }

    var type = member.Value switch {
      BoundValue.Bool => _compilation.GetSpecialType(SpecialType.System_Boolean),
      BoundValue.Whole => _compilation.GetSpecialType(SpecialType.System_Int32),
      BoundValue.Date => _compilation.GetSpecialType(SpecialType.System_DateTime),
      BoundValue.Object => member.Name == "SelectedItem" ? this.ItemsOf(element) ?? _compilation.GetSpecialType(SpecialType.System_Object) : _compilation.GetSpecialType(SpecialType.System_Object),
      _ => (ITypeSymbol)_compilation.GetSpecialType(SpecialType.System_String),
    };
    return new(type, [.. arguments], names[1..]) { Control = element, Member = member };
  }

  /// <summary>The type of the items a list is bound to.</summary>
  private ITypeSymbol? ItemsOf(MarkupScope list) {
    if (_view.Bindings.FirstOrDefault(b => b.Scope == list && b.Member.Value == BoundValue.Items) is not { } items)
      return null;
    try {
      return ItemOf(this.Find(list, items.Node).Type);
    } catch (UnresolvedException) {
      return null;
    }
  }

  private static string ControlType(MarkupScope scope) => scope.Outer is null || scope.Item is not null ? "Control" : scope.Type;

  /// <summary>The call; <paramref name="more"/> is what writes back, by position, and what has a name.</summary>
  private static string Call(MarkupScope scope, Found found, string type, string value, string property, string[] more)
    => $"{scope.Target}.BindPath<{ControlType(scope)}, {found.SourceType}, {type}>({SymbolDisplay.FormatLiteral(found.Path, true)}, [{string.Join(", ", found.Owners)}], s => {value}, (c, v) => {(property == "DataSource" ? "c.SetDataSource(v, false)" : $"{scope.Item ?? "c"}.{property} = v")}"
      + string.Concat(more.Concat(found.Arguments).Select(static (m, i) => (i == 0 ? ",\n      " : ", ") + m)) + ");";

  private void Convert(MarkupBinding binding) {
    var (scope, member, node, line) = binding;
    var found = this.Find(scope, node);
    var notes = new List<string>();
    var converter = this.ConverterOf(scope, node);
    var value = this.Shown(scope, member, node, found, converter, notes);
    var type = member.Value switch { BoundValue.Text or BoundValue.Content => "string", BoundValue.Bool or BoundValue.Visible => "bool", BoundValue.Whole => "int", BoundValue.Date => "System.DateTime", BoundValue.Command => _command, _ => "object" };
    var more = new List<string>();

    var written = node.Text("Mode")?.Trim();
    var mode = written is "TwoWay" or "OneWay" or "OneTime" or "OneWayToSource" ? written : member.IsTwoWay ? "TwoWay" : "OneWay";
    var trigger = node.Text("UpdateSourceTrigger")?.Trim();
    if (mode is "TwoWay" or "OneWayToSource" && member.Event is null)
      mode = mode == "TwoWay" ? "OneWay" : throw new UnresolvedException($"Nothing tells when {member.Property} changes.");
    if (mode is "TwoWay" or "OneWayToSource") {
      var back = !found.CanWrite ? null : this.Written(member, node, found.Type, converter);
      if (back is null && mode == "OneWayToSource")
        throw new UnresolvedException($"{found.Path} cannot be written.");
      if (back is null) {
        notes.Add(found.CanWrite ? $"An edit does not go back: convert it to {found.Type.ToDisplayString()} by hand." : $"{found.Path} cannot be written, so it goes one way.");
        mode = "OneWay";
      } else {
        more.AddRange(["BindingMode." + mode, $"(s, v) => {found.Value} = {back}", $"c => c.{member.Property}"]);
        var onLostFocus = trigger == "LostFocus" || trigger != "PropertyChanged" && member.OnLostFocus;
        if (trigger == "Explicit") {
          more.Add("update: DataSourceUpdateMode.Never");
          notes.Add("Nothing writes an edit back: call UpdateSource() of the PathBinding that BindPath returns.");
        } else if (onLostFocus)
          more.Add("update: DataSourceUpdateMode.OnValidation");
        else
          more.AddRange([$"(c, h) => c.{member.Event} += h", $"(c, h) => c.{member.Event} -= h"]);
      }
    }

    if (mode == "OneTime")
      more.Add("BindingMode.OneTime");
    if ((node.Text("FallbackValue") is { } fallback ? Constant(member, fallback) ?? throw new UnresolvedException($"Its FallbackValue {fallback} is no value of {member.Property}.") : member.Default) is { } otherwise)
      more.Add("fallback: " + otherwise);

    if (member.Value == BoundValue.Items)
      this.Selectors(scope, node, line, found);
    if (member.Value is BoundValue.Text or BoundValue.Content && scope.Type is "Label" or "Button" or "CheckBox" or "RadioButton")
      this.Emit(node, line, member.Name, $"{scope.Target}.UseMnemonic = false;");
    var source = found.SourceType.Replace("global::", "", StringComparison.Ordinal);
    this.Emit(node, line, member.Name, Call(scope, found, type, value, member.Property, [.. more]), found.Path == "." ? source : $"{source}.{found.Path}");
    foreach (var note in notes)
      _view.Record(line, member.Name, $"{SourceOf(node)}: {note}", trigger == "Explicit" || note.Contains("by hand", StringComparison.Ordinal) ? MigrationOutcome.NeedsAttention : MigrationOutcome.Adjusted);
    foreach (var left in node.Members.Where(static m => m.Kind == XamlMemberKind.Own && !_read.Contains(m.Name)))
      _view.Record(left.Position.Line, member.Name, $"The binding {SourceOf(node)} works without its {left.Name} (#484). Recreate what that does.");
  }

  /// <summary>How a list shows its items, and what stands for the selected one.</summary>
  private void Selectors(MarkupScope scope, XamlObject node, int line, Found found) {
    foreach (var name in MarkupView.ItemPaths) {
      var isText = name == "DisplayMemberPath";
      if (scope.Element.Get(name) is not { Length: > 0 } path)
        continue;

      var item = ItemOf(found.Type);
      var (type, value) = (item, "i");
      foreach (var part in path.Split('.')) {
        if (type is null || Members(type, part).OfType<IPropertySymbol>().FirstOrDefault() is not { } property) {
          _view.Record(scope.Element.LineOf(name), name, $"Recreate {name} = {path}: {(item is null ? "the type of the items is not known" : $"{type!.ToDisplayString()} has no property {part}")}.");
          type = null;
          break;
        }

        value += (value != "i" && CanBeNull(type) ? "?." : ".") + CodeNames.Escape(part);
        type = property.Type;
      }

      if (type is null)
        continue;
      _isUsed |= isText;
      this.Emit(node, line, name, $"{scope.Target}.{(isText ? "DisplaySelector" : "ValueSelector")} = static o => o is {item!.ToDisplayString(_full)} i ? {(isText ? Text(value, type) : value)} : {(isText ? "\"\"" : "null")};");
    }
  }

  // --- Values --------------------------------------------------------------------------------------

  /// <summary>A converter: the code for it, or the one of WPF that the import knows.</summary>
  private sealed record Converter(string? Code, string Parameter, string Culture) {
    internal bool IsVisibility => this.Code is null;
  }

  private Converter? ConverterOf(MarkupScope scope, XamlObject node) {
    if (node["Converter"] is not { } member)
      return null;
    if (member.Value is not XamlObject written)
      throw new UnresolvedException("Its converter is a text.");

    var culture = node.Text("ConverterCulture") is { } named ? $"{SharedClass}.CultureOf({SymbolDisplay.FormatLiteral(named, true)})" : Culture;
    if (scope.Element.Follow(written) is XamlObject { Type: { ClrNamespace: null, Name: "BooleanToVisibilityConverter" } } own) {
      resources.Take(own);
      return new(null, "", culture);
    }

    var (type, code) = this.ObjectOf(scope, written);
    if (!Is(type, "System.Windows.Data.IValueConverter"))
      throw new UnresolvedException($"{type.ToDisplayString()} is no IValueConverter.");

    _isUsed = true;
    var parameter = node["ConverterParameter"]?.Value switch {
      null => "null",
      XamlText text => SymbolDisplay.FormatLiteral(text.Text, true),
      XamlObject { Type.Name: "Null" } => "null",
      XamlObject other when scope.Element.Follow(other) is XamlText text => SymbolDisplay.FormatLiteral(text.Text, true),
      XamlObject other => this.ObjectOf(scope, other).Code,
      _ => throw new UnresolvedException("Its ConverterParameter is no single value."),
    };
    return new(code, parameter, culture);
  }

  private string Text(string value, ITypeSymbol type) {
    if (type.SpecialType == SpecialType.System_String)
      return value;
    _isUsed = true;
    return $"System.Convert.ToString({value}, {Culture})";
  }

  /// <summary>The value as the control shows it.</summary>
  private string Shown(MarkupScope scope, BoundMember member, XamlObject node, Found found, Converter? converter, List<string> notes) {
    var (value, type) = (found.Value, found.Type);
    // WPF's ranges count in doubles, which a converter can rely on.
    var given = found.Arguments.Any(static a => a.StartsWith("subscribeSource", StringComparison.Ordinal)) && type.SpecialType == SpecialType.System_Int32 ? $"(double){value}" : value;
    string Converted(string target) => $"{converter!.Code}.Convert({given}, typeof({target}), {converter.Parameter}, {converter.Culture})";
    string Mismatch() => throw new UnresolvedException($"{found.Path} is {type.ToDisplayString()}, which {member.Property} does not take.");

    string result;
    switch (member.Value) {
      case BoundValue.Text or BoundValue.Content:
        if (converter is { IsVisibility: true })
          Mismatch();
        var format = member.Value == BoundValue.Text ? node.Text("StringFormat") : scope.Element.Get(member.Name + "StringFormat");
        if (member.Value == BoundValue.Content && node["StringFormat"] is not null)
          notes.Add($"WPF does not use its StringFormat for {member.Name}, and neither does this.");
        if (format is not null) {
          _isUsed = true;
          result = $"string.Format({Culture}, {SymbolDisplay.FormatLiteral(format.Contains('{') ? format : $"{{0:{format}}}", true)}, {(converter is null ? value : Converted("string"))})";
        } else if (converter is null)
          result = Text(value, type);
        else
          result = $"System.Convert.ToString({Converted(member.Value == BoundValue.Text ? "string" : "object")}, {Culture})";
        break;

      case BoundValue.Bool:
        result = converter is { IsVisibility: false } ? Converted("bool") + " is true" : converter is null ? Flag() : Mismatch();
        break;

      case BoundValue.Visible:
        result = converter is { IsVisibility: false } ? Converted("System.Windows.Visibility") + " is System.Windows.Visibility.Visible"
          : converter is null && Bare(type).ToDisplayString() == "System.Windows.Visibility" ? $"{value} == System.Windows.Visibility.Visible"
          : converter is null ? Mismatch() : Flag();
        break;

      case BoundValue.Whole:
        result = converter is { IsVisibility: false } ? $"System.Convert.ToInt32({Converted("double")}, {Culture})"
          : converter is not null || !IsNumber(Bare(type)) ? Mismatch()
          : type.SpecialType == SpecialType.System_Int32 ? value
          : $"(int)System.Math.Round((double){(CanBeNull(type) ? $"{value}.GetValueOrDefault()" : value)})";
        break;

      case BoundValue.Date:
        result = converter is not null || Bare(type).SpecialType != SpecialType.System_DateTime ? throw new UnresolvedException($"{found.Path} is no plain DateTime.") : CanBeNull(type) ? $"{value} ?? System.DateTime.Today" : value;
        if (CanBeNull(type))
          notes.Add("The control always has a date; without one it shows today.");
        break;

      case BoundValue.Command:
        result = converter is { IsVisibility: false } ? $"({_command}){Converted(_command)}" : converter is null && Is(type, _command) ? value : Mismatch();
        break;

      default:
        result = converter is { IsVisibility: false } ? Converted("object") : converter is null ? value : Mismatch();
        break;
    }

    if (node.Text("TargetNullValue") is { } instead && CanBeNull(type))
      result = $"{value} is null ? {Constant(member, instead) ?? throw new UnresolvedException($"Its TargetNullValue {instead} is no value of {member.Property}.")} : {result}";
    return result;

    string Flag() => type.SpecialType == SpecialType.System_Boolean ? value : Bare(type).SpecialType == SpecialType.System_Boolean ? value + " == true" : Mismatch();
  }

  /// <summary>The value an edit gives the source; <see langword="null"/> when there is no conversion.</summary>
  private string? Written(BoundMember member, XamlObject node, ITypeSymbol type, Converter? converter) {
    var full = type.ToDisplayString(_full);
    if (converter is { IsVisibility: true })
      return null;
    if (converter is not null)
      return $"({full}){converter.Code}.ConvertBack(v, typeof({full}), {converter.Parameter}, {converter.Culture})";

    var bare = Bare(type);
    var isNullable = CanBeNull(type) && !type.IsReferenceType;
    switch (member.Value) {
      case BoundValue.Text: {
        if (type.SpecialType == SpecialType.System_Object)
          return "v";
        var parsed = bare.SpecialType switch {
          SpecialType.System_String => "v",
          SpecialType.System_Int16 or SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_UInt16 or SpecialType.System_UInt32 or SpecialType.System_UInt64 or SpecialType.System_Byte or SpecialType.System_SByte
            or SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal or SpecialType.System_DateTime or SpecialType.System_Boolean => $"System.Convert.To{bare.Name}(v, {Culture})",
          _ when bare.TypeKind == TypeKind.Enum => $"System.Enum.Parse<{bare.ToDisplayString(_full)}>(v)",
          _ => bare.ToDisplayString() is "System.TimeSpan" or "System.DateTimeOffset" or "System.DateOnly" or "System.TimeOnly" or "System.Guid" ? $"{bare.ToDisplayString(_full)}.Parse(v, {Culture})" : null,
        };
        if (parsed is null)
          return null;
        _isUsed |= parsed.Contains(Culture, StringComparison.Ordinal);
        if (isNullable)
          parsed = $"v.Length == 0 ? null : ({full}){parsed}";
        return node.Text("TargetNullValue") is { Length: > 0 } instead && CanBeNull(type) ? $"v == {SymbolDisplay.FormatLiteral(instead, true)} ? null : {parsed}" : parsed;
      }

      case BoundValue.Bool: return bare.SpecialType == SpecialType.System_Boolean ? "v" : null;
      case BoundValue.Date: return bare.SpecialType == SpecialType.System_DateTime ? "v" : null;
      case BoundValue.Whole: return bare.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal ? "v" : IsNumber(bare) ? $"({full})v" : null;
      case BoundValue.Object: return type.SpecialType == SpecialType.System_Object ? "v" : $"({full})v";
      default: return null;
    }
  }

  private static bool IsNumber(ITypeSymbol type) => type.SpecialType is >= SpecialType.System_SByte and <= SpecialType.System_Double;

  /// <summary>A text of the markup as a value of the control's property.</summary>
  private static string? Constant(BoundMember member, string text) => member.Value switch {
    BoundValue.Text or BoundValue.Content => SymbolDisplay.FormatLiteral(text, true),
    BoundValue.Bool => bool.TryParse(text, out var flag) ? flag ? "true" : "false" : null,
    BoundValue.Visible => text.Trim() switch { "Visible" => "true", "Hidden" or "Collapsed" => "false", _ => null },
    BoundValue.Whole => double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number) ? ((int)Math.Round(number)).ToString(System.Globalization.CultureInfo.InvariantCulture) : null,
    _ => null,
  };
}
