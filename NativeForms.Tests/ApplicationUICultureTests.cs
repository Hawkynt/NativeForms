using Hawkynt.NativeForms.Tests.Resources;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #227: <see cref="Application.UICulture"/> switches the language at run time, and the accessors the
/// generator makes from <c>Resources/TestStrings*.resx</c> (an <c>AdditionalFiles</c> item of this project)
/// follow it without reflection.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ApplicationUICultureTests {
  private string _culture = "";

  [SetUp]
  public void SetUp() => _culture = Application.UICulture;

  [TearDown]
  public void TearDown() => Application.UICulture = _culture;

  [Test]
  public void Given_StringsAndGerman_When_UICultureIsSetToGerman_Then_TheAccessorReturnsTheGermanText() {
    Application.UICulture = "";
    var english = TestStrings.Greeting;
    Application.UICulture = "de";

    Assert.Multiple(() => {
      Assert.That(english, Is.EqualTo("Hello"));
      Assert.That(TestStrings.Greeting, Is.EqualTo("Hallo"));
      Assert.That(TestStrings.Save, Is.EqualTo("Speichern"));
      Assert.That(TestStrings.Farewell, Is.EqualTo("Goodbye"), "missing in de: the neutral text");
      Assert.That(TestStrings.GetString(TestStrings.Keys.Save), Is.EqualTo("Speichern"));
    });
  }

  [Test]
  public void Given_ACulture_When_SetTwice_Then_UICultureChangedIsRaisedOnce() {
    Application.UICulture = "";
    var raised = 0;
    void Count(object? sender, EventArgs e) => ++raised;
    Application.UICultureChanged += Count;
    try {
      Application.UICulture = "fr-CA";
      Application.UICulture = "FR-ca";
    } finally {
      Application.UICultureChanged -= Count;
    }

    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(Application.UICulture, Is.EqualTo("fr-CA"));
    });
  }

  [TestCase("", new string[0])]
  [TestCase("de", new[] { "de" })]
  [TestCase("de-AT", new[] { "de-at", "de" })]
  [TestCase("zh-Hant-TW", new[] { "zh-hant-tw", "zh-hant", "zh" })]
  public void Given_ACulture_Then_TheFallbacksRunFromSpecificToGeneral(string culture, string[] expected) {
    Application.UICulture = culture;

    Assert.That(Application.UICultureFallbacks.ToArray(), Is.EqualTo(expected));
  }

  [Test]
  public void Given_Null_Then_TheAssignmentIsRefused()
    => Assert.That(() => Application.UICulture = null!, Throws.ArgumentNullException);
}
