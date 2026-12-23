using System.Reflection;
using Hawkynt.NativeForms.WinForms;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#443: a Windows Forms form with every label and link label member converts with nothing to fix, compiles and runs.</summary>
[TestFixture]
internal sealed class WinFormsLabelImportTests : ImportFixture {
  [Test]
  public void Given_labels_and_link_labels_with_their_Windows_Forms_members_Then_every_member_converts_and_runs() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["About.Designer.cs"] = """
        namespace Store;
        partial class About {
          private System.ComponentModel.IContainer components = null;
          private void InitializeComponent() {
            this.components = new System.ComponentModel.Container();
            this.caption = new System.Windows.Forms.Label();
            this.notes = new System.Windows.Forms.LinkLabel();
            this.SuspendLayout();
            this.caption.AutoEllipsis = true;
            this.caption.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.caption.ImageIndex = 1;
            this.caption.Name = "caption";
            this.caption.Text = "A caption far too long for its label";
            this.caption.AutoSizeChanged += new System.EventHandler(this.OnCaptionAutoSize);
            this.caption.TextAlignChanged += new System.EventHandler(this.OnCaptionAlign);
            this.notes.ActiveLinkColor = System.Drawing.Color.Red;
            this.notes.AutoSize = true;
            this.notes.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.notes.DisabledLinkColor = System.Drawing.Color.Gray;
            this.notes.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.notes.LinkArea = new System.Windows.Forms.LinkArea(9, 5);
            this.notes.LinkBehavior = System.Windows.Forms.LinkBehavior.HoverUnderline;
            this.notes.LinkColor = System.Drawing.Color.Green;
            this.notes.LinkVisited = true;
            this.notes.Name = "notes";
            this.notes.Text = "Read the &notes";
            this.notes.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.notes.UseMnemonic = false;
            this.notes.VisitedLinkColor = System.Drawing.Color.Purple;
            this.notes.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.OnNotes);
            this.Controls.Add(this.caption);
            this.Controls.Add(this.notes);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.Label caption;
          private System.Windows.Forms.LinkLabel notes;
        }
        """,
      ["About.cs"] = """
        using System;
        using System.Windows.Forms;
        namespace Store;
        public partial class About : Form {
          public About() {
            InitializeComponent();
            notes.Links.Add(0, 4, "https://example.test/read");
          }
          public string Clicked = "";
          private void OnCaptionAutoSize(object sender, EventArgs e) { }
          private void OnCaptionAlign(object sender, EventArgs e) { }
          private void OnNotes(object sender, LinkLabelLinkClickedEventArgs e) {
            LinkLabel.Link link = e.Link;
            Clicked = (string)link.LinkData + " " + e.Button;
          }
          public int Links() => notes.Links.Count;
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var designer = result.Files["About.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(result.Files.Values, Has.None.Contains("WINFORMS_ORIGINAL"), string.Join("\n", result.Files.Values));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, string.Join("\n", result.Files.Values));
      Assert.That(designer, Does.Contain("new LinkArea(9, 5)").Or.Contain("LinkArea(9, 5)"));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });

    var about = Run(result.Files);
    var caption = Field<Label>(about, "caption");
    var notes = Field<LinkLabel>(about, "notes");

    Assert.Multiple(() => {
      Assert.That((caption.AutoEllipsis, caption.FlatStyle, caption.ImageIndex), Is.EqualTo((true, FlatStyle.Flat, 1)));
      Assert.That((notes.ActiveLinkColor, notes.DisabledLinkColor, notes.LinkColor, notes.VisitedLinkColor), Is.EqualTo((System.Drawing.Color.Red, System.Drawing.Color.Gray, System.Drawing.Color.Green, System.Drawing.Color.Purple)));
      Assert.That((notes.AutoSize, notes.BorderStyle, notes.TextAlign, notes.UseMnemonic), Is.EqualTo((true, BorderStyle.FixedSingle, Drawing.ContentAlignment.MiddleLeft, false)));
      Assert.That((notes.LinkBehavior, notes.Links[1].Visited), Is.EqualTo((LinkBehavior.HoverUnderline, true)), "LinkVisited marked the designed link, now second in text order");
      Assert.That(notes.Links.Select(l => (l.Start, l.Length)), Is.EqualTo(new[] { (0, 4), (9, 5) }), "the code-behind added a second link");
      Assert.That(about.GetType().GetMethod("Links")!.Invoke(about, []), Is.EqualTo(2));
    });
  }

  /// <summary>Compiles the converted files against the toolkit and the compatibility package, and creates the form.</summary>
  private static Form Run(IReadOnlyDictionary<string, string> files) {
    WinFormsConversionTests.Compile(files);
    var compilation = WinFormsReference.Instance.Toolkit
      .AddSyntaxTrees(files.Select(f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key)))
      .WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    using var image = new MemoryStream();
    var emitted = compilation.Emit(image);
    Assert.That(emitted.Success, Is.True, string.Join("\n", emitted.Diagnostics));
    _ = typeof(ControlCompat);
    var assembly = Assembly.Load(image.ToArray());
    return (Form)Activator.CreateInstance(assembly.GetType("Store.About")!)!;
  }

  private static T Field<T>(object owner, string name)
    => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
}
