using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#489: the texts of WPF - inlines, links, documents, wrapping and access keys - imported.</summary>
[TestFixture]
internal sealed class WpfTextImportTests : ImportFixture {
  private const string Wpf = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" """;

  private sealed record View(string Designer, string Code, DesignScene Scene, MigrationItem[] Items) {
    internal string[] Attention => this.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => $"{i.Line} {i.Item}").ToArray();

    internal RichDocument Document(string name) => RtfSerializer.Parse(((RichTextBox)this.Scene.Find(name)!).Rtf);
  }

  /// <summary>Imports a window with <paramref name="content"/>, whose first line is 2. The result compiles.</summary>
  private async Task<View> Show(string content, string code = "") {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("MainWindow.xaml", $"<Window {Wpf} x:Class=\"Store.MainWindow\" Width=\"400\" Height=\"300\">\n{content}\n</Window>");
    this.Write("MainWindow.xaml.cs", $"using System.Diagnostics;\nnamespace Store; public partial class MainWindow {{ public MainWindow() {{ InitializeComponent(); }} {code} }}");
    var result = await this.Import();
    var file = result.Forms.Single();
    var (designer, source) = (File.ReadAllText(file), File.ReadAllText(file.Replace(".Designer.cs", ".cs")));
    var errors = WinFormsReference.Instance.Toolkit.WithOptions(new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary)).AddSyntaxTrees(
      Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(designer),
      Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(source),
      Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText("global using System; global using System.Drawing; global using Hawkynt.NativeForms;"))
      .GetDiagnostics().Where(static d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
    Assert.That(errors, Is.Empty, designer + source);
    var document = DesignDocument.Parse(designer);
    Assert.That(document.HasErrors, Is.False);
    return new(designer, source, DesignScene.Build(document, ToolkitCatalog.Catalog), result.Report.Items.Where(static i => i.File.EndsWith(".xaml", StringComparison.Ordinal)).ToArray());
  }

  [Test]
  public async Task Given_ATextWithALink_Then_TheLinkIsARangeOfTheLabelAndOpensItsAddress() {
    var view = await this.Show("""<StackPanel><TextBlock x:Name="help">Read the <Hyperlink NavigateUri="https://example.org">docs</Hyperlink> &amp; more</TextBlock></StackPanel>""");
    var label = (LinkLabel)view.Scene.Find("help")!;
    using (Assert.EnterMultipleScope()) {
      Assert.That((label.Text, label.LinkArea), Is.EqualTo(("Read the docs & more", new LinkArea(9, 4))));
      Assert.That(view.Designer, Does.Contain("this.help.Links[0].LinkData = \"https://example.org\";").And.Contain("this.help.UseMnemonic = false;"));
      Assert.That(view.Designer, Does.Contain("this.help.LinkClicked += this.OpenWebAddress;").And.Contain("UseShellExecute = true"));
      Assert.That(view.Attention, Is.Empty);
      Assert.That(view.Items.Single(static i => i.Item == "Hyperlink").Outcome, Is.EqualTo(MigrationOutcome.Adjusted));
    }
  }

  [Test]
  public async Task Given_AHandlerOfALink_Then_ItGetsTheAddressOfTheLink() {
    var view = await this.Show("""<Label x:Name="help"><Hyperlink x:Name="docs" NavigateUri="https://example.org/a" RequestNavigate="Open">Docs</Hyperlink></Label>""",
      "private void Open(object sender, System.Windows.Navigation.RequestNavigateEventArgs e) { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); e.Handled = true; }");
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Scene.Find("help"), Is.InstanceOf<LinkLabel>().With.Property("Text").EqualTo("Docs"));
      Assert.That(view.Designer, Does.Contain("this.help.LinkClicked += this.Open;").And.Not.Contain("OpenWebAddress").And.Contain("this.help.Links[0].Name = \"docs\";"));
      Assert.That(view.Code, Does.Contain("LinkLabelLinkClickedEventArgs e").And.Contain("new System.Diagnostics.ProcessStartInfo(new System.Uri((string)e.Link.LinkData").And.Not.Contain("Handled"));
      Assert.That(view.Attention, Is.EqualTo(new[] { "2 docs" }), "the name is no object here");
    }
  }

  [Test]
  public async Task Given_LinksWithDifferentHandlers_Then_TheReportHasThem() {
    var view = await this.Show("""
      <TextBlock x:Name="help"><Hyperlink Click="One">one</Hyperlink>,
        <Hyperlink Click="Two">two</Hyperlink>, <Hyperlink NavigateUri="Page2.xaml">three</Hyperlink></TextBlock>
      """, "private void One(object sender, System.Windows.RoutedEventArgs e) { } private void Two(object sender, System.Windows.RoutedEventArgs e) { }");
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Designer, Does.Contain("LinkArea = new LinkArea(0, 3)").And.Contain("Links.Add(5, 3)").And.Contain("Links.Add(10, 5)").And.Not.Contain("LinkClicked"));
      Assert.That(view.Attention, Is.EquivalentTo(new[] { "2 One", "3 Two", "3 NavigateUri" }));
    }
  }

  [Test]
  public async Task Given_ATextOfSeveralFormats_Then_AReadOnlyBoxShowsThem() {
    var view = await this.Show("""
      <StackPanel><TextBlock x:Name="note" TextWrapping="Wrap" FontSize="16">Plain <Bold>bold <Italic>both</Italic></Bold><LineBreak/><Run Foreground="Red" FontSize="24" TextDecorations="Underline">red</Run></TextBlock></StackPanel>
      """);
    var box = (RichTextBox)view.Scene.Find("note")!;
    using (Assert.EnterMultipleScope()) {
      Assert.That((box.Text.ReplaceLineEndings("\n"), box.ReadOnly, box.TabStop, box.BorderStyle, box.WordWrap), Is.EqualTo(("Plain bold both\nred", true, false, BorderStyle.None, true)));
      Assert.That(box.Height, Is.GreaterThan(40), "two lines, one of them large");
      Assert.That(view.Designer, Does.Contain("this.note.BackColor = theme.ControlBackground;").And.Contain("this.note.ForeColor = theme.ControlText;"), "it looks like the labels beside it");
      Assert.That(view.Document("note").Paragraphs.SelectMany(static p => p.Runs).Select(static r => (r.Text, r.Style, r.FontSize)), Is.EqualTo(new[] {
        ("Plain ", FontStyle.Regular, 12f), ("bold ", FontStyle.Bold, 12f), ("both", FontStyle.Bold | FontStyle.Italic, 12f), ("red", FontStyle.Underline, 18f) }));
      Assert.That(view.Document("note").Paragraphs[1].Runs[0].Color.ToArgb(), Is.EqualTo(System.Drawing.Color.Red.ToArgb()));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_ATextOfOneFormat_Then_ItIsALabelWithThatFont() {
    var view = await this.Show("""
      <StackPanel><TextBlock x:Name="a"><Bold><Run FontSize="20" Foreground="Blue">All</Run></Bold></TextBlock><TextBlock x:Name="b" TextDecorations="Strikethrough" Text="Old"/>
        <TextBlock x:Name="c" FontWeight="Bold"><Run FontWeight="Normal">R&amp;D</Run></TextBlock></StackPanel>
      """);
    var (a, b) = ((Label)view.Scene.Find("a")!, (Label)view.Scene.Find("b")!);
    using (Assert.EnterMultipleScope()) {
      Assert.That((a.Text, a.Font.Style, a.Font.SizeInPoints, a.ForeColor.ToArgb()), Is.EqualTo(("All", FontStyle.Bold, 15f, System.Drawing.Color.Blue.ToArgb())));
      Assert.That((b.Text, b.Font.Style), Is.EqualTo(("Old", FontStyle.Strikeout)));
      Assert.That(view.Scene.Find("c")!.Text, Is.EqualTo("R&&D"));
      Assert.That(view.Designer, Does.Not.Contain("this.c.Font"));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_WhatATextCannotHold_Then_TheReportHasItAndTheWordsStay() {
    var view = await this.Show("""
      <StackPanel><TextBlock x:Name="a">Press <Button Content="Go"/> now</TextBlock>
        <TextBlock x:Name="b"><Run x:Name="count">1</Run> item</TextBlock>
        <TextBlock x:Name="c"><Bold>See</Bold> <Hyperlink NavigateUri="https://example.org">this</Hyperlink></TextBlock></StackPanel>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(new[] { "a", "b", "c" }.Select(n => view.Scene.Find(n)!.Text), Is.EqualTo(new[] { "Press  now", "1 item", "See this" }));
      Assert.That(view.Attention, Is.EqualTo(new[] { "2 Button", "3 count", "4 Bold" }));
    }
  }

  [Test]
  public async Task Given_ADocument_Then_TheBoxHasItsParagraphsAndLists() {
    var view = await this.Show("""
      <RichTextBox x:Name="box"><FlowDocument FontSize="16"><Paragraph TextAlignment="Center" FontWeight="Bold">Title</Paragraph>
        <Paragraph Margin="10,0" TextIndent="20">First <Run Background="Yellow">marked</Run></Paragraph>
        <List><ListItem><Paragraph>a</Paragraph></ListItem><ListItem><Paragraph>b</Paragraph><List MarkerStyle="LowerRoman" StartIndex="4"><ListItem><Paragraph>c</Paragraph></ListItem></List></ListItem></List></FlowDocument></RichTextBox>
      """);
    var paragraphs = view.Document("box").Paragraphs;
    using (Assert.EnterMultipleScope()) {
      Assert.That(paragraphs.Select(static p => (p.ToPlainText(), p.Bullet)), Is.EqualTo(new[] { ("Title", false), ("First marked", false), ("a", true), ("b", true), ("iv. c", false) }));
      Assert.That((paragraphs[0].Alignment, paragraphs[0].Runs[0].Style, paragraphs[0].Runs[0].FontSize), Is.EqualTo((ContentAlignment.TopCenter, FontStyle.Bold, 12f)));
      Assert.That((paragraphs[1].Indent, paragraphs[1].HangingIndent, paragraphs[1].RightIndent), Is.EqualTo((30, -20, 10)));
      Assert.That(paragraphs[1].Runs[1].BackColor.ToArgb(), Is.EqualTo(System.Drawing.Color.Yellow.ToArgb()));
      Assert.That(paragraphs[2].Indent, Is.LessThan(paragraphs[4].Indent));
      Assert.That(((RichTextBox)view.Scene.Find("box")!).ReadOnly, Is.False);
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_AViewerWithATable_Then_ItIsReadOnlyAndTheRowsAreLines() {
    var view = await this.Show("""
      <FlowDocumentScrollViewer x:Name="view" Zoom="150"><FlowDocument><Paragraph>One</Paragraph><Paragraph>Two</Paragraph><Paragraph Margin="0">Three</Paragraph>
        <Table><TableRowGroup><TableRow><TableCell><Paragraph>x</Paragraph></TableCell><TableCell><Paragraph>y</Paragraph><Paragraph>z</Paragraph></TableCell></TableRow></TableRowGroup></Table>
        <BlockUIContainer><Button/></BlockUIContainer>
        <Paragraph Margin="0">At <Hyperlink NavigateUri="https://example.org">home</Hyperlink></Paragraph></FlowDocument></FlowDocumentScrollViewer>
      """);
    var box = (RichTextBox)view.Scene.Find("view")!;
    using (Assert.EnterMultipleScope()) {
      Assert.That((box.ReadOnly, box.ZoomFactor, box.DetectUrls), Is.EqualTo((true, 1.5f, false)));
      Assert.That(view.Document("view").Paragraphs.Select(static p => p.ToPlainText()), Is.EqualTo(new[] { "One", "", "Two", "Three", "x\ty z", "At home" }));
      Assert.That(view.Attention, Is.EquivalentTo(new[] { "3 Table", "4 Button", "5 Hyperlink" }));
    }
  }

  [TestCase("LowerLatin", 1, "a")]
  [TestCase("UpperLatin", 28, "AB")]
  [TestCase("UpperLatin", 702, "ZZ")]
  [TestCase("LowerRoman", 1994, "mcmxciv")]
  [TestCase("UpperRoman", 4, "IV")]
  [TestCase("Decimal", 12, "12")]
  public void Given_AListNumber_Then_ItIsWrittenInItsStyle(string style, int number, string expected) => Assert.That(ViewText.Marker(style, number), Is.EqualTo(expected));

  [Test]
  public async Task Given_WrappingAndTrimming_Then_LabelsAndFieldsDoTheSame() {
    var view = await this.Show("""
      <StackPanel><TextBlock x:Name="wraps" Width="80" TextWrapping="Wrap" Text="A text that needs more than one line"/><TextBlock x:Name="cut" TextTrimming="CharacterEllipsis" Text="A long text"/>
        <TextBox x:Name="soft" TextWrapping="Wrap"/><TextBox x:Name="hard" AcceptsReturn="True"/><TextBox x:Name="one"/></StackPanel>
      """);
    var (wraps, cut) = ((Label)view.Scene.Find("wraps")!, (Label)view.Scene.Find("cut")!);
    var fields = new[] { "soft", "hard", "one" }.Select(n => (TextBox)view.Scene.Find(n)!).Select(static t => (t.Multiline, t.WordWrap, t.AcceptsReturn));
    using (Assert.EnterMultipleScope()) {
      Assert.That((wraps.AutoSize, wraps.MaximumSize.Width, wraps.MinimumSize.Width), Is.EqualTo((true, 80, 80)));
      Assert.That((cut.AutoEllipsis, cut.AutoSize), Is.EqualTo((true, false)));
      Assert.That(fields, Is.EqualTo(new[] { (true, true, false), (true, false, true), (false, true, false) }));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_ALabelWithATarget_Then_ItsAccessKeyGoesThere() {
    var view = await this.Show("""
      <StackPanel><Label x:Name="caption" Content="_Name" Target="{Binding ElementName=nameBox}"/><AccessText x:Name="access" Text="_Go"/><CheckBox/><TextBox x:Name="nameBox"/><Label Content="_Gone" Target="{Binding ElementName=nowhere}"/></StackPanel>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(((Label)view.Scene.Find("caption")!).Text, Is.EqualTo("&Name"));
      Assert.That(view.Designer, Does.Contain("this.caption.MnemonicTarget = this.nameBox;"));
      Assert.That(view.Scene.Find("access"), Is.InstanceOf<Label>().With.Property("Text").EqualTo("&Go"));
      Assert.That(view.Attention, Is.EqualTo(new[] { "2 nowhere" }));
    }
  }
}
