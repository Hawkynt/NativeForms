using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

public sealed partial class DesignScene {
  private readonly HashSet<DesignComponent> _items = [];
  private readonly HashSet<DesignComponent> _building = [];

  // Use only known collection operations and literals. Never run constructors or expressions from the project.
  private void Populate(Control control, DesignComponent component, DesignerCatalog catalog, bool own) {
    _building.Add(component);
    var operations = component.Operations.ToList();
    Dictionary<string, Control>? cells = control is TableLayoutPanel ? [] : null;
    control.SuspendLayout();
    try {
      foreach (var statement in operations) {
        if (statement.Kind is DesignStatementKind.ItemsAdd or DesignStatementKind.ItemsAddRange) {
          foreach (var argument in statement.Arguments)
            this.AddItem(control, component.Document, statement.Member!, argument);
          continue;
        }

        if (statement.Kind is not (DesignStatementKind.ControlsAdd or DesignStatementKind.ControlsAddRange))
          continue;
        foreach (var name in statement.Arguments) {
          if (component.Document.FindComponent(name) is not { } child || _building.Contains(child) || _building.Count >= 128)
            continue;
          var view = this.BuildControl(child, catalog, own);
          cells?[name] = view;
          switch (control) {
            case TabControl tabs when view is TabPage page:
              tabs.TabPages.Add(page);
              break;
            case SplitContainer split when statement.Member == "Panel1.Controls":
              split.Panel1.Controls.Add(view);
              break;
            case SplitContainer split when statement.Member == "Panel2.Controls":
              split.Panel2.Controls.Add(view);
              break;
            case ToolStripContainer strips when ContainerPanel(strips, statement.Member) is { } panel:
              panel.Controls.Add(view);
              break;
            default:
              control.Controls.Add(view);
              break;
          }
        }
      }

      if (control is TableLayoutPanel layout)
        // Replay placements in source order after attaching the children. SetCellPosition can
        // precede Controls.Add or override the coordinates of an earlier three-argument Add.
        foreach (var op in operations) {
          if (op.Cell is { } cell && cells!.TryGetValue(op.Arguments[0], out var placed))
            layout.SetCellPosition(placed, cell.Column, cell.Row);
          else if (op.Kind == DesignStatementKind.Layout && op.Member is "SetColumnSpan" or "SetRowSpan"
              && op.Arguments is [var name, var size] && int.TryParse(size, NumberStyles.Integer, CultureInfo.InvariantCulture, out var span)
              && cells!.TryGetValue(name, out var child)) {
            if (op.Member == "SetColumnSpan")
              layout.SetColumnSpan(child, span);
            else
              layout.SetRowSpan(child, span);
          }
        }
    } finally {
      control.ResumeLayout(true);
      _building.Remove(component);
    }
  }

  /// <summary>The panel of a tool strip container a designer's <c>ContentPanel.Controls</c> or <c>TopToolStripPanel.Controls</c> path names.</summary>
  private static Control? ContainerPanel(ToolStripContainer container, string? path) => path switch {
    "ContentPanel.Controls" => container.ContentPanel,
    "TopToolStripPanel.Controls" => container.TopToolStripPanel,
    "BottomToolStripPanel.Controls" => container.BottomToolStripPanel,
    "LeftToolStripPanel.Controls" => container.LeftToolStripPanel,
    "RightToolStripPanel.Controls" => container.RightToolStripPanel,
    _ => null,
  };

  private void AddItem(Control control, DesignDocument document, string path, string code) {
    code = DesignConstants.Expand(document.Constants, code);
    if (path == "AutoCompleteCustomSource" && (control switch { ComboBox c => c.AutoCompleteCustomSource, TextBox t => t.AutoCompleteCustomSource, _ => null }) is { } suggesting
        && SyntaxFactory.ParseExpression(code) is LiteralExpressionSyntax { Token.Value: string suggestion }) {
      suggesting.Add(suggestion);
      return;
    }
    if (path == "Items" && control is ComboBox or ListBox && SyntaxFactory.ParseExpression(code) is LiteralExpressionSyntax literal) {
      if (control is ComboBox combo)
        combo.Items.Add(literal.Token.Value);
      else
        ((ListBox)control).Items.Add(literal.Token.Value);
      return;
    }
    if (control is TableLayoutPanel table && path is "ColumnStyles" or "RowStyles") {
      ApplyStyle(table, path, code);
      return;
    }
    if (DesignDocument.ReferencedName(code) is not { } name || document.FindComponent(name) is not { } component)
      return;
    if (control is DataGridView grid && path == "Columns") {
      var column = new DataGridViewColumn("", static _ => null);
      foreach (var p in component.Properties)
        switch (p.Name) {
          case "HeaderText" when TryConvert<string>(p.Value, out var text): column.HeaderText = text; break;
          case "Kind" when TryConvert<DataGridViewColumnKind>(p.Value, out var kind): column.Kind = kind; break;
          case "Width" when TryConvert<int>(p.Value, out var width) && width > 0: column.Width = width; break;
          case "ReadOnly" when TryConvert<bool>(p.Value, out var locked): column.ReadOnly = locked; break;
          case "Frozen" when TryConvert<bool>(p.Value, out var frozen): column.Frozen = frozen; break;
          case "WrapText" when TryConvert<bool>(p.Value, out var wrap): column.WrapText = wrap; break;
          case "AutoSizeMode" when TryConvert<DataGridViewAutoSizeColumnMode>(p.Value, out var mode): column.AutoSizeMode = mode; break;
          case "DefaultCellStyle" when TryConvert<DataGridViewCellStyle>(p.Value, out var style): column.DefaultCellStyle = style; break;
          case "ImageLayout" when TryConvert<DataGridViewImageCellLayout>(p.Value, out var layout): column.ImageLayout = layout; break;
          case "Description" when TryConvert<string>(p.Value, out var description): column.Description = description; break;
        }
      grid.Columns.Add(column);
      _items.Add(component);
      return;
    }
    if (control is ListView list && path == "Columns") {
      var header = new ColumnHeader();
      foreach (var p in component.Properties)
        switch (p.Name) {
          case "Text" when TryConvert<string>(p.Value, out var text): header.Text = text; break;
          case "Width" when TryConvert<int>(p.Value, out var width) && width >= 0: header.Width = width; break;
          case "TextAlign" when TryConvert<Drawing.ContentAlignment>(p.Value, out var align): header.TextAlign = align; break;
          case "ImageIndex" when TryConvert<int>(p.Value, out var image): header.ImageIndex = image; break;
          case "ImageKey" when TryConvert<string>(p.Value, out var key): header.ImageKey = key; break;
          case "DisplayIndex" when TryConvert<int>(p.Value, out var order) && order >= 0: header.DisplayIndex = order; break;
        }
      list.Columns.Add(header);
      _items.Add(component);
      return;
    }

    var collection = control is ToolStripBase strip ? strip.Items : null;
    if (path == "Items" && collection is not null)
      this.AddStripItem(collection, component);
  }

  private void AddStripItem(ToolStripItemCollection items, DesignComponent component) {
    if (_building.Contains(component) || _building.Count >= 128)
      return;
    ToolStripItem? item = component.TypeName.Split('.')[^1] switch {
      nameof(ToolStripMenuItem) => new ToolStripMenuItem(),
      nameof(ToolStripButton) => new ToolStripButton(),
      nameof(ToolStripDropDownButton) => new ToolStripDropDownButton(),
      nameof(ToolStripSplitButton) => new ToolStripSplitButton(),
      nameof(ToolStripSeparator) => new ToolStripSeparator(),
      nameof(ToolStripStatusLabel) => new ToolStripStatusLabel(),
      nameof(ToolStripLabel) => new ToolStripLabel(),
      nameof(ToolStripProgressBarItem) => new ToolStripProgressBarItem(),
      nameof(ToolStripComboBox) => new ToolStripComboBox(),
      nameof(ToolStripTextBox) => new ToolStripTextBox(),
      _ => null,
    };
    if (item is null)
      return;
    _items.Add(component);
    _building.Add(component);
    if (ConstructorText(component) is { } caption)
      item.Text = caption;
    // Entries first, so a Text naming one of them selects it.
    var suggestions = item switch {
      ToolStripComboBox combo => combo.AutoCompleteCustomSource,
      ToolStripTextBox box => box.AutoCompleteCustomSource,
      _ => null,
    };
    foreach (var op in component.Operations)
      if (op.Kind is DesignStatementKind.ItemsAdd or DesignStatementKind.ItemsAddRange)
        foreach (var code in op.Arguments)
          if (SyntaxFactory.ParseExpression(DesignConstants.Expand(component.Document.Constants, code)) is LiteralExpressionSyntax literal)
            switch (op.Member) {
              case "Items" when item is ToolStripComboBox list: list.Items.Add(literal.Token.Value); break;
              case "AutoCompleteCustomSource" when suggestions is not null && literal.Token.Value is string suggestion: suggestions.Add(suggestion); break;
            }
    foreach (var p in component.Properties)
      switch (p.Name) {
        case "Text" when item is ToolStripTextBox box && TryConvert<string>(p.Value, out var text): box.Text = text; break;
        case "Text" when item is ToolStripComboBox combo && TryConvert<string>(p.Value, out var text): combo.Text = text; break;
        case "Text" when TryConvert<string>(p.Value, out var text): item.Text = text; break;
        case "Enabled" when TryConvert<bool>(p.Value, out var enabled): item.Enabled = enabled; break;
        case "ToolTipText" when TryConvert<string>(p.Value, out var tip): item.ToolTipText = tip; break;
        case "Checked" when item is ToolStripMenuItem menu && TryConvert<bool>(p.Value, out var check): menu.Checked = check; break;
        case "Checked" when item is ToolStripButton button && TryConvert<bool>(p.Value, out var check): button.Checked = check; break;
        case "CheckState" when item is ToolStripMenuItem menu && TryConvert<CheckState>(p.Value, out var state): menu.CheckState = state; break;
        case "CheckState" when item is ToolStripButton button && TryConvert<CheckState>(p.Value, out var state): button.CheckState = state; break;
        case "ShortcutKeys" when item is ToolStripMenuItem menu && TryConvert<Keys>(p.Value, out var keys): menu.ShortcutKeys = keys; break;
        case "ShowShortcutKeys" when item is ToolStripMenuItem menu && TryConvert<bool>(p.Value, out var show): menu.ShowShortcutKeys = show; break;
        case "ShowDropDownArrow" when item is ToolStripDropDownButton button && TryConvert<bool>(p.Value, out var show): button.ShowDropDownArrow = show; break;
        case "DropDownButtonWidth" when item is ToolStripSplitButton split && TryConvert<int>(p.Value, out var width): split.DropDownButtonWidth = width; break;
        case "IsLink" when item is ToolStripLabel label && TryConvert<bool>(p.Value, out var link): label.IsLink = link; break;
        case "LinkBehavior" when item is ToolStripLabel label && TryConvert<LinkBehavior>(p.Value, out var behavior): label.LinkBehavior = behavior; break;
        case "LinkVisited" when item is ToolStripLabel label && TryConvert<bool>(p.Value, out var visited): label.LinkVisited = visited; break;
        case "LinkColor" when item is ToolStripLabel label && TryConvert<System.Drawing.Color>(p.Value, out var color): label.LinkColor = color; break;
        case "ActiveLinkColor" when item is ToolStripLabel label && TryConvert<System.Drawing.Color>(p.Value, out var color): label.ActiveLinkColor = color; break;
        case "VisitedLinkColor" when item is ToolStripLabel label && TryConvert<System.Drawing.Color>(p.Value, out var color): label.VisitedLinkColor = color; break;
        case "BorderSides" when item is ToolStripStatusLabel label && TryConvert<ToolStripStatusLabelBorderSides>(p.Value, out var sides): label.BorderSides = sides; break;
        case "BorderStyle" when item is ToolStripStatusLabel label && TryConvert<Border3DStyle>(p.Value, out var border): label.BorderStyle = border; break;
        case "Style" when item is ToolStripProgressBarItem gauge && TryConvert<ProgressBarStyle>(p.Value, out var style): gauge.Style = style; break;
        case "Value" when item is ToolStripProgressBarItem gauge && TryConvert<int>(p.Value, out var value): gauge.Value = value; break;
        case "Step" when item is ToolStripProgressBarItem gauge && TryConvert<int>(p.Value, out var step): gauge.Step = step; break;
        case "MarqueeAnimationSpeed" when item is ToolStripProgressBarItem gauge && TryConvert<int>(p.Value, out var speed): gauge.MarqueeAnimationSpeed = speed; break;
        case "Spring" when item is ToolStripStatusLabel label && TryConvert<bool>(p.Value, out var spring): label.Spring = spring; break;
        case "HostWidth" when item is ToolStripControlHost host && TryConvert<int>(p.Value, out var width) && width > 0: host.HostWidth = width; break;
        case "DropDownStyle" when item is ToolStripComboBox combo && TryConvert<ComboBoxStyle>(p.Value, out var style) && style != ComboBoxStyle.Simple: combo.DropDownStyle = style; break;
        case "MaxDropDownItems" when item is ToolStripComboBox combo && TryConvert<int>(p.Value, out var rows) && rows > 0: combo.MaxDropDownItems = rows; break;
        case "ReadOnly" when item is ToolStripTextBox box && TryConvert<bool>(p.Value, out var locked): box.ReadOnly = locked; break;
        case "MaxLength" when item is ToolStripTextBox box && TryConvert<int>(p.Value, out var length): box.MaxLength = length; break;
        case "PlaceholderText" when item is ToolStripTextBox box && TryConvert<string>(p.Value, out var hint): box.PlaceholderText = hint; break;
        case "TextBoxTextAlign" when item is ToolStripTextBox box && TryConvert<Drawing.ContentAlignment>(p.Value, out var align): box.TextBoxTextAlign = align; break;
        case "AcceptsReturn" when item is ToolStripTextBox box && TryConvert<bool>(p.Value, out var accepts): box.AcceptsReturn = accepts; break;
        case "AcceptsTab" when item is ToolStripTextBox box && TryConvert<bool>(p.Value, out var accepts): box.AcceptsTab = accepts; break;
        case "Multiline" when item is ToolStripTextBox box && TryConvert<bool>(p.Value, out var multiline): box.Multiline = multiline; break;
        case "WordWrap" when item is ToolStripTextBox box && TryConvert<bool>(p.Value, out var wrap): box.WordWrap = wrap; break;
        case "HideSelection" when item is ToolStripTextBox box && TryConvert<bool>(p.Value, out var hide): box.HideSelection = hide; break;
        case "ShortcutsEnabled" when item is ToolStripTextBox box && TryConvert<bool>(p.Value, out var shortcuts): box.ShortcutsEnabled = shortcuts; break;
        case "CharacterCasing" when item is ToolStripTextBox box && TryConvert<CharacterCasing>(p.Value, out var casing): box.CharacterCasing = casing; break;
        case "BorderStyle" when item is ToolStripTextBox box && TryConvert<BorderStyle>(p.Value, out var frame): box.BorderStyle = frame; break;
        case "AutoCompleteMode" when item is ToolStripTextBox box && TryConvert<AutoCompleteMode>(p.Value, out var mode): box.AutoCompleteMode = mode; break;
        case "AutoCompleteMode" when item is ToolStripComboBox combo && TryConvert<AutoCompleteMode>(p.Value, out var mode): combo.AutoCompleteMode = mode; break;
        case "AutoCompleteSource" when item is ToolStripTextBox box && TryConvert<AutoCompleteSource>(p.Value, out var source): box.AutoCompleteSource = source; break;
        case "AutoCompleteSource" when item is ToolStripComboBox combo && TryConvert<AutoCompleteSource>(p.Value, out var source): combo.AutoCompleteSource = source; break;
        case "MaxLength" when item is ToolStripComboBox combo && TryConvert<int>(p.Value, out var length): combo.MaxLength = length; break;
        case "DropDownHeight" when item is ToolStripComboBox combo && TryConvert<int>(p.Value, out var height) && height > 0: combo.DropDownHeight = height; break;
        case "DropDownWidth" when item is ToolStripComboBox combo && TryConvert<int>(p.Value, out var width) && width > 0: combo.DropDownWidth = width; break;
        case "IntegralHeight" when item is ToolStripComboBox combo && TryConvert<bool>(p.Value, out var integral): combo.IntegralHeight = integral; break;
        case "FlatStyle" when item is ToolStripComboBox combo && TryConvert<FlatStyle>(p.Value, out var flat): combo.FlatStyle = flat; break;
        case "Sorted" when item is ToolStripComboBox combo && TryConvert<bool>(p.Value, out var sorted): combo.Sorted = sorted; break;
        case "Name" when TryConvert<string>(p.Value, out var name): item.Name = name; break;
        case "Visible" when TryConvert<bool>(p.Value, out var visible): item.Available = visible; break;
        case "Available" when TryConvert<bool>(p.Value, out var available): item.Available = available; break;
        case "DisplayStyle" when TryConvert<ToolStripItemDisplayStyle>(p.Value, out var display): item.DisplayStyle = display; break;
        case "Alignment" when TryConvert<ToolStripItemAlignment>(p.Value, out var side): item.Alignment = side; break;
        case "ImageAlign" when TryConvert<Drawing.ContentAlignment>(p.Value, out var align): item.ImageAlign = align; break;
        case "TextAlign" when TryConvert<Drawing.ContentAlignment>(p.Value, out var align): item.TextAlign = align; break;
        case "TextImageRelation" when TryConvert<Drawing.TextImageRelation>(p.Value, out var relation): item.TextImageRelation = relation; break;
        case "ImageScaling" when TryConvert<ToolStripItemImageScaling>(p.Value, out var scaling): item.ImageScaling = scaling; break;
        case "ImageTransparentColor" when TryConvert<System.Drawing.Color>(p.Value, out var color): item.ImageTransparentColor = color; break;
        case "Overflow" when TryConvert<ToolStripItemOverflow>(p.Value, out var overflow): item.Overflow = overflow; break;
        case "AutoToolTip" when TryConvert<bool>(p.Value, out var auto): item.AutoToolTip = auto; break;
        case "DoubleClickEnabled" when TryConvert<bool>(p.Value, out var twice): item.DoubleClickEnabled = twice; break;
        case "BackColor" when TryConvert<System.Drawing.Color>(p.Value, out var color): item.BackColor = color; break;
        case "ForeColor" when TryConvert<System.Drawing.Color>(p.Value, out var color): item.ForeColor = color; break;
        case "Margin" when TryConvert<Padding>(p.Value, out var margin): item.Margin = margin; break;
        case "Padding" when TryConvert<Padding>(p.Value, out var padding): item.Padding = padding; break;
        case "MergeAction" when TryConvert<MergeAction>(p.Value, out var merge): item.MergeAction = merge; break;
        case "MergeIndex" when TryConvert<int>(p.Value, out var index): item.MergeIndex = index; break;
        case "TextDirection" when TryConvert<ToolStripTextDirection>(p.Value, out var direction): item.TextDirection = direction; break;
        case "RightToLeft" when TryConvert<RightToLeft>(p.Value, out var rtl): item.RightToLeft = rtl; break;
        case "AccessibleName" when TryConvert<string>(p.Value, out var accessible): item.AccessibleName = accessible; break;
        case "AccessibleDescription" when TryConvert<string>(p.Value, out var description): item.AccessibleDescription = description; break;
        case "AccessibleRole" when TryConvert<AccessibleRole>(p.Value, out var role): item.AccessibleRole = role; break;
      }
    if (item is ToolStripDropDownItem parent)
      foreach (var op in component.Operations)
        if (op.Member == "DropDownItems" && op.Kind is DesignStatementKind.ItemsAdd or DesignStatementKind.ItemsAddRange)
          foreach (var code in op.Arguments)
            if (DesignDocument.ReferencedName(code) is { } name && component.Document.FindComponent(name) is { } child)
              this.AddStripItem(parent.DropDownItems, child);
    items.Add(item);
    _building.Remove(component);
  }

  private static string? ConstructorText(DesignComponent component)
    => component.CreationArguments is { Length: > 0 } code && SyntaxFactory.ParseExpression(code) is LiteralExpressionSyntax { Token.Value: string text } ? text : null;

  private static void ApplyStyle(TableLayoutPanel table, string path, string code) {
    if (SyntaxFactory.ParseExpression(code) is not ObjectCreationExpressionSyntax creation
        || DesignValue.LastIdentifier(creation.Type) != (path == "ColumnStyles" ? "ColumnStyle" : "RowStyle"))
      return;
    var args = creation.ArgumentList?.Arguments ?? default;
    if (args.Count > 2)
      return;
    var kind = SizeType.AutoSize;
    var size = 0f;
    var scope = new ValueScope(static _ => false, ToolkitCatalog.IsEnumType);
    if (args.Count > 0 && (DesignValue.Classify(args[0].Expression, scope) is not { } type || !TryConvert(type, out kind)))
      return;
    if (args.Count == 2 && (DesignValue.Classify(args[1].Expression, scope) is not { } amount || !TryConvert(amount, out size) || !float.IsFinite(size) || size < 0))
      return;
    TableLayoutStyle style = path == "ColumnStyles" ? new ColumnStyle(kind, size) : new RowStyle(kind, size);
    if (creation.Initializer is { RawKind: (int)SyntaxKind.ObjectInitializerExpression } initializer) {
      foreach (var expression in initializer.Expressions) {
        if (expression is not AssignmentExpressionSyntax { Left: IdentifierNameSyntax name } assignment
            || DesignValue.Classify(assignment.Right, scope) is not { } value)
          continue;
        switch (name.Identifier.ValueText) {
          case "SizeType" when TryConvert<SizeType>(value, out var assignedKind):
            style.SizeType = assignedKind;
            break;
          case "Width" when style is ColumnStyle column && TryConvert<float>(value, out var width) && float.IsFinite(width) && width >= 0:
            column.Width = width;
            break;
          case "Height" when style is RowStyle row && TryConvert<float>(value, out var height) && float.IsFinite(height) && height >= 0:
            row.Height = height;
            break;
          case "MinimumSize" when TryConvert<int>(value, out var min) && min >= 0:
            style.MinimumSize = min;
            break;
          case "MaximumSize" when TryConvert<int>(value, out var max) && max >= 0:
            style.MaximumSize = max;
            break;
          case "SharedSizeGroup" when value.Kind == DesignValueKind.Null:
            style.SharedSizeGroup = null;
            break;
          case "SharedSizeGroup" when TryConvert<string>(value, out var group):
            style.SharedSizeGroup = group;
            break;
        }
      }
    }

    if (style is ColumnStyle columnStyle)
      table.ColumnStyles.Add(columnStyle);
    else
      table.RowStyles.Add((RowStyle)style);
  }
}
