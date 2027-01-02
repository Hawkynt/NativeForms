using System.Diagnostics;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#114: the line-based three-way merge an external edit of a dirty document goes through.</summary>
[TestFixture]
internal sealed class ThreeWayMergeTests {
  private static readonly string Base = """
    partial class MainForm
    {
        private void InitializeComponent()
        {
            this.okButton.Text = "OK";
            this.okButton.Location = new Point(12, 12);
            this.panel1.Size = new Size(200, 120);
            this.ClientSize = new Size(400, 300);
        }
    }

    """.ReplaceLineEndings("\n");

  private static string Change(string text, string from, string to) {
    Assert.That(text, Does.Contain(from), "the test's own edit must apply");
    return text.Replace(from, to);
  }

  [Test]
  public void Given_EditsOnDifferentLines_When_Merged_Then_BothAreIn() {
    var ours = Change(Base, "\"OK\"", "\"Save\"");
    var theirs = Change(Base, "new Size(400, 300)", "new Size(640, 480)");

    var result = ThreeWayMerge.Merge(Base, ours, theirs);

    Assert.Multiple(() => {
      Assert.That(result.IsClean, Is.True);
      Assert.That(result.Text, Is.EqualTo(Change(ours, "new Size(400, 300)", "new Size(640, 480)")));
    });
  }

  [Test]
  public void Given_AnInsertionHereAndADeletionThere_When_Merged_Then_BothAreIn() {
    var ours = Change(Base, "        this.okButton.Text", "        this.okButton.Enabled = false;\n        this.okButton.Text");
    var theirs = Change(Base, "        this.panel1.Size = new Size(200, 120);\n", "");

    var result = ThreeWayMerge.Merge(Base, ours, theirs);

    Assert.That(result.Text, Is.EqualTo(Change(ours, "        this.panel1.Size = new Size(200, 120);\n", "")));
  }

  [Test]
  public void Given_TheSameEditOnBothSides_When_Merged_Then_ItIsNoConflict() {
    var both = Change(Base, "\"OK\"", "\"Save\"");

    Assert.That(ThreeWayMerge.Merge(Base, both + "// ours\n", both).Text, Is.EqualTo(both + "// ours\n"));
  }

  [TestCase("ours")]
  [TestCase("theirs")]
  public void Given_OnlyOneSideChanged_When_Merged_Then_ThatSideWins(string side) {
    var changed = Change(Base, "\"OK\"", "\"Save\"");

    var result = side == "ours" ? ThreeWayMerge.Merge(Base, changed, Base) : ThreeWayMerge.Merge(Base, Base, changed);

    Assert.That(result.Text, Is.SameAs(changed));
  }

  [Test]
  public void Given_DifferentEditsOfTheSameLine_When_Merged_Then_ItIsAConflictWithItsLines() {
    var ours = Change(Base, "\"OK\"", "\"Save\"");
    var theirs = Change(Base, "\"OK\"", "\"Go\"");

    var result = ThreeWayMerge.Merge(Base, ours, theirs);

    Assert.Multiple(() => {
      Assert.That(result.IsClean, Is.False);
      Assert.That(result.Text, Is.Null);
      var conflict = result.Conflicts.Single();
      Assert.That(conflict.OursLine, Is.EqualTo(5));
      Assert.That(conflict.Ours, Is.EqualTo(new[] { "        this.okButton.Text = \"Save\";" }));
      Assert.That(conflict.Base, Is.EqualTo(new[] { "        this.okButton.Text = \"OK\";" }));
      Assert.That(conflict.Theirs, Is.EqualTo(new[] { "        this.okButton.Text = \"Go\";" }));
      Assert.That(conflict.Describe(), Is.EqualTo("line 5 here, line 5 on disk"));
    });
  }

  [Test]
  public void Given_AnEditAgainstADeletion_When_Merged_Then_ItIsAConflict() {
    var ours = Change(Base, "new Size(200, 120)", "new Size(300, 120)");
    var theirs = Change(Base, "        this.panel1.Size = new Size(200, 120);\n", "");

    var conflict = ThreeWayMerge.Merge(Base, ours, theirs).Conflicts.Single();

    Assert.Multiple(() => {
      Assert.That(conflict.Theirs, Is.Empty);
      Assert.That(conflict.Describe(), Is.EqualTo("line 7 here, deleted before line 7 on disk"));
    });
  }

  [Test]
  public void Given_DifferentInsertionsAtTheSamePlace_When_Merged_Then_ItIsAConflict() {
    var ours = Change(Base, "        this.ClientSize", "        A();\n        this.ClientSize");
    var theirs = Change(Base, "        this.ClientSize", "        B();\n        this.ClientSize");

    Assert.That(ThreeWayMerge.Merge(Base, ours, theirs).Conflicts, Has.Count.EqualTo(1));
  }

  [Test]
  public void Given_TwoSeparateConflicts_When_Merged_Then_BothAreReported() {
    var ours = Change(Change(Base, "\"OK\"", "\"A\""), "400, 300", "1, 1");
    var theirs = Change(Change(Base, "\"OK\"", "\"B\""), "400, 300", "2, 2");

    Assert.That(ThreeWayMerge.Merge(Base, ours, theirs).Conflicts.Select(c => c.OursLine), Is.EqualTo(new[] { 5, 8 }));
  }

  [Test]
  public void Given_CrLfTexts_When_Merged_Then_TheLineEndsStay() {
    var crlf = Base.ReplaceLineEndings("\r\n");
    var ours = Change(crlf, "\"OK\"", "\"Save\"");
    var theirs = Change(crlf, "400, 300", "640, 480");

    var result = ThreeWayMerge.Merge(crlf, ours, theirs);

    Assert.That(result.Text, Is.EqualTo(Change(ours, "400, 300", "640, 480")));
  }

  [Test]
  public void Given_NoFinalLineBreak_When_TheirsAppends_Then_ItMerges() {
    const string text = "a\nb\nc";

    Assert.Multiple(() => {
      Assert.That(ThreeWayMerge.Merge(text, "A\nb\nc", "a\nb\nc\nd\n").Text, Is.EqualTo("A\nb\nc\nd\n"));
      Assert.That(ThreeWayMerge.Merge(text, "A\nb\nc", "a\nb\nC").Text, Is.EqualTo("A\nb\nC"));
    });
  }

  [Test]
  public void Given_EmptyTexts_When_Merged_Then_TheyMerge() {
    Assert.Multiple(() => {
      Assert.That(ThreeWayMerge.Merge("", "", "").Text, Is.Empty);
      Assert.That(ThreeWayMerge.Merge("", "a\n", "").Text, Is.EqualTo("a\n"));
      Assert.That(ThreeWayMerge.Merge("", "a\n", "b\n").IsClean, Is.False);
    });
  }

  [Test]
  public void Given_RepeatedLines_When_Merged_Then_TheEditLandsOnTheRightOne() {
    const string text = "}\n}\n}\nx\n}\n}\n";

    var result = ThreeWayMerge.Merge(text, "}\n}\n}\nX\n}\n}\n", "}\n}\n}\nx\n}\n}\ny\n");

    Assert.That(result.Text, Is.EqualTo("}\n}\n}\nX\n}\n}\ny\n"));
  }

  [Test]
  public void Given_NullArguments_When_Merged_Then_TheyAreRefused() {
    Assert.Throws<ArgumentNullException>(() => ThreeWayMerge.Merge(null!, "", ""));
    Assert.Throws<ArgumentNullException>(() => ThreeWayMerge.Merge("", null!, ""));
    Assert.Throws<ArgumentNullException>(() => ThreeWayMerge.Merge("", "", null!));
  }

  /// <summary>
  /// The same cases through <c>git merge-file</c> as an independent oracle: where git merges cleanly, so do
  /// we, to the same text; where git reports conflicts, so do we.
  /// </summary>
  [TestCaseSource(nameof(OracleCases))]
  public void Given_ACase_When_MergedByGitToo_Then_BothAgree(string name, string @base, string ours, string theirs) {
    using var scratch = new ScratchFolder();
    File.WriteAllText(scratch.File("base"), @base);
    File.WriteAllText(scratch.File("ours"), ours);
    File.WriteAllText(scratch.File("theirs"), theirs);
    var (exit, output) = Git(scratch.Path, "merge-file", "-p", "ours", "base", "theirs");
    if (exit < 0)
      Assert.Ignore("git is not available: " + output);

    var result = ThreeWayMerge.Merge(@base, ours, theirs);

    Assert.That(result.IsClean, Is.EqualTo(exit == 0), name);
    if (exit == 0)
      Assert.That(result.Text, Is.EqualTo(output), name);
  }

  private static IEnumerable<TestCaseData> OracleCases() {
    var ok = Base.Replace("\"OK\"", "\"Save\"");
    yield return new("disjoint", Base, ok, Base.Replace("400, 300", "640, 480"));
    yield return new("same line", Base, ok, Base.Replace("\"OK\"", "\"Go\""));
    yield return new("identical edit", Base, ok, ok);
    yield return new("insert and delete", Base, Base.Replace("        this.ClientSize", "        X();\n        this.ClientSize"), Base.Replace("        this.panel1.Size = new Size(200, 120);\n", ""));
    yield return new("edit against delete", Base, Base.Replace("200, 120", "300, 120"), Base.Replace("        this.panel1.Size = new Size(200, 120);\n", ""));
    yield return new("adjacent lines", Base, ok, Base.Replace("new Point(12, 12)", "new Point(20, 20)"));
    yield return new("both append", Base, Base + "// a\n", Base + "// b\n");
    yield return new("insert above a delete", Base, Base.Replace("        this.okButton.Text", "        X();\n        this.okButton.Text"), Base.Replace("        this.panel1.Size = new Size(200, 120);\n", ""));
    yield return new("no final break", "a\nb\nc", "A\nb\nc", "a\nb\nc\nd\n");
  }

  private static (int ExitCode, string Output) Git(string folder, params string[] args) {
    var start = new ProcessStartInfo("git") { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
    foreach (var arg in args)
      start.ArgumentList.Add(arg);

    try {
      using var process = Process.Start(start)!;
      var output = process.StandardOutput.ReadToEnd();
      process.WaitForExit();
      return (process.ExitCode, output);
    } catch (System.ComponentModel.Win32Exception e) {
      return (-1, e.Message);
    }
  }
}
