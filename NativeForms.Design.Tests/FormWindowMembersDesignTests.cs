using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#455: the form's caption, taskbar and chrome members reach the property grid and survive a
/// <c>.Designer.cs</c> round trip.</summary>
[TestFixture]
internal sealed class FormWindowMembersDesignTests {
  private static DesignerTypeInfo Form => ToolkitCatalog.Catalog.Find("Form") ?? throw new AssertionException("Form is not catalogued");

  [TestCase("ControlBox", typeof(bool), true)]
  [TestCase("HelpButton", typeof(bool), false)]
  [TestCase("KeyPreview", typeof(bool), false)]
  [TestCase("ShowIcon", typeof(bool), true)]
  [TestCase("ShowInTaskbar", typeof(bool), true)]
  [TestCase("SizeGripStyle", typeof(SizeGripStyle), SizeGripStyle.Auto)]
  [TestCase("FormScreenCaptureMode", typeof(ScreenCaptureMode), ScreenCaptureMode.Allow)]
  [TestCase("FormCornerPreference", typeof(FormCornerPreference), FormCornerPreference.Default)]
  public void Given_Form_When_ThePropertyGridListsIt_Then_TheMemberIsThereWithItsDefault(string name, Type type, object defaultValue) {
    var property = Form.FindProperty(name);
    Assert.That(property, Is.Not.Null, name);
    Assert.Multiple(() => {
      Assert.That(property!.PropertyType, Is.EqualTo(type));
      Assert.That(Form.GetDefaultValue(property), Is.EqualTo(defaultValue));
    });
  }

  [TestCase("TransparencyKey")]
  [TestCase("FormBorderColor")]
  [TestCase("FormCaptionBackColor")]
  [TestCase("FormCaptionTextColor")]
  public void Given_Form_When_AColourMemberIsListed_Then_ItDefaultsToEmpty(string name) {
    var property = Form.FindProperty(name);
    Assert.That(property?.PropertyType, Is.EqualTo(typeof(Color)), name);
    Assert.That(Form.GetDefaultValue(property!), Is.EqualTo(Color.Empty));
  }

  [Test]
  public void Given_Form_When_TheReferencesAndTheIconAreListed_Then_TheyHaveTheirTypes() {
    Assert.Multiple(() => {
      Assert.That(Form.FindProperty("MainMenuStrip")?.PropertyType, Is.EqualTo(typeof(MenuStrip)));
      Assert.That(Form.FindProperty("Icon")?.PropertyType, Is.EqualTo(typeof(Drawing.IImage)));
      Assert.That(Form.FindProperty("MaximizedBounds"), Is.Null, "a run-time value, hidden as in WinForms");
    });
  }

  [TestCase("Activated")]
  [TestCase("Deactivate")]
  [TestCase("Shown")]
  [TestCase("HelpButtonClicked")]
  [TestCase("DpiChanged")]
  [TestCase("InputLanguageChanged")]
  [TestCase("InputLanguageChanging")]
  [TestCase("MaximizedBoundsChanged")]
  [TestCase("MinimumSizeChanged")]
  [TestCase("MaximumSizeChanged")]
  [TestCase("FormBorderColorChanged")]
  [TestCase("FormCaptionBackColorChanged")]
  [TestCase("FormCaptionTextColorChanged")]
  [TestCase("FormCornerPreferenceChanged")]
  [TestCase("FormClosed")]
  public void Given_Form_When_TheEventsAreListed_Then_TheEventIsThere(string name)
    => Assert.That(Form.FindEvent(name), Is.Not.Null, name);

  [Test]
  public void Given_TheNewMembersOnTheRoot_When_WrittenAndReadAgain_Then_TheyKeepTheirValues() {
    var doc = DesignDocument.Create("Splash");
    doc.AddComponent("menu", "MenuStrip", DesignDocument.RootName);
    doc.SetProperty(DesignDocument.RootName, "ControlBox", DesignValue.Bool(false));
    doc.SetProperty(DesignDocument.RootName, "ShowInTaskbar", DesignValue.Bool(false));
    doc.SetProperty(DesignDocument.RootName, "KeyPreview", DesignValue.Bool(true));
    doc.SetProperty(DesignDocument.RootName, "SizeGripStyle", DesignValue.Enum("SizeGripStyle", "Show"));
    doc.SetProperty(DesignDocument.RootName, "MainMenuStrip", DesignValue.Reference("menu"));

    var text = doc.Write();
    var again = DesignDocument.Parse(text);

    Assert.Multiple(() => {
      Assert.That(again.Diagnostics, Is.Empty, text);
      Assert.That(text, Does.Contain("this.ControlBox = false;").And.Contain("this.MainMenuStrip = this.menu;"));
      Assert.That(again.RootComponent.Properties.Select(p => p.Name),
        Is.SupersetOf(new[] { "ControlBox", "ShowInTaskbar", "KeyPreview", "SizeGripStyle", "MainMenuStrip" }));
      Assert.That(again.Write(), Is.EqualTo(text), "the round trip is byte for byte");
    });
  }
}
