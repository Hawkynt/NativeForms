using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#111: the generated catalog of the toolkit's own controls, as the designer sees it.</summary>
[TestFixture]
internal sealed class ToolkitCatalogTests {
  private static DesignerCatalog Catalog => ToolkitCatalog.Catalog;

  private static DesignerTypeInfo ButtonInfo => Catalog.Find("Button") ?? throw new AssertionException("Button is not catalogued");

  private static DesignerPropertyInfo Property(DesignerTypeInfo type, string name)
    => type.FindProperty(name) ?? throw new AssertionException($"{type.Name}.{name} is not catalogued");

  // --- Given the extender providers: ToolTip, ErrorProvider, HelpProvider (#590) --------------------

  [TestCase("ToolTip", "ToolTip", typeof(string))]
  [TestCase("ErrorProvider", "Error", typeof(string))]
  [TestCase("ErrorProvider", "IconAlignment", typeof(ErrorIconAlignment))]
  [TestCase("ErrorProvider", "IconPadding", typeof(int))]
  [TestCase("HelpProvider", "HelpString", typeof(string))]
  [TestCase("HelpProvider", "HelpKeyword", typeof(string))]
  [TestCase("HelpProvider", "HelpNavigator", typeof(HelpNavigator))]
  [TestCase("HelpProvider", "ShowHelp", typeof(bool))]
  public void Given_AProvider_When_Listed_Then_ItsExtenderPropertyIsCatalogued(string provider, string name, Type type) {
    var extender = Catalog.Find(provider)?.FindExtender(name);
    Assert.That(extender, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(extender!.PropertyType, Is.EqualTo(type));
      Assert.That(extender.SetMethod, Is.EqualTo("Set" + name));
      Assert.That(extender.CanExtend(typeof(Button)), Is.True);
    });
  }

  [Test]
  public void Given_TheProviders_When_TheirExtendersAreReadAndWritten_Then_TheyReachTheToolkitMethods() {
    var tips = new ToolTip();
    var errors = new ErrorProvider();
    var button = new Button();
    var info = Catalog.Find("ToolTip")!;
    info.FindExtender("ToolTip")!.SetValue(tips, button, "Saves");
    Catalog.Find("ErrorProvider")!.FindExtender("IconPadding")!.SetValue(errors, button, 4);
    Assert.Multiple(() => {
      Assert.That(tips.GetToolTip(button), Is.EqualTo("Saves"));
      Assert.That(errors.GetIconPadding(button), Is.EqualTo(4));
      Assert.That(info.GetExtenderDefault(info.FindExtender("ToolTip")!, ButtonInfo), Is.EqualTo(""));
      Assert.That(Catalog.Find("ErrorProvider")!.GetExtenderDefault(Catalog.Find("ErrorProvider")!.FindExtender("IconAlignment")!, ButtonInfo),
        Is.EqualTo(ErrorIconAlignment.MiddleRight));
      Assert.That(ButtonInfo.Extenders, Is.Empty);
    });
  }

  // --- Given Chart: catalogued from the chart package ------------------------------------------------

  [Test]
  public void Given_Chart_When_Listed_Then_ItIsADataAndVisualizationToolWithItsProperties() {
    var chart = Catalog.Find("Hawkynt.NativeForms.Charting.Chart") ?? throw new AssertionException("Chart is not catalogued");

    Assert.Multiple(() => {
      Assert.That(Catalog.Find("Chart"), Is.SameAs(chart), "the simple name is unambiguous");
      Assert.That(chart.Category, Is.EqualTo("Data and visualization"));
      Assert.That(chart.IsToolboxItem, Is.True);
      Assert.That(chart.CreateInstance(), Is.InstanceOf<Hawkynt.NativeForms.Charting.Chart>());
      Assert.That(chart.FindProperty("ChartType"), Is.Not.Null);
      Assert.That(chart.FindProperty("Title"), Is.Not.Null);
      Assert.That(chart.FindProperty("ColorPalette"), Is.Not.Null);
      Assert.That(Catalog.IsEnumType("Hawkynt.NativeForms.Charting.ChartType"), Is.True);
    });
  }

  [Test]
  public void Given_DiagramControl_When_Listed_Then_ItIsADataAndVisualizationToolWithItsProperties() {
    var diagram = Catalog.Find("Hawkynt.NativeForms.Diagrams.DiagramControl") ?? throw new AssertionException("DiagramControl is not catalogued");

    Assert.Multiple(() => {
      Assert.That(Catalog.Find("DiagramControl"), Is.SameAs(diagram), "the simple name is unambiguous");
      Assert.That(diagram.Category, Is.EqualTo("Data and visualization"));
      Assert.That(diagram.IsToolboxItem, Is.True);
      Assert.That(diagram.CreateInstance(), Is.InstanceOf<Hawkynt.NativeForms.Diagrams.DiagramControl>());
      Assert.That(diagram.FindProperty("DiagramType"), Is.Not.Null);
      Assert.That(diagram.FindProperty("ColorPalette"), Is.Not.Null);
      Assert.That(diagram.FindProperty("PanOffset"), Is.Null, "where the user dragged the picture is not a setting");
      Assert.That(Catalog.IsEnumType("Hawkynt.NativeForms.Diagrams.DiagramType"), Is.True);
    });
  }

  // --- Given Button: its properties, defaults and events ------------------------------------------

  [TestCase("Text")]
  [TestCase("Location")]
  [TestCase("Size")]
  [TestCase("Enabled")]
  [TestCase("Visible")]
  [TestCase("Anchor")]
  [TestCase("Dock")]
  [TestCase("BackColor")]
  [TestCase("FlatStyle")]
  [TestCase("TabIndex")]
  public void Given_Button_When_Listed_Then_ThePropertyIsBrowsable(string name)
    => Assert.That(ButtonInfo.FindProperty(name), Is.Not.Null);

  [Test]
  public void Given_Button_When_DefaultsAreRead_Then_TheyAreAFreshButtons() {
    var fresh = new Button();
    var info = ButtonInfo;
    Assert.Multiple(() => {
      Assert.That(info.GetDefaultValue(Property(info, "Text")), Is.EqualTo(fresh.Text));
      Assert.That(info.GetDefaultValue(Property(info, "Location")), Is.EqualTo(Point.Empty));
      Assert.That(info.GetDefaultValue(Property(info, "Size")), Is.EqualTo(fresh.Size));
      Assert.That(info.GetDefaultValue(Property(info, "Enabled")), Is.EqualTo(true));
      Assert.That(info.GetDefaultValue(Property(info, "Visible")), Is.EqualTo(true));
      Assert.That(info.GetDefaultValue(Property(info, "Dock")), Is.EqualTo(DockStyle.None));
    });
  }

  [Test]
  public void Given_Button_When_TypesAreRead_Then_TheyAreThePropertyTypes() {
    var info = ButtonInfo;
    Assert.Multiple(() => {
      Assert.That(Property(info, "Text").PropertyType, Is.EqualTo(typeof(string)));
      Assert.That(Property(info, "Location").PropertyType, Is.EqualTo(typeof(Point)));
      Assert.That(Property(info, "Enabled").PropertyType, Is.EqualTo(typeof(bool)));
      Assert.That(Property(info, "Dock").PropertyType, Is.EqualTo(typeof(DockStyle)));
    });
  }

  [Test]
  public void Given_Button_When_EventsAreListed_Then_ClickIsAnEventHandler() {
    var click = ButtonInfo.FindEvent("Click");
    Assert.That(click, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(click!.HandlerType, Is.EqualTo(typeof(EventHandler)));
      Assert.That(click.ArgumentsTypeName, Is.EqualTo("System.EventArgs"));
    });
  }

  // #436: the changed, lifecycle and input events of Control reach the designer with their argument types.
  [TestCase("BackColorChanged", "System.EventArgs")]
  [TestCase("EnabledChanged", "System.EventArgs")]
  [TestCase("VisibleChanged", "System.EventArgs")]
  [TestCase("ParentChanged", "System.EventArgs")]
  [TestCase("DataContextChanged", "System.EventArgs")]
  [TestCase("MouseHover", "System.EventArgs")]
  [TestCase("MouseClick", "MouseEventArgs")]
  [TestCase("ControlAdded", "ControlEventArgs")]
  [TestCase("ControlRemoved", "ControlEventArgs")]
  [TestCase("Layout", "LayoutEventArgs")]
  [TestCase("Paint", "PaintEventArgs")]
  public void Given_Button_When_EventsAreListed_Then_TheControlEventIsCatalogued(string name, string arguments) {
    var e = ButtonInfo.FindEvent(name);
    Assert.That(e, Is.Not.Null);
    Assert.That(e!.ArgumentsTypeName, Does.EndWith(arguments));
  }

  // #437: validation reaches the designer: the flag on every control, the events with their arguments,
  // and AutoValidate on the root form.
  [TestCase("CausesValidationChanged", "System.EventArgs")]
  [TestCase("Validating", "System.ComponentModel.CancelEventArgs")]
  [TestCase("Validated", "System.EventArgs")]
  public void Given_Button_When_EventsAreListed_Then_TheValidationEventIsCatalogued(string name, string arguments) {
    var e = ButtonInfo.FindEvent(name);
    Assert.That(e, Is.Not.Null);
    Assert.That(e!.ArgumentsTypeName, Is.EqualTo(arguments));
  }

  [Test]
  public void Given_CausesValidation_Then_EveryControlOffersIt_DefaultingToTrue() {
    var info = Property(ButtonInfo, "CausesValidation");
    Assert.Multiple(() => {
      Assert.That(info.PropertyType, Is.EqualTo(typeof(bool)));
      Assert.That(ButtonInfo.GetDefaultValue(info), Is.EqualTo(true));
    });
  }

  [Test]
  public void Given_Form_Then_AutoValidateIsOffered_DefaultingToPreventFocusChange() {
    var form = Catalog.Find("Form") ?? throw new AssertionException("Form is not catalogued");
    var info = Property(form, "AutoValidate");
    Assert.Multiple(() => {
      Assert.That(info.PropertyType, Is.EqualTo(typeof(AutoValidate)));
      Assert.That(form.GetDefaultValue(info), Is.EqualTo(AutoValidate.EnablePreventFocusChange));
      Assert.That(form.FindEvent("AutoValidateChanged"), Is.Not.Null);
    });
  }

  [Test]
  public void Given_DataContext_Then_TheDesignerDoesNotOfferIt_AsInWinForms()
    => Assert.That(ButtonInfo.FindProperty("DataContext"), Is.Null);

  [Test]
  public void Given_Button_When_TextIsDescribed_Then_TheDescriptionIsTheXmlSummary() {
    var description = Property(ButtonInfo, "Text").Description;
    Assert.That(description, Is.Not.Null.And.Not.Empty);
    Assert.That(description, Does.Not.Contain("<").And.Not.Contain("  "));
  }

  [Test]
  public void Given_Button_When_Created_Then_EachCallGivesANewButton() {
    var a = ButtonInfo.CreateInstance();
    var b = ButtonInfo.Factory();
    Assert.Multiple(() => {
      Assert.That(a, Is.InstanceOf<Button>());
      Assert.That(b, Is.Not.SameAs(a));
      Assert.That(ButtonInfo.Type, Is.EqualTo(typeof(Button)));
      Assert.That(ButtonInfo.FullName, Is.EqualTo("Hawkynt.NativeForms.Button"));
      Assert.That(ButtonInfo.Category, Is.EqualTo("Common controls"));
      Assert.That(ButtonInfo.IconKey, Is.EqualTo("Button"));
    });
  }

  [Test]
  public void Given_AProperty_When_SetThroughTheCatalog_Then_TheControlChanges() {
    var button = new Button();
    var text = Property(ButtonInfo, "Text");
    text.SetValue(button, "OK");
    Assert.Multiple(() => {
      Assert.That(button.Text, Is.EqualTo("OK"));
      Assert.That(text.GetValue(button), Is.EqualTo("OK"));
    });
  }

  // --- Serialization: a default is not written, a change is --------------------------------------

  [Test]
  public void Given_APropertyAtItsDefault_When_Asked_Then_ItIsNotSerialized()
    => Assert.That(ButtonInfo.ShouldSerialize(new Button(), Property(ButtonInfo, "Text")), Is.False);

  [Test]
  public void Given_AChangedProperty_When_Asked_Then_ItIsSerialized() {
    var button = new Button { Text = "OK", Location = new Point(1, 0), Enabled = false };
    var info = ButtonInfo;
    Assert.Multiple(() => {
      Assert.That(info.ShouldSerialize(button, Property(info, "Text")), Is.True);
      Assert.That(info.ShouldSerialize(button, Property(info, "Location")), Is.True, "one pixel off the default is a change");
      Assert.That(info.ShouldSerialize(button, Property(info, "Enabled")), Is.True);
      Assert.That(info.ShouldSerialize(button, Property(info, "Visible")), Is.False);
    });
  }

  [Test]
  public void Given_APropertyChangedAndRestored_When_Asked_Then_ItIsNotSerialized() {
    var button = new Button { Text = "OK" };
    button.Text = new Button().Text;
    Assert.That(ButtonInfo.ShouldSerialize(button, Property(ButtonInfo, "Text")), Is.False);
  }

  /// <summary>
  /// The whole toolbox at once: every type constructs, every property reads, and a fresh instance writes
  /// nothing. A property whose default depends on the clock or on the instance would fail here.
  /// </summary>
  /// <remarks>
  /// The known exceptions start at the construction instant: two fresh <c>DateTimePicker</c>s differ by a few ticks, two
  /// fresh <c>TimePicker</c>s by a second when the clock moves on between them (#1076). Windows Forms answers that with a <c>ShouldSerializeValue</c>
  /// method that remembers whether the value was set; the catalog has no such hook yet (#111, Should).
  /// </remarks>
  [Test]
  public void Given_EveryToolboxType_When_FreshlyCreated_Then_NoPropertyIsSerialized() {
    var offenders = new List<string>();
    foreach (var type in Catalog.Types) {
      var instance = type.CreateInstance();
      foreach (var property in type.Properties)
        if (type.ShouldSerialize(instance, property))
          offenders.Add(type.Name + "." + property.Name);
    }

    Assert.That(offenders, Is.SubsetOf(new[] { "DateTimePicker.Value", "TimePicker.Value" }));
  }

  // --- What is not in the catalog or the toolbox ---------------------------------------------------

  [TestCase("Control", TestName = "an abstract control is not catalogued")]
  [TestCase("OwnerDrawnControl", TestName = "the abstract owner-draw base is not catalogued")]
  [TestCase("Component", TestName = "the abstract component base is not catalogued")]
  [TestCase("DockStyle", TestName = "an enum is not a component")]
  [TestCase("Missing", TestName = "an unknown name finds nothing")]
  public void Given_ATypeTheDesignerCannotPlace_When_Found_Then_ItIsAbsent(string name)
    => Assert.That(Catalog.Find(name), Is.Null);

  [Test]
  public void Given_Form_When_TheToolboxIsListed_Then_ItIsCataloguedButNotOffered() {
    var form = Catalog.Find("Form");
    Assert.That(form, Is.Not.Null, "the root of a design needs its properties");
    Assert.Multiple(() => {
      Assert.That(form!.IsToolboxItem, Is.False);
      Assert.That(Catalog.Toolbox, Does.Not.Contain(form));
      Assert.That(Catalog.Toolbox, Does.Contain(ButtonInfo));
    });
  }

  // #454: the container members WinForms forms set reach the property grid, and the Splitter the toolbox.
  [TestCase("SplitContainer", "BorderStyle")]
  [TestCase("SplitContainer", "IsSplitterFixed")]
  [TestCase("SplitContainer", "SplitterIncrement")]
  [TestCase("Splitter", "BorderStyle")]
  [TestCase("Splitter", "MinSize")]
  [TestCase("Splitter", "MinExtra")]
  [TestCase("Splitter", "Dock")]
  [TestCase("TableLayoutPanel", "GrowStyle")]
  [TestCase("TableLayoutSplitter", "ResizeDirection")]
  [TestCase("TableLayoutSplitter", "ResizeBehavior")]
  [TestCase("GroupBox", "FlatStyle")]
  public void Given_AContainer_When_Listed_Then_ThePropertyIsBrowsable(string type, string property)
    => Assert.That(Catalog.Find(type)?.FindProperty(property), Is.Not.Null);

  [TestCase("SplitContainer", "SplitterMoving", "SplitterCancelEventArgs")]
  [TestCase("SplitContainer", "SplitterMoved", "SplitterEventArgs")]
  [TestCase("Splitter", "SplitterMoving", "SplitterEventArgs")]
  [TestCase("Splitter", "SplitterMoved", "SplitterEventArgs")]
  [TestCase("TableLayoutSplitter", "SplitterMoved", "SplitterEventArgs")]
  [TestCase("TableLayoutPanel", "CellPaint", "TableLayoutCellPaintEventArgs")]
  public void Given_AContainer_When_EventsAreListed_Then_TheEventCarriesItsArguments(string type, string name, string arguments)
    => Assert.That(Catalog.Find(type)?.FindEvent(name)?.ArgumentsTypeName, Does.EndWith("." + arguments));

  // #449: the grid's editing pipeline and row management reach the property grid and the events page.
  [TestCase("ShowCellErrors", true)]
  [TestCase("ShowEditingIcon", true)]
  [TestCase("ShowRowErrors", true)]
  [TestCase("StandardTab", false)]
  [TestCase("AllowUserToAddRows", true)]
  [TestCase("AllowUserToDeleteRows", true)]
  [TestCase("AllowUserToResizeRows", true)]
  public void Given_DataGridView_When_Listed_Then_TheEditingSwitchIsDesignableWithItsWinFormsDefault(string property, bool expected) {
    var grid = Catalog.Find("DataGridView")!;
    Assert.That(grid.GetDefaultValue(Property(grid, property)), Is.EqualTo(expected));
  }

  [TestCase("CellFormatting", "DataGridViewCellFormattingEventArgs")]
  [TestCase("CellParsing", "DataGridViewCellParsingEventArgs")]
  [TestCase("CellValueChanged", "DataGridViewCellEventArgs")]
  [TestCase("CellValidated", "DataGridViewCellEventArgs")]
  [TestCase("DataError", "DataGridViewDataErrorEventArgs")]
  [TestCase("EditingControlShowing", "DataGridViewEditingControlShowingEventArgs")]
  [TestCase("CellErrorTextNeeded", "DataGridViewCellErrorTextNeededEventArgs")]
  [TestCase("RowErrorTextNeeded", "DataGridViewRowErrorTextNeededEventArgs")]
  [TestCase("UserAddedRow", "DataGridViewRowEventArgs")]
  [TestCase("UserDeletingRow", "DataGridViewRowCancelEventArgs")]
  [TestCase("RowsAdded", "DataGridViewRowsAddedEventArgs")]
  [TestCase("RowsRemoved", "DataGridViewRowsRemovedEventArgs")]
  [TestCase("CancelRowEdit", "QuestionEventArgs")]
  [TestCase("DataBindingComplete", "DataGridViewBindingCompleteEventArgs")]
  [TestCase("SortCompare", "DataGridViewSortCompareEventArgs")]
  [TestCase("Sorted", "EventArgs")]
  public void Given_DataGridView_When_EventsAreListed_Then_TheEditingEventCarriesItsArguments(string name, string arguments)
    => Assert.That(Catalog.Find("DataGridView")?.FindEvent(name)?.ArgumentsTypeName, Does.EndWith("." + arguments));

  // #449: the selection, copy and view settings are designable, with the toolkit's defaults.
  [TestCase("SelectionMode", DataGridViewSelectionMode.RowHeaderSelect)]
  [TestCase("ClipboardCopyMode", DataGridViewClipboardCopyMode.EnableWithAutoHeaderText)]
  [TestCase("ScrollBars", ScrollBars.Both)]
  [TestCase("AutoSizeColumnsMode", DataGridViewAutoSizeColumnMode.None)]
  [TestCase("AutoSize", false)]
  public void Given_DataGridView_When_Listed_Then_TheSelectionAndViewSettingsAreDesignable(string property, object expected) {
    var grid = Catalog.Find("DataGridView")!;
    Assert.That(grid.GetDefaultValue(Property(grid, property)), Is.EqualTo(expected));
  }

  [Test]
  public void Given_Splitter_When_Listed_Then_TheToolboxOffersItUnderContainersAndLayout() {
    var splitter = Catalog.Find("Splitter");
    Assert.That(splitter, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(splitter!.Category, Is.EqualTo("Containers and layout"));
      Assert.That(Catalog.Toolbox, Does.Contain(splitter));
      Assert.That(splitter.FindProperty("SplitPosition"), Is.Null, "the target's size is what a form stores");
      Assert.That(splitter.GetDefaultValue(Property(splitter, "Dock")), Is.EqualTo(DockStyle.Left));
    });
  }

  [Test]
  public void Given_Components_When_Listed_Then_TheyAreInTheComponentsCategory() {
    var timer = Catalog.Find("Timer");
    Assert.That(timer, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(timer!.Category, Is.EqualTo("Components"));
      Assert.That(timer.FindProperty("Interval"), Is.Not.Null);
      Assert.That(timer.FindEvent("Tick"), Is.Not.Null);
    });
  }

  [Test]
  public void Given_TheImageList_When_Listed_Then_TheTrayOffersItWithItsSizeDepthAndTransparentColour() {
    var images = Catalog.Find("ImageList");
    Assert.That(images, Is.Not.Null, "a component with the Windows Forms constructors");
    Assert.Multiple(() => {
      Assert.That(images!.Category, Is.EqualTo("Components"));
      Assert.That(Catalog.Toolbox, Does.Contain(images));
      Assert.That(images.FindProperty("ImageSize")?.PropertyType, Is.EqualTo(typeof(System.Drawing.Size)));
      Assert.That(images.FindProperty("ColorDepth")?.PropertyType, Is.EqualTo(typeof(ColorDepth)));
      Assert.That(images.FindProperty("TransparentColor"), Is.Not.Null);
    });
  }

  [Test]
  public void Given_TheHelpProvider_When_Listed_Then_ItIsAComponentInTheToolbox_WithItsHelpNamespace() {
    var help = Catalog.Find("HelpProvider");
    Assert.That(help, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(help!.Category, Is.EqualTo("Components"));
      Assert.That(Catalog.Toolbox, Does.Contain(help));
      Assert.That(help.FindProperty("HelpNamespace")?.PropertyType, Is.EqualTo(typeof(string)));
    });
  }

  [Test]
  public void Given_ErrorProvider_When_Listed_Then_TheTrayOffersItWithItsSettings() {
    var errors = Catalog.Find("ErrorProvider");
    Assert.That(errors, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(errors!.Category, Is.EqualTo("Components"));
      Assert.That(Catalog.Toolbox, Does.Contain(errors));
      Assert.That(errors.FindProperty("BlinkRate"), Is.Not.Null);
      Assert.That(errors.FindProperty("BlinkStyle"), Is.Not.Null);
      Assert.That(Catalog.IsEnumType("ErrorIconAlignment"), Is.True);
    });
  }

  [TestCase("ListBox")]
  [TestCase("ComboBox")]
  [TestCase("CheckedListBox")]
  public void Given_AListControl_When_Listed_Then_ItsDataMembersAreSettings(string type) {
    var list = Catalog.Find(type) ?? throw new AssertionException(type + " is not catalogued");
    Assert.Multiple(() => {
      foreach (var name in new[] { "DisplayMember", "ValueMember", "FormatString" })
        Assert.That(Property(list, name).PropertyType, Is.EqualTo(typeof(string)), name);
      Assert.That(Property(list, "FormattingEnabled").PropertyType, Is.EqualTo(typeof(bool)));
      Assert.That(list.FindProperty("DataSource"), Is.Not.Null);
      foreach (var name in new[] { "DataSourceChanged", "DisplayMemberChanged", "ValueMemberChanged", "SelectedValueChanged", "Format" })
        Assert.That(list.FindEvent(name), Is.Not.Null, name);
    });
  }

  [Test]
  public void Given_BindingSource_When_Listed_Then_TheTrayOffersItWithItsSettings() {
    var source = Catalog.Find("BindingSource");
    Assert.That(source, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(source!.Category, Is.EqualTo("Components"));
      Assert.That(Catalog.Toolbox, Does.Contain(source));
      foreach (var name in new[] { "DataMember", "Filter", "Sort" })
        Assert.That(Property(source, name).PropertyType, Is.EqualTo(typeof(string)), name);
      Assert.That(Property(source, "AllowNew").PropertyType, Is.EqualTo(typeof(bool)));
      foreach (var name in new[] { "CurrentChanged", "PositionChanged", "ListChanged", "AddingNew", "DataError" })
        Assert.That(source.FindEvent(name), Is.Not.Null, name);
    });
  }

  [Test]
  public void Given_BindingNavigator_When_Listed_Then_ItIsAToolStripWithItsItems() {
    var navigator = Catalog.Find("BindingNavigator");
    Assert.That(navigator, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(navigator!.Category, Is.EqualTo("Menus and navigation"));
      Assert.That(Catalog.Toolbox, Does.Contain(navigator));
      Assert.That(Property(navigator, "CountItemFormat").PropertyType, Is.EqualTo(typeof(string)));
      foreach (var name in new[] { "BindingSource", "MoveFirstItem", "MoveNextItem", "PositionItem", "CountItem", "AddNewItem", "DeleteItem" })
        Assert.That(navigator.FindProperty(name), Is.Not.Null, name);
      Assert.That(navigator.FindEvent("RefreshItems"), Is.Not.Null);
    });
  }

  [Test]
  public void Given_AListBoundThroughABindingSource_When_ParsedAndWritten_Then_ItRoundTrips() {
    const string designer = """
      namespace Sample;

      partial class Shop
      {
          private void InitializeComponent()
          {
              this.components = new Hawkynt.NativeForms.ComponentModel.Container();
              this.customers = new BindingSource(this.components);
              this.picker = new ComboBox();
              this.navigator = new BindingNavigator(this.components);
              this.SuspendLayout();
              //
              // customers
              //
              this.customers.Sort = "Name";
              //
              // picker
              //
              this.picker.DataSource = this.customers;
              this.picker.DisplayMember = "Name";
              this.picker.ValueMember = "Id";
              this.picker.FormatString = "C2";
              this.picker.FormattingEnabled = true;
              this.picker.SelectedValueChanged += this.picker_SelectedValueChanged;
              //
              // navigator
              //
              this.navigator.BindingSource = this.customers;
              this.navigator.CountItemFormat = "of {0}";
              //
              // Shop
              //
              this.Controls.Add(this.navigator);
              this.Controls.Add(this.picker);
              this.ResumeLayout(false);
          }

          private Hawkynt.NativeForms.ComponentModel.IContainer components;
          private BindingSource customers;
          private ComboBox picker;
          private BindingNavigator navigator;
      }
      """;

    var doc = DesignDocument.Parse(designer);
    var picker = doc.FindComponent("picker")!;

    Assert.Multiple(() => {
      Assert.That(doc.Diagnostics, Is.Empty);
      Assert.That(picker.Properties.Select(p => p.Name), Is.EqualTo(new[] { "DataSource", "DisplayMember", "ValueMember", "FormatString", "FormattingEnabled" }));
      Assert.That(doc.FindComponent("customers")!.CreationArguments, Is.EqualTo("this.components"));
      Assert.That(doc.FindComponent("navigator")!.Properties.Select(p => p.Name), Is.EqualTo(new[] { "BindingSource", "CountItemFormat" }));
      Assert.That(doc.Write(), Is.EqualTo(designer));
    });
  }

  [TestCase("OpenFileDialog", "ShowReadOnly", "FileOk")]
  [TestCase("SaveFileDialog", "OverwritePrompt", "HelpRequest")]
  [TestCase("FolderBrowserDialog", "RootFolder", "HelpRequest")]
  [TestCase("ColorDialog", "AllowFullOpen", "HelpRequest")]
  [TestCase("FontDialog", "ShowEffects", "Apply")]
  public void Given_ACommonDialog_When_Listed_Then_TheTrayOffersItWithItsOptions(string type, string property, string @event) {
    var dialog = Catalog.Find(type);
    Assert.That(dialog, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(dialog!.Category, Is.EqualTo("Components"));
      Assert.That(Catalog.Toolbox, Does.Contain(dialog));
      Assert.That(dialog.FindProperty(property), Is.Not.Null);
      Assert.That(dialog.FindProperty("Tag"), Is.Not.Null);
      Assert.That(dialog.FindEvent(@event), Is.Not.Null);
    });
  }

  [TestCase("PrintDocument", "DocumentName", "PrintPage")]
  [TestCase("PrintDialog", "AllowSomePages", "HelpRequest")]
  [TestCase("PageSetupDialog", "EnableMetric", "HelpRequest")]
  public void Given_APrintingComponent_When_Listed_Then_TheTrayOffersIt(string type, string property, string @event) {
    var component = Catalog.Find(type);
    Assert.That(component, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(component!.Category, Is.EqualTo("Components"));
      Assert.That(Catalog.Toolbox, Does.Contain(component));
      Assert.That(component.FindProperty(property), Is.Not.Null);
      Assert.That(component.FindProperty("PrinterSettings"), Is.Null, "the printer is chosen at run time");
      Assert.That(component.FindEvent(@event), Is.Not.Null);
    });
  }

  [Test]
  public void Given_ThePrintPreview_When_Listed_Then_TheControlIsOfferedAndTheDialogIsCreatedInCode() {
    var control = Catalog.Find("PrintPreviewControl");
    var dialog = Catalog.Find("PrintPreviewDialog");
    Assert.Multiple(() => {
      Assert.That(control?.Category, Is.EqualTo("Data and visualization"));
      Assert.That(Catalog.Toolbox, Does.Contain(control));
      Assert.That(control!.FindProperty("Zoom")?.PropertyType, Is.EqualTo(typeof(double)));
      Assert.That(control.FindEvent("StartPageChanged"), Is.Not.Null);
      Assert.That(dialog, Is.Not.Null);
      Assert.That(Catalog.Toolbox, Does.Not.Contain(dialog));
    });
  }

  [Test]
  public void Given_ADialogsDefaults_When_Read_Then_TheyAreAFreshDialogs() {
    var save = Catalog.Find("SaveFileDialog")!;
    var font = Catalog.Find("FontDialog")!;
    var folder = Catalog.Find("FolderBrowserDialog")!;
    Assert.Multiple(() => {
      Assert.That(save.GetDefaultValue(Property(save, "OverwritePrompt")), Is.EqualTo(true));
      Assert.That(save.GetDefaultValue(Property(save, "CheckFileExists")), Is.EqualTo(false));
      Assert.That(font.GetDefaultValue(Property(font, "ShowEffects")), Is.EqualTo(true));
      Assert.That(folder.GetDefaultValue(Property(folder, "RootFolder")), Is.EqualTo(Environment.SpecialFolder.Desktop));
    });
  }

  [TestCase("Button", "Bounds", TestName = "a geometry alias hidden by [DesignerBrowsable(false)]")]
  [TestCase("Button", "Width", TestName = "Width is hidden in favour of Size")]
  [TestCase("Form", "Owner", TestName = "a run-time relation hidden by [DesignerBrowsable(false)]")]
  [TestCase("Button", "Controls", TestName = "a read-only property cannot be written")]
  [TestCase("Button", "Handle", TestName = "a run-time handle is read-only")]
  [TestCase("DataGridView", "RowHiddenSelector", TestName = "a delegate is code, not a value")]
  public void Given_AMemberTheDesignerCannotWrite_When_Listed_Then_ItIsAbsent(string type, string property)
    => Assert.That(Catalog.Find(type)!.FindProperty(property), Is.Null);

  // --- Lookups -------------------------------------------------------------------------------------

  [TestCase("Button")]
  [TestCase("Hawkynt.NativeForms.Button")]
  [TestCase("global::Hawkynt.NativeForms.Button")]
  public void Given_ATypeName_When_Found_Then_ItResolvesToButton(string name)
    => Assert.That(Catalog.Find(name), Is.SameAs(ButtonInfo));

  [TestCase("DockStyle", true)]
  [TestCase("Hawkynt.NativeForms.DockStyle", true)]
  [TestCase("global::Hawkynt.NativeForms.AnchorStyles", true)]
  [TestCase("ContentAlignment", true, TestName = "an enum of a property in another namespace")]
  [TestCase("AccordionExpandMode", true, TestName = "an enum the old hand-kept list did not know")]
  [TestCase("CloseReason", true, TestName = "a public enum no designable property uses")]
  [TestCase("DayOfWeek", true, TestName = "a BCL enum a property uses")]
  [TestCase("Strings", false, TestName = "a class is not an enum")]
  [TestCase("Button", false, TestName = "a control is not an enum")]
  [TestCase("RichTextBoxWordPunctuations", false, TestName = "a Windows Forms enum the toolkit does not have")]
  [TestCase("dockstyle", false, TestName = "the match is case sensitive")]
  [TestCase("", false)]
  public void Given_AName_When_AskedIfItIsAnEnum_Then_TheCatalogAnswers(string name, bool expected)
    => Assert.That(ToolkitCatalog.IsEnumType(name), Is.EqualTo(expected));

  // --- The code model asks the catalog -------------------------------------------------------------

  [TestCase("DockStyle.Fill", DesignValueKind.Enum)]
  [TestCase("AccordionExpandMode.Single", DesignValueKind.Enum)]
  [TestCase("Strings.Ok", null)]
  public void Given_NoEnumCallback_When_AValueIsParsed_Then_TheCatalogClassifiesIt(string code, DesignValueKind? kind) {
    if (kind is { } k)
      Assert.That(DesignValue.Parse(code).Kind, Is.EqualTo(k));
    else
      Assert.That(() => DesignValue.Parse(code), Throws.ArgumentException);
  }

  [Test]
  public void Given_NoEnumCallback_When_ADocumentIsParsed_Then_ACatalogEnumIsAReadableValue() {
    var doc = DesignDocument.Parse("""
      partial class F {
        private Accordion accordion1;
        private Label label1;
        private void InitializeComponent() {
          this.accordion1 = new Accordion();
          this.label1 = new Label();
          this.accordion1.ExpandMode = AccordionExpandMode.Single;
          this.label1.Text = Strings.Ok;
        }
      }
      """);

    var statements = doc.Statements;
    Assert.Multiple(() => {
      Assert.That(statements.Single(s => s.Member == "ExpandMode").Kind, Is.EqualTo(DesignStatementKind.Property));
      Assert.That(statements.Single(s => s.Member == "Text").Kind, Is.EqualTo(DesignStatementKind.Opaque));
    });
  }
}
