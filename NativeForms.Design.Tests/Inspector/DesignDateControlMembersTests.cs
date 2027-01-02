namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #457: the date controls' calendar, colour, layout and spinner members reach the designer — listed by
/// the catalog, edited in the property grid with the right editors, written into
/// <c>InitializeComponent</c> and read back into the live preview.
/// </summary>
[TestFixture]
internal sealed class DesignDateControlMembersTests {
  private const string Designer = """
    partial class Planner {
      private void InitializeComponent() {
        this.due = new DateTimePicker();
        this.month = new MonthCalendar();
        this.SuspendLayout();
        this.due.Name = "due";
        this.month.Name = "month";
        this.Controls.Add(this.due);
        this.Controls.Add(this.month);
        this.ResumeLayout(false);
      }
      private DateTimePicker due;
      private MonthCalendar month;
    }

    """;

  [TestCase("DateTimePicker", "CalendarFont", "CalendarForeColor", "CalendarMonthBackground", "CalendarTitleBackColor", "CalendarTitleForeColor", "CalendarTrailingForeColor", "DropDownAlign", "ShowUpDown")]
  [TestCase("MonthCalendar", "AnnuallyBoldedDates", "BoldedDates", "MonthlyBoldedDates", "CalendarDimensions", "ScrollChange", "SelectionRange", "ShowToday", "ShowTodayCircle", "ShowWeekNumbers", "TitleBackColor", "TitleForeColor", "TrailingForeColor")]
  public void The_catalog_offers_the_new_properties(string type, params string[] properties) {
    var info = ToolkitCatalog.Catalog.Find(type)!;

    Assert.That(properties.Where(p => info.FindProperty(p) is null), Is.Empty);
  }

  [Test]
  public void The_catalog_offers_FormatChanged() => Assert.That(ToolkitCatalog.Catalog.Find("DateTimePicker")!.FindEvent("FormatChanged"), Is.Not.Null);

  [Test]
  public void Picker_edits_in_the_property_grid_are_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "due");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("DropDownAlign").Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(inspector.PropertyRows.Row("DropDownAlign").Choices, Is.EqualTo(new[] { "Left", "Right" }));
      Assert.That(inspector.PropertyRows.Row("ShowUpDown").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
      Assert.That(inspector.EventRows.Select(r => r.Name), Does.Contain("FormatChanged"));
    });

    Assert.That(inspector.SetValue("DropDownAlign", "Right"), Is.True);
    Assert.That(inspector.SetValue("ShowUpDown", "True"), Is.True);
    Assert.That(inspector.SetValue("CalendarTitleBackColor", "Navy"), Is.True);
    Assert.That(inspector.SetValue("CalendarMonthBackground", "#FFFFF0"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var due = (DateTimePicker)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("due")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That((due.DropDownAlign, due.ShowUpDown), Is.EqualTo((LeftRightAlignment.Right, true)), written);
      Assert.That(due.CalendarTitleBackColor.ToArgb(), Is.EqualTo(System.Drawing.Color.Navy.ToArgb()));
      Assert.That(due.CalendarMonthBackground.ToArgb(), Is.EqualTo(System.Drawing.Color.FromArgb(255, 255, 240).ToArgb()));
    });
  }

  [Test]
  public void Calendar_edits_in_the_property_grid_are_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "month");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("ShowToday").Get(), Is.EqualTo("True"), "the Windows Forms default");
      Assert.That(inspector.PropertyRows.Row("ShowTodayCircle").Get(), Is.EqualTo("True"));
      Assert.That(inspector.PropertyRows.Row("ShowWeekNumbers").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
    });

    Assert.That(inspector.SetValue("CalendarDimensions", "2, 1"), Is.True);
    Assert.That(inspector.SetValue("ScrollChange", "1"), Is.True);
    Assert.That(inspector.SetValue("ShowToday", "False"), Is.True);
    Assert.That(inspector.SetValue("ShowWeekNumbers", "True"), Is.True);
    Assert.That(inspector.SetValue("TitleForeColor", "White"), Is.True);
    Assert.That(inspector.SetValue("TrailingForeColor", "Gray"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var month = (MonthCalendar)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("month")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(written, Does.Contain("this.month.CalendarDimensions = new Size(2, 1);"), written);
      Assert.That((month.CalendarDimensions, month.ScrollChange, month.ShowToday, month.ShowWeekNumbers), Is.EqualTo((new System.Drawing.Size(2, 1), 1, false, true)));
      Assert.That((month.TitleForeColor, month.TrailingForeColor), Is.EqualTo((System.Drawing.Color.White, System.Drawing.Color.Gray)));
    });
  }

  [Test]
  public void Bolded_dates_and_a_selection_range_in_the_file_survive_the_round_trip() {
    var text = Designer.Replace("""this.month.Name = "month";""", """
      this.month.BoldedDates = new System.DateTime[] { new System.DateTime(2027, 1, 15, 0, 0, 0, 0) };
            this.month.Name = "month";
            this.month.SelectionRange = new SelectionRange(new System.DateTime(2026, 3, 2, 0, 0, 0, 0), new System.DateTime(2026, 3, 4, 0, 0, 0, 0));
      """, StringComparison.Ordinal);
    var doc = DesignDocument.Parse(text);

    Assert.Multiple(() => {
      Assert.That(doc.Diagnostics, Is.Empty);
      Assert.That(doc.Write(), Is.EqualTo(text));
      Assert.That(DesignScene.Build(doc, ToolkitCatalog.Catalog).Find("month"), Is.TypeOf<MonthCalendar>());
    });
  }
}
