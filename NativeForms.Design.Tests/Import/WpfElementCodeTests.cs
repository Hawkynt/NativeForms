using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#491: code of a WPF view that uses members of its elements, imported, compiled and run.</summary>
[TestFixture]
internal sealed class WpfElementCodeTests : WpfCodeFixture {
  private const string Elements = """
    <StackPanel x:Name="panel">
      <Button x:Name="go" Content="Go" Click="Go_Click"/><TextBlock x:Name="text"/><Label x:Name="label" Content="_Name"/>
      <CheckBox x:Name="check" Content="Check"/><CheckBox x:Name="three" IsThreeState="True"/><RadioButton x:Name="radio"/><ToggleButton x:Name="toggle"/>
      <TextBox x:Name="box"/><PasswordBox x:Name="secret"/><ListBox x:Name="list"/><ComboBox x:Name="combo"/>
      <GroupBox x:Name="group" Header="Group"><Canvas x:Name="canvas"><Button x:Name="placed"/></Canvas></GroupBox>
      <Expander x:Name="more" Header="More"><Grid x:Name="grid"><Label x:Name="inGrid"/></Grid></Expander>
      <Button x:Name="rich"><StackPanel><TextBlock Text="a"/><TextBox/></StackPanel></Button>
      <StackPanel x:Name="across" Orientation="Horizontal"><Label Content="1"/></StackPanel><StackPanel x:Name="empty"/><WrapPanel x:Name="wrap"/>
      <Menu><MenuItem x:Name="item" Header="_File"><MenuItem x:Name="sub" Header="Open" IsCheckable="True"/></MenuItem></Menu>
      <TabControl x:Name="tabs"><TabItem x:Name="tab" Header="One"/><TabItem Header="Two"/></TabControl>
    </StackPanel>
    """;

  private static string Handler(string statement) => $"private void Go_Click(object sender, RoutedEventArgs e) {{ {statement} }}";

  private Task Run(string statement, Action<Running> check, string more = "")
    => this.Show(more + Handler(statement), running => {
      running.Go();
      check(running);
    }, body: Elements);

  /// <summary>The culture of the converted code; a test run can be without the data of any.</summary>
  private static CultureInfo AmericanOrInvariant {
    get {
      try {
        return CultureInfo.GetCultureInfo("en-US");
      } catch (CultureNotFoundException) {
        return CultureInfo.InvariantCulture;
      }
    }
  }

  // --- texts ---

  [TestCase("label.Content = \"_Save & go\";", "&Save && go")]
  [TestCase("label.Content = 1.5;", "1.5")]
  [TestCase("label.Content = true;", "True")]
  [TestCase("label.Content = null;", "")]
  [TestCase("string s = \"a_b & c__d\"; label.Content = s;", "a&b && c_d")]
  [TestCase("label.Content = text.Text == \"\" ? \"_Yes\" : \"_No\";", "&Yes")]
  [TestCase("label.Content += \"s\";", "&Names")]
  [TestCase("label.Content = check.Content;", "Check")]
  [TestCase("label.Content = (string)label.Content + label.Content;", "&NameName")]
  [TestCase("this.label.Content = \"a\";", "a")]
  [TestCase("((Label)this.label).Content = \"b\";", "b")]
  public async Task Given_a_content_When_code_sets_it_Then_the_control_shows_it(string statement, string expected)
    => await this.Run(statement, running => Assert.That(running.Of<Label>("label").Text, Is.EqualTo(expected), this.Hand));

  /// <summary>WPF writes a date as its type converter does, and in the culture of the view, which is en-US.</summary>
  [TestCase("new DateTime(2027, 1, 2)", "d")]
  [TestCase("new DateTime(2027, 1, 2, 3, 4, 5)", "g")]
  public async Task Given_a_date_as_content_Then_it_is_written_as_in_wpf(string date, string format)
    => await this.Run($"label.Content = {date};", running => Assert.That(running.Of<Label>("label").Text, Is.EqualTo(new DateTime(2027, 1, 2, 3, 4, 5).ToString(format, AmericanOrInvariant))));

  [TestCase("text.Text = (label.Content == \"_Name\") + \" \" + (label.Content != \"x\") + \" \" + label.Content;", "True True _Name")]
  [TestCase("text.Text = (radio.Content == null) + \" \" + ((Button)sender).Content.ToString().Length;", "True 2")]
  [TestCase("var b = sender as Button; text.Text = (string)b.Content;", "Go")]
  [TestCase("if (sender is Button b) text.Text = (string)b.Content;", "Go")]
  [TestCase("Button b = (Button)sender; b.Content = \"x\"; text.Text = go.Content + \"y\";", "xy")]
  [TestCase("secret.Password = \"p\"; text.Text = secret.Password + group.Header + more.Header + tab.Header + item.Header;", "pGroupMoreOne_File")]
  [TestCase("Title = \"T\"; text.Text = this.Title + Title;", "TT")]
  [TestCase("text.Text = \"Tom & Jerry_\";", "Tom & Jerry_")]
  public async Task Given_a_text_When_code_reads_it_Then_it_is_that_of_wpf(string statement, string expected)
    => await this.Run(statement, running => Assert.That(running.Text, Is.EqualTo(expected), this.Hand));

  /// <summary>A text block has no access keys, and its <c>&amp;</c> is one.</summary>
  [Test]
  public async Task Given_a_text_block_When_code_sets_its_text_Then_it_has_no_access_key()
    => await this.Run("text.Text = \"Tom & Jerry\";", static running => Assert.That(running.Of<Label>("text").UseMnemonic, Is.False));

  // --- checks ---

  [TestCase("check.IsChecked = true; if (check.IsChecked == true) text.Text = \"a\";", "a", "if (check.Checked)")]
  [TestCase("if (check.IsChecked != true) text.Text = \"a\";", "a", "if (!check.Checked)")]
  [TestCase("if (false == check.IsChecked) text.Text = \"a\";", "a", "if (!check.Checked)")]
  [TestCase("check.IsChecked = !check.IsChecked; if ((bool)check.IsChecked) text.Text = \"a\";", "a", "if (check.Checked)")]
  [TestCase("radio.IsChecked = true; if (radio.IsChecked.Value && !toggle.IsChecked.Value) text.Text = \"a\";", "a", "if (radio.Checked && !toggle.Checked)")]
  [TestCase("if (!(check.IsChecked ?? false) && !check.IsChecked.GetValueOrDefault()) text.Text = \"a\";", "a", "if (!(check.Checked) && !check.Checked)")]
  [TestCase("bool? b = check.IsChecked; text.Text = b.HasValue + \" \" + b;", "True False", "bool? b = ((bool?)check.Checked);")]
  [TestCase("if ((sender as RadioButton)?.IsChecked != true) text.Text = \"a\";", "a", "(sender as RadioButton)?.Checked != true")]
  [TestCase("sub.IsChecked = true; text.Text = sub.IsChecked.ToString();", "True", "sub.Checked = true;")]
  [TestCase("three.IsChecked = null; text.Text = (three.IsChecked == null) + \" \" + (three.IsChecked == true) + \" \" + (three.IsChecked == false) + \" \" + three.IsChecked.HasValue;", "True False False False", "three.CheckState = CheckState.Indeterminate;")]
  [TestCase("three.IsChecked = true; text.Text = three.IsChecked + \" \" + (three.IsChecked == true);", "True True", "three.CheckState == CheckState.Checked")]
  [TestCase("bool? b = null; three.IsChecked = b; text.Text = (three.IsChecked == null).ToString();", "True", null)]
  public async Task Given_is_checked_Then_the_code_does_what_it_did(string statement, string shown, string? expected) {
    await this.Run(statement, running => Assert.That(running.Text, Is.EqualTo(shown), this.Hand));
    if (expected is not null)
      Assert.That(this.Hand, Does.Contain(expected));
  }

  // --- states ---

  [TestCase("box.Visibility = Visibility.Collapsed; if (box.Visibility != Visibility.Visible) text.Text = \"a\";", "a", "box.Visible = false;")]
  [TestCase("box.Visibility = box.Visibility == System.Windows.Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; text.Text = box.IsVisible.ToString();", "False", "box.Visible = box.Visible ? false : true;")]
  [TestCase("box.Visibility = Visibility.Collapsed; if (Visibility.Collapsed == box.Visibility) text.Text = \"a\";", "a", "if (!box.Visible)")]
  [TestCase("label.Visibility = Visibility.Collapsed; box.Visibility = label.Visibility; text.Text = box.IsVisible.ToString();", "False", "box.Visible = label.Visible;")]
  [TestCase("box.IsEnabled = false; item.IsEnabled = false; text.Text = box.IsEnabled + \" \" + item.IsEnabled;", "False False", "box.Enabled = false;")]
  [TestCase("box.IsReadOnly = true; more.IsExpanded = !more.IsExpanded; text.Text = box.IsReadOnly + \" \" + more.IsExpanded;", "True True", "more.Expanded = !more.Expanded;")]
  [TestCase("this.Topmost = true; WindowState = WindowState.Maximized; text.Text = (WindowState == WindowState.Maximized) + \" \" + Topmost;", "True True", "WindowState = FormWindowState.Maximized;")]
  public async Task Given_a_state_Then_it_is_that_of_the_control(string statement, string shown, string expected) {
    await this.Run(statement, running => Assert.That(running.Text, Is.EqualTo(shown), this.Hand));
    Assert.That(this.Hand, Does.Contain(expected));
  }

  [Test]
  public async Task Given_a_hidden_control_Then_the_report_says_that_it_leaves_no_gap() {
    await this.Run("box.Visibility = Visibility.Hidden;", static running => Assert.That(running.Of<TextBox>("box").Visible, Is.False));
    Assert.That(_items.Where(static i => i.Item == "Go_Click" && i.Detail.Contains("Visibility.Hidden", StringComparison.Ordinal)).Select(static i => i.Outcome), Is.EqualTo(new[] { MigrationOutcome.Adjusted }));
  }

  [TestCase("label.Background = Brushes.Salmon;", "Salmon")]
  [TestCase("label.Background = new SolidColorBrush(Colors.Red);", "Red")]
  [TestCase("label.Background = new System.Windows.Media.SolidColorBrush(Color.FromRgb(255, 0, 0));", "#FF0000")]
  [TestCase("label.Background = new SolidColorBrush(Color.FromArgb(0xFF, 0, 128, 0));", "#008000")]
  [TestCase("label.Background = text.Text == \"\" ? Brushes.Blue : null;", "Blue")]
  public async Task Given_a_brush_of_one_colour_Then_the_control_has_it(string statement, string colour)
    => await this.Show(Handler(statement), running => {
      running.Go();
      Assert.That(running.Of<Label>("label").BackColor.ToArgb(), Is.EqualTo(ColorTranslator.FromHtml(colour).ToArgb()));
    }, "using System.Windows.Media;", body: Elements);

  // --- lists and events ---

  [Test]
  public async Task Given_a_list_When_code_fills_it_Then_nothing_is_selected_and_the_event_tells_of_the_next_choice()
    => await this.Run("list.SelectionChanged += OnSelected; list.ItemsSource = new System.Collections.Generic.List<string> { \"a\", \"b\" }; text.Text += list.SelectedIndex; list.SelectedIndex = 1;",
      static running => Assert.That(running.Text, Is.EqualTo("-1b")), "private void OnSelected(object sender, SelectionChangedEventArgs e) { if (list.SelectedItem != null) text.Text += list.SelectedItem; } ");

  [Test]
  public async Task Given_events_of_the_window_in_code_Then_they_come() {
    await this.Show("private bool _loaded; private void Wire() { Loaded += (s, e) => _loaded = true; this.Closing += OnClosing; } private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e) { e.Cancel = true; } " + Handler("Wire(); text.Text = _loaded.ToString();"),
      static running => running.Go(), body: Elements);
    Assert.That(this.Hand, Does.Contain("Load += (s, e)").And.Contain("this.FormClosing += OnClosing;"));
  }

  // --- children ---

  [Test]
  public async Task Given_a_stack_panel_When_code_adds_elements_Then_they_are_below_or_beside_the_others()
    => await this.Run("""
      for (int i = 0; i < 3; ++i) { var t = new TextBlock { Text = "a & b" + i, Margin = new Thickness(2) }; empty.Children.Add(t); }
      empty.Children.RemoveAt(1);
      Button b = new Button(); b.Content = "_New"; b.Click += Go2; panel.Children.Add(b); across.Children.Add(new CheckBox { Content = "2", IsChecked = true });
      text.Text = empty.Children.Count + " " + panel.Children.Contains(b) + " " + panel.Children.IndexOf(go);
      foreach (UIElement c in empty.Children) c.IsEnabled = false;
      """.ReplaceLineEndings(" "), running => {
        Assert.That(running.Text, Is.EqualTo("2 True 0"));
        running.Form.PerformLayout();
        var (first, second) = ((Label)running.Of<TableLayoutPanel>("empty").Controls[0], (Label)running.Of<TableLayoutPanel>("empty").Controls[1]);
        Assert.That((first.Text, first.UseMnemonic, first.Enabled, first.Margin), Is.EqualTo(("a & b0", false, false, new Padding(2))));
        Assert.That(second.Top, Is.GreaterThanOrEqualTo(first.Bottom).And.LessThan(first.Bottom + 12), "right below");
        Assert.That(second.Left, Is.EqualTo(first.Left));
        var panel = running.Of<TableLayoutPanel>("panel");
        var (last, before) = (panel.Controls[^1], panel.Controls[^2]);
        Assert.That((last.Text, last.Top >= before.Bottom, last.Width), Is.EqualTo(("&New", true, before.Width)));
        Assert.That(last.Height, Is.LessThan(60), "as high as its text");
        var across = running.Of<TableLayoutPanel>("across");
        Assert.That(((CheckBox)across.Controls[1]).Checked && across.Controls[1].Left >= across.Controls[0].Right && across.Controls[1].Top == across.Controls[0].Top);
      }, "private void Go2(object sender, RoutedEventArgs e) { } ");

  [Test]
  public async Task Given_a_stack_panel_When_code_clears_and_fills_it_Then_it_starts_at_the_top_again()
    => await this.Run("across.Children.Clear(); empty.Children.Add(new Label { Content = \"old\" }); empty.Children.Clear(); empty.Children.Add(new Label { Content = \"new\" }); ((Label)empty.Children[0]).Content += \"er\"; empty.Children.Remove(label);", static running => {
      running.Form.PerformLayout();
      var only = running.Of<TableLayoutPanel>("empty").Controls.Single();
      Assert.That((only.Text, only.Top), Is.EqualTo(("newer", 0)));
      Assert.That(running.Of<TableLayoutPanel>("across").Controls, Is.Empty);
    });

  [Test]
  public async Task Given_a_canvas_or_a_wrap_panel_When_code_places_elements_Then_they_are_there()
    => await this.Run("double x = 20.6; var b = new Button { Content = \"b\", Width = 50 }; canvas.Children.Add(b); Canvas.SetLeft(b, x); Canvas.SetTop(b, 30); wrap.Children.Add(new Label()); text.Text = Canvas.GetLeft(b) / 2 + \" \" + canvas.Children.Count;", static running => {
      var added = running.Of<Panel>("canvas").Controls[1];
      Assert.That((added.Location, added.Width, running.Text), Is.EqualTo((new Point(21, 30), 50, "10.5 2")));
      Assert.That(running.Of<FlowLayoutPanel>("wrap").Controls, Has.Count.EqualTo(1));
    });

  [Test]
  public async Task Given_a_menu_item_When_code_adds_one_to_it_Then_it_is_in_the_menu()
    => await this.Run("var m = new MenuItem { Header = \"_Close\", IsCheckable = true }; m.Click += Go2; item.Items.Add(m); text.Text = item.Items.Count.ToString();", static running => {
      Assert.That(running.Text, Is.EqualTo("2"));
      var added = (ToolStripMenuItem)((ToolStripMenuItem)running.Form.MainMenuStrip!.Items[0]).DropDownItems[1];
      Assert.That((added.Text, added.CheckOnClick), Is.EqualTo(("&Close", true)));
    }, "private void Go2(object sender, RoutedEventArgs e) { text.Text = ((MenuItem)sender).Header.ToString(); } ");

  // --- what is not known ---

  [TestCase("rich.Content = \"a\";")]
  [TestCase("label.Content = box;")]
  [TestCase("label.Content = new StackPanel();")]
  [TestCase("grid.Children.Add(new Label());")]
  [TestCase("var p = new StackPanel();")]
  [TestCase("tab.Visibility = Visibility.Collapsed;")]
  [TestCase("foreach (var c in panel.Children) if (c is TextBlock) text.Text = \"a\";")]
  [TestCase("foreach (var c in panel.Children) if (c is StackPanel) text.Text = \"a\";")]
  [TestCase("label.Background = new SolidColorBrush(Color.FromArgb(100, 0, 128, 0));")]
  [TestCase("label.Background = new LinearGradientBrush();")]
  [TestCase("text.Text = label.Background.ToString();")]
  [TestCase("Find().Content = \"a\";")]
  public async Task Given_what_has_no_counterpart_Then_it_is_reported_and_not_guessed(string statement) {
    await this.Convert(Handler(statement) + " private Button Find() => go;", "using System.Windows.Media;", body: Elements);
    Assert.That(this.Lost, Has.Exactly(1).StartsWith("2 Go_Click"), this.Hand);
  }

  /// <summary>An item of a menu is no control here, so the cast would fail while the application runs.</summary>
  [Test]
  public async Task Given_a_handler_of_a_menu_item_When_it_casts_to_an_element_Then_it_is_reported() {
    await this.Convert(Handler("") + " private void Open(object sender, RoutedEventArgs e) { ((FrameworkElement)sender).IsEnabled = false; }",
      body: "<StackPanel><Button x:Name=\"go\" Click=\"Go_Click\"/><Menu><MenuItem Header=\"a\" Click=\"Open\"/></Menu></StackPanel>");
    Assert.That(this.Lost, Has.Exactly(1).StartsWith("2 Open"), this.Hand);
  }

  /// <summary>Types of the project, or of a namespace the file uses, that have the name of one of WPF.</summary>
  [Test]
  public async Task Given_a_type_of_the_project_with_a_name_of_wpf_Then_it_stays() {
    this.Write("Slider.cs", "namespace Store; public class Slider { public bool IsEnabled = true; } public class TextBlock { public string Text = \"t\"; }");
    await this.Show("private Slider _slider = new Slider(); private Calendar _days = new GregorianCalendar(); " + Handler("TextBlock t = new TextBlock(); object o = _slider; text.Text = t.Text + ((Slider)o).IsEnabled + _slider.IsEnabled + _days.MinSupportedDateTime.Year;"), running => {
      running.Go();
      Assert.That(running.Text, Is.EqualTo("tTrueTrue1"), this.Hand);
    }, "using System.Globalization;", body: Elements);
  }

  /// <summary>A name the code declares is not the element of that name.</summary>
  [Test]
  public async Task Given_a_variable_with_the_name_of_an_element_Then_its_members_stay() {
    this.Write("Note.cs", "namespace Store; public class Note { public string Content; }");
    await this.Run("var note = new Note(); note.Content = \"_a\"; Show(note); text.Text = note.Content;", running => Assert.That(running.Text, Is.EqualTo("_a!"), this.Hand),
      "private void Show(Note label) { label.Content += \"!\"; } ");
  }
}
