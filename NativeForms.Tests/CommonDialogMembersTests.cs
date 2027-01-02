using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The common dialog members WinForms code uses beyond showing a dialog (#769): <c>Reset</c>, a subclass's
/// <c>RunDialog(nint)</c>, the file dialogs' <c>FileNames</c>, <c>SafeFileName(s)</c>, <c>OpenFile</c>,
/// <c>ClientGuid</c> and <c>CustomPlaces</c>, and <c>ColorDialog.CustomColors</c>.
/// </summary>
[TestFixture]
internal sealed class CommonDialogMembersTests {
  /// <summary><c>FOLDERID_Documents</c> (KnownFolders.h).</summary>
  private static readonly Guid Documents = new("FDD39AD0-238F-46AF-ADB4-6C85480369C7");

  private string _folder = null!;

  [SetUp]
  public void CreateFolder() {
    _folder = Path.Combine(Path.GetTempPath(), "nf-dialog-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(_folder);
  }

  [TearDown]
  public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

  /// <summary>A dialog of a project's own, as Ookii.Dialogs derives them: the platform-specific work in <c>RunDialog</c>.</summary>
  private sealed class OwnDialog : CommonDialog {
    public nint Owner = -1;
    public bool Answer = true;
    public int Resets;

    public override void Reset() => ++this.Resets;

    protected override bool RunDialog(nint hwndOwner) {
      this.Owner = hwndOwner;
      return this.Answer;
    }
  }

  [Test]
  public void A_subclass_runs_its_own_RunDialog_with_the_owner_handle() {
    var form = new Form();
    var dialog = new OwnDialog();
    DialogResult ok = default, cancel = default;
    var backend = new HeadlessBackend {
      RunAction = () => {
        ok = dialog.ShowDialog(form);
        dialog.Answer = false;
        cancel = dialog.ShowDialog(form);
      },
    };

    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(ok, Is.EqualTo(DialogResult.OK));
      Assert.That(cancel, Is.EqualTo(DialogResult.Cancel));
      Assert.That(dialog.Owner, Is.EqualTo(form.Handle));
    });
  }

  [Test]
  public void Reset_is_overridable_on_the_base() {
    CommonDialog dialog = new OwnDialog();

    dialog.Reset();

    Assert.That(((OwnDialog)dialog).Resets, Is.EqualTo(1));
  }

  [Test]
  public void Reset_puts_a_file_dialogs_options_back() {
    var dialog = new OpenFileDialog {
      FileName = "a.txt", Filter = "Text|*.txt", FilterIndex = 2, InitialDirectory = _folder, Title = "Pick", DefaultExt = "txt",
      CheckFileExists = false, Multiselect = true, ShowReadOnly = true, RestoreDirectory = true, ClientGuid = Guid.NewGuid(),
    };
    dialog.CustomPlaces.Add(_folder);

    dialog.Reset();

    Assert.Multiple(() => {
      Assert.That(dialog.FileName, Is.Empty);
      Assert.That(dialog.Filter, Is.Empty);
      Assert.That(dialog.FilterIndex, Is.EqualTo(1));
      Assert.That(dialog.InitialDirectory, Is.Empty);
      Assert.That(dialog.Title, Is.Empty);
      Assert.That(dialog.DefaultExt, Is.Empty);
      Assert.That(dialog.CheckFileExists, Is.True, "the open dialog's own default");
      Assert.That(dialog.Multiselect, Is.False);
      Assert.That(dialog.ShowReadOnly, Is.False);
      Assert.That(dialog.RestoreDirectory, Is.False);
      Assert.That(dialog.ClientGuid, Is.Null);
      Assert.That(dialog.CustomPlaces, Is.Empty);
      Assert.That(dialog.AddExtension && dialog.CheckPathExists && dialog.ValidateNames && dialog.DereferenceLinks, Is.True);
    });
  }

  [Test]
  public void Reset_puts_a_save_dialogs_prompts_back() {
    var dialog = new SaveFileDialog { OverwritePrompt = false, CreatePrompt = true, CheckWriteAccess = false };

    dialog.Reset();

    Assert.Multiple(() => {
      Assert.That(dialog.OverwritePrompt, Is.True);
      Assert.That(dialog.CreatePrompt, Is.False);
      Assert.That(dialog.CheckWriteAccess, Is.True);
    });
  }

  [Test]
  public void Reset_puts_the_colour_font_and_folder_dialogs_back() {
    var color = new ColorDialog { Color = Color.Red, FullOpen = true, AllowFullOpen = false, CustomColors = [1, 2] };
    var font = new FontDialog { Color = Color.Red, ShowApply = true, FixedPitchOnly = true, MinSize = 8, MaxSize = 20 };
    var folder = new FolderBrowserDialog { SelectedPath = _folder, Description = "d", ShowNewFolderButton = false, ClientGuid = Guid.NewGuid() };

    color.Reset();
    font.Reset();
    folder.Reset();

    Assert.Multiple(() => {
      Assert.That(color.Color, Is.EqualTo(Color.Black));
      Assert.That(color.FullOpen, Is.False);
      Assert.That(color.AllowFullOpen, Is.True);
      Assert.That(color.CustomColors, Is.EqualTo(Enumerable.Repeat(0xFFFFFF, 16)));
      Assert.That(font.Color, Is.EqualTo(Color.Black));
      Assert.That(font.ShowApply || font.FixedPitchOnly, Is.False);
      Assert.That(font.MinSize + font.MaxSize, Is.Zero);
      Assert.That(font.ShowEffects && font.AllowScriptChange, Is.True);
      Assert.That(folder.SelectedPath, Is.Empty);
      Assert.That(folder.Description, Is.Empty);
      Assert.That(folder.ShowNewFolderButton, Is.True);
      Assert.That(folder.ClientGuid, Is.Null);
    });
  }

  [Test]
  public void FileNames_is_on_the_base_and_SafeFileName_strips_the_folders() {
    var first = Path.Combine(_folder, "a.txt");
    var second = Path.Combine(_folder, "b.txt");
    File.WriteAllText(first, "a");
    File.WriteAllText(second, "b");
    var backend = new HeadlessBackend { FileDialogResult = [first, second] };
    var open = new OpenFileDialog(backend) { Multiselect = true };
    var save = new SaveFileDialog(backend) { OverwritePrompt = false };

    open.ShowDialog();
    backend.FileDialogResult = [second];
    save.ShowDialog();
    FileDialog asBase = save;

    Assert.Multiple(() => {
      Assert.That(((FileDialog)open).FileNames, Is.EqualTo(new[] { first, second }));
      Assert.That(open.SafeFileName, Is.EqualTo("a.txt"));
      Assert.That(open.SafeFileNames, Is.EqualTo(new[] { "a.txt", "b.txt" }));
      Assert.That(asBase.FileNames, Is.EqualTo(new[] { second }));
    });
  }

  [Test]
  public void OpenFile_opens_the_chosen_file_to_read_and_the_saved_one_to_write() {
    var path = Path.Combine(_folder, "data.txt");
    File.WriteAllText(path, "hello");
    var open = new OpenFileDialog { FileName = path };
    var save = new SaveFileDialog { FileName = Path.Combine(_folder, "out.txt") };

    using (var read = open.OpenFile()) {
      Assert.That(read.CanRead && !read.CanWrite, Is.True);
      Assert.That(new StreamReader(read).ReadToEnd(), Is.EqualTo("hello"));
    }

    using (var write = save.OpenFile())
      write.Write("bye"u8);

    Assert.That(File.ReadAllText(Path.Combine(_folder, "out.txt")), Is.EqualTo("bye"));
  }

  [Test]
  public void OpenFile_without_a_name_throws() => Assert.Multiple(() => {
    Assert.Throws<ArgumentNullException>(() => new OpenFileDialog().OpenFile());
    Assert.Throws<ArgumentNullException>(() => new SaveFileDialog().OpenFile());
  });

  [Test]
  public void ClientGuid_and_the_custom_places_reach_the_backend() {
    var backend = new HeadlessBackend();
    var id = Guid.NewGuid();
    var dialog = new SaveFileDialog(backend) { ClientGuid = id };
    dialog.CustomPlaces.Add(_folder);
    dialog.CustomPlaces.Add(Documents);
    var folders = new FolderBrowserDialog(backend) { ClientGuid = id };

    dialog.ShowDialog();
    folders.ShowDialog();

    var options = backend.FileDialogs[0];
    Assert.Multiple(() => {
      Assert.That(options.ClientGuid, Is.EqualTo(id));
      Assert.That(options.CustomPlaces!.Select(p => p.Path), Is.EqualTo(new[] { _folder, string.Empty }));
      Assert.That(options.CustomPlaces![1].KnownFolderGuid, Is.EqualTo(Documents));
      Assert.That(backend.FileDialogs[1].ClientGuid, Is.EqualTo(id));
    });
  }

  [Test]
  public void A_custom_place_is_a_path_or_a_known_folder() {
    var place = new FileDialogCustomPlace(_folder);
    var known = new FileDialogCustomPlace(Documents);

    Assert.Multiple(() => {
      Assert.That(place.Path, Is.EqualTo(_folder));
      Assert.That(place.KnownFolderGuid, Is.EqualTo(Guid.Empty));
      Assert.That(place.ResolvePath(), Is.EqualTo(_folder));
      Assert.That(known.Path, Is.Empty);
      Assert.That(known.ResolvePath(), Is.EqualTo(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) is { Length: > 0 } documents ? documents : null));
      Assert.That(new FileDialogCustomPlace(Guid.NewGuid()).ResolvePath(), Is.Null, "an unknown folder has no path off Windows");
    });

    place.KnownFolderGuid = Documents;
    Assert.That(place.Path, Is.Empty, "setting one clears the other, as in WinForms");
    place.Path = _folder;
    Assert.That(place.KnownFolderGuid, Is.EqualTo(Guid.Empty));
  }

  [Test]
  public void CustomColors_seed_the_dialog_and_carry_back_the_users() {
    var backend = new HeadlessBackend { ColorDialogResult = Color.Blue, CustomColorsAnswer = [0x0000FF, 0x00FF00] };
    var dialog = new ColorDialog(backend) { CustomColors = [0x112233] };

    var seeded = (int[])dialog.CustomColors.Clone();
    dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(seeded, Has.Length.EqualTo(16));
      Assert.That(seeded[0], Is.EqualTo(0x112233));
      Assert.That(seeded[1], Is.EqualTo(0xFFFFFF), "the slots not given stay white");
      Assert.That(backend.SeededCustomColors![0], Is.EqualTo(0x112233), "the dialog is seeded with them");
      Assert.That(dialog.CustomColors[..2], Is.EqualTo(new[] { 0x0000FF, 0x00FF00 }));
    });
  }

  [Test]
  public void CustomColors_hands_out_a_copy() {
    var dialog = new ColorDialog { CustomColors = [5] };

    dialog.CustomColors[0] = 9;

    Assert.That(dialog.CustomColors[0], Is.EqualTo(5));
  }
}
