using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#268: the rule engine, its incremental re-checks, the <c>.editorconfig</c> severities, the fixes and the built-in rules.</summary>
[TestFixture]
public sealed class DesignRuleTests {
  private static DesignSession Session(string? designer = null)
    => DesignSession.Open(designer ?? InspectorSamples.Editor, InspectorSamples.EditorCode, designerFileName: "Editor.Designer.cs");

  private static JsonObject Json(string text) => JsonNode.Parse(text)!.AsObject();

  private static DesignerCommandResult Run(DesignSession session, string command, string json) {
    var result = session.Commands.Execute(command, Json(json));
    Assert.That(result.Error, Is.Null, command);
    return result;
  }

  /// <summary>A rule that reports nothing and counts which components it checked.</summary>
  private sealed class CountingRule(string id, IReadOnlySet<string>? properties = null, bool relatives = false) : DesignRule(id, "Counts", "Test", DesignRuleSeverity.Warning) {
    public List<string> Checked { get; } = [];

    public override IReadOnlySet<string>? Properties => properties;

    public override bool WatchesRelatives => relatives;

    public override IEnumerable<DesignFinding> Check(DesignComponent component, DesignRuleContext context) {
      this.Checked.Add(component.Name);
      return [];
    }
  }

  #region Acceptance

  [Test]
  public void Given_ARuleWithAFix_When_TheFixIsApplied_Then_ItIsOneUndoStepAndTheFindingDisappears() {
    var session = Session();
    var rules = session.Rules;
    Run(session, "component.move", """{ "moves": [ { "component": "button1", "x": 380, "y": 20 } ] }""");
    var finding = rules.Findings.Single();
    Assert.Multiple(() => {
      Assert.That(finding.RuleId, Is.EqualTo("NFD2001"));
      Assert.That(finding.Component, Is.EqualTo("button1"));
      Assert.That(finding.Severity, Is.EqualTo(DesignRuleSeverity.Warning));
      Assert.That(finding.Fixes.Select(f => f.Title), Is.EqualTo(new[] { "Move inside the form", "Shrink to fit the form" }));
    });

    var undoDepth = session.History.UndoTexts;
    var result = rules.ApplyFix(finding.Fixes[0]);
    Assert.Multiple(() => {
      Assert.That(result.Changed, Is.True);
      Assert.That(session.History.Text, Does.Contain("this.button1.Location = new Point(325, 20);"));
      Assert.That(session.History.UndoDescription, Is.EqualTo("Move"));
      Assert.That(rules.Findings, Is.Empty);
    });

    session.History.Undo();
    Assert.Multiple(() => {
      Assert.That(session.History.UndoTexts, Is.EqualTo(undoDepth), "the fix was exactly one step");
      Assert.That(rules.Findings.Single().RuleId, Is.EqualTo("NFD2001"), "undo brings the finding back");
    });
  }

  [Test]
  public void Given_ARuleDisabledInEditorConfig_Then_ItDoesNotReport() {
    var session = Session();
    session.Rules.Settings = DesignRuleSettings.Parse("""
      root = true

      [*.cs]
      nativeforms_designer.rule.NFD2001.severity = none
      """, "Editor.Designer.cs");
    Run(session, "component.move", """{ "moves": [ { "component": "button1", "x": 380, "y": 20 } ] }""");

    Assert.That(session.Rules.Findings, Is.Empty);
  }

  [Test]
  public void Given_AnEdit_Then_OnlyRulesInterestedInTheChangedComponentReRun() {
    var session = Session();
    var any = new CountingRule("T1");
    var located = new CountingRule("T2", new HashSet<string> { "Location" });
    var relatives = new CountingRule("T3", new HashSet<string> { "Text" }, relatives: true);
    using var engine = new DesignRuleEngine(session.Commands, [any, located, relatives]);
    Assert.That(any.Checked, Is.EquivalentTo(new[] { "this", "panel1", "button1", "label1", "timer1" }), "the first run checks everything");
    any.Checked.Clear();
    located.Checked.Clear();
    relatives.Checked.Clear();

    Run(session, "property.set", """{ "component": "button1", "property": "Text", "value": "Save" }""");

    Assert.Multiple(() => {
      Assert.That(any.Checked, Is.EqualTo(new[] { "button1" }));
      Assert.That(located.Checked, Is.Empty, "Text is not one of its properties");
      Assert.That(relatives.Checked, Is.EquivalentTo(new[] { "button1", "this" }), "the parent re-checks too");
    });
  }

  #endregion

  #region Engine

  [Test]
  public void Given_TheSampleForm_Then_ItHasNoFindings()
    => Assert.That(Session().Rules.Findings, Is.Empty);

  [Test]
  public void Given_TheCheckCounter_When_ANonLayoutPropertyChanges_Then_TheLayoutRulesDoNotRun() {
    var session = Session();
    var rules = session.Rules;
    var before = rules.CheckCount;
    Run(session, "property.set", """{ "component": "button1", "property": "Text", "value": "Save" }""");

    var components = session.History.Document.Components.Count;
    Assert.That(rules.CheckCount - before, Is.EqualTo(1 + components + 1), "NFD1001 (Text) looks at button1, NFD1002 (access keys) at every component and the form; no layout rule runs");
  }

  [Test]
  public void Given_TheFormShrinks_Then_ItsChildrenAreReChecked() {
    var session = Session();
    Run(session, "component.resize", """{ "changes": [ { "component": "this", "width": 250, "height": 300 } ] }""");

    var finding = session.Rules.Findings.Single();
    Assert.Multiple(() => {
      Assert.That(finding.Component, Is.EqualTo("panel1"));
      Assert.That(finding.Message, Does.Contain("reaches outside the form (250×300)"));
      Assert.That(finding.Fixes.Select(f => f.Title), Is.EqualTo(new[] { "Move inside the form", "Shrink to fit the form" }));
    });
  }

  [Test]
  public void Given_AComponentWithAFinding_When_ItIsRemoved_Then_TheFindingGoes() {
    var session = Session();
    Run(session, "component.move", """{ "moves": [ { "component": "button1", "x": 380, "y": 20 } ] }""");
    Assert.That(session.Rules.Findings, Has.Count.EqualTo(1));

    Run(session, "component.remove", """{ "components": ["button1"] }""");

    Assert.That(session.Rules.Findings, Is.Empty);
  }

  [Test]
  public void Given_ASeverityInEditorConfig_Then_FindingsCarryIt() {
    var session = Session();
    Run(session, "component.move", """{ "moves": [ { "component": "button1", "x": 380, "y": 20 } ] }""");
    var changed = 0;
    session.Rules.FindingsChanged += (_, _) => ++changed;

    session.Rules.Settings = DesignRuleSettings.Parse("[*.Designer.cs]\nnativeforms_designer.rule.nfd2001.severity = error\n", "Editor.Designer.cs");

    Assert.Multiple(() => {
      Assert.That(session.Rules.Findings.Single().Severity, Is.EqualTo(DesignRuleSeverity.Error));
      Assert.That(changed, Is.EqualTo(1));
      Assert.That(session.Surface.Badges["button1"].Severity, Is.EqualTo(DesignRuleSeverity.Error));
    });
  }

  [Test]
  public void Given_Findings_Then_TheSurfaceShowsOneBadgePerComponent() {
    var session = Session();
    var adorners = 0;
    _ = session.Rules;
    session.Surface.AdornersChanged += (_, _) => ++adorners;
    Run(session, "component.move", """{ "moves": [ { "component": "button1", "x": 380, "y": 20 } ] }""");

    Assert.Multiple(() => {
      Assert.That(session.Surface.Badges.Keys, Is.EqualTo(new[] { "button1" }));
      Assert.That(adorners, Is.GreaterThan(0));
    });

    session.Rules.ApplyFix(session.Rules.Findings[0].Fixes[1]);
    Assert.Multiple(() => {
      Assert.That(session.Surface.Badges, Is.Empty);
      Assert.That(session.History.Text, Does.Contain("this.button1.Size = new Size(20, 23);"));
    });
  }

  [Test]
  public void Given_TwoRulesWithOneId_Then_TheEngineRefuses() {
    var session = Session();
    Assert.Throws<ArgumentException>(() => _ = new DesignRuleEngine(session.Commands, [new CountingRule("X1"), new CountingRule("x1")]));
  }

  [Test]
  public void Given_ADisposedEngine_Then_ItNoLongerFollowsEdits() {
    var session = Session();
    var rule = new CountingRule("T1");
    var engine = new DesignRuleEngine(session.Commands, [rule]);
    engine.Dispose();
    rule.Checked.Clear();
    Run(session, "property.set", """{ "component": "button1", "property": "Text", "value": "Save" }""");

    Assert.That(rule.Checked, Is.Empty);
  }

  [Test]
  public void Given_TheBuiltinRules_Then_TheirIdsAreUniqueAndDocumented() {
    var docs = File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "..", "docs", "designer-rules.md"));
    Assert.Multiple(() => {
      Assert.That(DesignRuleEngine.Builtin.Select(r => r.Id), Is.Unique);
      foreach (var rule in DesignRuleEngine.Builtin)
        Assert.That(docs, Does.Contain("## " + rule.Id + " "), rule.Id);
    });
  }

  #endregion

  #region Built-in rules

  [Test]
  public void Given_APictureBoxWithoutAnAccessibleName_Then_NFD1001ReportsItAndTheFixNamesIt() {
    var session = Session();
    Run(session, "component.add", """{ "type": "PictureBox", "x": 10, "y": 200, "width": 32, "height": 32 }""");
    var finding = session.Rules.Findings.Single();
    Assert.Multiple(() => {
      Assert.That(finding.RuleId, Is.EqualTo("NFD1001"));
      Assert.That(finding.Component, Is.EqualTo("pictureBox1"));
      Assert.That(finding.Property, Is.EqualTo("AccessibleName"));
    });

    session.Rules.ApplyFix(finding.Fixes.Single());
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Does.Contain("this.pictureBox1.AccessibleName = \"Picture box 1\";"));
      Assert.That(session.Rules.Findings, Is.Empty);
    });
  }

  [Test]
  public void Given_AButtonWithAnImageAndNoText_Then_NFD1001ReportsItUntilItGetsText() {
    var designer = InspectorSamples.Editor.Replace(
      "this.button1.Text = \"OK\";",
      "this.button1.Text = \"\";\n        this.button1.Image = global::Sample.Properties.Resources.Save;");
    var session = Session(designer);
    Assert.That(session.Rules.Findings.Single().RuleId, Is.EqualTo("NFD1001"));

    Run(session, "property.set", """{ "component": "button1", "property": "Text", "value": "Save" }""");
    Assert.That(session.Rules.Findings, Is.Empty);
  }

  [Test]
  public void Given_AControlWithZeroWidth_Then_NFD2002ReportsItAndTheFixResetsTheSize() {
    var session = Session();
    Run(session, "property.set", """{ "component": "label1", "property": "Size", "value": "0, 20" }""");
    var finding = session.Rules.Findings.Single();
    Assert.That(finding.RuleId, Is.EqualTo("NFD2002"));

    session.Rules.ApplyFix(finding.Fixes.Single());
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Does.Not.Contain("this.label1.Size"));
      Assert.That(session.Rules.Findings.Where(f => f.RuleId == "NFD2002"), Is.Empty);
    });
  }

  [Test]
  public void Given_AControlInsideAPanel_When_ItReachesOut_Then_NFD2001NamesThePanel() {
    var session = Session();
    Run(session, "component.add", """{ "type": "Button", "parent": "panel1", "x": 100, "y": 10, "width": 75, "height": 23 }""");

    var finding = session.Rules.Findings.Single();
    Assert.Multiple(() => {
      Assert.That(finding.Message, Does.Contain("outside panel1 (150×120)"));
      Assert.That(finding.Fixes[0].Title, Is.EqualTo("Move inside panel1"));
    });
  }

  [Test]
  public void Given_ADockedControl_Then_NFD2001IgnoresIt() {
    var session = Session();
    Run(session, "component.move", """{ "moves": [ { "component": "button1", "x": 380, "y": 20 } ] }""");
    Run(session, "property.set", """{ "component": "button1", "property": "Dock", "value": "Bottom" }""");

    Assert.That(session.Rules.Findings, Is.Empty);
  }

  [Test]
  public void Given_AFastTimer_Then_NFD3001SuggestsSixteenMilliseconds() {
    var session = Session();
    Run(session, "property.set", """{ "component": "timer1", "property": "Interval", "value": "5" }""");
    var finding = session.Rules.Findings.Single();
    Assert.Multiple(() => {
      Assert.That(finding.RuleId, Is.EqualTo("NFD3001"));
      Assert.That(finding.Severity, Is.EqualTo(DesignRuleSeverity.Suggestion));
    });

    session.Rules.ApplyFix(finding.Fixes.Single());
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Does.Contain("this.timer1.Interval = 16;"));
      Assert.That(session.Rules.Findings, Is.Empty);
    });
  }

  [TestCase("pictureBox1", "Picture box 1")]
  [TestCase("saveButton", "Save button")]
  [TestCase("logo_image", "Logo image")]
  [TestCase("OKButton", "Ok button")]
  public void Given_AComponentName_Then_ItsWordsMakeTheDefaultAccessibleName(string name, string words)
    => Assert.That(BuiltinRules.Words(name), Is.EqualTo(words));

  #endregion

  #region Settings

  [TestCase("*", "Editor.Designer.cs", true)]
  [TestCase("*.cs", "Forms/Editor.Designer.cs", true)]
  [TestCase("*.Designer.cs", "Editor.cs", false)]
  [TestCase("{*.Designer.cs,*.resx}", "Forms/Editor.Designer.cs", true)]
  [TestCase("Forms/*.cs", "Forms/Editor.Designer.cs", true)]
  [TestCase("Forms/*.cs", "Other/Forms/Editor.Designer.cs", false)]
  [TestCase("**/Forms/*.cs", "Other/Forms/Editor.Designer.cs", true)]
  [TestCase("/Editor.Designer.cs", "Forms/Editor.Designer.cs", false)]
  [TestCase("Edit?r.[DX]esigner.cs", "Editor.Designer.cs", true)]
  [TestCase("[!E]ditor.Designer.cs", "Editor.Designer.cs", false)]
  public void Given_AnEditorConfigGlob_Then_ItMatchesAsEditorConfigDoes(string glob, string path, bool matches)
    => Assert.That(DesignRuleSettings.Matches(glob, path), Is.EqualTo(matches));

  [Test]
  public void Given_SeverityValues_Then_EachMapsAndTheLastSectionWins() {
    var settings = DesignRuleSettings.Parse("""
      # comment
      [*]
      nativeforms_designer.rule.A.severity = warning
      nativeforms_designer.rule.B.severity = silent
      nativeforms_designer.rule.C.severity = info
      nativeforms_designer.rule.D.severity = bogus
      [*.txt]
      nativeforms_designer.rule.A.severity = error
      [*.cs]
      nativeforms_designer.rule.C.severity = error
      ; other tools' keys are ignored
      dotnet_diagnostic.CA1000.severity = none
      """, "Editor.Designer.cs");

    Assert.That(settings.Severities, Is.EquivalentTo(new Dictionary<string, DesignRuleSeverity> {
      ["A"] = DesignRuleSeverity.Warning,
      ["B"] = DesignRuleSeverity.None,
      ["C"] = DesignRuleSeverity.Error,
    }));
  }

  [Test]
  public void Given_NestedEditorConfigs_When_Loaded_Then_TheCloserOneWinsAndRootStopsTheWalk() {
    var top = Path.Combine(TestContext.CurrentContext.WorkDirectory, "rules-" + Guid.NewGuid().ToString("N")[..8]);
    var project = Path.Combine(top, "project");
    var forms = Path.Combine(project, "Forms");
    Directory.CreateDirectory(forms);
    try {
      File.WriteAllText(Path.Combine(top, ".editorconfig"), "[*]\nnativeforms_designer.rule.NFD9001.severity = error\n");
      File.WriteAllText(Path.Combine(project, ".editorconfig"), "root = true\n[*.cs]\nnativeforms_designer.rule.NFD2001.severity = error\nnativeforms_designer.rule.NFD3001.severity = none\n");
      File.WriteAllText(Path.Combine(forms, ".editorconfig"), "[*.Designer.cs]\nnativeforms_designer.rule.NFD2001.severity = suggestion\n");

      var settings = DesignRuleSettings.Load(Path.Combine(forms, "Editor.Designer.cs"));

      Assert.That(settings.Severities, Is.EquivalentTo(new Dictionary<string, DesignRuleSeverity> {
        ["NFD2001"] = DesignRuleSeverity.Suggestion,
        ["NFD3001"] = DesignRuleSeverity.None,
      }));
    } finally {
      Directory.Delete(top, recursive: true);
    }
  }

  #endregion
}
