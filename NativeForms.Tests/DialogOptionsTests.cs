using CancelEventArgs = System.ComponentModel.CancelEventArgs;
using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The full option sets of the common dialogs (#462): what each option sends to the backend, and the
/// checks the core runs itself where a platform dialog does not — through the headless dialog fakes.
/// </summary>
[TestFixture]
internal sealed class DialogOptionsTests {
  private string _folder = null!;

  [SetUp]
  public void CreateFolder() {
    _folder = Path.Combine(Path.GetTempPath(), "nf-dialog-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(_folder);
  }

  [TearDown]
  public void RemoveFolder() {
    foreach (var file in Directory.EnumerateFiles(_folder))
      File.SetAttributes(file, FileAttributes.Normal);

    Directory.Delete(_folder, recursive: true);
  }

  private string Existing(string name) {
    var path = Path.Combine(_folder, name);
    File.WriteAllText(path, "x");
    return path;
  }

  private string Missing(string name) => Path.Combine(_folder, name);

  private static HeadlessBackend Unchecked() => new() { HandledFlags = FileDialogFlags.None };

  // --- CommonDialog --------------------------------------------------------------------------------

  [Test]
  public void Given_ACommonDialog_Then_ItIsAComponentWithATag() {
    var tag = new object();
    using var container = new Container();
    var dialog = new ColorDialog { Tag = tag };
    container.Add(dialog);

    Assert.Multiple(() => {
      Assert.That(dialog, Is.InstanceOf<Component>());
      Assert.That(dialog.Tag, Is.SameAs(tag));
      Assert.That(dialog.Container, Is.SameAs(container));
    });
  }

  [Test]
  public void Given_ShowHelp_When_TheUserPressesHelp_Then_HelpRequestIsRaisedOnEveryDialog() {
    var backend = new HeadlessBackend { PressesHelp = true };
    var raised = new List<object?>();
    CommonDialog[] dialogs = [
      new OpenFileDialog(backend) { ShowHelp = true },
      new SaveFileDialog(backend) { ShowHelp = true },
      new ColorDialog(backend) { ShowHelp = true },
      new FontDialog(backend) { ShowHelp = true },
    ];
    foreach (var dialog in dialogs) {
      dialog.HelpRequest += (sender, _) => raised.Add(sender);
      dialog.ShowDialog();
    }

    Assert.That(raised, Is.EqualTo(dialogs));
  }

  [Test]
  public void Given_NoShowHelp_Then_TheBackendGetsNoHelpCallback() {
    var backend = new HeadlessBackend { PressesHelp = true };
    var raised = 0;
    var open = new OpenFileDialog(backend);
    var color = new ColorDialog(backend);
    var font = new FontDialog(backend);
    open.HelpRequest += (_, _) => ++raised;
    color.HelpRequest += (_, _) => ++raised;
    font.HelpRequest += (_, _) => ++raised;

    open.ShowDialog();
    color.ShowDialog();
    font.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(raised, Is.Zero);
      Assert.That(backend.LastFileDialog!.Value.HelpRequested, Is.Null);
      Assert.That(backend.LastColorDialog!.Value.HelpRequested, Is.Null);
      Assert.That(backend.LastFontDialog!.Value.HelpRequested, Is.Null);
    });
  }

  // --- ColorDialog ---------------------------------------------------------------------------------

  [Test]
  public void Given_ANewColorDialog_Then_TheDefaultsAreThoseOfWindowsForms() {
    var dialog = new ColorDialog();

    Assert.Multiple(() => {
      Assert.That(dialog.AllowFullOpen, Is.True);
      Assert.That(dialog.FullOpen, Is.False);
      Assert.That(dialog.AnyColor, Is.False);
      Assert.That(dialog.SolidColorOnly, Is.False);
      Assert.That(dialog.ShowHelp, Is.False);
    });
  }

  [Test]
  public void Given_ColorOptions_Then_TheyReachTheBackend() {
    var backend = new HeadlessBackend();
    new ColorDialog(backend) { AllowFullOpen = false, FullOpen = true, AnyColor = true, SolidColorOnly = true, ShowHelp = true, Color = Color.Red }.ShowDialog();

    var options = backend.LastColorDialog!.Value;
    Assert.Multiple(() => {
      Assert.That(options.Flags, Is.EqualTo(ColorDialogFlags.FullOpen | ColorDialogFlags.AnyColor | ColorDialogFlags.SolidColorOnly | ColorDialogFlags.ShowHelp));
      Assert.That(options.Color, Is.EqualTo(Color.Red));
      Assert.That(options.HelpRequested, Is.Not.Null);
    });
  }

  // --- FontDialog ----------------------------------------------------------------------------------

  [Test]
  public void Given_ANewFontDialog_Then_TheDefaultsAreThoseOfWindowsForms() {
    var dialog = new FontDialog();

    Assert.Multiple(() => {
      Assert.That(dialog.AllowScriptChange, Is.True);
      Assert.That(dialog.AllowSimulations, Is.True);
      Assert.That(dialog.AllowVectorFonts, Is.True);
      Assert.That(dialog.AllowVerticalFonts, Is.True);
      Assert.That(dialog.FixedPitchOnly, Is.False);
      Assert.That(dialog.FontMustExist, Is.False);
      Assert.That(dialog.ScriptsOnly, Is.False);
      Assert.That(dialog.ShowApply, Is.False);
      Assert.That(dialog.ShowColor, Is.False);
      Assert.That(dialog.ShowEffects, Is.True);
      Assert.That(dialog.ShowHelp, Is.False);
      Assert.That(dialog.MinSize, Is.Zero);
      Assert.That(dialog.MaxSize, Is.Zero);
      Assert.That(dialog.Color, Is.EqualTo(Color.Black));
    });
  }

  [Test]
  public void Given_FontOptions_Then_TheyReachTheBackend() {
    var backend = new HeadlessBackend();
    new FontDialog(backend) {
      AllowScriptChange = false, AllowSimulations = false, AllowVectorFonts = false, AllowVerticalFonts = false,
      FixedPitchOnly = true, FontMustExist = true, ScriptsOnly = true, ShowApply = true, ShowColor = true,
      ShowEffects = true, ShowHelp = true, MinSize = 8, MaxSize = 20, Color = Color.Blue,
    }.ShowDialog();

    var options = backend.LastFontDialog!.Value;
    Assert.Multiple(() => {
      Assert.That(options.Flags, Is.EqualTo(FontDialogFlags.FixedPitchOnly | FontDialogFlags.FontMustExist | FontDialogFlags.ScriptsOnly
          | FontDialogFlags.ShowApply | FontDialogFlags.ShowColor | FontDialogFlags.ShowEffects | FontDialogFlags.ShowHelp));
      Assert.That((options.MinSize, options.MaxSize), Is.EqualTo((8, 20)));
      Assert.That(options.Color, Is.EqualTo(Color.Blue));
      Assert.That(options.Apply, Is.Not.Null);
      Assert.That(options.HelpRequested, Is.Not.Null);
    });
  }

  [Test]
  public void Given_SizeLimits_When_TheBackendAnswersOutsideThem_Then_TheFontIsClamped() {
    var backend = new HeadlessBackend { FontDialogResult = new Font("Serif", 40f) };
    var dialog = new FontDialog(backend) { MinSize = 8, MaxSize = 24 };

    dialog.ShowDialog();
    var large = dialog.Font.SizeInPoints;
    backend.FontDialogResult = new Font("Serif", 4f);
    dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(large, Is.EqualTo(24f));
      Assert.That(dialog.Font.SizeInPoints, Is.EqualTo(8f));
      Assert.That(dialog.Font.Family, Is.EqualTo("Serif"));
    });
  }

  [Test]
  public void Given_MinSizeAboveMaxSize_Then_TheOtherLimitFollows() {
    var dialog = new FontDialog { MaxSize = 10 };
    dialog.MinSize = 14;

    Assert.That((dialog.MinSize, dialog.MaxSize), Is.EqualTo((14, 14)));
  }

  [Test]
  public void Given_ShowColor_Then_TheChosenColorIsKept_AndWithoutItTheColorStays() {
    var backend = new HeadlessBackend { FontDialogResult = new Font("Serif", 12f), FontDialogColor = Color.Green };
    var with = new FontDialog(backend) { ShowColor = true };
    var without = new FontDialog(backend);

    with.ShowDialog();
    without.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(with.Color, Is.EqualTo(Color.Green));
      Assert.That(without.Color, Is.EqualTo(Color.Black));
    });
  }

  [Test]
  public void Given_NoShowEffects_Then_UnderlineAndStrikeoutStayAsTheyWere() {
    var backend = new HeadlessBackend { FontDialogResult = new Font("Serif", 12f, FontStyle.Bold | FontStyle.Underline) };
    var dialog = new FontDialog(backend) { ShowEffects = false, Font = new Font("Sans", 10f, FontStyle.Strikeout) };

    dialog.ShowDialog();

    Assert.That(dialog.Font.Style, Is.EqualTo(FontStyle.Bold | FontStyle.Strikeout));
  }

  [Test]
  public void Given_ShowApply_When_TheUserApplies_Then_ApplyIsRaisedWithTheCurrentChoice() {
    var backend = new HeadlessBackend();
    backend.FontDialogApplies.Add(new(new Font("Mono", 11f), Color.Red));
    var dialog = new FontDialog(backend) { ShowApply = true, ShowColor = true };
    (string Family, Color Color)? seen = null;
    dialog.Apply += (_, _) => seen = (dialog.Font.Family, dialog.Color);

    var result = dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.Cancel));
      Assert.That(seen, Is.EqualTo(("Mono", Color.Red)));
    });
  }

  // --- FolderBrowserDialog -------------------------------------------------------------------------

  [Test]
  public void Given_ANewFolderBrowserDialog_Then_TheDefaultsAreThoseOfWindowsForms() {
    var dialog = new FolderBrowserDialog();

    Assert.Multiple(() => {
      Assert.That(dialog.AddToRecent, Is.True);
      Assert.That(dialog.AutoUpgradeEnabled, Is.True);
      Assert.That(dialog.InitialDirectory, Is.Empty);
      Assert.That(dialog.Multiselect, Is.False);
      Assert.That(dialog.OkRequiresInteraction, Is.False);
      Assert.That(dialog.RootFolder, Is.EqualTo(Environment.SpecialFolder.Desktop));
      Assert.That(dialog.ShowHiddenFiles, Is.False);
      Assert.That(dialog.ShowNewFolderButton, Is.True);
      Assert.That(dialog.ShowPinnedPlaces, Is.True);
      Assert.That(dialog.UseDescriptionForTitle, Is.False);
      Assert.That(dialog.SelectedPaths, Is.Empty);
    });
  }

  [Test]
  public void Given_Multiselect_Then_SelectedPathsHoldsEveryChosenFolder() {
    var backend = new HeadlessBackend { FileDialogResult = ["/a", "/b", "/c"] };
    var dialog = new FolderBrowserDialog(backend) { Multiselect = true };

    var result = dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(backend.LastFileDialog!.Value.Multiselect, Is.True);
      Assert.That(dialog.SelectedPaths, Is.EqualTo(new[] { "/a", "/b", "/c" }));
      Assert.That(dialog.SelectedPath, Is.EqualTo("/a"));
    });
  }

  [Test]
  public void Given_FolderOptions_Then_TheyReachTheBackend() {
    var backend = new HeadlessBackend();
    new FolderBrowserDialog(backend) {
      AddToRecent = false, AutoUpgradeEnabled = false, OkRequiresInteraction = true, ShowHiddenFiles = true,
      ShowNewFolderButton = false, ShowPinnedPlaces = false,
    }.ShowDialog();

    Assert.That(backend.LastFileDialog!.Value.Flags, Is.EqualTo(FileDialogFlags.OkRequiresInteraction | FileDialogFlags.ShowHiddenFiles));
  }

  [Test]
  public void Given_NoSelectedPath_Then_TheInitialDirectoryIsTheStart_ThenTheRootFolder() {
    var backend = new HeadlessBackend();
    new FolderBrowserDialog(backend) { InitialDirectory = _folder }.ShowDialog();
    var initial = backend.LastFileDialog!.Value.InitialDirectory;
    new FolderBrowserDialog(backend) { InitialDirectory = _folder, SelectedPath = "/x" }.ShowDialog();
    var selected = backend.LastFileDialog!.Value.InitialDirectory;
    new FolderBrowserDialog(backend) { RootFolder = Environment.SpecialFolder.UserProfile }.ShowDialog();
    var root = backend.LastFileDialog!.Value;
    new FolderBrowserDialog(backend).ShowDialog();
    var platform = backend.LastFileDialog!.Value;

    Assert.Multiple(() => {
      Assert.That(initial, Is.EqualTo(_folder));
      Assert.That(selected, Is.EqualTo("/x"));
      Assert.That(root.InitialDirectory, Is.EqualTo(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
      Assert.That(root.RootFolder, Is.EqualTo(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
      Assert.That(platform.InitialDirectory, Is.Empty);
      Assert.That(platform.RootFolder, Is.Null);
    });
  }

  [Test]
  public void Given_UseDescriptionForTitle_Then_TheDescriptionWinsOverTheTitle() {
    var backend = new HeadlessBackend();
    new FolderBrowserDialog(backend) { Title = "Export", Description = "Pick the export folder", UseDescriptionForTitle = true }.ShowDialog();

    Assert.That(backend.LastFileDialog!.Value.Title, Is.EqualTo("Pick the export folder"));
  }

  // --- FileDialog: defaults and forwarding ---------------------------------------------------------

  [Test]
  public void Given_NewFileDialogs_Then_TheDefaultsAreThoseOfWindowsForms() {
    var open = new OpenFileDialog();
    var save = new SaveFileDialog();

    Assert.Multiple(() => {
      foreach (FileDialog dialog in (FileDialog[])[open, save]) {
        Assert.That(dialog.AddExtension, Is.True);
        Assert.That(dialog.AddToRecent, Is.True);
        Assert.That(dialog.AutoUpgradeEnabled, Is.True);
        Assert.That(dialog.CheckPathExists, Is.True);
        Assert.That(dialog.DefaultExt, Is.Empty);
        Assert.That(dialog.DereferenceLinks, Is.True);
        Assert.That(dialog.OkRequiresInteraction, Is.False);
        Assert.That(dialog.RestoreDirectory, Is.False);
        Assert.That(dialog.ShowHelp, Is.False);
        Assert.That(dialog.ShowHiddenFiles, Is.False);
        Assert.That(dialog.ShowPinnedPlaces, Is.True);
        Assert.That(dialog.SupportMultiDottedExtensions, Is.False);
        Assert.That(dialog.ValidateNames, Is.True);
      }

      Assert.That(open.CheckFileExists, Is.True);
      Assert.That(open.ReadOnlyChecked, Is.False);
      Assert.That(open.SelectReadOnly, Is.True);
      Assert.That(open.ShowPreview, Is.False);
      Assert.That(open.ShowReadOnly, Is.False);
      Assert.That(save.CheckFileExists, Is.False);
      Assert.That(save.CheckWriteAccess, Is.True);
      Assert.That(save.CreatePrompt, Is.False);
      Assert.That(save.ExpandedMode, Is.True);
      Assert.That(save.OverwritePrompt, Is.True);
    });
  }

  [Test]
  public void Given_FileOptions_Then_TheyReachTheBackend() {
    var backend = new HeadlessBackend();
    new OpenFileDialog(backend) {
      ShowHiddenFiles = true, ShowPreview = true, ShowReadOnly = true, ReadOnlyChecked = true, ShowPinnedPlaces = false,
      OkRequiresInteraction = true, AddToRecent = false, AutoUpgradeEnabled = false, DefaultExt = ".txt",
    }.ShowDialog();
    var open = backend.LastFileDialog!.Value;
    new SaveFileDialog(backend) { ExpandedMode = false, CreatePrompt = true }.ShowDialog();
    var save = backend.LastFileDialog!.Value;

    Assert.Multiple(() => {
      foreach (var flag in (FileDialogFlags[])[FileDialogFlags.ShowHiddenFiles, FileDialogFlags.ShowPreview, FileDialogFlags.ShowReadOnly,
          FileDialogFlags.ReadOnlyChecked, FileDialogFlags.OkRequiresInteraction, FileDialogFlags.CheckFileExists, FileDialogFlags.SelectReadOnly])
        Assert.That(open.Has(flag), Is.True, flag.ToString());
      foreach (var flag in (FileDialogFlags[])[FileDialogFlags.ShowPinnedPlaces, FileDialogFlags.AddToRecent, FileDialogFlags.AutoUpgrade])
        Assert.That(open.Has(flag), Is.False, flag.ToString());
      Assert.That(open.DefaultExtension, Is.EqualTo("txt"));
      Assert.That(save.Has(FileDialogFlags.ExpandedMode), Is.False);
      Assert.That(save.Has(FileDialogFlags.CreatePrompt | FileDialogFlags.OverwritePrompt | FileDialogFlags.CheckWriteAccess), Is.True);
    });
  }

  [Test]
  public void Given_ShowReadOnly_Then_ReadOnlyCheckedCarriesTheUsersAnswer() {
    var backend = new HeadlessBackend { FileDialogResult = ["/a.txt"], FileDialogReadOnlyChecked = true };
    var shown = new OpenFileDialog(backend) { ShowReadOnly = true };
    var hidden = new OpenFileDialog(backend);

    shown.ShowDialog();
    hidden.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(shown.ReadOnlyChecked, Is.True);
      Assert.That(hidden.ReadOnlyChecked, Is.False);
    });
  }

  // --- FileDialog: the core's checks ---------------------------------------------------------------

  [Test]
  public void Given_OverwritePromptAndAnExistingFile_When_Confirmed_Then_TheUserIsAskedBeforeOK() {
    var target = this.Existing("report.txt");
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([target]);
    backend.MessageBoxResult = DialogResult.Yes;
    var dialog = new SaveFileDialog(backend) { Title = "Save report" };

    var result = dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(backend.MessageBoxes, Has.Count.EqualTo(1));
      Assert.That(backend.MessageBoxes[0].Text, Does.StartWith(target).And.Contain("already exists"));
      Assert.That(backend.MessageBoxes[0].Buttons, Is.EqualTo(MessageBoxButtons.YesNo));
      Assert.That(backend.MessageBoxes[0].Caption, Is.EqualTo("Save report"));
      Assert.That(dialog.FileName, Is.EqualTo(target));
    });
  }

  [Test]
  public void Given_OverwritePrompt_When_TheUserSaysNo_Then_TheDialogReopensWhereTheUserWas() {
    var target = this.Existing("report.txt");
    var other = this.Missing("other.txt");
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([target]);
    backend.FileDialogScript.Enqueue([other]);
    backend.MessageBoxResult = DialogResult.No;
    var dialog = new SaveFileDialog(backend);

    var result = dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(backend.FileDialogs, Has.Count.EqualTo(2));
      Assert.That(backend.FileDialogs[1].FileName, Is.EqualTo("report.txt"));
      Assert.That(backend.FileDialogs[1].InitialDirectory, Is.EqualTo(_folder));
      Assert.That(dialog.FileName, Is.EqualTo(other));
    });
  }

  [Test]
  public void Given_ABackendThatKeepsItsDialogOpen_When_ACheckRefuses_Then_TheDialogStaysOpen() {
    var target = this.Existing("report.txt");
    var other = this.Missing("other.txt");
    var backend = new HeadlessBackend { HandledFlags = FileDialogFlags.None, ValidatesFileDialog = true };
    backend.FileDialogScript.Enqueue([target]);
    backend.FileDialogScript.Enqueue([other]);
    backend.MessageBoxResult = DialogResult.No;
    var dialog = new SaveFileDialog(backend);

    var result = dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(backend.FileDialogs, Has.Count.EqualTo(1));
      Assert.That(backend.MessageBoxes, Has.Count.EqualTo(1), "the accepted answer is not checked twice");
      Assert.That(dialog.FileName, Is.EqualTo(other));
    });
  }

  [Test]
  public void Given_NoOverwritePrompt_Then_AnExistingFileIsTakenWithoutAsking() {
    var target = this.Existing("report.txt");
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([target]);

    var result = new SaveFileDialog(backend) { OverwritePrompt = false }.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(backend.MessageBoxes, Is.Empty);
    });
  }

  [Test]
  public void Given_ABackendThatPromptsItself_Then_TheCoreDoesNotAskAgain_UnlessTheNameChanged() {
    this.Existing("report.txt");
    var typed = this.Existing("report");
    var backend = new HeadlessBackend { HandledFlags = FileDialogFlags.OverwritePrompt, MessageBoxResult = DialogResult.Yes };
    backend.FileDialogScript.Enqueue([typed]);
    new SaveFileDialog(backend) { AddExtension = false }.ShowDialog();
    var asked = backend.MessageBoxes.Count;
    backend.FileDialogScript.Enqueue([typed]);
    new SaveFileDialog(backend) { DefaultExt = "txt" }.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(asked, Is.Zero);
      Assert.That(backend.MessageBoxes, Has.Count.EqualTo(1));
      Assert.That(backend.MessageBoxes[0].Text, Does.StartWith(Path.Combine(_folder, "report.txt")));
    });
  }

  [Test]
  public void Given_CreatePrompt_When_TheFileDoesNotExist_Then_TheUserIsAsked() {
    var target = this.Missing("new.txt");
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([target]);
    backend.MessageBoxResult = DialogResult.Yes;

    var result = new SaveFileDialog(backend) { CreatePrompt = true }.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(backend.MessageBoxes.Single().Text, Does.Contain("does not exist"));
    });
  }

  [Test]
  public void Given_CheckFileExists_When_TheFileIsMissing_Then_AWarningShowsAndTheDialogReopens() {
    var missing = this.Missing("gone.txt");
    var present = this.Existing("here.txt");
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([missing]);
    backend.FileDialogScript.Enqueue([present]);
    var dialog = new OpenFileDialog(backend);

    var result = dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(backend.MessageBoxes.Single().Buttons, Is.EqualTo(MessageBoxButtons.OK));
      Assert.That(backend.MessageBoxes.Single().Text, Does.Contain("File not found"));
      Assert.That(backend.FileDialogs, Has.Count.EqualTo(2));
      Assert.That(dialog.FileName, Is.EqualTo(present));
    });
  }

  [Test]
  public void Given_CheckPathExists_When_TheFolderIsMissing_Then_TheNameIsRefused() {
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([Path.Combine(_folder, "nowhere", "a.txt")]);

    var result = new SaveFileDialog(backend).ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.Cancel));
      Assert.That(backend.MessageBoxes.Single().Text, Does.Contain("Path does not exist"));
    });
  }

  [Test]
  public void Given_AnInvalidName_Then_ValidateNamesRefusesIt_AndWithoutItEveryCheckIsSkipped() {
    var bad = _folder + Path.DirectorySeparatorChar + "a\0b.txt"; // Path.Combine refuses it on .NET Framework
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([bad]);
    var refused = new SaveFileDialog(backend).ShowDialog();
    var warnings = backend.MessageBoxes.Count;
    backend.FileDialogScript.Enqueue([this.Missing("missing")]);
    var unchecked_ = new OpenFileDialog(backend) { ValidateNames = false };
    var taken = unchecked_.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(refused, Is.EqualTo(DialogResult.Cancel));
      Assert.That(warnings, Is.EqualTo(1));
      Assert.That(taken, Is.EqualTo(DialogResult.OK));
      Assert.That(unchecked_.FileName, Is.EqualTo(this.Missing("missing")), "no extension, no existence check");
    });
  }

  [TestCase("", "Text files|*.txt|All files|*.*", 1, false, "notes.txt")]
  [TestCase("md", "Text files|*.txt|All files|*.*", 1, false, "notes.md")]
  [TestCase("", "All files|*.*|Text files|*.txt", 1, false, "notes")]
  [TestCase("", "Text files|*.txt|All files|*.*", 2, false, "notes")]
  [TestCase("", "Archives|*.tar.gz", 1, false, "notes.gz")]
  [TestCase("", "Archives|*.tar.gz", 1, true, "notes.tar.gz")]
  [TestCase("", "", 1, false, "notes")]
  public void Given_AddExtension_Then_ANameWithoutOneGetsTheWindowsFormsChoice(string defaultExt, string filter, int filterIndex, bool multiDotted, string expected) {
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([this.Missing("notes")]);
    var dialog = new SaveFileDialog(backend) { DefaultExt = defaultExt, Filter = filter, FilterIndex = filterIndex, SupportMultiDottedExtensions = multiDotted };

    dialog.ShowDialog();

    Assert.That(dialog.FileName, Is.EqualTo(this.Missing(expected)));
  }

  [Test]
  public void Given_AddExtensionOffOrANameWithAnExtension_Then_TheNameIsKept() {
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([this.Missing("notes")]);
    backend.FileDialogScript.Enqueue([this.Missing("notes.log")]);
    var off = new SaveFileDialog(backend) { AddExtension = false, DefaultExt = "txt" };
    var typed = new SaveFileDialog(backend) { DefaultExt = "txt" };

    off.ShowDialog();
    typed.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(off.FileName, Is.EqualTo(this.Missing("notes")));
      Assert.That(typed.FileName, Is.EqualTo(this.Missing("notes.log")));
    });
  }

  [Test]
  public void Given_CheckFileExists_When_AddingAnExtension_Then_TheFirstExistingCandidateWins() {
    var existing = this.Existing("notes.log");
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([this.Missing("notes")]);
    var dialog = new OpenFileDialog(backend) { Filter = "Text|*.txt;*.log" };

    var result = dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(dialog.FileName, Is.EqualTo(existing));
    });
  }

  [Test]
  public void Given_DefaultExtWithALeadingDot_Then_TheDotIsDropped()
      => Assert.That(new SaveFileDialog { DefaultExt = ".csv" }.DefaultExt, Is.EqualTo("csv"));

  [Test]
  public void Given_FileOkCancels_Then_TheDialogReopens_AndTheHandlerSawTheChoice() {
    var first = this.Existing("a.txt");
    var second = this.Existing("b.txt");
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([first]);
    backend.FileDialogScript.Enqueue([second]);
    var dialog = new OpenFileDialog(backend);
    var seen = new List<string>();
    dialog.FileOk += (_, e) => {
      seen.Add(dialog.FileName);
      e.Cancel = seen.Count == 1;
    };

    var result = dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(seen, Is.EqualTo(new[] { first, second }));
      Assert.That(backend.FileDialogs, Has.Count.EqualTo(2));
      Assert.That(dialog.FileName, Is.EqualTo(second));
    });
  }

  [Test]
  public void Given_FileOkCancels_OnABackendThatKeepsItsDialogOpen_Then_TheDialogStaysOpen() {
    var first = this.Existing("a.txt");
    var second = this.Existing("b.txt");
    var backend = new HeadlessBackend { HandledFlags = FileDialogFlags.None, ValidatesFileDialog = true };
    backend.FileDialogScript.Enqueue([first]);
    backend.FileDialogScript.Enqueue([second]);
    var dialog = new OpenFileDialog(backend);
    var calls = 0;
    dialog.FileOk += (_, e) => e.Cancel = ++calls == 1;

    dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(backend.FileDialogs, Has.Count.EqualTo(1));
      Assert.That(calls, Is.EqualTo(2));
      Assert.That(dialog.FileName, Is.EqualTo(second));
    });
  }

  [Test]
  public void Given_FileOkCancelsAndTheUserGivesUp_Then_ThePreviousChoiceStays() {
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([this.Existing("a.txt")]);
    var dialog = new OpenFileDialog(backend) { FileName = "before.txt" };
    dialog.FileOk += (_, e) => e.Cancel = true;

    var result = dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.Cancel));
      Assert.That(dialog.FileName, Is.EqualTo("before.txt"));
      Assert.That(dialog.FileNames, Is.EqualTo(new[] { "before.txt" }), "FileNames follows FileName, as in WinForms");
    });
  }

  [Test]
  public void Given_SelectReadOnlyOff_Then_AReadOnlyFileIsRefused() {
    var locked = this.Existing("locked.txt");
    File.SetAttributes(locked, FileAttributes.ReadOnly);
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([locked]);

    var refused = new OpenFileDialog(backend) { SelectReadOnly = false }.ShowDialog();
    backend.FileDialogScript.Enqueue([locked]);
    var allowed = new OpenFileDialog(backend).ShowDialog();

    Assert.Multiple(() => {
      Assert.That(refused, Is.EqualTo(DialogResult.Cancel));
      Assert.That(backend.MessageBoxes.Single().Text, Does.Contain("read-only"));
      Assert.That(allowed, Is.EqualTo(DialogResult.OK));
    });
  }

  [Test]
  public void Given_CheckWriteAccess_When_TheFileCannotBeWritten_Then_ItIsRefused() {
    if (!OperatingSystem.IsWindows() && Environment.UserName == "root")
      Assert.Ignore("root writes any file.");

    var locked = this.Existing("locked.txt");
    File.SetAttributes(locked, FileAttributes.ReadOnly);
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([locked]);
    backend.MessageBoxResult = DialogResult.Yes;

    var refused = new SaveFileDialog(backend).ShowDialog();
    backend.FileDialogScript.Enqueue([locked]);
    var unchecked_ = new SaveFileDialog(backend) { CheckWriteAccess = false }.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(refused, Is.EqualTo(DialogResult.Cancel));
      Assert.That(backend.MessageBoxes.Select(m => m.Text), Has.Some.Contains("permission"));
      Assert.That(unchecked_, Is.EqualTo(DialogResult.OK));
    });
  }

  [Test]
  public void Given_CheckWriteAccess_Then_ANewFileIsProbedAndLeftUncreated() {
    var target = this.Missing("new.txt");
    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([target]);

    var result = new SaveFileDialog(backend).ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(File.Exists(target), Is.False);
    });
  }

#if NET6_0_OR_GREATER // an older framework does not resolve links
  [Test]
  public void Given_DereferenceLinks_Then_ALinkAnswersWithItsTarget() {
    var target = this.Existing("target.txt");
    var link = this.Missing("link.txt");
    try {
      File.CreateSymbolicLink(link, target);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      Assert.Ignore("Symbolic links need a privilege this account lacks: " + e.Message);
    }

    var backend = Unchecked();
    backend.FileDialogScript.Enqueue([link]);
    backend.FileDialogScript.Enqueue([link]);
    var resolved = new OpenFileDialog(backend);
    var kept = new OpenFileDialog(backend) { DereferenceLinks = false };

    resolved.ShowDialog();
    kept.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(resolved.FileName, Is.EqualTo(target));
      Assert.That(kept.FileName, Is.EqualTo(link));
    });
  }
#endif

  [Test]
  public void Given_RestoreDirectory_Then_TheCurrentDirectoryIsPutBack() {
    var before = Environment.CurrentDirectory;
    try {
      var backend = new HeadlessBackend { FileDialogResult = ["/a.txt"], PressesHelp = true };
      var restoring = new OpenFileDialog(backend) { ShowHelp = true, RestoreDirectory = true };
      restoring.HelpRequest += (_, _) => Environment.CurrentDirectory = _folder;
      restoring.ShowDialog();
      var afterRestoring = Environment.CurrentDirectory;

      // Read the moved-to folder back: macOS reports the temporary folder through its /private/var link target.
      var moved = _folder;
      var plain = new OpenFileDialog(backend) { ShowHelp = true };
      plain.HelpRequest += (_, _) => { Environment.CurrentDirectory = _folder; moved = Environment.CurrentDirectory; };
      plain.ShowDialog();

      Assert.Multiple(() => {
        Assert.That(afterRestoring, Is.EqualTo(before));
        Assert.That(Environment.CurrentDirectory, Is.EqualTo(moved));
      });
    } finally {
      Environment.CurrentDirectory = before;
    }
  }
}
