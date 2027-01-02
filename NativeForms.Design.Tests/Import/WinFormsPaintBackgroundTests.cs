namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #770: an <c>OnPaintBackground</c> override converts unguarded. WinForms paints the background before <c>OnPaint</c>;
/// the toolkit's panels do too, its labels, check and radio boxes, group boxes and list views call it from their own
/// <c>OnPaint</c>, and for any other owner-drawn base the importer calls it at the start of the class's <c>OnPaint</c>.
/// </summary>
[TestFixture]
internal sealed class WinFormsPaintBackgroundTests {
  private static string Converts(string classes) {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Controls.cs"] = $$"""
        using System.Drawing;
        using System.Windows.Forms;
        {{classes}}
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Controls.cs"];
    Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
    return code;
  }

  private static int Count(string text, string part) => (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;

  [Test]
  public void A_panel_that_paints_no_background_keeps_its_override_as_written() {
    var code = Converts("""
      class Glass : Panel {
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) {
          base.OnPaint(e);
          e.Graphics.DrawLine(Pens.Black, 0, 0, Width, Height);
        }
      }
      """);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("protected override void OnPaintBackground(PaintEventArgs e) { }"));
      Assert.That(code, Does.Not.Contain("this.OnPaintBackground(e);"), "Panel's OnPaint calls it");
    });
  }

  [Test]
  public void A_painted_control_gets_its_background_painted_before_its_OnPaint() {
    var code = Converts("""
      class Dial : Control {
        protected override void OnPaintBackground(PaintEventArgs e) {
          base.OnPaintBackground(e);
          e.Graphics.FillRectangle(Brushes.Red, 0, 0, 4, 4);
        }
        protected override void OnPaint(PaintEventArgs e) {
          e.Graphics.DrawLine(Pens.Black, 0, 0, 10, 10);
        }
      }
      """);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("base.OnPaintBackground(e);"));
      Assert.That(code.IndexOf("this.OnPaintBackground(e);", StringComparison.Ordinal),
        Is.GreaterThan(code.IndexOf("protected override void OnPaint(PaintEventArgs e)", StringComparison.Ordinal)).And.LessThan(code.IndexOf("DrawLine", StringComparison.Ordinal)));
      Assert.That(Count(code, "this.OnPaintBackground(e);"), Is.EqualTo(1));
    });
  }

  [Test]
  public void A_control_with_only_a_background_gets_an_OnPaint_that_paints_it() {
    var code = Converts("""
      class Plate : Button {
        protected override void OnPaintBackground(PaintEventArgs pevent) {
          pevent.Graphics.FillRectangle(Brushes.Navy, ClientRectangle);
        }
      }
      """);
    Assert.That(code, Does.Contain("protected override void OnPaint(PaintEventArgs e)").And.Contain("this.OnPaintBackground(e);").And.Contain("base.OnPaint(e);"));
  }

  [Test]
  public void A_panel_whose_OnPaint_skips_the_base_needs_no_call_as_the_toolkit_paints_the_background_first() {
    var code = Converts("""
      class Shade : Panel {
        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.FillRectangle(Brushes.Gray, ClientRectangle);
        protected override void OnPaint(PaintEventArgs e) => e.Graphics.DrawLine(Pens.Black, 0, 0, 10, 10);
      }
      """);
    Assert.That(Count(code, "this.OnPaintBackground(e);"), Is.Zero, code);
  }

  [Test]
  public void A_derived_class_relies_on_its_converted_base_to_paint_the_background() {
    var code = Converts("""
      class Dial : Control {
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { }
      }
      class RedDial : Dial {
        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.FillRectangle(Brushes.Red, ClientRectangle);
      }
      """);
    Assert.Multiple(() => {
      Assert.That(Count(code, "this.OnPaintBackground(e);"), Is.EqualTo(1), code);
      Assert.That(code, Does.Contain("protected override void OnPaint(PaintEventArgs e) {\n    this.OnPaintBackground(e);\n  }"), code);
    });
  }

  [Test]
  public void A_form_that_paints_its_background_keeps_the_override_guarded_with_the_reason() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Main : Form {
          protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Color.Black);
        }
        """,
    }, WinFormsReference.Instance.Folder);

    Assert.Multiple(() => {
      Assert.That(result.Files["Main.cs"], Does.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items, Has.Some.Matches<MigrationItem>(e => e.Item == "OnPaintBackground" && e.Detail.Contains("paints its own background", StringComparison.Ordinal)));
    });
  }
}
