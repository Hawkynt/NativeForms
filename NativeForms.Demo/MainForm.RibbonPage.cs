using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Demo;

internal sealed partial class MainForm {
  /// <summary>
  /// The Ribbon page: an Office-style <see cref="Ribbon"/> across the top — three tabs, groups of
  /// large and small items, a latching toggle and a hosted combo box — over an Outlook-style
  /// <see cref="Accordion"/> whose three panes carry real nested controls. The two switches beside
  /// the accordion drive the ribbon's minimized state and squeeze its width until the trailing
  /// group collapses into its drop-down button.
  /// </summary>
  private TabPage BuildRibbonPage() {
    var page = new TabPage("Ribbon") { ImageIndex = _IconYellow };

    // --- The ribbon -------------------------------------------------------------------------

    var ribbon = new Ribbon {
      Bounds = new(16, 36, 800, 140),
      ImageList = _icons,
    };

    var home = new RibbonTab("Home");

    var clipboard = new RibbonGroup("Clipboard") { ImageIndex = _IconOpen };
    var paste = new RibbonButton("Paste") { ImageList = _icons, ImageIndex = _IconOpen };
    var pasteRuns = 0;
    paste.Command = new RelayCommand(() => {
      ++pasteRuns;
      this.SetStatus($"Ribbon: the Paste command ran {pasteRuns} time(s).");
    });
    var cut = new RibbonButton("Cut", RibbonItemSize.Small) { ImageList = _icons, ImageIndex = _IconRed };
    cut.Click += (_, _) => this.SetStatus("Ribbon: Cut clicked.");
    var copy = new RibbonButton("Copy", RibbonItemSize.Small) { ImageList = _icons, ImageIndex = _IconGreen };
    copy.Click += (_, _) => this.SetStatus("Ribbon: Copy clicked.");
    var format = new RibbonButton("Format", RibbonItemSize.Small) { ImageList = _icons, ImageIndex = _IconBlue };
    format.Click += (_, _) => this.SetStatus("Ribbon: Format clicked.");
    clipboard.Items.AddRange(paste, cut, copy, format);

    var font = new RibbonGroup("Font") { ImageIndex = _IconGear };
    var bold = new RibbonToggleButton("Bold", RibbonItemSize.Small) { ImageList = _icons, ImageIndex = _IconPurple };
    bold.CheckedChanged += (_, _) => this.SetStatus($"Ribbon: Bold is {(bold.Checked ? "on" : "off")}.");
    var italic = new RibbonToggleButton("Italic", RibbonItemSize.Small) { ImageList = _icons, ImageIndex = _IconYellow };
    italic.CheckedChanged += (_, _) => this.SetStatus($"Ribbon: Italic is {(italic.Checked ? "on" : "off")}.");
    var underline = new RibbonToggleButton("Underline", RibbonItemSize.Small) { ImageList = _icons, ImageIndex = _IconFile };
    font.Items.AddRange(bold, italic, underline);

    var styles = new RibbonGroup("Styles") { ImageIndex = _IconFolder };
    var styleCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    styleCombo.Items.AddRange(["Normal", "Heading 1", "Heading 2", "Quote"]);
    styleCombo.SelectedIndex = 0;
    styleCombo.SelectedIndexChanged += (_, _) => this.SetStatus($"Ribbon: style \"{styleCombo.Text}\" picked.");
    styles.Items.Add(new RibbonHostItem(styleCombo) { HostWidth = 140 });
    var clearStyle = new RibbonButton("Clear", RibbonItemSize.Small) { ImageList = _icons, ImageIndex = _IconNew };
    clearStyle.Click += (_, _) => this.SetStatus("Ribbon: Clear formatting clicked.");
    styles.Items.Add(clearStyle);

    // A large button with a long caption, to show two-line wrapping keeping the column compact.
    var editing = new RibbonGroup("Editing") { ImageIndex = _IconGear };
    var findReplace = new RibbonButton("Find and Replace") { ImageList = _icons, ImageIndex = _IconPurple };
    findReplace.Click += (_, _) => this.SetStatus("Ribbon: Find and Replace clicked.");
    editing.Items.Add(findReplace);

    home.Groups.AddRange(clipboard, font, styles, editing);

    var insert = new RibbonTab("Insert");
    var illustrations = new RibbonGroup("Illustrations") { ImageIndex = _IconBlue };
    var picture = new RibbonButton("Picture") { ImageList = _icons, ImageIndex = _IconBlue };
    picture.Click += (_, _) => this.SetStatus("Ribbon: Picture clicked.");
    illustrations.Items.AddRange(
        picture,
        new RibbonButton("Chart", RibbonItemSize.Small) { ImageList = _icons, ImageIndex = _IconGreen },
        new RibbonButton("Shape", RibbonItemSize.Small) { ImageList = _icons, ImageIndex = _IconRed });
    var tables = new RibbonGroup("Tables") { ImageIndex = _IconFile };
    var table = new RibbonGridButton("Table") { ImageList = _icons, ImageIndex = _IconFile, MaxColumns = 10, MaxRows = 8 };
    table.RangeSelected += (_, e) => this.SetStatus($"Ribbon: insert {e.Columns} × {e.Rows} table.");
    tables.Items.Add(table);
    // Hosted controls in a ribbon group: a date picker, a time picker (no seconds) and a check box,
    // the same RibbonHostItem route the Styles combo uses.
    var fields = new RibbonGroup("Fields") { ImageIndex = _IconGear };
    var insertDate = new DateTimePicker { Format = DateTimePickerFormat.Short };
    insertDate.ValueChanged += (_, _) => this.SetStatus($"Ribbon: date field {insertDate.Value:d}.");
    var insertTime = new TimePicker { ShowSeconds = false };
    insertTime.ValueChanged += (_, _) => this.SetStatus($"Ribbon: time field {insertTime.Value:hh\\:mm}.");
    var trackChanges = new CheckBox { Text = "Track changes" };
    trackChanges.CheckedChanged += (_, _) => this.SetStatus($"Ribbon: track changes {(trackChanges.Checked ? "on" : "off")}.");
    var fieldColor = new ColorPicker { SelectedColor = Color.RoyalBlue };
    fieldColor.SelectedColorChanged += (_, _) => this.SetStatus($"Ribbon: colour {fieldColor.SelectedColor.Name}.");
    var fieldState = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    fieldState.Items.AddRange(["Draft", "Final", "Archived"]);
    fieldState.SelectedIndex = 0;
    fieldState.SelectedIndexChanged += (_, _) => this.SetStatus($"Ribbon: state \"{fieldState.Text}\".");
    var fieldNote = new TextBox { Text = "note" };
    fields.Items.AddRange(
        new RibbonHostItem(insertDate) { HostWidth = 130 },
        new RibbonHostItem(insertTime) { HostWidth = 90 },
        new RibbonHostItem(trackChanges) { HostWidth = 130 },
        new RibbonHostItem(fieldColor) { HostWidth = 60 },
        new RibbonHostItem(fieldState) { HostWidth = 120 },
        new RibbonHostItem(fieldNote) { HostWidth = 120 });

    insert.Groups.AddRange(illustrations, tables, fields);

    var view = new RibbonTab("View");
    var zoom = new RibbonGroup("Zoom") { ImageIndex = _IconGear };
    zoom.Items.AddRange(
        new RibbonButton("Zoom") { ImageList = _icons, ImageIndex = _IconGear },
        new RibbonButton("100 %", RibbonItemSize.Small),
        new RibbonButton("Fit", RibbonItemSize.Small));
    // Owner-drawn fields: they size to a small row and keep working when the group collapses into
    // its flyout, which a hosted ComboBox or NumericUpDown cannot follow into a popup.
    var pageSetup = new RibbonGroup("Page Setup") { ImageIndex = _IconFile };
    var paper = new RibbonComboBox("Paper") { FieldWidth = 90 };
    paper.Items.AddRange(["A4", "A5", "Letter", "Legal"]);
    paper.SelectedIndex = 0;
    paper.SelectedIndexChanged += (_, _) => this.SetStatus($"Ribbon: paper \"{paper.SelectedItem}\".");
    var margin = new RibbonSpinner("Margin") { FieldWidth = 60, Minimum = 0, Maximum = 50, Value = 20 };
    margin.ValueChanged += (_, _) => this.SetStatus($"Ribbon: margin {margin.Value} mm.");
    var scale = new RibbonSpinner("Scale") { FieldWidth = 60, Minimum = 0.5m, Maximum = 4m, Increment = 0.25m, DecimalPlaces = 2, Value = 1m };
    scale.ValueChanged += (_, _) => this.SetStatus($"Ribbon: scale {scale.Value}.");
    pageSetup.Items.AddRange(paper, margin, scale);
    view.Groups.AddRange(zoom, pageSetup);

    ribbon.Tabs.AddRange(home, insert, view);

    // The File button opens a backstage over the whole window: a page with a hosted label, a command
    // that runs and closes it, and a second page whose content is only created when first shown.
    var backstage = new Backstage();
    backstage.Items.Add(new BackstagePage("Info", new Label { Text = "An owner-drawn backstage: Escape or the back arrow returns to the ribbon." }));
    var backstageSave = new BackstageCommand("Save");
    backstageSave.Click += (_, _) => this.SetStatus("Ribbon: Save chosen in the backstage.");
    backstage.Items.Add(backstageSave);
    backstage.Items.Add(new BackstagePage("About", new Label { Text = "NativeForms demo" }));
    backstage.PageSelected += (_, e) => this.SetStatus($"Ribbon: backstage page \"{e.Page.Text}\".");
    ribbon.ApplicationButton = new RibbonApplicationButton("File") { Backstage = backstage };
    ribbon.SelectedIndexChanged += (_, _)
        => this.SetStatus($"Ribbon: the {ribbon.SelectedTab?.Text} tab is showing.");

    // Quick Access Toolbar: icon-only commands at the right of the tab strip, reachable from any tab.
    var qatSave = new RibbonButton("Save") { ImageList = _icons, ImageIndex = _IconOpen };
    qatSave.Click += (_, _) => this.SetStatus("Ribbon: Quick Access Save.");
    var qatUndo = new RibbonButton("Undo") { ImageList = _icons, ImageIndex = _IconRed };
    qatUndo.Click += (_, _) => this.SetStatus("Ribbon: Quick Access Undo.");
    var qatRedo = new RibbonButton("Redo") { ImageList = _icons, ImageIndex = _IconGreen };
    qatRedo.Click += (_, _) => this.SetStatus("Ribbon: Quick Access Redo.");
    ribbon.QuickAccessItems.AddRange(qatSave, qatUndo, qatRedo);

    // Contextual tab group: a colour-coded "Table Tools" family shown only in context.
    var design = new RibbonTab("Design");
    var tableStyles = new RibbonGroup("Table Styles");
    tableStyles.Items.AddRange(
        new RibbonButton("Banded", RibbonItemSize.Small) { ImageList = _icons, ImageIndex = _IconBlue },
        new RibbonButton("Header", RibbonItemSize.Small) { ImageList = _icons, ImageIndex = _IconGreen });
    design.Groups.Add(tableStyles);
    ribbon.Tabs.Add(design);
    var tableTools = new RibbonContextualTabGroup("Table Tools", Color.FromArgb(0xFF, 0x00, 0x80, 0x00));
    ribbon.ContextualTabGroups.Add(tableTools);
    tableTools.Add(design);
    tableTools.Visible = true;

    // --- The accordion ----------------------------------------------------------------------

    var accordion = new Accordion {
      Bounds = new(16, 210, 300, 330),
      ImageList = _icons,
    };

    var mail = new AccordionPane("Mail") { ImageIndex = _IconBlue };
    mail.Controls.Add(new Label { Bounds = new(12, 10, 260, 18), Text = "Folders" });
    var folders = new ListBox { Bounds = new(12, 32, 264, 120) };
    folders.Items.AddRange(["Inbox", "Drafts", "Sent", "Archive"]);
    folders.SelectedIndex = 0;
    folders.SelectedIndexChanged += (_, _) => this.SetStatus($"Accordion: folder \"{folders.SelectedItem}\" selected.");
    mail.Controls.Add(folders);
    mail.Controls.Add(new CheckBox { Bounds = new(12, 160, 264, 20), Text = "Unread messages only" });
    var compose = new Button { Bounds = new(12, 188, 120, 28), Text = "Compose" };
    compose.Click += (_, _) => this.SetStatus("Accordion: Compose clicked.");
    mail.Controls.Add(compose);

    var calendar = new AccordionPane("Calendar") { ImageIndex = _IconGreen };
    calendar.Controls.Add(new Label { Bounds = new(12, 10, 260, 18), Text = "Show" });
    var calendarDay = new RadioButton { Bounds = new(12, 34, 264, 20), Text = "Day", Checked = true };
    calendar.Controls.Add(calendarDay);
    calendar.Controls.Add(new RadioButton { Bounds = new(12, 58, 264, 20), Text = "Work week" });
    calendar.Controls.Add(new RadioButton { Bounds = new(12, 82, 264, 20), Text = "Month" });
    // Kept inside 124 px so the Calendar body is complete even when a second pane is open beside
    // it and the two split the height the headers leave.
    calendar.Controls.Add(new CheckBox { Bounds = new(12, 104, 264, 20), Text = "Show declined events" });

    var contacts = new AccordionPane("Contacts") { ImageIndex = _IconPurple };
    contacts.Controls.Add(new Label { Bounds = new(12, 10, 80, 18), Text = "Search:" });
    contacts.Controls.Add(new TextBox { Bounds = new(96, 8, 180, 24), Text = "Hawkynt" });
    contacts.Controls.Add(new CheckBox { Bounds = new(12, 40, 264, 20), Text = "Favourites first", Checked = true });

    accordion.Panes.AddRange(mail, calendar, contacts);
    accordion.SelectedIndexChanged += (_, _)
        => this.SetStatus($"Accordion: the {accordion.SelectedPane?.Text} pane is open.");

    // --- The switches beside the accordion --------------------------------------------------

    var minimize = new CheckBox { Bounds = new(340, 214, 240, 20), Text = "Minimize the ribbon" };
    minimize.CheckedChanged += (_, _) => ribbon.Minimized = minimize.Checked;

    // Keep the switch and the double-click gesture in step: minimizing either way ticks the box.
    ribbon.MinimizedChanged += (_, _) => minimize.Checked = ribbon.Minimized;

    // Wide enough for the caption plus the check square once GTK measures it in the real font;
    // the layout audit fails a box that would elide its own text.
    var multiple = new CheckBox { Bounds = new(340, 240, 280, 20), Text = "Accordion: allow several open" };
    multiple.CheckedChanged += (_, _) => accordion.ExpandMode =
        multiple.Checked ? AccordionExpandMode.Multiple : AccordionExpandMode.Single;

    var narrow = new Button { Bounds = new(340, 270, 200, 28), Text = "Narrow the ribbon" };
    narrow.Click += (_, _) => {
      ribbon.Width = ribbon.Width > 420 ? 380 : 800;
      this.SetStatus($"Ribbon: width is {ribbon.Width} px — groups collapse as it shrinks.");
    };

    // A standalone GridPicker: the same reusable control the ribbon's Table button pops up, here
    // dropped straight onto the page to show it composes anywhere.
    var gridCaption = Caption("Grid picker (reusable table chooser)", 340, 308, 280);
    var gridPicker = new GridPicker { Bounds = new(340, 332, 120, 128), MaxColumns = 6, MaxRows = 5 };
    gridPicker.RangeSelected += (_, e) => this.SetStatus($"Grid: insert {e.Columns} × {e.Rows} table.");

    var accordionCaption = Caption("Accordion (Outlook-style navigation pane)", 16, 186, 380);

    page.Controls.AddRange(
        Caption("Ribbon (tabs → groups → items; double-click a tab to minimize)", 16, 12, 520),
        ribbon,
        accordionCaption,
        accordion,
        minimize,
        multiple,
        narrow,
        gridCaption,
        gridPicker);

    // The ribbon has no automatic layout owner, so minimizing it — which shrinks it to just its
    // tab strip — re-flows the content below by hand off PreferredHeightChanged, the honest
    // contract for a plain container.
    var baseRibbonHeight = ribbon.Height;
    (Control Control, int Top)[] below =
    [
        (accordionCaption, accordionCaption.Top),
            (accordion, accordion.Top),
            (minimize, minimize.Top),
            (multiple, multiple.Top),
            (narrow, narrow.Top),
            (gridCaption, gridCaption.Top),
            (gridPicker, gridPicker.Top),
        ];
    ribbon.PreferredHeightChanged += (_, _) => {
      var delta = ribbon.Height - baseRibbonHeight;
      foreach (var (control, top) in below)
        control.Top = top + delta;
    };

    // Snapshotted the instant each value was authored, so the restore cannot drift away from it.
    var ribbonTab = ribbon.SelectedIndex;
    var ribbonWidth = ribbon.Width;
    var accordionPane = accordion.SelectedIndex;
    var boldChecked = bold.Checked;
    var italicChecked = italic.Checked;
    var folderIndex = folders.SelectedIndex;
    var styleIndex = styleCombo.SelectedIndex;
    this.OnReset(() => {
      minimize.Checked = false;
      multiple.Checked = false;
      ribbon.Minimized = false;
      ribbon.Width = ribbonWidth;
      ribbon.SelectedIndex = ribbonTab;
      accordion.ExpandMode = AccordionExpandMode.Single;
      accordion.SelectedIndex = accordionPane;
      bold.Checked = boldChecked;
      italic.Checked = italicChecked;
      folders.SelectedIndex = folderIndex;
      styleCombo.SelectedIndex = styleIndex;
      paper.SelectedIndex = 0;
      margin.Value = 20;
      scale.Value = 1m;
    });

    this.Publish("ribbon.page", page);
    this.Publish("ribbon.control", ribbon);
    this.Publish("ribbon.backstage", backstage);
    this.Publish("ribbon.accordion", accordion);
    this.Publish("ribbon.paste", paste);
    this.Publish("ribbon.bold", bold);
    this.Publish("ribbon.clipboard", clipboard);
    this.Publish("ribbon.styles", styles);
    this.Publish("ribbon.styleCombo", styleCombo);
    this.Publish("ribbon.calendarDay", calendarDay);
    this.Publish("ribbon.minimize", minimize);
    this.Publish("ribbon.multiple", multiple);
    this.Publish("ribbon.narrow", narrow);
    this.Publish("ribbon.table", table);
    this.Publish("ribbon.picture", picture);
    this.Publish("ribbon.gridPicker", gridPicker);
    this.Publish("ribbon.mailPane", mail);
    this.Publish("ribbon.calendarPane", calendar);
    this.Publish("ribbon.contactsPane", contacts);
    this.Publish("ribbon.folders", folders);
    this.Publish("ribbon.compose", compose);

    return page;
  }
}
