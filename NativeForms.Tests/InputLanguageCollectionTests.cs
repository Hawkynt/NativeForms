using System.Globalization;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary><c>InputLanguage.InstalledInputLanguages</c> as WinForms' <c>InputLanguageCollection</c> (#769): indexer, <c>Contains</c>, <c>IndexOf</c>, <c>CopyTo</c>.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class InputLanguageCollectionTests {
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  [Test]
  public void The_installed_languages_are_a_collection_with_the_WinForms_queries() {
    var german = new InputLanguage(CultureInfo.InvariantCulture, "German", 0x0407);
    var english = new InputLanguage(CultureInfo.InvariantCulture, "US", 0x0409);
    var french = new InputLanguage(CultureInfo.InvariantCulture, "French", 0x040C);
    var backend = new HeadlessBackend { InputLanguage = german, DefaultInputLanguage = english };
    backend.InputLanguages.AddRange([english, german]);
    BackendRegistry.Register(backend);

    InputLanguageCollection installed = InputLanguage.InstalledInputLanguages;
    var copy = new InputLanguage[3];
    installed.CopyTo(copy, 1);

    Assert.Multiple(() => {
      Assert.That(installed, Has.Count.EqualTo(2));
      Assert.That(installed[1], Is.SameAs(german));
      Assert.That(installed.Contains(english), Is.True);
      Assert.That(installed.Contains(french), Is.False);
      Assert.That(installed.IndexOf(german), Is.EqualTo(1));
      Assert.That(installed.IndexOf(french), Is.EqualTo(-1));
      Assert.That(copy, Is.EqualTo(new[] { null, english, german }));
      Assert.That(installed, Is.EqualTo(new[] { english, german }));
    });
  }
}
