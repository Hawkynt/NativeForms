namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#235: the WinForms → NativeForms mapping table, checked against both sides.</summary>
[TestFixture]
internal sealed partial class WinFormsMappingTests {
  private static WinFormsMapping Mapping => WinFormsMapping.Default;

  [Test]
  public void Given_TheTable_Then_EveryNameExistsOnBothSides() {
    var problems = WinFormsMappingValidator.Validate(Mapping, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
  }

  [Test]
  public void Given_ATargetMemberTheCatalogLacks_Then_TheCheckFails() {
    var bogus = new WinFormsMapping(1, [
      .. Mapping.Types.Where(t => t.Name != "Button"),
      Mapping.FindType("Button")! with { Properties = [new("Text", WinFormsMemberKind.Rename, "Caption")] },
    ], Mapping.Enums);

    var problems = WinFormsMappingValidator.Validate(bogus, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.That(problems, Has.Some.Contains("Button.Text → Button.Caption: no such toolkit property."));
  }

  [Test]
  public void Given_AControlPropertyTheDesignerDoesNotOffer_Then_TheCheckFails() {
    // A toolkit property that exists but is not in the catalog (the designer could not show it).
    var hidden = ToolkitCatalog.Catalog.Find("Button")!;
    var chain = new List<Microsoft.CodeAnalysis.INamedTypeSymbol>();
    for (var t = WinFormsReference.Instance.Target("Button"); t is not null; t = t.BaseType)
      chain.Add(t);
    var notCatalogued = chain.SelectMany(static t => t.GetMembers()).OfType<Microsoft.CodeAnalysis.IPropertySymbol>()
      .First(p => !p.IsStatic && !p.IsIndexer && p.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public && hidden.FindProperty(p.Name) is null
        && p.SetMethod is { DeclaredAccessibility: Microsoft.CodeAnalysis.Accessibility.Public }).Name;
    var bogus = new WinFormsMapping(1, [
      .. Mapping.Types.Where(t => t.Name != "Button"),
      Mapping.FindType("Button")! with { Properties = [new("Text", WinFormsMemberKind.Rename, notCatalogued)] },
    ], Mapping.Enums);

    var problems = WinFormsMappingValidator.Validate(bogus, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.That(problems, Has.Some.Contains($"Button.Text → Button.{notCatalogued}: not in the toolkit catalog."));
  }

  [Test]
  public void Given_AGetterOnlyMember_Then_ItMapsWithoutACatalogEntry() {
    // The catalog lists what the designer can set; a member WinForms only reads at run time is never in it.
    var grid = Mapping.FindType("DataGridView")!;
    var reading = new WinFormsMapping(1, [
      .. Mapping.Types.Where(t => t.Name != "DataGridView"),
      grid with { Properties = [.. grid.Properties.Where(p => p.Source != "SelectedRows"), new("SelectedRows", WinFormsMemberKind.Same, "SelectedRows")] },
    ], Mapping.Enums);

    var problems = WinFormsMappingValidator.Validate(reading, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
  }

  [TestCase("DataGridViewColumn")]
  [TestCase("DataGridViewTextBoxColumn")]
  [TestCase("DataGridViewCheckBoxColumn")]
  [TestCase("DataGridViewComboBoxColumn")]
  [TestCase("DataGridViewButtonColumn")]
  [TestCase("DataGridViewImageColumn")]
  [TestCase("DataGridViewLinkColumn")]
  public void Given_AGridColumnType_Then_TheTableDescribesWhatItsMembersBecome(string column) {
    // The rewriter makes every designer column a toolkit DataGridViewColumn of the matching Kind; the table says so.
    var type = Mapping.FindType(column);
    var members = Mapping.Effective(column, static t => t.Properties).Select(static p => p.Source).ToHashSet();

    Assert.Multiple(() => {
      Assert.That(type?.Target, Is.EqualTo("DataGridViewColumn"));
      Assert.That(type!.Note, Is.Not.Empty);
      Assert.That(members, Is.SupersetOf(new[] {
        "HeaderText", "Name", "Width", "ValueType", "DataPropertyName", "ReadOnly", "Visible", "SortMode", "AutoSizeMode",
        "DefaultCellStyle", "FillWeight", "MinimumWidth", "Frozen",
      }));
      Assert.That(Mapping.FindProperty(column, "Frozen")?.Kind, Is.EqualTo(WinFormsMemberKind.Same), "columns freeze; only rows do not yet");
    });
  }

  [Test]
  public void Given_AComboBoxColumn_Then_ItsChoiceMembersKeepTheirNames() {
    foreach (var member in new[] { "DataSource", "DisplayMember", "ValueMember", "Items" })
      Assert.That(Mapping.FindProperty("DataGridViewComboBoxColumn", member), Has.Property("Kind").EqualTo(WinFormsMemberKind.Same)
          .And.Property("Target").EqualTo(member), member);
    Assert.That(Mapping.FindProperty("DataGridViewComboBoxColumn", "DisplayMember")!.Note, Does.Contain("ItemDisplaySelector").And.Contain("ItemValueSelector"));
  }

  [Test]
  public void Given_AComboBoxColumn_Then_HowItsListShowsCarriesOver() {
    foreach (var member in new[] { "DisplayStyleForCurrentCellOnly", "DropDownWidth", "MaxDropDownItems", "Sorted" })
      Assert.That(Mapping.FindProperty("DataGridViewComboBoxColumn", member), Has.Property("Kind").EqualTo(WinFormsMemberKind.Same), member);
    Assert.Multiple(() => {
      Assert.That(Mapping.FindProperty("DataGridViewComboBoxColumn", "DisplayStyle")!.Conversion, Is.EqualTo(WinFormsConversion.Enum));
      Assert.That(Mapping.FindProperty("DataGridViewComboBoxColumn", "AutoComplete")!.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(Mapping.FindProperty("DataGridViewTextBoxColumn", "MaxInputLength")!.Kind, Is.EqualTo(WinFormsMemberKind.Same));
    });
  }

  [Test]
  public void Given_AGridsMouseEvents_Then_TheyKeepTheirNames() {
    foreach (var member in new[] { "CellMouseDown", "CellMouseUp", "CellMouseClick", "CellMouseDoubleClick", "CellMouseMove", "CellMouseEnter", "CellMouseLeave", "RowHeaderMouseClick", "RowHeaderMouseDoubleClick", "ColumnHeaderMouseDoubleClick", "CellContentDoubleClick" })
      Assert.That(Mapping.FindEvent("DataGridView", member), Has.Property("Kind").EqualTo(WinFormsMemberKind.Same), member);
    Assert.Multiple(() => {
      Assert.That(Mapping.FindEvent("DataGridView", "ColumnDividerDoubleClick")!.Note, Does.Contain("pointer position"));
      Assert.That(Mapping.FindEvent("DataGridView", "RowDividerDoubleClick")!.Note, Does.Contain("pointer position"));
      Assert.That(Mapping.FindMethod("DataGridView", "AutoResizeColumn"), Has.Property("Kind").EqualTo(WinFormsMemberKind.Same));
      Assert.That(Mapping.FindMethod("DataGridView", "AutoResizeRow"), Has.Property("Kind").EqualTo(WinFormsMemberKind.Same));
    });
  }

  [Test]
  public void Given_AGridsNotificationEvents_Then_TheyCarryOver() {
    foreach (var member in new[] { "CellEnter", "CellLeave", "RowEnter", "RowLeave", "Scroll", "AllowUserToAddRowsChanged", "ReadOnlyChanged", "ColumnAdded", "ColumnWidthChanged", "CellToolTipTextNeeded", "CellContextMenuStripNeeded", "RowContextMenuStripNeeded" })
      Assert.That(Mapping.FindEvent("DataGridView", member), Has.Property("Kind").EqualTo(WinFormsMemberKind.Same), member);
    Assert.That(Mapping.FindEvent("DataGridView", "AutoSizeColumnsModeChanged")!.Args, Is.EqualTo("EventArgs"));
  }

  [Test]
  public void Given_AnImageColumn_Then_ItsImageMembersCarryOver() {
    Assert.Multiple(() => {
      Assert.That(Mapping.FindProperty("DataGridViewImageColumn", "Image")?.Conversion, Is.EqualTo(WinFormsConversion.Image));
      Assert.That(Mapping.FindProperty("DataGridViewImageColumn", "Icon")?.Target, Is.EqualTo("Image"));
      Assert.That(Mapping.FindProperty("DataGridViewImageColumn", "ImageLayout")?.Conversion, Is.EqualTo(WinFormsConversion.Enum));
      Assert.That(Mapping.FindProperty("DataGridViewImageColumn", "Description")?.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(Mapping.FindProperty("DataGridViewImageColumn", "ValuesAreIcons")?.Kind, Is.EqualTo(WinFormsMemberKind.Drop));
      Assert.That(Mapping.FindEnum("System.Windows.Forms.DataGridViewImageCellLayout")!.Map("Stretch"), Is.EqualTo("Stretch"));
    });
  }

  [Test]
  public void Given_AGridsColumnAndRowChangedEvents_Then_EveryOneHasAMapping() {
    string[] carried = [
      "AutoSizeColumnModeChanged", "ColumnContextMenuStripChanged", "ColumnDataPropertyNameChanged", "ColumnDefaultCellStyleChanged",
      "ColumnMinimumWidthChanged", "ColumnSortModeChanged", "ColumnStateChanged", "ColumnToolTipTextChanged",
      "RowDefaultCellStyleChanged", "RowErrorTextChanged", "RowHeightChanged", "RowStateChanged",
      "CellContextMenuStripChanged", "CellErrorTextChanged", "CellStateChanged", "CellStyleChanged", "CellToolTipTextChanged",
      "RowContextMenuStripChanged", "RowMinimumHeightChanged", "RowDirtyStateNeeded", "RowHeightInfoNeeded", "RowHeightInfoPushed",
      "ColumnHeaderCellChanged", "RowHeaderCellChanged",
    ];
    string[] unsupported = [];

    Assert.Multiple(() => {
      foreach (var member in carried)
        Assert.That(Mapping.FindEvent("DataGridView", member)?.Kind, Is.EqualTo(WinFormsMemberKind.Same), member);
      foreach (var member in new[] { "CellStyleContentChanged", "ColumnDividerWidthChanged", "RowDividerHeightChanged", "RowUnshared" })
        Assert.That(Mapping.FindEvent("DataGridView", member)?.Kind, Is.EqualTo(WinFormsMemberKind.Drop), member);
      foreach (var member in unsupported)
        Assert.That(Mapping.FindEvent("DataGridView", member)?.Kind, Is.EqualTo(WinFormsMemberKind.Unsupported), member);
      Assert.That(Mapping.FindEvent("DataGrid", "DataSourceChanged")?.Kind, Is.EqualTo(WinFormsMemberKind.Same), "DataGridView raises it now");
      Assert.That(Mapping.FindEvent("DataGrid", "ReadOnlyChanged")?.Kind, Is.EqualTo(WinFormsMemberKind.Same), "DataGridView raises it now");
    });
  }

  [Test]
  public void Given_ACellsAndARowsOwnSettings_Then_TheyCarryOver() {
    Assert.Multiple(() => {
      foreach (var member in new[] { "Style", "Tag", "ContextMenuStrip", "ErrorText", "ToolTipText", "ReadOnly" })
        Assert.That(Mapping.FindProperty("DataGridViewCell", member)?.Kind, Is.EqualTo(WinFormsMemberKind.Same), "DataGridViewCell." + member);
      Assert.That(Mapping.FindProperty("DataGridViewRow", "ContextMenuStrip")?.Kind, Is.EqualTo(WinFormsMemberKind.Same), "a row's menu");
      Assert.That(Mapping.FindProperty("DataGridViewRow", "MinimumHeight")?.Kind, Is.EqualTo(WinFormsMemberKind.Same), "a row's minimum height");
      Assert.That(Mapping.FindProperty("DataGridViewColumn", "ContextMenuStrip")?.Kind, Is.EqualTo(WinFormsMemberKind.Same), "a column's menu");
    });
  }

  [Test]
  public void Given_AColumnsAndARowsHeaderCell_Then_TheyCarryOverAsViews() {
    Assert.Multiple(() => {
      Assert.That(Mapping.FindProperty("DataGridViewColumn", "HeaderCell")?.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(Mapping.FindProperty("DataGridViewRow", "HeaderCell")?.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(Mapping.FindProperty("DataGridViewColumnHeaderCell", "SortGlyphDirection")?.Conversion, Is.EqualTo(WinFormsConversion.Enum));
      foreach (var member in new[] { "Value", "Style", "ToolTipText", "OwningColumn", "Tag" })
        Assert.That(Mapping.FindProperty("DataGridViewColumnHeaderCell", member)?.Kind, Is.EqualTo(WinFormsMemberKind.Same), "DataGridViewColumnHeaderCell." + member);
      foreach (var member in new[] { "Value", "ToolTipText", "ErrorText", "OwningRow" })
        Assert.That(Mapping.FindProperty("DataGridViewRowHeaderCell", member)?.Kind, Is.EqualTo(WinFormsMemberKind.Same), "DataGridViewRowHeaderCell." + member);
      Assert.That(Mapping.FindProperty("DataGridViewColumn", "CellTemplate")?.Kind, Is.EqualTo(WinFormsMemberKind.Drop), "the Kind stands for the template");
    });
  }

  [Test]
  public void Given_TheGridsTextBoxEditingControl_Then_ItAndItsEditingMembersCarryOver() {
    Assert.Multiple(() => {
      Assert.That(Mapping.FindType("DataGridViewTextBoxEditingControl")?.Target, Is.EqualTo("DataGridViewTextBoxEditingControl"));
      foreach (var member in new[] { "EditingControlDataGridView", "EditingControlFormattedValue", "EditingControlRowIndex", "EditingControlValueChanged" })
        Assert.That(Mapping.FindProperty("DataGridViewTextBoxEditingControl", member)?.Kind, Is.EqualTo(WinFormsMemberKind.Same), member);
      Assert.That(Mapping.FindProperty("DataGridViewTextBoxEditingControl", "Text")?.Kind, Is.EqualTo(WinFormsMemberKind.Same), "a text box underneath");
      Assert.That(Mapping.FindMethod("DataGridViewTextBoxEditingControl", "PrepareEditingControlForEdit")?.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(Mapping.FindType("DataGridViewComboBoxEditingControl")?.Note, Does.Contain("popup"), "a combo cell hosts no control");
    });
  }

  [Test]
  public void Given_TheGridsComboBoxEditingControl_Then_ItAndItsEditingMembersCarryOver() {
    Assert.Multiple(() => {
      Assert.That(Mapping.FindType("DataGridViewComboBoxEditingControl")?.Target, Is.EqualTo("DataGridViewComboBoxEditingControl"));
      foreach (var member in new[] { "EditingControlDataGridView", "EditingControlFormattedValue", "EditingControlRowIndex", "EditingControlValueChanged" })
        Assert.That(Mapping.FindProperty("DataGridViewComboBoxEditingControl", member)?.Kind, Is.EqualTo(WinFormsMemberKind.Same), member);
      Assert.That(Mapping.FindProperty("DataGridViewComboBoxEditingControl", "SelectedIndex")?.Kind, Is.EqualTo(WinFormsMemberKind.Same), "a combo box underneath");
      Assert.That(Mapping.FindMethod("DataGridViewComboBoxEditingControl", "GetEditingControlFormattedValue")?.Kind, Is.EqualTo(WinFormsMemberKind.Same));
    });
  }

  [Test]
  public void Given_AVirtualGridsCellValueEvents_Then_TheyCarryOver() {
    foreach (var member in new[] { "CellValueNeeded", "CellValuePushed", "NewRowNeeded" })
      Assert.That(Mapping.FindEvent("DataGridView", member)!.Note, Does.Contain("VirtualMode").Or.Contain("virtual"), member);
  }

  [Test]
  public void Given_AGridsPaintEventsAndFrozenRows_Then_TheyCarryOver() {
    foreach (var member in new[] { "CellPainting", "RowPrePaint", "RowPostPaint" })
      Assert.That(Mapping.FindEvent("DataGridView", member)!.Note, Does.Contain("IGraphics"), member);
    Assert.That(Mapping.FindProperty("DataGridViewRow", "Frozen"), Has.Property("Kind").EqualTo(WinFormsMemberKind.Same));
  }

  [Test]
  public void Given_AMemberOnlyCodeSets_Then_ItMapsWithoutACatalogEntry() {
    // CurrentCell is settable but hidden from the WinForms designer; the toolkit's is not catalogued either.
    var currentCell = Mapping.FindProperty("DataGridView", "CurrentCell");
    var problems = WinFormsMappingValidator.Validate(Mapping, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.Multiple(() => {
      Assert.That(currentCell?.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(ToolkitCatalog.Catalog.Find("DataGridView")!.FindProperty("CurrentCell"), Is.Null);
      Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
    });
  }

  [Test]
  public void Given_ASettableMemberOntoAGetterOnlyOne_Then_TheCheckFails() {
    // WinForms code assigns DataGridView.DataSource; a toolkit property without a setter could not take it.
    var grid = Mapping.FindType("DataGridView")!;
    var bogus = new WinFormsMapping(1, [
      .. Mapping.Types.Where(t => t.Name != "DataGridView"),
      grid with { Properties = [.. grid.Properties.Where(p => p.Source != "DataSource"), new("DataSource", WinFormsMemberKind.Rename, "SelectedRows")] },
    ], Mapping.Enums);

    var problems = WinFormsMappingValidator.Validate(bogus, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.That(problems, Has.Some.Contains("DataGridView.DataSource → DataGridView.SelectedRows: WinForms sets it, the toolkit's has no setter."));
  }

  [Test]
  public void Given_AWinFormsNameThatDoesNotExist_Then_TheCheckFails() {
    var bogus = new WinFormsMapping(1, [
      .. Mapping.Types.Where(t => t.Name != "Label"),
      Mapping.FindType("Label")! with { Events = [new("Clicked", WinFormsMemberKind.Same, "Click")] },
    ], [.. Mapping.Enums.Where(e => !e.Source.EndsWith(".DockStyle", StringComparison.Ordinal)),
      new("System.Windows.Forms.DockStyle", "Hawkynt.NativeForms.DockStyle", [new("Top", "Top")])]);

    var problems = WinFormsMappingValidator.Validate(bogus, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.Multiple(() => {
      Assert.That(problems, Has.Some.Contains("Label.Clicked: no such WinForms event."));
      Assert.That(problems, Has.Some.Contains("System.Windows.Forms.DockStyle.Fill: not listed."));
    });
  }

  [Test]
  public void Given_ButtonFlatStyle_Then_ItMapsToFlatStyleThroughTheEnumMap() {
    var flatStyle = Mapping.FindProperty("Button", "FlatStyle")!;
    var map = Mapping.FindEnum("System.Windows.Forms.FlatStyle")!;

    Assert.Multiple(() => {
      Assert.That(flatStyle.Target, Is.EqualTo("FlatStyle"));
      Assert.That(flatStyle.Conversion, Is.EqualTo(WinFormsConversion.Enum));
      Assert.That(map.Target, Is.EqualTo("Hawkynt.NativeForms.FlatStyle"));
      Assert.That(map.Map("Popup"), Is.EqualTo("Popup"));
      Assert.That(map.Map("System"), Is.EqualTo("System"));
    });
  }

  [Test]
  public void Given_AnMdiForm_Then_ItsMdiMembersMapOntoTheToolkits() {
    Assert.Multiple(() => {
      Assert.That(Mapping.FindProperty("System.Windows.Forms.Form", "IsMdiContainer")!.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(Mapping.FindProperty("System.Windows.Forms.Form", "MdiChildrenMinimizedAnchorBottom")!.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(Mapping.FindEvent("System.Windows.Forms.Form", "MdiChildActivate")!.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(Mapping.FindProperty("System.Windows.Forms.MenuStrip", "MdiWindowListItem")!.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(Mapping.FindType("System.Windows.Forms.MdiClient")!.Target, Is.EqualTo("MdiClient"));
    });
  }

  [Test]
  public void Given_ADerivedType_Then_MembersFallThroughToItsBaseEntries() {
    Assert.Multiple(() => {
      Assert.That(Mapping.FindProperty("CheckBox", "Anchor")!.Target, Is.EqualTo("Anchor"), "from Control");
      Assert.That(Mapping.FindProperty("CheckBox", "UseVisualStyleBackColor")!.Kind, Is.EqualTo(WinFormsMemberKind.Drop), "from ButtonBase");
      Assert.That(Mapping.FindMethod("Form", "SuspendLayout")!.Kind, Is.EqualTo(WinFormsMemberKind.Same));
      Assert.That(Mapping.FindProperty("ContextMenuStrip", "Anchor"), Is.Null, "a component inherits no control members");
      Assert.That(Mapping.FindProperty("Button", "NoSuchProperty"), Is.Null);
      Assert.That(Mapping.FindType("ToolStripOverflow")!.IsSupported, Is.False);
      Assert.That(Mapping.FindType("ToolStripPanelRow")!.IsSupported, Is.True, "#349");
      Assert.That(Mapping.FindType("ThreadExceptionDialog")!.IsSupported, Is.True, "#609");
      Assert.That(Mapping.FindProperty("ComboBox", "DisplayMember")!.Kind, Is.EqualTo(WinFormsMemberKind.Same), "#445, from ListControl");
      Assert.That(Mapping.FindMethod("ErrorProvider", "SetError")!.Kind, Is.EqualTo(WinFormsMemberKind.Same), "#347");
      Assert.That(Mapping.FindEnum("FormBorderStyle")!.Map("Fixed3D"), Is.EqualTo("FixedSingle"));
      Assert.That(Mapping.FindEnum("DialogResult")!.Map("NoSuchValue"), Is.Null);
    });
  }

  [Test]
  public void Given_EveryWinFormsToolboxType_Then_TheTableHasAnEntry() {
    // Coverage is measurable only if no designable type is silently missing: every public, concrete
    // component class of System.Windows.Forms needs an entry, mapped or not.
    var reference = WinFormsReference.Instance;
    var component = reference.Source("System.ComponentModel.Component")!;
    var forms = reference.WinForms.References.Select(reference.WinForms.GetAssemblyOrModuleSymbol)
      .OfType<Microsoft.CodeAnalysis.IAssemblySymbol>().Single(a => a.Name == "System.Windows.Forms");
    var missing = forms.GlobalNamespace.GetNamespaceMembers().Single(n => n.Name == "System").GetNamespaceMembers().Single(n => n.Name == "Windows")
      .GetNamespaceMembers().Single(n => n.Name == "Forms").GetTypeMembers()
      .Where(t => t.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public && t is { IsAbstract: false, TypeKind: Microsoft.CodeAnalysis.TypeKind.Class })
      .Where(t => Derives(t, component))
      .Select(t => t.ToDisplayString())
      .Where(name => Mapping.FindType(name) is null)
      .Order(StringComparer.Ordinal)
      .ToList();

    Assert.That(missing, Is.Empty);
  }

  [Test]
  public void Given_TheTable_Then_TheCommittedCoverageDocumentIsCurrent() {
    var expected = WinFormsCoverage.Render(Mapping, WinFormsReference.Instance).ReplaceLineEndings("\n");

    Assert.That(GeneratedDocument.Problem(RepositoryRoot(), "docs/winforms-import.md", expected), Is.Null);
  }

  [Test]
  public void Given_CorpusBaselineRows_Then_TypesCountPerSourceFormAndMembersForTheDeclaringType() {
    var mapping = new WinFormsMapping(1, [
      new("System.Windows.Forms.Control", null, "Control") { IsBase = true, Properties = [new("Font", WinFormsMemberKind.Convert, "Font"), new("Tag", WinFormsMemberKind.Same, "Tag")] },
      new("System.Windows.Forms.Label", "System.Windows.Forms.Control", "Label") { Properties = [new("Text", WinFormsMemberKind.Same, "Text"), new("UseMnemonic", WinFormsMemberKind.Unsupported)] },
      new("System.Windows.Forms.Button", "System.Windows.Forms.Control", "Button"),
      new("System.Windows.Forms.StatusBar", "System.Windows.Forms.Control", null),
    ], []);

    var uses = ImportCorpusCoverage.Analyze(mapping, [
      "A.Designer.cs | source | Label | 2",
      "B.Designer.cs | source | Label | 1",
      "A.Designer.cs | source | StatusBar | 1",
      "A.Designer.cs | Label.Font | Convert | 2",
      "A.Designer.cs | this.label1.Text | Mapped | 1",
      "A.Designer.cs | component | Label | 2",
    ]).ToDictionary(u => u.Type.Name);

    Assert.Multiple(() => {
      Assert.That(uses.Keys, Is.EquivalentTo(new[] { "Control", "Label", "Button" }), "unsupported types have no mapped rows to test");
      Assert.That(uses["Label"].Forms, Is.EquivalentTo(new[] { "A.Designer.cs", "B.Designer.cs" }));
      Assert.That(uses["Button"].Forms, Is.Empty);
      Assert.That(uses["Control"].Used, Is.EqualTo(new[] { "Font" }), "Font is declared on Control");
      Assert.That(uses["Control"].Unused, Is.EqualTo(new[] { "Tag" }));
      Assert.That(uses["Label"].Unused, Is.EqualTo(new[] { "Text" }), "a source expression is no member row; unsupported rows are not mapped");
    });
  }

  [Test]
  public void Given_VisualScores_Then_TheCoverageDocumentListsTheFormsWorstFirst() {
    var text = ImportCorpusCoverage.Render(Mapping, new Dictionary<string, string[]>(), [
      "grid | Main.Designer.cs | 0.912 | 5/6",
      "matching | Form1.Designer.cs | 0.400 | 1/3",
    ]);
    Assert.Multiple(() => {
      Assert.That(text, Does.Contain("## Original against conversion"));
      Assert.That(text, Does.Contain("| matching | `Form1.Designer.cs` | 0.400 | 1/3 |"));
      Assert.That(text.IndexOf("Form1.Designer.cs", StringComparison.Ordinal), Is.LessThan(text.IndexOf("Main.Designer.cs", StringComparison.Ordinal)));
      Assert.That(ImportCorpusCoverage.Render(Mapping, new Dictionary<string, string[]>(), []), Does.Contain("No scores recorded yet."));
    });
  }

  [Test]
  public void Given_TheCorpusBaselines_Then_TheCommittedCorpusCoverageDocumentIsCurrent() {
    var root = RepositoryRoot();
    var expected = ImportCorpusCoverage.Render(Mapping, ImportCorpusCoverage.Baselines(root), ImportCorpusCoverage.VisualScores(root)).ReplaceLineEndings("\n");

    Assert.That(GeneratedDocument.Problem(root, "docs/import-corpus-coverage.md", expected), Is.Null);
  }

  [Test]
  public void Given_TheCoverage_Then_StatusesFollowTheOwnMembers() {
    var reference = WinFormsReference.Instance;

    Assert.Multiple(() => {
      Assert.That(WinFormsCoverage.Of(Mapping.FindType("ToolStripOverflow")!, reference).Status, Is.EqualTo(WinFormsCoverage.Status.Unsupported));
      Assert.That(WinFormsCoverage.Of(Mapping.FindType("ThreadExceptionDialog")!, reference).Status, Is.EqualTo(WinFormsCoverage.Status.Mapped), "#609");
      Assert.That(WinFormsCoverage.Of(Mapping.FindType("BindingSource")!, reference).Status, Is.EqualTo(WinFormsCoverage.Status.Mapped), "#348");
      Assert.That(WinFormsCoverage.Of(Mapping.FindType("BindingNavigator")!, reference).Status, Is.EqualTo(WinFormsCoverage.Status.Mapped), "#348");
      Assert.That(WinFormsCoverage.Of(Mapping.FindType("HScrollBar")!, reference).Status, Is.EqualTo(WinFormsCoverage.Status.Mapped));
      Assert.That(WinFormsCoverage.Of(Mapping.FindType("DataGrid")!, reference).Status, Is.EqualTo(WinFormsCoverage.Status.Mapped), "#762");
      Assert.That(WinFormsCoverage.Of(Mapping.FindType("ListBox")!, reference).Properties.Single(p => p.Name == "Items").IsHandled, Is.True, "through Items.AddRange");
    });
  }

  [Test]
  public void Given_TheTable_Then_NoMemberWithAToolkitCounterpartIsLeftUnmapped() {
    var unmapped = WinFormsCoverage.UnmappedCounterparts(Mapping, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.That(unmapped, Is.Empty, "The toolkit has these members; map them in WinFormsMapping.Data.cs:" + Environment.NewLine + string.Join(Environment.NewLine, unmapped));
  }

  [Test]
  public void Given_AMemberTheToolkitHasButTheTableDoesNotList_Then_TheCheckNamesIt() {
    var control = Mapping.FindType("Control")!;
    var bogus = new WinFormsMapping(1, [
      .. Mapping.Types.Where(t => t != control),
      control with { Properties = [.. control.Properties.Where(p => p.Source != "Visible")], Events = [.. control.Events.Where(e => e.Source != "Click")] },
    ], Mapping.Enums);

    var unmapped = WinFormsCoverage.UnmappedCounterparts(bogus, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.That(unmapped, Is.SupersetOf(new[] { "Control.Visible", "Control.Click" }));
  }

  [Test]
  public void Given_TheTable_Then_CoverageDoesNotFallBehindTheBaseline() {
    var path = Path.Combine(RepositoryRoot(), "NativeForms.Design.Tests", "Import", "WinFormsCoverage.baseline");
    var current = WinFormsCoverage.Measure(Mapping, WinFormsReference.Instance);
    var mode = GeneratedDocument.Current;
    if (!File.Exists(path) && mode == GeneratedDocument.Mode.Rewrite)
      File.WriteAllText(path, WinFormsCoverage.Write(current));

    Assert.That(File.Exists(path), Is.True, $"{path} is missing; write it with NATIVEFORMS_REGENERATE_DOCS=1.");
    var committed = WinFormsCoverage.Read(File.ReadAllText(path));
    var comparison = WinFormsCoverage.Compare(committed, current);

    // A regression fails in every mode; an improvement the committed baseline does not hold yet is the refresh's to write.
    Assert.That(comparison.Worse, Is.Empty,
      "WinForms import coverage regressed (if that is deliberate, edit WinFormsCoverage.baseline by hand):" + Environment.NewLine + string.Join(Environment.NewLine, comparison.Worse));
    if (mode == GeneratedDocument.Mode.Rewrite && !comparison.IsUnchanged) {
      File.WriteAllText(path, WinFormsCoverage.Write(current));
      return;
    }

    if (mode == GeneratedDocument.Mode.Regenerate) {
      GeneratedDocument.Write(Path.Combine(GeneratedDocument.OutputFolder, "NativeForms.Design.Tests", "Import", "WinFormsCoverage.baseline"), WinFormsCoverage.Write(current));
      return;
    }

    Assert.That(comparison.IsUnchanged, Is.True,
      "WinForms import coverage improved; update WinFormsCoverage.baseline with NATIVEFORMS_REGENERATE_DOCS=1:" + Environment.NewLine
      + string.Join(Environment.NewLine, comparison.Better.Concat(comparison.Counts)));
  }

  [Test]
  public void Given_AMappedMemberThatIsNoLongerMapped_Then_TheRatchetNamesTheRegressedRow() {
    var control = Mapping.FindType("Control")!;
    var bogus = new WinFormsMapping(1, [
      .. Mapping.Types.Where(t => t != control),
      control with { Properties = [.. control.Properties.Where(p => p.Source != "Visible")] },
    ], Mapping.Enums);
    var before = WinFormsCoverage.Measure(Mapping, WinFormsReference.Instance);
    var after = WinFormsCoverage.Measure(bogus, WinFormsReference.Instance);

    var regression = WinFormsCoverage.Compare(before, after);
    var improvement = WinFormsCoverage.Compare(after, before);

    Assert.Multiple(() => {
      Assert.That(regression.Worse, Is.EqualTo(new[] { "member Control.Visible: mapped → not mapped" }));
      Assert.That(regression.Better, Is.Empty);
      Assert.That(regression.Counts, Has.Some.EqualTo($"members not mapped: {before.Counts["members not mapped"]} → {before.Counts["members not mapped"] + 1}"));
      Assert.That(improvement.Worse, Is.Empty);
      Assert.That(improvement.Better, Is.EqualTo(new[] { "member Control.Visible: not mapped → mapped" }));
      Assert.That(WinFormsCoverage.Compare(before, WinFormsCoverage.Read(WinFormsCoverage.Write(before))).IsUnchanged, Is.True, "round trip");
    });
  }

  [Test]
  public void Given_ATypeListedTwice_Then_TheTableIsRejected()
    => Assert.That(() => new WinFormsMapping(1, [Mapping.Types[0], Mapping.Types[0]], []), Throws.ArgumentException);

  private static bool Derives(Microsoft.CodeAnalysis.INamedTypeSymbol type, Microsoft.CodeAnalysis.INamedTypeSymbol root) {
    for (var t = type.BaseType; t is not null; t = t.BaseType)
      if (Microsoft.CodeAnalysis.SymbolEqualityComparer.Default.Equals(t, root))
        return true;

    return false;
  }

  private static string RepositoryRoot() {
    var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;

    return root?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
  }
}
