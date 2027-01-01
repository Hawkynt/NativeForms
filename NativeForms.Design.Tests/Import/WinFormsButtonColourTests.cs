using Hawkynt.NativeForms.Design;
using NUnit.Framework;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #1197: a BackColor that <c>UseVisualStyleBackColor</c> hides in Windows Forms does not colour the button. Checked against
/// dotnet/winforms: ButtonBase.BackColor turns the switch off, and only the standard style's ButtonStandardAdapter asks it.
/// </summary>
[TestFixture]
internal sealed class WinFormsButtonColourTests {
  private const string On = "it.UseVisualStyleBackColor = true;";
  private const string Off = "it.UseVisualStyleBackColor = false;";
  private const string Red = "it.BackColor = System.Drawing.Color.Red;";
  private const string Grey = "it.BackColor = System.Drawing.SystemColors.Control;";
  private const string Toggle = "it.Appearance = System.Windows.Forms.Appearance.Button;";

  private static WinFormsConversionResult Convert(string kind, string designer, string code, bool reference = true) {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = $$"""
        using System;
        using System.Drawing;
        using System.Windows.Forms;
        namespace Sample;
        public partial class Main : Form {
          public Main() { InitializeComponent(); }
          {{code}}
        }
        """,
      ["Main.Designer.cs"] = $$"""
        namespace Sample;
        partial class Main {
          private void InitializeComponent() {
            this.it = new System.Windows.Forms.{{kind}}();
            this.SuspendLayout();
            {{designer.Replace("it.", "this.it.", StringComparison.Ordinal)}}
            this.Controls.Add(this.it);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.{{kind}} it;
        }
        """,
    }, reference ? WinFormsReference.Instance.Folder : null);
    WinFormsConversionTests.Compile(result.Files);
    return result;
  }

  /// <summary>The code-behind without what InitializeComponent set that moved there, under <c>#if</c>.</summary>
  private static string Own(WinFormsConversionResult result) => result.Files["Main.cs"].Split("  /// <summary>What InitializeComponent")[0];

  private static MigrationItem[] Colours(WinFormsConversionResult result) => [.. result.Report.Items.Where(static i => i.Item == "it.BackColor")];

  [TestCase("Button", Red + On, false, TestName = "on after the colour: the theme's face")]
  [TestCase("Button", On + Red, true, TestName = "on before the colour: the colour")]
  [TestCase("Button", Red + Off, true, TestName = "off after the colour: the colour")]
  [TestCase("Button", Red, true, TestName = "no switch: the colour")]
  [TestCase("Button", On + Red + On, false, TestName = "on before and after")]
  [TestCase("Button", Red + On + Off, true, TestName = "off last")]
  [TestCase("Button", Red + On + "it.BackColor = System.Drawing.Color.Blue;", true, TestName = "a colour last")]
  [TestCase("Button", "it.FlatStyle = System.Windows.Forms.FlatStyle.Flat;" + Red + On, true, TestName = "a flat button shows its colour")]
  [TestCase("Button", Red + On + "it.FlatStyle = System.Windows.Forms.FlatStyle.Popup;", true, TestName = "a popup button shows its colour")]
  [TestCase("CheckBox", Red + On, true, TestName = "a plain check box shows its colour")]
  [TestCase("RadioButton", Red + On, true, TestName = "a plain radio button shows its colour")]
  [TestCase("CheckBox", Toggle + Red + On, false, TestName = "a check box that looks like a button")]
  [TestCase("CheckBox", Red + On + Toggle, false, TestName = "a check box that looks like a button, set last")]
  [TestCase("RadioButton", Toggle + Red + On, false, TestName = "a radio button that looks like a button")]
  [TestCase("RadioButton", Toggle + On + Red, true, TestName = "a radio button, on before the colour")]
  [TestCase("Button", Grey, false, TestName = "the default colour without a switch")]
  [TestCase("Button", Grey + Off, false, TestName = "the default colour, off")]
  [TestCase("Button", "it.BackColor = System.Drawing.Color.FromKnownColor(System.Drawing.KnownColor.Control);" + Off, false, TestName = "the default colour by number")]
  [TestCase("CheckBox", Grey, true, TestName = "a plain check box keeps the default colour")]
  [TestCase("Button", "it.FlatStyle = System.Windows.Forms.FlatStyle.Flat;" + Grey, true, TestName = "a flat button keeps the default colour")]
  public void Given_AButtonOfADesigner_When_Imported_Then_ItHasOnlyAColourWindowsFormsShows(string kind, string designer, bool kept) {
    foreach (var reference in new[] { true, false }) {
      var result = Convert(kind, designer, "", reference);
      var code = result.Files["Main.Designer.cs"];

      Assert.Multiple(() => {
        Assert.That(code, kept ? Does.Contain("this.it.BackColor =") : Does.Not.Contain("BackColor"), code);
        Assert.That(code, Does.Not.Contain("UseVisualStyleBackColor"));
        Assert.That(Colours(result).Any(static i => i.Outcome == MigrationOutcome.Adjusted && i.Detail.StartsWith("Left out: ", StringComparison.Ordinal)), Is.EqualTo(!kept));
      });
    }
  }

  [Test]
  public void Given_CodeThatReadsAHiddenColour_When_Imported_Then_TheReportAsksToLook() {
    var result = Convert("Button", Red + On, "bool IsRed => it.BackColor == Color.Red;");
    Assert.That(Colours(result).Select(static i => i.Outcome), Does.Contain(MigrationOutcome.NeedsAttention));
  }

  [Test]
  public void Given_CodeThatComparesTheDefaultColour_When_Imported_Then_BothStay() {
    var result = Convert("Button", Grey, "void Flip() { if (it.BackColor == SystemColors.Control) it.BackColor = Color.Red; else it.BackColor = SystemColors.Control; }");
    Assert.Multiple(() => {
      Assert.That(result.Files["Main.Designer.cs"], Does.Contain("this.it.BackColor ="));
      Assert.That(result.Files["Main.cs"], Does.Not.Contain("ResetBackColor"));
    });
  }

  [TestCase("void Mark(bool on) { if (on) it.BackColor = Color.Red; else it.UseVisualStyleBackColor = true; }", "else it.ResetBackColor();", TestName = "turned on again")]
  [TestCase("void Mark(bool on) { if (on) { this.it.BackColor = Color.Red; } else { this.it.BackColor = SystemColors.Control; } }", "this.it.ResetBackColor();", TestName = "the default colour again")]
  [TestCase("void Add() { var b = new Button(); b.BackColor = Color.Red; b.UseVisualStyleBackColor = true; Controls.Add(b); }", "b.BackColor = Color.Red; b.ResetBackColor();", TestName = "a local button")]
  [TestCase("void Add() { var b = new Button { BackColor = Color.Red }; b.UseVisualStyleBackColor = true; Controls.Add(b); }", "b.ResetBackColor();", TestName = "a colour in the initializer")]
  [TestCase("class Mine : Button { public Mine() { BackColor = Color.Red; UseVisualStyleBackColor = true; } }", "BackColor = Color.Red; ResetBackColor();", TestName = "a button of its own")]
  public void Given_CodeThatGivesTheFaceBack_When_Imported_Then_ItResetsTheColour(string code, string expected) {
    var result = Convert("Button", On, code);
    var converted = Own(result);
    Assert.Multiple(() => {
      Assert.That(converted, Does.Contain(expected), converted);
      Assert.That(converted, Does.Not.Contain("UseVisualStyleBackColor"), converted);
      Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention && i.Item.Contains("BackColor", StringComparison.Ordinal)), Is.Empty);
    });
  }

  [TestCase(Red + On, "void Show() { it.UseVisualStyleBackColor = false; }", true, TestName = "a hidden colour shown later")]
  [TestCase(Red, "void Show(bool on) { it.UseVisualStyleBackColor = on; }", true, TestName = "a computed switch")]
  [TestCase(On, "void Show() { it.BackColor = Color.Red; it.UseVisualStyleBackColor = false; }", false, TestName = "off after a colour of the code")]
  [TestCase(On, "void Show(bool on) { it.UseVisualStyleBackColor = on; }", false, TestName = "no colour at all")]
  [TestCase("it.FlatStyle = System.Windows.Forms.FlatStyle.Flat;" + Red, "void Show(bool on) { it.UseVisualStyleBackColor = on; }", false, TestName = "a flat button")]
  public void Given_ASwitchInCode_When_ItCannotBeDecided_Then_TheReportAsksToLook(string designer, string code, bool asks) {
    var result = Convert("Button", designer, code);
    var item = result.Report.Items.Single(static i => i.File == "Main.cs" && i.Item == "Button.UseVisualStyleBackColor");
    Assert.Multiple(() => {
      Assert.That(item.Outcome, Is.EqualTo(asks ? MigrationOutcome.NeedsAttention : MigrationOutcome.Adjusted));
      Assert.That(Own(result), Does.Not.Contain("UseVisualStyleBackColor"));
    });
  }
}
