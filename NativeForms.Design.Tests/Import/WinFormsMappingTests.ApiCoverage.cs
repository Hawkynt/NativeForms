using static Hawkynt.NativeForms.Design.Tests.WinFormsApiCoverage;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#435: the runtime API coverage report, <c>docs/winforms-api-coverage.md</c>, and its ratchet.</summary>
internal sealed partial class WinFormsMappingTests {
  private const string Forms = "System.Windows.Forms.";

  private static readonly Lazy<IReadOnlyList<TypeRows>> _api = new(() => Classify(Mapping, GdiPlusMapping.Default, WinFormsReference.Instance));

  private static IReadOnlyList<TypeRows> Api => _api.Value;

  private static string N(int value) => value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

  private static Row RowOf(IReadOnlyList<TypeRows> types, string type, string id)
    => types.Single(t => t.Type == type).Members.Single(m => m.Id == id);

  [Test]
  public void Given_TheReferencePack_Then_TheCommittedApiCoverageDocumentIsCurrent() {
    var root = RepositoryRoot();
    var expected = Render(Api, WinFormsReference.Instance, ImportCorpusCoverage.Baselines(root)).ReplaceLineEndings("\n");

    Assert.That(GeneratedDocument.Problem(root, "docs/winforms-api-coverage.md", expected), Is.Null);
  }

  [Test]
  public void Given_TheReferencePack_Then_ApiCoverageDoesNotFallBehindTheBaseline() {
    var path = Path.Combine(RepositoryRoot(), "NativeForms.Design.Tests", "Import", "WinFormsApiCoverage.baseline");
    var current = Measure(Api);
    var mode = GeneratedDocument.Current;
    if (!File.Exists(path) && mode == GeneratedDocument.Mode.Rewrite)
      File.WriteAllText(path, Write(current));

    Assert.That(File.Exists(path), Is.True, $"{path} is missing; write it with NATIVEFORMS_REGENERATE_DOCS=1.");
    var comparison = Compare(Read(File.ReadAllText(path)), current);

    // A regression fails in every mode; an improvement the committed baseline does not hold yet is the refresh's to write.
    Assert.That(comparison.Worse, Is.Empty,
      "WinForms API coverage regressed (if that is deliberate, edit WinFormsApiCoverage.baseline by hand):" + Environment.NewLine + string.Join(Environment.NewLine, comparison.Worse));
    if (mode == GeneratedDocument.Mode.Rewrite && !comparison.IsUnchanged) {
      File.WriteAllText(path, Write(current));
      return;
    }

    if (mode == GeneratedDocument.Mode.Regenerate) {
      GeneratedDocument.Write(Path.Combine(GeneratedDocument.OutputFolder, "NativeForms.Design.Tests", "Import", "WinFormsApiCoverage.baseline"), Write(current));
      return;
    }

    Assert.That(comparison.IsUnchanged, Is.True,
      "WinForms API coverage improved; update WinFormsApiCoverage.baseline with NATIVEFORMS_REGENERATE_DOCS=1:" + Environment.NewLine
      + string.Join(Environment.NewLine, comparison.Better.Concat(comparison.Counts)));
  }

  [Test]
  public void Given_AMissingMemberThatGetsAMappingRow_Then_ItsStatusFlipsAndTheTotalsMove() {
    // Any property still missing on a mapped top-level type will do: the first one the report lists.
    var (type, member) = Api
      .Where(t => t.Type.StartsWith(Forms, StringComparison.Ordinal) && !t.Type[Forms.Length..].Contains('.') && Mapping.FindType(t.Type[Forms.Length..]) is not null)
      .SelectMany(t => t.Members.Where(m => m.Status == Status.Missing && m.Id.All(char.IsLetterOrDigit)).Select(m => (t.Type, m.Id)))
      .First(c => WinFormsReference.Instance.WinForms.GetTypeByMetadataName(c.Type)?.GetMembers(c.Id).OfType<Microsoft.CodeAnalysis.IPropertySymbol>().Any() == true);
    var mapped = Mapping.FindType(type[Forms.Length..])!;
    var withTarget = new WinFormsMapping(1, [
      .. Mapping.Types.Where(t => t != mapped),
      mapped with { Properties = [.. mapped.Properties, new(member, WinFormsMemberKind.Compat, member)] },
    ], Mapping.Enums);
    var after = Classify(withTarget, GdiPlusMapping.Default, WinFormsReference.Instance);
    var (was, now) = (Measure(Api), Measure(after));

    var improvement = Compare(was, now);
    Assert.Multiple(() => {
      Assert.That(RowOf(after, type, member), Is.EqualTo(new Row(type, member, Status.Mapped, "from `Hawkynt.NativeForms.WinForms`")));
      Assert.That(improvement.Worse, Is.Empty);
      Assert.That(improvement.Better, Is.EqualTo(new[] { $"member {type}.{member}: missing → mapped or rewritten" }));
      Assert.That(improvement.Counts, Is.EquivalentTo(new[] {
        $"members mapped: {was.Counts["members mapped"]} → {was.Counts["members mapped"] + 1}",
        $"members missing: {was.Counts["members missing"]} → {was.Counts["members missing"] - 1}",
      }));
      Assert.That(Render(after, WinFormsReference.Instance, new Dictionary<string, string[]>()),
        Does.Contain($"| missing | {N(now.Counts["types missing"])} | {N(now.Counts["members missing"])} | 0 |"));
    });
  }

  [Test]
  public void Given_AMappedMemberThatLosesItsMappingRow_Then_TheRatchetNamesTheRegressedRow() {
    var item = Mapping.FindType("MenuItem")!;
    var withoutShortcut = new WinFormsMapping(1, [
      .. Mapping.Types.Where(t => t != item),
      item with { Properties = [.. item.Properties.Where(p => p.Source != "Shortcut")] },
    ], Mapping.Enums);
    var before = Measure(Api);
    var after = Measure(Classify(withoutShortcut, GdiPlusMapping.Default, WinFormsReference.Instance));

    var regression = Compare(before, after);
    Assert.Multiple(() => {
      Assert.That(regression.Worse, Is.EqualTo(new[] { $"member {Forms}MenuItem.Shortcut: mapped or rewritten → missing" }));
      Assert.That(regression.Better, Is.Empty);
      Assert.That(Compare(after, before).Better, Is.EqualTo(new[] { $"member {Forms}MenuItem.Shortcut: missing → mapped or rewritten" }));
      Assert.That(Compare(before, Read(Write(before))).IsUnchanged, Is.True, "round trip");
    });
  }

  [Test]
  public void Given_ACorpusProjectCallingBeginInvoke_Then_TheReportListsItWithItsCallCount() {
    const string source = """
      using System;
      using System.Windows.Forms;

      class MainForm : Form {
        void Report(string text) {
          if (InvokeRequired) {
            BeginInvoke(new MethodInvoker(() => Text = text));
            return;
          }
          label.BeginInvoke(new MethodInvoker(() => label.Text = text));
          label.BeginInvoke(() => label.Text = "");
        }

        readonly Label label = new();
      }
      """;
    var uses = WinFormsApiUses.Count(WinFormsApiUses.Compile([("MainForm.cs", source)], WinFormsReference.Instance.WinForms.References));
    var baselines = new Dictionary<string, string[]> { ["sample"] = [.. WinFormsApiUses.Rows("App.csproj", uses)] };

    var report = Render(Api, WinFormsReference.Instance, baselines);

    Assert.Multiple(() => {
      Assert.That(uses, Does.ContainKey($"{Forms}Control.BeginInvoke(Delegate)").WithValue(2));
      Assert.That(uses, Does.ContainKey($"{Forms}Control.BeginInvoke(Action)").WithValue(1));
      Assert.That(uses, Does.ContainKey($"{Forms}Control.InvokeRequired").WithValue(1));
      Assert.That(uses, Does.ContainKey($"{Forms}Control.Text").WithValue(3));
      Assert.That(uses, Does.ContainKey($"{Forms}Control.Text (set)").WithValue(3));
      Assert.That(uses, Does.ContainKey($"{Forms}Label..ctor()").WithValue(1));
      Assert.That(RowOf(Api, Forms + "Control", "BeginInvoke(Delegate)").Status, Is.EqualTo(Status.Mapped));
      Assert.That(report, Does.Contain("`BeginInvoke(Action)` (1), `BeginInvoke(Delegate)` (2)"));
      Assert.That(report, Does.Contain("`Text` (3)"), "an assignment is a use of the member, counted once");
      Assert.That(report, Does.Contain("(1 samples counted)"));
    });
  }

  [Test]
  public void Given_AMemberOutOfScope_Then_ItsRowNamesWhy() {
    var createParams = RowOf(Api, Forms + "Control", "CreateParams");
    var report = Render(Api, WinFormsReference.Instance, new Dictionary<string, string[]>());

    Assert.Multiple(() => {
      Assert.That(createParams.Status, Is.EqualTo(Status.OutOfScope));
      Assert.That(createParams.Detail, Does.Contain("window class"));
      Assert.That(report, Does.Contain($"`CreateParams`: {createParams.Detail}"));
      Assert.That(Api.SelectMany(t => t.Members.Prepend(t.Self)).Where(r => r.Status == Status.OutOfScope && string.IsNullOrWhiteSpace(r.Detail)).Select(r => r.Key), Is.Empty,
        "every out-of-scope row gives its reason");
    });
  }

  [Test]
  public void Given_TheScrollableBase_Then_NamingItIsRewrittenToAPanelBase() {
    var self = Api.Single(t => t.Type == Forms + "ScrollableControl").Self;

    Assert.Multiple(() => {
      Assert.That(self.Status, Is.EqualTo(Status.Rewritten));
      Assert.That(self.Detail, Does.Contain("`Panel`"));
    });
  }

  [Test]
  public void Given_TheTypedDragAndTheKeyedDragRaiser_Then_TheDragIsMappedAndTheRaiserOutOfScopeAsItsSiblings() {
    var raiser = RowOf(Api, Forms + "Control", "RaiseDragEvent(object, DragEventArgs)");

    Assert.Multiple(() => {
      Assert.That(RowOf(Api, Forms + "Control", "DoDragDropAsJson<T>(T, DragDropEffects)").Status, Is.EqualTo(Status.Mapped));
      Assert.That(RowOf(Api, Forms + "Control", "DoDragDropAsJson<T>(T, DragDropEffects, Bitmap, Point, bool)").Status, Is.EqualTo(Status.Mapped));
      Assert.That(raiser.Status, Is.EqualTo(Status.OutOfScope));
      Assert.That(raiser.Detail, Is.EqualTo(RowOf(Api, Forms + "Control", "RaiseKeyEvent(object, KeyEventArgs)").Detail));
    });
  }

  [TestCase("Graphics", "FromHdc(nint)")]
  [TestCase("Graphics", "GetHdc()")]
  [TestCase("Graphics", "ReleaseHdc(nint)")]
  [TestCase("Graphics", "FromHdcInternal(nint)")]
  [TestCase("IDeviceContext", "GetHdc()")]
  [TestCase("Brush", "SetNativeBrush(nint)")]
  [TestCase("Region", "GetHrgn(Graphics)")]
  [TestCase("Image", "FromHbitmap(nint)")]
  [TestCase("Bitmap", "GetHbitmap()")]
  [TestCase("Bitmap", "GetHicon()")]
  [TestCase("Bitmap", "FromHicon(nint)")]
  [TestCase("Icon", "Handle")]
  [TestCase("Icon", "FromHandle(nint)")]
  [TestCase("BufferedGraphics", "Render(nint)")]
  [TestCase("BufferedGraphicsContext", "Allocate(nint, Rectangle)")]
  public void Given_AGdiPlusMemberThatTakesOrMakesAWin32Handle_Then_ItIsOutOfScopeWithItsReason(string type, string member) {
    var row = RowOf(Api, "System.Drawing." + type, member);

    Assert.Multiple(() => {
      Assert.That(row.Status, Is.EqualTo(Status.OutOfScope), row.Detail);
      Assert.That(row.Detail, Does.Contain("Win32 GDI handles"));
    });
  }

  [TestCase("PaperKind")]
  [TestCase("PaperSource")]
  [TestCase("PaperSourceKind")]
  [TestCase("PrinterResolution")]
  [TestCase("PrinterResolutionKind")]
  [TestCase("PrinterUnit")]
  [TestCase("PrinterUnitConvert")]
  [TestCase("PageSettings")]
  [TestCase("PrinterSettings")]
  [TestCase("PrinterSettings.PaperSizeCollection")]
  [TestCase("PrinterSettings.PaperSourceCollection")]
  [TestCase("PrinterSettings.PrinterResolutionCollection")]
  [TestCase("PrinterSettings.StringCollection")]
  [TestCase("MarginsConverter")]
  public void Given_APrinterSettingsType_Then_NoneOfItsMembersIsMissing(string type) {
    // #767: the printer's capabilities, trays, resolutions and units have counterparts; the DEVMODE handles and the
    // property grid's converter are out of scope with their reason.
    var rows = Api.Single(t => t.Type == "System.Drawing.Printing." + type);

    Assert.That(rows.Members.Prepend(rows.Self).Where(r => r.Status == Status.Missing).Select(r => r.Key), Is.Empty);
  }

  [TestCase("System.Drawing.Printing.PrintController")]
  [TestCase("System.Drawing.Printing.StandardPrintController")]
  [TestCase("System.Drawing.Printing.PreviewPrintController")]
  [TestCase("System.Drawing.Printing.PreviewPageInfo")]
  [TestCase("System.Drawing.Printing.PrintDocument")]
  [TestCase(Forms + "PrintControllerWithStatusDialog")]
  public void Given_APrintControllerType_Then_NoneOfItsMembersIsMissing(string type) {
    // #767: a document prints through a controller: the standard one, a preview, one of the application's own or one with a status window.
    var rows = Api.Single(t => t.Type == type);

    Assert.That(rows.Members.Prepend(rows.Self).Where(r => r.Status == Status.Missing).Select(r => r.Key), Is.Empty);
  }

  [Test]
  public void Given_ThePrintingGroup_Then_NoMemberIsMissing() {
    // #767 closes: every printing member WinForms code uses has a counterpart or is out of scope with its reason.
    var missing = Api.SelectMany(t => t.Members.Prepend(t.Self)).Where(r => r.Status == Status.Missing && GroupOf(r).Issue == 767).Select(r => r.Key);

    Assert.That(missing, Is.Empty);
  }

  [TestCase("PageSettings", "SetHdevmode(nint)")]
  [TestCase("PageSettings", "CopyToHdevmode(nint)")]
  [TestCase("PrinterSettings", "GetHdevmode()")]
  [TestCase("PrinterSettings", "GetHdevnames()")]
  [TestCase("PrinterSettings", "SetHdevnames(nint)")]
  public void Given_APrintingMemberThatTakesOrMakesADevmodeHandle_Then_ItIsOutOfScopeWithItsReason(string type, string member) {
    var row = RowOf(Api, "System.Drawing.Printing." + type, member);

    Assert.Multiple(() => {
      Assert.That(row.Status, Is.EqualTo(Status.OutOfScope), row.Detail);
      Assert.That(row.Detail, Does.Contain("DEVMODE"));
    });
  }

  [TestCase("System.Drawing.Graphics", "CopyFromScreen(int, int, int, int, Size)", "screen")]
  [TestCase("System.Drawing.Graphics", "GetContextInfo()", "device-context")]
  [TestCase("System.Drawing.Graphics", "AddMetafileComment(byte[])", "Metafiles")]
  [TestCase("System.Drawing.Imaging.Metafile", ".ctor(string)", "Metafiles")]
  [TestCase("System.Drawing.Text.InstalledFontCollection", ".ctor()", "font families")]
  [TestCase("System.Drawing.Text.PrivateFontCollection", "AddMemoryFont(nint, int)", "font families")]
  [TestCase("System.Drawing.FontFamily", "Families", "font families")]
  [TestCase("System.Drawing.FontFamily", "GetFamilies(Graphics)", "font families")]
  [TestCase("System.Drawing.ToolboxBitmapAttribute", ".ctor(Type, string)", "toolbox")]
  [TestCase("System.Drawing.Icon", "ExtractIcon(string, int, int)", "executables")]
  [TestCase("System.Drawing.StringFormat", "SetDigitSubstitution(int, StringDigitSubstitute)", "Digits")]
  [TestCase("System.Windows.Forms.ControlPaint", "CreateHBitmapColorMask(Bitmap, nint)", "Win32 GDI handles")]
  public void Given_AGdiPlusMemberWithNoCounterpartForGood_Then_ItIsOutOfScopeWithItsReason(string type, string member, string reason) {
    var row = RowOf(Api, type, member);

    Assert.Multiple(() => {
      Assert.That(row.Status, Is.EqualTo(Status.OutOfScope), row.Detail);
      Assert.That(row.Detail, Does.Contain(reason));
    });
  }

  [TestCase("ImageIndexConverter", "TypeConverter")]
  [TestCase("ImageKeyConverter", "TypeConverter")]
  [TestCase("LinkConverter", "TypeConverter")]
  [TestCase("LinkArea.LinkAreaConverter", "TypeConverter")]
  [TestCase("OpacityConverter", "TypeConverter")]
  [TestCase("SelectionRangeConverter", "TypeConverter")]
  [TestCase("AmbientProperties", "ActiveX")]
  [TestCase("IComponentEditorPageSite", "design-time")]
  [TestCase("IFileReaderService", "design-time")]
  [TestCase("RelatedImageListAttribute", "design-time")]
  [TestCase("DockingAttribute", "design-time")]
  [TestCase("DockingBehavior", "design-time")]
  [TestCase("IWindowTarget", "window procedure")]
  [TestCase("PreProcessControlState", "message preprocessing")]
  [TestCase("StructFormat", "not used")]
  [TestCase("LinkState", "no public WinForms member")]
  [TestCase("ICommandExecutor", "no public WinForms member")]
  [TestCase("WindowsFormsSection", "app.config")]
  [TestCase("FrameStyle", "DrawReversibleFrame")]
  [TestCase("OwnerDrawPropertyBag", "GetItemRenderStyles")]
  [TestCase("IDataGridViewEditingCell", "custom cell")]
  [TestCase("IAsyncDropTarget", "asynchronous drop")]
  public void Given_ARemainingTypeWithoutACounterpart_Then_ItIsOutOfScopeWithItsReason(string type, string reason) {
    var types = Api.Where(t => t.Type == Forms + type).ToList();

    Assert.That(types, Has.Count.EqualTo(1), type);
    var self = types[0].Self;
    Assert.Multiple(() => {
      Assert.That(self.Status, Is.EqualTo(Status.OutOfScope), self.Detail);
      Assert.That(self.Detail, Does.Contain(reason));
    });
  }

  [TestCase("ResXDataNode")]
  [TestCase("ResXFileRef")]
  [TestCase("ResXFileRef.Converter")]
  [TestCase("ResXResourceReader")]
  [TestCase("ResXResourceSet")]
  [TestCase("ResXResourceWriter")]
  public void Given_TheResXTypes_Then_TheyAreOutOfScopeAsTheyCreateTypesByName(string type) {
    var self = Api.Single(t => t.Type == "System.Resources." + type).Self;

    Assert.Multiple(() => {
      Assert.That(self.Status, Is.EqualTo(Status.OutOfScope), self.Detail);
      Assert.That(self.Detail, Does.Contain("NativeAOT forbids"));
    });
  }

  [TestCase("System.Drawing.FontConverter", "reflection")]
  [TestCase("System.Drawing.FontConverter.FontNameConverter", "reflection")]
  [TestCase("System.Drawing.ImageConverter", "reflection")]
  [TestCase("System.Drawing.Graphics.EnumerateMetafileProc", "Metafiles")]
  [TestCase("System.Drawing.Imaging.MetafileType", "Metafiles")]
  [TestCase("System.Drawing.StringDigitSubstitute", "Digits")]
  [TestCase("System.Drawing.StringUnit", "StringUnit")]
  [TestCase("System.Drawing.Imaging.ColorPalette", "palettes")]
  [TestCase("System.Drawing.Imaging.DitherType", "palettes")]
  public void Given_AGdiPlusTypeWithNoCounterpartForGood_Then_ItAndItsMembersAreOutOfScopeWithItsReason(string type, string reason) {
    var rows = Api.Single(t => t.Type == type);

    Assert.Multiple(() => {
      Assert.That(rows.Self.Status, Is.EqualTo(Status.OutOfScope), rows.Self.Detail);
      Assert.That(rows.Self.Detail, Does.Contain(reason));
      Assert.That(rows.Members.Where(static m => m.Status != Status.OutOfScope).Select(static m => m.Id), Is.Empty);
    });
  }

  [Test]
  public void Given_AStripMemberWinFormsHidesFromCode_Then_ItIsOutOfScope() {
    var gripStyle = RowOf(Api, Forms + "ToolStripDropDown", "GripStyle");
    var tabIndex = RowOf(Api, Forms + "ToolStripDropDown", "TabIndex");
    var reorder = RowOf(Api, Forms + "ToolStrip", "AllowItemReorder");

    Assert.Multiple(() => {
      Assert.That(gripStyle.Status, Is.EqualTo(Status.OutOfScope));
      Assert.That(gripStyle.Detail, Does.Contain("EditorBrowsable(Never)"));
      Assert.That(tabIndex.Status, Is.EqualTo(Status.OutOfScope));
      Assert.That(reorder.Status, Is.EqualTo(Status.Mapped), "a member WinForms shows stays a member to map");
    });
  }

  [Test]
  public void Given_AStripMemberOfAPartNativeFormsDoesNotHave_Then_ItIsOutOfScopeWithItsReason() {
    var opacity = RowOf(Api, Forms + "ToolStripDropDown", "Opacity");
    var keyDown = RowOf(Api, Forms + "ToolStripDropDown", "KeyDown");
    var parent = RowOf(Api, Forms + "ToolStrip", "SetItemParent(ToolStripItem, ToolStrip)");
    var bar = RowOf(Api, Forms + "ToolStripProgressBar", "ProgressBar");

    Assert.Multiple(() => {
      Assert.That(opacity.Status, Is.EqualTo(Status.OutOfScope));
      Assert.That(opacity.Detail, Does.Contain("menu engine"));
      Assert.That(keyDown.Status, Is.EqualTo(Status.OutOfScope));
      Assert.That(keyDown.Detail, Does.Contain("ProcessDialogKey"));
      Assert.That(parent.Status, Is.EqualTo(Status.OutOfScope));
      Assert.That(parent.Detail, Does.Contain("`Items`"));
      Assert.That(bar.Status, Is.EqualTo(Status.OutOfScope));
      Assert.That(bar.Detail, Does.Contain("gauge"));
    });
  }

  [Test]
  public void Given_TheCoverage_Then_EveryMissingRowBelongsToAGroupWithAnIssue() {
    var missing = Api.SelectMany(t => t.Members.Prepend(t.Self)).Where(r => r.Status == Status.Missing).ToList();

    Assert.Multiple(() => {
      Assert.That(missing.Select(GroupOf).Where(g => g.Issue <= 0).Select(g => g.Name).Distinct(), Is.Empty);
      Assert.That(GroupOf(RowOf(Api, Forms + "ToolStripRenderer", "DrawToolStripPanelBackground(ToolStripPanelRenderEventArgs)")).Issue, Is.EqualTo(349), "a panel member waits for the panels");
      Assert.That(GroupOf(RowOf(Api, Forms + "ToolStripManager", "SaveSettings(Form)")).Issue, Is.EqualTo(349));
      Assert.That(RowOf(Api, Forms + "ToolStrip", "LayoutSettings").Status, Is.EqualTo(Status.Mapped), "a strip hands out its flow or grid settings");
      Assert.That(RowOf(Api, Forms + "ToolStrip", "CreateLayoutSettings(ToolStripLayoutStyle)").Status, Is.EqualTo(Status.Mapped));
      Assert.That(RowOf(Api, Forms + "ToolStripItemTextRenderEventArgs", "TextFormat").Status, Is.EqualTo(Status.Mapped), "TextFormatFlags is in the core");
      Assert.That(RowOf(Api, Forms + "ToolStripTextBox", "GetLineFromCharIndex(int)").Status, Is.EqualTo(Status.Mapped), "the text box's character queries forward to the hosted text box");
      Assert.That(Api.Single(t => t.Type == Forms + "ToolStripTextBox").Members.Where(m => m.Id == "AutoCompleteCustomSource (set)"), Is.Empty, "the setter forwards to the text box's");
      Assert.That(GroupOf(RowOf(Api, Forms + "ToolStripRenderer", "CreateDisabledImage(Image)")).Issue, Is.EqualTo(761), "the rest of the type stays");
      Assert.That(Groups.Select(g => g.Issue), Is.Unique, "one group per issue");
      Assert.That(RowOf(Api, Forms + "ToolStripItem", "DoDragDrop(object, DragDropEffects, Bitmap, Point, bool)").Status, Is.EqualTo(Status.Mapped), "an item drags with an image as a control does");
      Assert.That(Api.SelectMany(t => t.Members.Prepend(t.Self)).Select(r => r.Key), Is.Unique, "every row has a key of its own");
      Assert.That(GroupOf(Forms + "TreeNode").Name, Does.StartWith("Lists"));
      Assert.That(GroupOf(Forms + "DataGridViewColumn").Issue, Is.EqualTo(715), "the grid before the removed DataGrid");
      Assert.That(GroupOf(Forms + "Control.ControlAccessibleObject").Issue, Is.EqualTo(269), "accessibility before Control");
      Assert.That(GroupOf("System.Drawing.Printing.PrinterResolution").Name, Is.EqualTo("Printing"), "printing before GDI+");
      Assert.That(GroupOf(Forms + "ToolStripPanelRow").Issue, Is.EqualTo(349), "the container's panels before the strips");
      Assert.That(GroupOf(Forms + "ToolStripContentPanelRenderEventArgs").Issue, Is.EqualTo(349));
      Assert.That(GroupOf(Forms + "ToolStripRenderer").Issue, Is.EqualTo(761));
    });
  }

  [TestCase("FlatButtonAppearance", "BorderColor")]
  [TestCase("FlatButtonAppearance", "BorderSize")]
  [TestCase("FlatButtonAppearance", "CheckedBackColor")]
  [TestCase("FlatButtonAppearance", "MouseDownBackColor")]
  [TestCase("FlatButtonAppearance", "MouseOverBackColor")]
  [TestCase("FlatButtonAppearance", TypeId)]
  [TestCase("Button", "NotifyDefault(bool)")]
  [TestCase("ButtonBase", "IsDefault")]
  [TestCase("ButtonBase", "OnRequestCommandExecute(EventArgs)")]
  [TestCase("ButtonBase", "ResetFlagsandPaint()")]
  [TestCase("IButtonControl", TypeId)]
  [TestCase("IButtonControl", "DialogResult")]
  [TestCase("IButtonControl", "NotifyDefault(bool)")]
  [TestCase("IButtonControl", "PerformClick()")]
  public void Given_AButtonMemberOfTheRemainingGroup_Then_ItIsMapped(string type, string id) {
    var row = id == TypeId ? Api.Single(t => t.Type == Forms + type).Self : RowOf(Api, Forms + type, id);

    Assert.That(row.Status, Is.EqualTo(Status.Mapped), row.Detail);
  }

  [TestCase(TypeId)]
  [TestCase("Left")]
  [TestCase("Top")]
  [TestCase("Right")]
  [TestCase("Bottom")]
  [TestCase("Middle")]
  [TestCase("All")]
  public void Given_Border3DSide_Then_ItMapsToTheCompatibilityPackage(string id) {
    var row = id == TypeId ? Api.Single(t => t.Type == Forms + "Border3DSide").Self : RowOf(Api, Forms + "Border3DSide", id);

    Assert.That(row.Status, Is.EqualTo(Status.Mapped), row.Detail);
  }

  [Test]
  public void Given_TheMembersTheIssueNames_Then_EachHasARowAndNoneIsMissing() {
    // #435 names these: each has a row, and none is missing any more (ProcessCmdKey came with #770).
    string[] named = [
      "Control.Invoke(Delegate)", "Control.BeginInvoke(Delegate)", "Control.InvokeRequired", "Control.CreateGraphics()", "Control.SetStyle(ControlStyles, bool)",
      "Control.WndProc(ref Message)", "Control.DefWndProc(ref Message)", "Control.ProcessCmdKey(ref Message, Keys)", "Application.Run(Form)", "Application.DoEvents()",
      "MessageBox.Show(string)", "Clipboard.SetText(string)", "Cursor.Current", "Cursors.WaitCursor", "SendKeys.Send(string)", "Screen.PrimaryScreen",
      "SystemInformation.DoubleClickTime", "ControlPaint.DrawBorder3D(Graphics, Rectangle)", "TextRenderer.MeasureText(string, Font)",
      "IMessageFilter.PreFilterMessage(ref Message)", "Application.AddMessageFilter(IMessageFilter)", "ToolStripManager.Renderer",
    ];
    var rows = Api.SelectMany(t => t.Members.Prepend(t.Self)).ToDictionary(r => r.Key, StringComparer.Ordinal);

    Assert.Multiple(() => {
      Assert.That(named.Where(n => !rows.ContainsKey(Forms + n)), Is.Empty, "no row");
      Assert.That(named.Where(n => rows.TryGetValue(Forms + n, out var row) && row.Status == Status.Missing), Is.Empty);
      Assert.That(GroupOf(Forms + "Control").Issue, Is.EqualTo(770));
    });
  }

  [Test]
  public void Given_TheRuntimeSampleThatConvertsWithNothingGuarded_Then_NoMemberItUsesIsMissing() {
    // The oracle: tests/import-corpus/runtime converts with no statement guarded or broken (WinFormsRuntimeApi.baseline),
    // so the report must not call any member it uses missing.
    var sources = WinFormsRuntimeApiTests.Sources().Select(static s => (s.Key, s.Value));
    var uses = WinFormsApiUses.Count(WinFormsApiUses.Compile(sources, WinFormsReference.Instance.WinForms.References));
    var rows = Api.SelectMany(t => t.Members.Prepend(t.Self)).ToList();
    var weights = Weigh(rows, Uses(new Dictionary<string, string[]> { ["runtime"] = [.. WinFormsApiUses.Rows("RuntimeApi.csproj", uses)] }));

    Assert.That(uses, Has.Count.GreaterThan(100), "the sample uses the runtime API");
    Assert.That(rows.Where(r => r.Status == Status.Missing && weights.GetValueOrDefault(r.Key)?.Count > 0).Select(r => $"{r.Key}: {r.Detail}"), Is.Empty);
  }

  [Test]
  public void Given_BaselineApiRows_Then_UsesSumOverSamplesAndAssignmentsCountForTheMember() {
    var baselines = new Dictionary<string, string[]> {
      ["one"] = ["App.sln | build | Succeeded | 1", $"App.sln | api | {Forms}Control.Text | 2", $"App.sln | api | {Forms}Control.Text (set) | 3", $"App.sln | api | {Forms}Control.Parent (set) | 1"],
      ["two"] = [$"Two.sln | api | {Forms}Control.Text | 4", "Main.cs | open | Succeeded | 1", $"Two.sln | api | {Forms}Nowhere.Member | 5"],
    };
    var uses = Uses(baselines);
    Row[] rows = [new(Forms + "Control", "Text", Status.Mapped, null), new(Forms + "Control", "Parent", Status.Mapped, null), new(Forms + "Control", "Parent (set)", Status.Missing, null)];

    var weights = Weigh(rows, uses);

    Assert.Multiple(() => {
      Assert.That(uses[$"{Forms}Control.Text"].Count, Is.EqualTo(6));
      Assert.That(uses[$"{Forms}Control.Text"].Samples, Is.EqualTo(new[] { "one", "two" }));
      Assert.That(uses, Has.Count.EqualTo(4));
      Assert.That(weights[$"{Forms}Control.Text"].Count, Is.EqualTo(6), "the assignments are among the uses of Text already: it has no row of its own for them");
      Assert.That(weights[$"{Forms}Control.Parent (set)"].Count, Is.EqualTo(1));
      Assert.That(weights.ContainsKey($"{Forms}Control.Parent"), Is.False);
      Assert.That(weights[""].Count, Is.EqualTo(5), "a key without a row");
    });
  }

  [Test]
  public void Given_AnInheritedMemberUsedThroughADerivedTypeWhoseCounterpartHasIt_Then_ThatUseIsMapped() {
    const string source = """
      using System.Drawing;
      using System.Windows.Forms;

      class Settings : Form {
        void Pick(DataGridView grid) {
          _ = grid.Columns.IsReadOnly;
          _ = grid.Rows[0].Cells.IsReadOnly;
        }
      }
      """;
    var uses = WinFormsApiUses.Count(WinFormsApiUses.Compile([("Settings.cs", source)], WinFormsReference.Instance.WinForms.References));
    var all = Api.SelectMany(t => t.Members.Prepend(t.Self)).ToList();

    var weights = Weigh(all, Uses(new Dictionary<string, string[]> { ["sample"] = [.. WinFormsApiUses.Rows("App.csproj", uses)] }));

    const string member = "IsReadOnly";
    var names = RowOf(Api, Forms + "BaseCollection", member);
    Assert.Multiple(() => {
      Assert.That(uses, Does.ContainKey($"{Forms}BaseCollection.{member}").WithValue(2));
      Assert.That(uses, Does.ContainKey($"{Forms}BaseCollection.{member} on {Forms}DataGridViewColumnCollection").WithValue(1));
      Assert.That(uses, Does.ContainKey($"{Forms}BaseCollection.{member} on {Forms}DataGridViewCellCollection").WithValue(1));
      Assert.That(names.Status, Is.EqualTo(Status.Missing));
      Assert.That(names.On, Does.Contain(Forms + "DataGridViewColumnCollection").And.Not.Contain(Forms + "DataGridViewCellCollection"));
      Assert.That(weights[names.Key].Count, Is.EqualTo(1), "only the use on the cell collection is missing");
      Assert.That(weights[ThroughDerived].Count, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_APropertyReadToCallAMethodAMappingRowRewrites_Then_ThatUseIsRewritten() {
    // DataGrid.TableStyles is not mapped onto the grid that stands for a data grid; TableStyles.Add has a mapping row (#468).
    const string source = """
      using System.Windows.Forms;

      class Grid {
        readonly DataGrid grid = new();

        int Fill(DataGridTableStyle style) {
          grid.TableStyles.Add(style);
          return grid.TableStyles.Count;
        }
      }
      """;
    var uses = WinFormsApiUses.Count(WinFormsApiUses.Compile([("Grid.cs", source)], WinFormsReference.Instance.WinForms.References));
    var all = Api.SelectMany(t => t.Members.Prepend(t.Self)).ToList();

    var weights = Weigh(all, Uses(new Dictionary<string, string[]> { ["sample"] = [.. WinFormsApiUses.Rows("App.csproj", uses)] }));

    var styles = RowOf(Api, Forms + "DataGrid", "TableStyles");
    Assert.Multiple(() => {
      Assert.That(uses, Does.ContainKey($"{Forms}DataGrid.TableStyles").WithValue(2));
      Assert.That(uses, Does.ContainKey($"{Forms}DataGrid.TableStyles then Add").WithValue(1));
      Assert.That(styles.Status, Is.Not.EqualTo(Status.Mapped));
      Assert.That(styles.Then, Does.Contain("Add"));
      Assert.That(weights[styles.Key].Count, Is.EqualTo(1), "only the Count is left");
      Assert.That(weights[ThroughCall].Count, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_SourcesThatOverrideImplementAndIndex_Then_EachUseCountsForTheWinFormsMember() {
    const string source = """
      using System.Drawing;
      using System.Windows.Forms;

      class Canvas : Control, IMessageFilter {
        protected override void OnPaint(PaintEventArgs e) {
          using var pen = new Pen(Color.Red);
          e.Graphics.DrawLine(pen, 0, 0, Width, Height);
          var first = Controls[0];
          Controls[0].Visible = Size != Size.Empty;
        }

        public bool PreFilterMessage(ref Message m) => false;
      }
      """;

    var uses = WinFormsApiUses.Count(WinFormsApiUses.Compile([("Canvas.cs", source)], WinFormsReference.Instance.WinForms.References));

    Assert.Multiple(() => {
      Assert.That(uses, Does.ContainKey($"{Forms}Control.OnPaint(PaintEventArgs)").WithValue(1), "the override");
      Assert.That(uses, Does.ContainKey($"{Forms}IMessageFilter.PreFilterMessage(ref Message)").WithValue(1), "the implementation");
      Assert.That(uses, Does.ContainKey($"{Forms}Control.ControlCollection.this[int]").WithValue(2), "the indexer");
      Assert.That(uses, Does.ContainKey($"{Forms}Control.Visible (set)").WithValue(1));
      Assert.That(uses, Does.ContainKey("System.Drawing.Pen..ctor(Color)").WithValue(1));
      Assert.That(uses, Does.ContainKey("System.Drawing.Size.op_Inequality(Size, Size)").WithValue(1), "the operator");
      Assert.That(uses, Does.ContainKey("System.Drawing.Graphics.DrawLine(Pen, int, int, int, int)").WithValue(1));
      Assert.That(uses.Keys, Has.None.StartsWith("Canvas"), "only WinForms and System.Drawing members");
    });
  }

  [TestCase("PropertyGrid", "CanShowCommands", Status.Mapped)]
  [TestCase("PropertyGrid", "ContextMenuDefaultLocation", Status.Mapped)]
  [TestCase("PropertyGrid", "DrawFlatToolbar", Status.Mapped)]
  [TestCase("PropertyGrid", "ResetSelectedProperty()", Status.Mapped)]
  [TestCase("PropertyGrid", "SelectedGridItem", Status.Mapped)]
  [TestCase("PropertyGrid", "SortByCategoryImage", Status.Mapped)]
  [TestCase("PropertyGrid", "SortByPropertyImage", Status.Mapped)]
  [TestCase("PropertyGrid", "OnSelectedGridItemChanged(SelectedGridItemChangedEventArgs)", Status.Rewritten)]
  [TestCase("PropertyGrid", "PropertyTabs", Status.OutOfScope)]
  [TestCase("PropertyGrid", "CreatePropertyTab(Type)", Status.OutOfScope)]
  [TestCase("PropertyGrid", "BrowsableAttributes", Status.OutOfScope)]
  [TestCase("PropertyGrid", "OnComComponentNameChanged(ComponentRenameEventArgs)", Status.OutOfScope)]
  [TestCase("PropertyGrid", "OnNotifyPropertyValueUIItemsChanged(object, EventArgs)", Status.OutOfScope)]
  [TestCase("PropertyGrid", "ShowPropertyPageImage", Status.OutOfScope)]
  [TestCase("PropertyGrid", "ToolStripRenderer", Status.OutOfScope)]
  [TestCase("GridItem", "Label", Status.Mapped)]
  [TestCase("GridItem", "Value", Status.Mapped)]
  [TestCase("GridItem", "Tag", Status.Mapped)]
  [TestCase("GridItem", "GridItemType", Status.Mapped)]
  [TestCase("GridItem", "GridItems", Status.Mapped)]
  [TestCase("GridItem", "Expandable", Status.Mapped)]
  [TestCase("GridItem", "Expanded", Status.Mapped)]
  [TestCase("GridItem", "Parent", Status.Mapped)]
  [TestCase("GridItem", "Select()", Status.Mapped)]
  [TestCase("GridItem", "PropertyDescriptor", Status.OutOfScope)]
  [TestCase("GridItem", ".ctor()", Status.OutOfScope)]
  [TestCase("GridItemCollection", "Count", Status.Mapped)]
  [TestCase("GridItemCollection", "Empty", Status.Mapped)]
  [TestCase("GridItemType", "Category", Status.Mapped)]
  [TestCase("PropertyValueChangedEventArgs", "ChangedItem", Status.Mapped)]
  [TestCase("PropertyValueChangedEventArgs", ".ctor(GridItem, object)", Status.Mapped)]
  [TestCase("PropertyTabChangedEventArgs", "NewTab", Status.OutOfScope)]
  public void Given_APropertyGridMemberOfTheRemainingGroup_Then_ItHasACounterpartOrAReason(string type, string id, Status status) {
    var row = RowOf(Api, Forms + type, id);

    Assert.That(row.Status, Is.EqualTo(status), row.Detail);
  }

  [Test]
  public void Given_ThePropertyTabCollection_Then_ItIsOutOfScopeAsTheGridHasOneTab() {
    var self = Api.Single(t => t.Type == Forms + "PropertyGrid.PropertyTabCollection").Self;

    Assert.Multiple(() => {
      Assert.That(self.Status, Is.EqualTo(Status.OutOfScope));
      Assert.That(self.Detail, Does.Contain("one Properties tab"));
    });
  }

  [TestCase("HandledMouseEventArgs", TypeId)]
  [TestCase("HandledMouseEventArgs", ".ctor(MouseButtons, int, int, int, int)")]
  [TestCase("HandledMouseEventArgs", ".ctor(MouseButtons, int, int, int, int, bool)")]
  [TestCase("HandledMouseEventArgs", "Handled")]
  [TestCase("UpDownBase", ".ctor()")]
  [TestCase("UpDownBase", "ChangingText")]
  [TestCase("UpDownBase", "OnChanged(object, EventArgs)")]
  [TestCase("UpDownBase", "OnTextBoxKeyDown(object, KeyEventArgs)")]
  [TestCase("UpDownBase", "OnTextBoxKeyPress(object, KeyPressEventArgs)")]
  [TestCase("UpDownBase", "OnTextBoxLostFocus(object, EventArgs)")]
  [TestCase("UpDownBase", "OnTextBoxResize(object, EventArgs)")]
  [TestCase("UpDownBase", "OnTextBoxTextChanged(object, EventArgs)")]
  [TestCase("UpDownBase", "Select(int, int)")]
  [TestCase("UpDownBase", "UserEdit")]
  [TestCase("NumericUpDown", "BeginInit()")]
  [TestCase("NumericUpDown", "EndInit()")]
  [TestCase("NumericUpDown", "ParseEditText()")]
  [TestCase("TrackBar", "BeginInit()")]
  [TestCase("TrackBar", "EndInit()")]
  [TestCase("TrackBar", "SetRange(int, int)")]
  [TestCase("ProgressBar", "Increment(int)")]
  public void Given_AnUpDownOrBarMemberOfTheRemainingGroup_Then_ItIsMapped(string type, string id) {
    var row = id == TypeId ? Api.Single(t => t.Type == Forms + type).Self : RowOf(Api, Forms + type, id);

    Assert.That(row.Status, Is.EqualTo(Status.Mapped), row.Detail);
  }

  [TestCase("ITypedDataObject", TypeId)]
  [TestCase("ITypedDataObject", "TryGetData<T>(out T)")]
  [TestCase("ITypedDataObject", "TryGetData<T>(string, out T)")]
  [TestCase("ITypedDataObject", "TryGetData<T>(string, bool, out T)")]
  [TestCase("ITypedDataObject", "TryGetData<T>(string, Func<TypeName, Type>, bool, out T)")]
  public void Given_TheTypedDataObject_Then_ItIsMapped(string type, string id) {
    var row = id == TypeId ? Api.Single(t => t.Type == Forms + type).Self : RowOf(Api, Forms + type, id);

    Assert.That(row.Status, Is.EqualTo(Status.Mapped), row.Detail);
  }

  [TestCase("DateTimePicker", "MinimumDateTime")]
  [TestCase("DateTimePicker", "MaximumDateTime")]
  [TestCase("DateTimePicker", "MinDateTime")]
  [TestCase("DateTimePicker", "MaxDateTime")]
  [TestCase("DateTimePicker", "DefaultMonthBackColor")]
  [TestCase("DateTimePicker", "DefaultTitleBackColor")]
  [TestCase("DateTimePicker", "DefaultTitleForeColor")]
  [TestCase("DateTimePicker", "DefaultTrailingForeColor")]
  [TestCase("DateTimePicker", "PreferredHeight")]
  [TestCase("MonthCalendar", "GetDisplayRange(bool)")]
  [TestCase("MonthCalendar", "HitTest(Point)")]
  [TestCase("MonthCalendar", "HitTest(int, int)")]
  [TestCase("MonthCalendar", "SetCalendarDimensions(int, int)")]
  [TestCase("MonthCalendar", "SingleMonthSize")]
  [TestCase("MonthCalendar", "TodayDateSet")]
  [TestCase("MonthCalendar.HitArea", TypeId)]
  [TestCase("MonthCalendar.HitArea", "PrevMonthDate")]
  [TestCase("MonthCalendar.HitTestInfo", "HitArea")]
  [TestCase("MonthCalendar.HitTestInfo", "Point")]
  [TestCase("MonthCalendar.HitTestInfo", "Time")]
  public void Given_ACalendarMemberOfTheRemainingGroup_Then_ItIsMapped(string type, string id) {
    var row = id == TypeId ? Api.Single(t => t.Type == Forms + type).Self : RowOf(Api, Forms + type, id);

    Assert.That(row.Status, Is.EqualTo(Status.Mapped), row.Detail);
  }

  [Test]
  public void Given_TheCalendarsHitAreas_Then_TheirValuesAreWinForms() {
    // The oracle: the reference pack's enum, so a cast integer means the same area on both sides.
    var winForms = WinFormsReference.Instance.WinForms.GetTypeByMetadataName(Forms + "MonthCalendar+HitArea")!;
    var values = winForms.GetMembers().OfType<Microsoft.CodeAnalysis.IFieldSymbol>().Where(f => f.HasConstantValue)
      .ToDictionary(f => f.Name, f => (int)f.ConstantValue!);

    Assert.That(Enum.GetValues<MonthCalendar.HitArea>().ToDictionary(v => v.ToString(), v => (int)v), Is.EquivalentTo(values));
  }

  [Test]
  public void Given_TheRestOfTheDateGroup_Then_DayDefaultIsRewrittenAndTheBoldingArgumentsAreOutOfScope() {
    var day = RowOf(Api, Forms + "Day", "Default");

    Assert.Multiple(() => {
      Assert.That(day.Status, Is.EqualTo(Status.Rewritten));
      Assert.That(day.Detail, Does.Contain("FirstDayOfWeek"));
      Assert.That(Api.Single(t => t.Type == Forms + "DateBoldEventArgs").Self.Status, Is.EqualTo(Status.OutOfScope));
      Assert.That(Api.Single(t => t.Type == Forms + "DateBoldEventHandler").Self.Status, Is.EqualTo(Status.OutOfScope));
    });
  }

  [Test]
  public void Given_TheUpDownButtonArguments_Then_TheyAreOutOfScopeAsNoPublicMemberUsesThem() {
    var self = Api.Single(t => t.Type == Forms + "UpDownEventArgs").Self;

    Assert.Multiple(() => {
      Assert.That(self.Status, Is.EqualTo(Status.OutOfScope));
      Assert.That(self.Detail, Does.Contain("internal button event"));
      Assert.That(Api.Single(t => t.Type == Forms + "UpDownEventHandler").Self.Status, Is.EqualTo(Status.OutOfScope));
    });
  }
  [TestCase("ListBindingHelper")]
  [TestCase("ListBindingConverter")]
  [TestCase("ICurrencyManagerProvider")]
  [TestCase("BindingSource")]
  public void Given_AListMetadataType_Then_NoneOfItsMembersIsMissing(string type) {
    // #716: item properties, list names, descriptor sorts and related currencies are described from the items'
    // [Bindable] lookup; the property grid's converter is out of scope with its reason.
    var rows = Api.Single(t => t.Type == Forms + type);

    Assert.That(rows.Members.Prepend(rows.Self).Where(r => r.Status == Status.Missing).Select(r => r.Key), Is.Empty);
  }

  [Test]
  public void Given_TheDataBindingGroup_Then_NoMemberIsMissing() {
    // #716 closes: every data binding member WinForms code uses has a counterpart or is out of scope with its reason.
    var missing = Api.SelectMany(t => t.Members.Prepend(t.Self)).Where(r => r.Status == Status.Missing && GroupOf(r).Issue == 716).Select(r => r.Key);

    Assert.That(missing, Is.Empty);
  }

  [Test]
  public void Given_TheItemChangedArguments_Then_TheyBelongToTheDataBindingGroup()
    => Assert.That(GroupOf(Api.Single(t => t.Type == Forms + "ItemChangedEventArgs").Self).Issue, Is.EqualTo(716));

  [TestCase("GetItemProperties()")]
  [TestCase("GetItemProperties(ArrayList, ArrayList)")]
  [TestCase("GetItemProperties(Type, int, ArrayList, ArrayList)")]
  [TestCase("GetListName(ArrayList)")]
  public void Given_ACurrencysItemDescription_Then_ItIsNotMissing(string member)
    => Assert.That(RowOf(Api, Forms + "BindingManagerBase", member).Status, Is.Not.EqualTo(Status.Missing));
  [TestCase("Label", "CalcImageRenderBounds(Image, Rectangle, ContentAlignment)")]
  [TestCase("Label", "DrawImage(Graphics, Image, Rectangle, ContentAlignment)")]
  [TestCase("Label", "PreferredWidth")]
  [TestCase("Label", "RenderTransparent")]
  [TestCase("LinkLabel", "OverrideCursor")]
  [TestCase("LinkLabel", "PointInLink(int, int)")]
  [TestCase("LinkLabel.LinkCollection", ".ctor(LinkLabel)")]
  [TestCase("CloseReason", "FormOwnerClosing")]
  [TestCase("CloseReason", "TaskManagerClosing")]
  [TestCase("CloseReason", "WindowsShutDown")]
  [TestCase("DrawToolTipEventArgs", ".ctor(Graphics, IWin32Window, Control, Rectangle, string, Color, Color, Font)")]
  [TestCase("DrawToolTipEventArgs", "AssociatedWindow")]
  [TestCase("DrawToolTipEventArgs", "Font")]
  [TestCase("DrawToolTipEventArgs", "DrawText(TextFormatFlags)")]
  [TestCase("PopupEventArgs", ".ctor(IWin32Window, Control, bool, Size)")]
  [TestCase("PopupEventArgs", "AssociatedWindow")]
  [TestCase("PopupEventArgs", "IsBalloon")]
  public void Given_ALabelOrTipMemberOfTheRemainingGroup_Then_ItIsMapped(string type, string id) {
    var row = RowOf(Api, Forms + type, id);

    Assert.That(row.Status, Is.EqualTo(Status.Mapped), row.Detail);
  }
}
