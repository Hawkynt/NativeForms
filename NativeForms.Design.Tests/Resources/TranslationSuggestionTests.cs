namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#234: translation suggestions through a provider, marked for review.</summary>
[TestFixture]
internal sealed class TranslationSuggestionTests {
  private string _root = null!;

  [SetUp]
  public void SetUp() {
    _root = Path.Combine(Path.GetTempPath(), "nf-suggest-" + Guid.NewGuid().ToString("N")[..12]);
    Directory.CreateDirectory(_root);
  }

  [TearDown]
  public void TearDown() {
    try {
      Directory.Delete(_root, recursive: true);
    } catch (IOException) {
    } catch (UnauthorizedAccessException) {
    }
  }

  private ResourceTable Sample() {
    var neutral = ResxDocument.CreateEmpty();
    neutral.Set(ResxEntry.String("Save", "Save"));
    neutral.Set(ResxEntry.String("Greeting", "Hello, {0}!"));
    neutral.Set(ResxEntry.Bytes("Logo", [1], "System.Drawing.Bitmap, System.Drawing"));
    neutral.Save(Path.Combine(_root, "Strings.resx"));
    var table = ResourceTable.Load(Path.Combine(_root, "Strings.resx"));
    table.AddCulture("de");
    return table;
  }

  [TestCase("Save", "[Šåvé !!!]")]
  [TestCase("Hello, {0}!", "[Ĥéļļö, {0}! !!!!!!]")]
  [TestCase("", "[]")]
  public void Given_Text_When_PseudoLocalized_Then_ItIsAccentedPaddedAndBracketed(string text, string expected)
    => Assert.That(PseudoLocalizationProvider.Localize(text), Is.EqualTo(expected));

  [Test]
  public void Given_ThePseudoProvider_When_Suggesting_Then_ValuesAreWrittenAsOneStepAndMarkedForReview() {
    var table = this.Sample();

    var count = TranslationSuggestions.SuggestAsync(table, new PseudoLocalizationProvider(), "de", table.Keys).GetAwaiter().GetResult();

    Assert.Multiple(() => {
      Assert.That(count, Is.EqualTo(2), "the image is not sent");
      Assert.That(table.GetValue("Save", "de"), Is.EqualTo("[Šåvé !!!]"));
      Assert.That(TranslationSuggestions.NeedsReview(table, "Save", "de"), Is.True);
      Assert.That(table.UndoDescription, Is.EqualTo("Suggest de (pseudo)"));
      Assert.That(ResourceExchange.ExportXliff12(table, "de"), Does.Contain("state=\"needs-review-translation\""));
    });

    Assert.That(TranslationSuggestions.Accept(table, "Save", "de"), Is.True);
    Assert.Multiple(() => {
      Assert.That(TranslationSuggestions.NeedsReview(table, "Save", "de"), Is.False);
      Assert.That(table.GetValue("Save", "de"), Is.EqualTo("[Šåvé !!!]"));
      Assert.That(TranslationSuggestions.Accept(table, "Save", "de"), Is.False);
    });

    table.Undo();
    table.Undo();
    Assert.That(table.GetEntry("Save", "de"), Is.Null);
  }

  [Test]
  public void Given_TheRegistry_When_NoProviderIsNamed_Then_NoneIsCreated() {
    var created = 0;
    var providers = new TranslationSuggestionProviders();
    providers.Register("spy", () => {
      ++created;
      return new PseudoLocalizationProvider();
    });

    Assert.Multiple(() => {
      Assert.That(providers.Create(null), Is.Null);
      Assert.That(providers.Create(" "), Is.Null);
      Assert.That(providers.Create("unknown"), Is.Null);
      Assert.That(created, Is.Zero);
      Assert.That(providers.Create("SPY"), Is.Not.Null);
      Assert.That(created, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_AProviderAnsweringTheWrongCount_When_Suggesting_Then_NothingChanges() {
    var table = this.Sample();
    Assert.That(() => TranslationSuggestions.SuggestAsync(table, new Wrong(), "de", table.Keys).GetAwaiter().GetResult(), Throws.InvalidOperationException);
    Assert.That(table.CanUndo, Is.True, "only the AddCulture step");
    Assert.That(table.UndoDescription, Is.EqualTo("Add culture de"));
  }

  private sealed class Wrong : ITranslationSuggestionProvider {
    public string Name => "wrong";

    public Task<IReadOnlyList<string?>> SuggestAsync(IReadOnlyList<TranslationRequest> items, string sourceCulture, string targetCulture, IReadOnlyDictionary<string, string> glossary, CancellationToken cancellationToken = default)
      => Task.FromResult<IReadOnlyList<string?>>([]);
  }
}
