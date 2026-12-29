using System.Diagnostics;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>
/// <c>scripts/update-screenshots.sh</c>, which generate.yml runs to take over regenerated pictures: a picture the
/// documentation links to is added as soon as a run produces it, any other unknown one is only named.
/// </summary>
[TestFixture]
[Platform("Linux")]
internal sealed class UpdateScreenshotsTests {
  private string _root = "";

  [SetUp]
  public void SetUp() {
    _root = Directory.CreateTempSubdirectory("nativeforms-screenshots-").FullName;
    foreach (var folder in new[] { "docs/screenshots/backends", "new" })
      Directory.CreateDirectory(Path.Combine(_root, folder));
    this.Write("README.md", "| ![Charts](docs/screenshots/36-charts.png)<br>**Charts** | see [the menu](docs/screenshots/menu.png)\n![not made](docs/screenshots/37-later.png)\n");
    this.Write("docs/backends.md", "![Web](screenshots/backends/16-web.png)\n");
  }

  [TearDown]
  public void TearDown() => Directory.Delete(_root, recursive: true);

  [Test]
  public void Given_ANewPictureTheReadmeLinksTo_When_Updated_Then_ItIsAddedAndOthersAreNamed() {
    foreach (var name in new[] { "36-charts.png", "36-charts-trend.png", "harts.png", "menu.png", "16-web.png" })
      this.Write("new/" + name, name);

    var output = this.Run("docs/screenshots");

    Assert.Multiple(() => {
      Assert.That(this.Pictures("docs/screenshots"), Is.EqualTo(new[] { "36-charts.png", "menu.png" }));
      Assert.That(File.ReadAllText(Path.Combine(_root, "docs/screenshots/36-charts.png")), Is.EqualTo("36-charts.png"));
      Assert.That(output, Does.Contain("36-charts.png: new, added"));
      foreach (var skipped in new[] { "36-charts-trend.png", "harts.png", "16-web.png" })
        Assert.That(output, Does.Contain($"{skipped}: new, not linked, skipped"));
    });
  }

  [Test]
  public void Given_ANewStripTheBackendsPageLinksTo_When_Updated_Then_ItIsAdded() {
    foreach (var name in new[] { "16-web.png", "17-diagram.png", "36-charts.png" })
      this.Write("new/" + name, name);

    var output = this.Run("docs/screenshots/backends");

    Assert.Multiple(() => {
      Assert.That(this.Pictures("docs/screenshots/backends"), Is.EqualTo(new[] { "16-web.png" }));
      Assert.That(output, Does.Contain("17-diagram.png: new, not linked, skipped"));
      Assert.That(output, Does.Contain("36-charts.png: new, not linked, skipped"));
    });
  }

  private void Write(string path, string text) => File.WriteAllText(Path.Combine(_root, path), text);

  private string[] Pictures(string folder)
    => [.. Directory.EnumerateFiles(Path.Combine(_root, folder), "*.png").Select(static f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

  private string Run(string docs) {
    var start = new ProcessStartInfo("bash", [Path.Combine(GeneratedFileList.RepositoryRoot(), "scripts", "update-screenshots.sh"), "new", docs]) {
      WorkingDirectory = _root,
      RedirectStandardOutput = true,
    };
    using var process = Process.Start(start)!;
    var output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    Assert.That(process.ExitCode, Is.Zero, output);
    return output;
  }
}
