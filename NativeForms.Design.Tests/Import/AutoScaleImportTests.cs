namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// A Windows Forms form scales the moment <c>AutoScaleDimensions</c> or <c>AutoScaleMode</c> is set while its
/// layout is not suspended (<c>ContainerControl.LayoutScalingNeeded</c> lays out at once). A designer file
/// without <c>SuspendLayout()</c> therefore scales the form before it sets <c>ClientSize</c> and adds its
/// controls, which keep their designed pixels. A NativeForms form scales when it is first realized, so the
/// import calls <c>PerformAutoScale()</c> where Windows Forms scales.
/// </summary>
[TestFixture]
internal sealed class AutoScaleImportTests {
  private static string Designer(bool suspended) => $$"""
    namespace Store {
      partial class Home {
        private System.Windows.Forms.TextBox textBox1;
        private void InitializeComponent() {
          this.textBox1 = new System.Windows.Forms.TextBox();
          {{(suspended ? "this.SuspendLayout();" : "")}}
          this.textBox1.Location = new System.Drawing.Point(490, 246);
          this.textBox1.Size = new System.Drawing.Size(216, 31);
          this.AutoScaleDimensions = new System.Drawing.SizeF(10F, 25F);
          this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
          this.ClientSize = new System.Drawing.Size(800, 450);
          this.Controls.Add(this.textBox1);
          this.ResumeLayout(false);
          this.PerformLayout();
        }
      }
    }
    """;

  private const string Code = """
    namespace Store {
      public partial class Home : System.Windows.Forms.Form {
        public Home() { InitializeComponent(); }
      }
    }
    """;

  private static IReadOnlyDictionary<string, string> Convert(bool suspended)
    => WinFormsConverter.Convert(new Dictionary<string, string> { ["Home.Designer.cs"] = Designer(suspended), ["Home.cs"] = Code }).Files;

  [Test]
  public void Given_a_form_whose_layout_is_not_suspended_when_imported_then_it_scales_where_Windows_Forms_scales() {
    var files = Convert(suspended: false);
    var designer = files["Home.Designer.cs"];
    WinFormsConversionTests.Compile(files);

    var lines = designer.Split('\n').Select(l => l.Trim()).ToList();
    var dimensions = lines.FindIndex(l => l.StartsWith("this.AutoScaleDimensions = ", StringComparison.Ordinal));
    var mode = lines.FindIndex(l => l.StartsWith("this.AutoScaleMode = ", StringComparison.Ordinal));
    var clientSize = lines.FindIndex(l => l.StartsWith("this.ClientSize = ", StringComparison.Ordinal));
    Assert.Multiple(() => {
      Assert.That(lines[dimensions + 1], Is.EqualTo("this.PerformAutoScale();"), designer);
      Assert.That(lines[mode + 1], Is.EqualTo("this.PerformAutoScale();"), designer);
      Assert.That(mode, Is.LessThan(clientSize), "the client size and the controls come after the scaling point, unscaled");
    });
  }

  [Test]
  public void Given_a_form_whose_layout_is_suspended_when_imported_then_it_scales_when_it_opens() {
    var designer = Convert(suspended: true)["Home.Designer.cs"];

    Assert.That(designer, Does.Not.Contain("PerformAutoScale"), designer);
  }
}
