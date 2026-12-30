using System.Reflection;
using Hawkynt.NativeForms.WinForms;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#447: a Windows Forms form with every spinner member converts with nothing to fix, compiles and runs.</summary>
[TestFixture]
internal sealed class WinFormsUpDownImportTests : ImportFixture {
  [Test]
  public void Given_spinners_with_their_Windows_Forms_members_Then_every_member_converts_and_runs() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = """
        namespace Store;
        partial class Shop {
          private void InitializeComponent() {
            this.amount = new System.Windows.Forms.NumericUpDown();
            this.size = new System.Windows.Forms.DomainUpDown();
            this.SuspendLayout();
            this.amount.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.amount.Hexadecimal = true;
            this.amount.InterceptArrowKeys = false;
            this.amount.Maximum = new decimal(new int[] { 1000, 0, 0, 0 });
            this.amount.Name = "amount";
            this.amount.ReadOnly = true;
            this.amount.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.amount.UpDownAlign = System.Windows.Forms.LeftRightAlignment.Left;
            this.amount.Value = new decimal(new int[] { 255, 0, 0, 0 });
            this.size.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.size.Items.Add("Small");
            this.size.Items.Add("Large");
            this.size.Name = "size";
            this.size.ReadOnly = true;
            this.size.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            this.size.UpDownAlign = System.Windows.Forms.LeftRightAlignment.Left;
            this.Controls.Add(this.amount);
            this.Controls.Add(this.size);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.NumericUpDown amount;
          private System.Windows.Forms.DomainUpDown size;
        }
        """,
      ["Shop.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Shop : Form {
          public Shop() {
            InitializeComponent();
            amount.Accelerations.Add(new NumericUpDownAcceleration(2, 10));
            amount.Accelerations.AddRange(new NumericUpDownAcceleration[] { new NumericUpDownAcceleration(5, 100) });
          }
          public int Steps() {
            var total = 0;
            foreach (NumericUpDownAcceleration step in amount.Accelerations)
              total += step.Seconds;
            return total + amount.Accelerations.Count;
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var designer = result.Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(result.Files.Values, Has.None.Contains("WINFORMS_ORIGINAL"), string.Join("\n", result.Files.Values));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, string.Join("\n", result.Files.Values));
      Assert.That(designer, Does.Contain("LeftRightAlignment.Left"));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });

    var shop = Run(result.Files);
    var amount = Field<NumericUpDown>(shop, "amount");
    var size = Field<DomainUpDown>(shop, "size");

    Assert.Multiple(() => {
      Assert.That((amount.BorderStyle, amount.Hexadecimal, amount.InterceptArrowKeys, amount.ReadOnly), Is.EqualTo((BorderStyle.FixedSingle, true, false, true)));
      Assert.That((amount.TextAlign, amount.UpDownAlign), Is.EqualTo((Drawing.ContentAlignment.MiddleRight, LeftRightAlignment.Left)));
      Assert.That((amount.Value, amount.Text), Is.EqualTo((255m, "FF")));
      Assert.That((size.BorderStyle, size.ReadOnly, size.TextAlign, size.UpDownAlign), Is.EqualTo((BorderStyle.None, true, Drawing.ContentAlignment.MiddleCenter, LeftRightAlignment.Left)));
      Assert.That(amount.Accelerations.Select(a => (a.Seconds, a.Increment)), Is.EqualTo(new[] { (2, 10m), (5, 100m) }));
      Assert.That(shop.GetType().GetMethod("Steps")!.Invoke(shop, []), Is.EqualTo(9), "the code-behind walks the table");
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
    return (Form)Activator.CreateInstance(assembly.GetType("Store.Shop")!)!;
  }

  private static T Field<T>(object owner, string name)
    => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
}
