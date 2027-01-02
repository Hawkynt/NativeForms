using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// The startup probe's fixture forms (PRD §4, #277) are designer output, not hand-written code: these
/// tests build them through the designer's code model and require the committed files to be exactly
/// what it writes. Set <c>NATIVEFORMS_REGENERATE_FIXTURES=1</c> to rewrite them after a writer change.
/// </summary>
[TestFixture]
public sealed class StartupFixtureTests {
  private const string Namespace = "Hawkynt.NativeForms.StartupProbe";

  /// <summary>One row of the fixture: the ten control types a typical data-entry form mixes.</summary>
  private static readonly (string Type, string Prefix, bool HasText)[] _row = [
    ("Label", "label", true),
    ("TextBox", "textBox", true),
    ("Button", "button", true),
    ("CheckBox", "checkBox", true),
    ("RadioButton", "radioButton", true),
    ("ComboBox", "comboBox", false),
    ("NumericUpDown", "numericUpDown", false),
    ("ListBox", "listBox", false),
    ("ProgressBar", "progressBar", false),
    ("TrackBar", "trackBar", false),
  ];

  private const int CellWidth = 92;
  private const int CellHeight = 26;
  private const int BlockWidth = 10 * (CellWidth + 4) + 16;
  private const int BlockHeight = 10 * (CellHeight + 2) + 16;

  [TestCase(100)]
  [TestCase(1000)]
  public void Committed_fixture_is_what_the_designer_writes(int controls) {
    var expected = Build(controls);
    var path = Path.Combine(RepositoryRoot(), "NativeForms.StartupProbe", $"FixtureForm{controls}.Designer.cs");
    if (Environment.GetEnvironmentVariable("NATIVEFORMS_REGENERATE_FIXTURES") == "1")
      File.WriteAllText(path, expected);

    Assert.That(File.Exists(path), Is.True, $"{path} is missing; regenerate with NATIVEFORMS_REGENERATE_FIXTURES=1.");
    // A Windows checkout may have turned the line endings into CRLF; the text is what has to match.
    Assert.That(File.ReadAllText(path).ReplaceLineEndings("\n"), Is.EqualTo(expected),
        "The fixture differs from the designer's output; regenerate with NATIVEFORMS_REGENERATE_FIXTURES=1.");
  }

  [TestCase(100, 100)]
  [TestCase(1000, 1011)]
  public void Fixture_reads_back_with_its_control_count(int controls, int components) {
    var document = DesignDocument.Parse(Build(controls));

    Assert.That(document.Diagnostics, Is.Empty);
    Assert.That(document.Components, Has.Count.EqualTo(components));
  }

  /// <summary>
  /// The fixture of <paramref name="controls"/> controls: 100 sit directly on the form; 1 000 are ten
  /// blocks of 100 in a scrolling panel, as a long settings form would be laid out.
  /// </summary>
  internal static string Build(int controls) {
    var document = DesignDocument.Create($"FixtureForm{controls}", "Form", Namespace);
    if (controls == 100) {
      document.SetProperty(DesignDocument.RootName, "ClientSize", DesignValue.Size(BlockWidth, BlockHeight));
      document.SetProperty(DesignDocument.RootName, "Text", DesignValue.String("Startup fixture, 100 controls"));
      AddBlock(document, DesignDocument.RootName, 0, 0);
      return document.Write();
    }

    document.SetProperty(DesignDocument.RootName, "ClientSize", DesignValue.Size(BlockWidth + 24, 700));
    document.SetProperty(DesignDocument.RootName, "Text", DesignValue.String($"Startup fixture, {controls} controls"));
    document.AddComponent("scroller", "Panel", DesignDocument.RootName);
    document.SetProperty("scroller", "Dock", DesignValue.Enum("DockStyle", "Fill"));
    document.SetProperty("scroller", "AutoScroll", DesignValue.Bool(true));
    for (var block = 0; block < controls / 100; ++block) {
      var name = $"block{block + 1}";
      document.AddComponent(name, "Panel", "scroller");
      document.SetProperty(name, "Location", DesignValue.Point(0, block * BlockHeight));
      document.SetProperty(name, "Size", DesignValue.Size(BlockWidth, BlockHeight));
      document.SetProperty(name, "TabIndex", DesignValue.Int(block));
      AddBlock(document, name, block * 100, 0);
    }

    return document.Write();
  }

  private static void AddBlock(DesignDocument document, string parent, int first, int top) {
    for (var row = 0; row < 10; ++row)
      for (var column = 0; column < _row.Length; ++column) {
        var (type, prefix, hasText) = _row[column];
        var index = first + row * _row.Length + column;
        var name = $"{prefix}{first / 10 + row + 1}";
        document.AddComponent(name, type, parent);
        document.SetProperty(name, "Location", DesignValue.Point(8 + column * (CellWidth + 4), top + 8 + row * (CellHeight + 2)));
        document.SetProperty(name, "Size", DesignValue.Size(CellWidth, CellHeight));
        if (hasText)
          document.SetProperty(name, "Text", DesignValue.String($"{type} {index + 1}"));
        document.SetProperty(name, "TabIndex", DesignValue.Int(index - first));
      }
  }

  private static string RepositoryRoot() {
    var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;

    return root?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
  }
}
