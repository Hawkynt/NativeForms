namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>
/// Generated files are main-only (docs/PRD.md §17.13): <c>.github/generated-files.txt</c> is the one list of them
/// that generate.yml commits on main and strip-generated.sh resets on a pull-request branch.
/// </summary>
[TestFixture]
internal sealed class GeneratedFileListTests {
  [Test]
  public void A_star_stays_in_its_segment_and_an_exclusion_takes_a_path_out_again() {
    var list = GeneratedFileList.Parse("""
      # comment

      docs/*.md
      NativeForms.*/README.md
      !docs/keep.md
      """);
    Assert.Multiple(() => {
      Assert.That(list.Matches("docs/winforms-import.md"), Is.True);
      Assert.That(list.Matches("docs/sub/winforms-import.md"), Is.False, "* does not cross /");
      Assert.That(list.Matches("docs/keep.md"), Is.False, "excluded");
      Assert.That(list.Matches("NativeForms.Core/README.md"), Is.True);
      Assert.That(list.Matches("README.md"), Is.False);
    });
  }

  [Test]
  public void Every_pattern_names_a_file_of_the_tree() {
    var root = GeneratedFileList.RepositoryRoot();
    var list = GeneratedFileList.Load();
    Assert.Multiple(() => {
      Assert.That(list.Includes, Is.Not.Empty);
      foreach (var pattern in list.Includes.Concat(list.Excludes))
        Assert.That(GeneratedFileList.Expand(root, pattern), Is.Not.Empty, pattern);
    });
  }

  [Test]
  public void The_list_names_the_generated_documents_and_leaves_the_hand_written_ones_alone() {
    var list = GeneratedFileList.Load();
    Assert.Multiple(() => {
      foreach (var generated in new[] {
                 "docs/screenshots/01-basics.png", "docs/screenshots/backends/00-basics.png",
                 "NativeForms.Core/README.md", "NativeForms.Core/REFERENCE.md", "NativeForms.Designer/README.md",
                 "docs/winforms-import.md", "docs/winforms-import-third-party.md", "docs/import-corpus-coverage.md",
                 "docs/winforms-api-coverage.md", "docs/wpf-import.md",
                 "NativeForms.Design.Tests/Import/WinFormsCoverage.baseline", "NativeForms.Design.Tests/Import/WinFormsApiCoverage.baseline",
                 "NativeForms.Design.Tests/Import/WpfCoverage.baseline",
               })
        Assert.That(list.Matches(generated), Is.True, generated);
      foreach (var written in new[] { "README.md", "docs/README.md", "templates/README.md", "docs/designer.md", "docs/PRD.md", "tests/import-corpus/visual.txt" })
        Assert.That(list.Matches(written), Is.False, written);
    });
  }
}
