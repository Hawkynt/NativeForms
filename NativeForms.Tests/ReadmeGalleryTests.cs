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
    var start = readme.IndexOf("## 🖼️ Screenshots", StringComparison.Ordinal);
    Assert.That(start, Is.Not.Negative);
    var gallery = readme[start..readme.IndexOf("\n## ", start, StringComparison.Ordinal)];
    var last = -1;
    foreach (var name in Autopilot.GalleryNames) {
      var path = $"docs/screenshots/{name}.png";
      var position = gallery.IndexOf($"({path})", StringComparison.Ordinal);
      Assert.That(position, Is.GreaterThan(last), $"{path} missing or out of order");
      Assert.That(File.Exists(Path.Combine(root.FullName, path)), Is.True, path);
      last = position;
    }
  }
}
