using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests.Fakes;

/// <summary>
/// A task dialog peer that behaves as Win32's does — a click the core agrees to closes the dialog, the Help
/// button asks for help instead, navigation shows the new page and reports it — and records every call.
/// <see cref="Script"/> plays the user while the dialog is open.
/// </summary>
internal sealed class RecordingTaskDialogPeer : ITaskDialogPeer {
  private ITaskDialogEvents? _events;
  private int _result = 2;

  /// <summary>What the user does while the dialog shows; the dialog closes with Cancel when it returns without closing it.</summary>
  public Action<RecordingTaskDialogPeer>? Script { get; set; }

  public List<TaskDialogContent> Pages { get; } = [];

  public List<string> Calls { get; } = [];

  public IWindowPeer? Owner { get; private set; }

  public bool Closed { get; private set; }

  public TaskDialogContent Content => this.Pages[^1];

  public ITaskDialogEvents Events => _events!;

  public int Show(TaskDialogContent content, IWindowPeer? owner, ITaskDialogEvents events) {
    _events = events;
    this.Owner = owner;
    this.Pages.Add(content);
    events.OnCreated();
    this.Script?.Invoke(this);
    if (!this.Closed)
      this.UserCloses();

    events.OnDestroyed();
    return _result;
  }

  /// <summary>The close box: Cancel, which the core may refuse.</summary>
  public void UserCloses() {
    if (this.Closed)
      return;

    if (this.Events.OnButtonClicked(2)) {
      _result = 2;
      this.Closed = true;
    } else if (!this.Content.AllowCancel)
      // Win32 ignores the close box without cancellation; a test that never closes would hang, so end here.
      this.Closed = true;
  }

  /// <summary>A button pressed by the user.</summary>
  public void UserClicks(int id) => this.ClickButton(id);

  public void Navigate(TaskDialogContent content) {
    this.Calls.Add("Navigate");
    this.Pages.Add(content);
    this.Events.OnNavigated();
  }

  public void ClickButton(int id) {
    this.Calls.Add($"ClickButton {id}");
    if (this.Closed || !this.Events.OnButtonClicked(id))
      return;

    if (id == 9) {
      this.Events.OnHelp();
      return;
    }

    _result = id;
    this.Closed = true;
  }

  public void ClickRadioButton(int id) {
    this.Calls.Add($"ClickRadioButton {id}");
    this.Events.OnRadioButtonClicked(id);
  }

  public void ClickVerification(bool isChecked) {
    this.Calls.Add($"ClickVerification {isChecked}");
    this.Events.OnVerificationClicked(isChecked);
  }

  public void SetButtonEnabled(int id, bool enabled) => this.Calls.Add($"SetButtonEnabled {id} {enabled}");

  public void SetButtonShield(int id, bool shield) => this.Calls.Add($"SetButtonShield {id} {shield}");

  public void SetRadioButtonEnabled(int id, bool enabled) => this.Calls.Add($"SetRadioButtonEnabled {id} {enabled}");

  public void SetText(TaskDialogTextElement element, string text) => this.Calls.Add($"SetText {element} {text}");

  public void SetIcon(bool footnote, TaskDialogStandardIcon standardIcon, IImage? image) => this.Calls.Add($"SetIcon {footnote} {standardIcon}");

  public void SetProgressBar(TaskDialogProgressBarState state, int minimum, int maximum, int value, int marqueeSpeed)
      => this.Calls.Add($"SetProgressBar {state} {minimum} {maximum} {value} {marqueeSpeed}");
}
