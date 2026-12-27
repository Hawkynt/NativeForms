using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Printing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#746: the window <c>ShowDialog(owner)</c> names reaches every common dialog the backend shows.</summary>
[TestFixture]
internal sealed class DialogOwnerTests {
  private static readonly Dictionary<string, Func<HeadlessBackend, CommonDialog>> _dialogs = new() {
    ["colour"] = static _ => new ColorDialog(),
    ["font"] = static _ => new FontDialog(),
    ["print"] = static _ => new PrintDialog(),
    ["page setup"] = static backend => new PageSetupDialog { Document = new PrintDocument(backend) },
    ["open"] = static _ => new OpenFileDialog(),
    ["save"] = static _ => new SaveFileDialog(),
    ["folder"] = static _ => new FolderBrowserDialog(),
  };

  private static IEnumerable<string> Dialogs => _dialogs.Keys;

  /// <summary>The owner the backend was asked to show the most recent dialog over.</summary>
  private static IWindowPeer? Asked(HeadlessBackend backend, string dialog) => dialog switch {
    "colour" => backend.LastColorDialog!.Value.Owner,
    "font" => backend.LastFontDialog!.Value.Owner,
    "print" => ((HeadlessPrintSystem)backend.PrintSystem!).PrintDialogs[^1].Owner,
    "page setup" => ((HeadlessPrintSystem)backend.PrintSystem!).PageSetupDialogs[^1].Owner,
    _ => backend.LastFileDialog!.Value.Owner,
  };

  [TestCaseSource(nameof(Dialogs))]
  public void Given_an_owner_Then_its_window_reaches_the_dialog(string name) {
    var form = new Form();
    var button = new Button();
    form.Controls.Add(button);
    var backend = new HeadlessBackend { PrintSystem = new HeadlessPrintSystem() };
    IWindowPeer? window = null, byForm = null, byControl = null, byNobody = null, afterwards = null;
    backend.RunAction = () => {
      window = form.WindowPeer;
      var dialog = _dialogs[name](backend);
      dialog.ShowDialog(form);
      byForm = Asked(backend, name);
      dialog.ShowDialog(button);
      byControl = Asked(backend, name);
      dialog.ShowDialog(null);
      byNobody = Asked(backend, name);
      dialog.ShowDialog();
      afterwards = Asked(backend, name);
    };

    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(window, Is.Not.Null);
      Assert.That(byForm, Is.SameAs(window));
      Assert.That(byControl, Is.SameAs(window), "a control stands for its form");
      Assert.That(byNobody, Is.Null);
      Assert.That(afterwards, Is.Null, "the owner is of one call only");
    });
  }
}
