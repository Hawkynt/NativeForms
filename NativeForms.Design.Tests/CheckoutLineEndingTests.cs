namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// The tests compare raw-string samples against LF text, so the checkout has to be LF on every runner,
/// Windows included (#656, <c>.gitattributes</c>). A CRLF checkout turned those samples into CRLF and made
/// assertions pass or fail by platform (#583, #592). Tests of CRLF handling build their input in code.
/// </summary>
[TestFixture]
public sealed class CheckoutLineEndingTests {
  [Test]
  public void Given_ARawStringSample_Then_ItsLinesEndInLf() {
    const string sample = """
      first
      second
      """;

    Assert.That(sample, Is.EqualTo("first\nsecond"));
  }

  [Test]
  public void Given_TheCheckout_Then_NoProjectSourceFileHasCrLf() {
    var root = RepositoryRoot();
    var crlf = new List<string>();
    foreach (var project in Directory.EnumerateDirectories(root, "NativeForms.*"))
      foreach (var path in Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories)) {
        var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
        if (relative.Contains("/bin/", StringComparison.Ordinal) || relative.Contains("/obj/", StringComparison.Ordinal))
          continue;

        if (File.ReadAllText(path).Contains("\r\n", StringComparison.Ordinal))
          crlf.Add(relative);
      }

    Assert.That(crlf, Is.Empty, "checked out with CRLF; .gitattributes pins text files to eol=lf");
  }

  private static string RepositoryRoot() {
    var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;

    return root?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
  }
}
