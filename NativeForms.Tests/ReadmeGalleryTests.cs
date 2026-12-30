using Hawkynt.NativeForms.Demo;

namespace Hawkynt.NativeForms.Tests;

[TestFixture]
internal sealed class ReadmeGalleryTests {
  [Test]
  public void Every_autopilot_page_has_a_gallery_image_in_tab_order() {
    var root = new DirectoryInfo(AppContext.BaseDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;
    Assert.That(root, Is.Not.Null);
    var readme = File.ReadAllText(Path.Combine(root!.FullName, "README.md"));
    // The pictures are generated on main (.github/generated-files.txt): a page added since the last refresh gets
    // its picture after the landing, so only where the generated files are asserted (NATIVEFORMS_ASSERT_GENERATED=1,
    // ci.yml on main) must every picture exist; everywhere else only the README's order is checked.
    var picturesFollowMain = Environment.GetEnvironmentVariable("NATIVEFORMS_ASSERT_GENERATED") != "1"
        || Environment.GetEnvironmentVariable("NATIVEFORMS_REGENERATE_DOCS") == "1";

    Assert.That(GalleryProblems(readme, Autopilot.GalleryNames, path => File.Exists(Path.Combine(root.FullName, path)), picturesFollowMain), Is.Empty);
  }

  [Test]
  public void A_page_listed_out_of_order_fails_whether_or_not_its_picture_exists_yet() {
    const string readme = "## 🖼️ Screenshots\n\n![b](docs/screenshots/b.png)\n![a](docs/screenshots/a.png)\n\n## Next\n";
    Assert.Multiple(() => {
      Assert.That(GalleryProblems(readme, ["a", "b"], _ => true, picturesFollowMain: false), Is.EqualTo(new[] { "docs/screenshots/b.png missing or out of order" }));
      Assert.That(GalleryProblems(readme, ["a", "b"], _ => true, picturesFollowMain: true), Is.EqualTo(new[] { "docs/screenshots/b.png missing or out of order" }));
    });
  }

  [Test]
  public void A_picture_not_generated_yet_fails_only_where_the_pictures_are_committed() {
    const string readme = "## 🖼️ Screenshots\n\n![a](docs/screenshots/a.png)\n![b](docs/screenshots/b.png)\n\n## Next\n";
    Assert.Multiple(() => {
      Assert.That(GalleryProblems(readme, ["a", "b"], path => path.EndsWith("a.png", StringComparison.Ordinal), picturesFollowMain: false), Is.EqualTo(new[] { "docs/screenshots/b.png does not exist" }));
      Assert.That(GalleryProblems(readme, ["a", "b"], path => path.EndsWith("a.png", StringComparison.Ordinal), picturesFollowMain: true), Is.Empty);
    });
  }

  private static List<string> GalleryProblems(string readme, IEnumerable<string> names, Func<string, bool> exists, bool picturesFollowMain) {
    var start = readme.IndexOf("## 🖼️ Screenshots", StringComparison.Ordinal);
    if (start < 0)
      return ["README.md has no screenshot gallery"];
    var gallery = readme[start..readme.IndexOf("\n## ", start, StringComparison.Ordinal)];
    var problems = new List<string>();
    var last = -1;
    foreach (var name in names) {
      var path = $"docs/screenshots/{name}.png";
      var position = gallery.IndexOf($"({path})", StringComparison.Ordinal);
      if (position <= last)
        problems.Add($"{path} missing or out of order");
      else
        last = position;
      if (!picturesFollowMain && !exists(path))
        problems.Add($"{path} does not exist");
    }
    return problems;
  }
}
