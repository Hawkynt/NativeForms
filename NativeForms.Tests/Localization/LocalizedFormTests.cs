using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Localization;

/// <summary>#231: a localizable form shows the values of <see cref="Application.UICulture"/>, also after a switch at run time.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class LocalizedFormTests {
  private string _culture = "";

  [SetUp]
  public void SetUp() => _culture = Application.UICulture;

  [TearDown]
  public void TearDown() => Application.UICulture = _culture;

  [Test]
  public void Given_UICultureGerman_When_TheFormIsCreated_Then_ItShowsTheGermanValues() {
    Application.UICulture = "de";
    var form = new LocalizedTestForm();

    Assert.Multiple(() => {
      Assert.That(form.SaveButton.Text, Is.EqualTo("Speichern"));
      Assert.That(form.SaveButton.Size, Is.EqualTo(new Size(96, 23)), "a typed row");
      Assert.That(form.SaveButton.Location, Is.EqualTo(new Point(12, 40)), "not localized: the neutral literal");
      Assert.That(form.Greeting.Text, Is.EqualTo("Hallo"));
      Assert.That(form.Text, Is.EqualTo("Einstellungen"));
    });
  }

  [Test]
  public void Given_TheNeutralCulture_When_TheFormIsCreated_Then_ItShowsTheLiteralsOfInitializeComponent() {
    Application.UICulture = "";
    var form = new LocalizedTestForm();

    Assert.Multiple(() => {
      Assert.That(form.SaveButton.Text, Is.EqualTo("Save"));
      Assert.That(form.SaveButton.Size, Is.EqualTo(new Size(75, 23)));
      Assert.That(form.Text, Is.EqualTo("Settings"));
    });
  }

  [Test]
  public void Given_AnOpenForm_When_TheCultureSwitches_Then_ItsValuesFollow_AndTheNeutralOnesComeBack() {
    Application.UICulture = "";
    var form = new LocalizedTestForm();

    Application.UICulture = "de";
    var german = (form.SaveButton.Text, form.SaveButton.Size, form.Text);
    Application.UICulture = "ar";
    var arabic = (form.SaveButton.Text, form.SaveButton.Size, form.RightToLeft);
    Application.UICulture = "";

    Assert.Multiple(() => {
      Assert.That(german, Is.EqualTo(("Speichern", new Size(96, 23), "Einstellungen")));
      Assert.That(arabic, Is.EqualTo(("Save", new Size(75, 23), RightToLeft.Yes)), "German values do not stay behind");
      Assert.That(form.SaveButton.Text, Is.EqualTo("Save"));
      Assert.That(form.RightToLeft, Is.EqualTo(RightToLeft.Inherit), "the default before any culture applied");
      Assert.That(form.Text, Is.EqualTo("Settings"));
    });
  }

  [Test]
  public void Given_ARegionalCulture_Then_ItsOwnValuesApplyOverTheLanguageOnes() {
    Application.UICulture = "de-CH";
    var form = new LocalizedTestForm();

    Assert.Multiple(() => {
      Assert.That(form.Greeting.Text, Is.EqualTo("Grüezi"), "de-CH");
      Assert.That(form.SaveButton.Text, Is.EqualTo("Speichern"), "de");
    });
  }

  [Test]
  public void Given_ACultureWithoutResources_Then_TheNeutralValuesShow() {
    Application.UICulture = "fr";
    var form = new LocalizedTestForm();

    Assert.That(form.SaveButton.Text, Is.EqualTo("Save"));
  }

  [Test]
  public void Given_AClosedForm_When_TheCultureSwitches_Then_ItIsLeftAlone() {
    Application.UICulture = "";
    var form = new LocalizedTestForm();
    Application.Run(form, new HeadlessBackend());
    form.Close();

    Application.UICulture = "de";

    Assert.That(form.SaveButton.Text, Is.EqualTo("Save"));
  }
}
