using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>
/// The task dialog — a message box grown up: a heading and text, an icon, standard and custom buttons or
/// command links, radio buttons, a verification box, an expander, a footnote and a progress bar, which can
/// change while it is shown and navigate from page to page (<see cref="TaskDialogPage.Navigate"/>). The
/// Windows Forms API, shown by Win32's own <c>TaskDialogIndirect</c>, and composed from the toolkit's
/// controls in the platform's theme on GTK and macOS.
/// </summary>
/// <example>
/// <code>
/// var result = TaskDialog.ShowDialog(owner, new TaskDialogPage {
///   Caption = "Editor",
///   Heading = "Save changes to Untitled?",
///   Buttons = { TaskDialogButton.Yes, TaskDialogButton.No, TaskDialogButton.Cancel },
///   Icon = TaskDialogIcon.Warning,
/// });
/// if (result == TaskDialogButton.Yes) Save();
/// </code>
/// </example>
public sealed partial class TaskDialog : ITaskDialogEvents {
  private TaskDialogPage? _page;
  private TaskDialogButton? _result;
  private bool _raisedCreated;
  private bool _destroyed;
  private bool _inNavigate;
  private bool _suppressClick;

  /// <summary>How many navigations ran; a Click handler that navigated must not close the dialog with its button.</summary>
  private int _navigations;

  private TaskDialog() { }

  /// <summary>
  /// Whether task dialogs are composed from the toolkit's controls instead of shown by the platform.
  /// <see langword="null"/> (the default) decides as <see cref="MessageBox.UseOwnerDrawn"/> does: composed under a
  /// dark theme, which the Win32 dialog would ignore. Platforms without a task dialog always compose it.
  /// </summary>
  public static bool? UseOwnerDrawn { get; set; }

  /// <summary>The page shown now, or <see langword="null"/> once the dialog has closed.</summary>
  public TaskDialogPage? BoundPage => _page;

  /// <summary>The peer showing the dialog while it is open.</summary>
  internal ITaskDialogPeer? Peer { get; private set; }

  /// <summary>How many radio button <see cref="TaskDialogRadioButton.CheckedChanged"/> handlers are running.</summary>
  internal int RadioButtonEventDepth { get; private set; }

  /// <summary>Shows <paramref name="page"/> modally, centred on the screen, and returns the button that closed it.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="page"/> is <see langword="null"/>.</exception>
  /// <exception cref="InvalidOperationException">The page cannot be shown, or no message loop is running.</exception>
  public static TaskDialogButton ShowDialog(TaskDialogPage page, TaskDialogStartupLocation startupLocation = TaskDialogStartupLocation.CenterScreen)
      => ShowDialog(RequireBackend(), null, page, startupLocation);

  /// <summary>Shows <paramref name="page"/> modally, owned by <paramref name="owner"/>, and returns the button that closed it.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="page"/> is <see langword="null"/>.</exception>
  /// <exception cref="InvalidOperationException">The page cannot be shown, or no message loop is running.</exception>
  public static TaskDialogButton ShowDialog(IWin32Window owner, TaskDialogPage page, TaskDialogStartupLocation startupLocation = TaskDialogStartupLocation.CenterOwner)
      => ShowDialog(owner.OwnerForm()?.Backend ?? RequireBackend(), owner.OwnerForm(), page, startupLocation);

  /// <summary>Shows the dialog on an explicit backend. Intended for tests.</summary>
  internal static TaskDialogButton ShowDialog(IPlatformBackend backend, Form? owner, TaskDialogPage page, TaskDialogStartupLocation startupLocation) {
    ArgumentNullException.ThrowIfNull(page);
    if (startupLocation is not (TaskDialogStartupLocation.CenterScreen or TaskDialogStartupLocation.CenterOwner))
      throw new ArgumentOutOfRangeException(nameof(startupLocation), startupLocation, null);

    page.Validate();
    var dialog = new TaskDialog { _page = page };
    var peer = CreatePeer(backend);
    dialog.Peer = peer;
    var content = page.Bind(dialog, startupLocation == TaskDialogStartupLocation.CenterOwner && owner is not null);
    try {
      var id = peer.Show(content, owner?.WindowPeer, dialog);
      return dialog._result is { } result && result.ButtonId == id
          ? result
          : dialog._page?.FindButton(id) ?? Placeholder(id);
    } finally {
      // A peer that returned without reporting the end (an exception) still ends the page.
      ((ITaskDialogEvents)dialog).OnDestroyed();
      dialog._page?.Unbind();
      dialog._page = null;
      dialog.Peer = null;
    }
  }

  /// <summary>Closes the dialog with Cancel as the result, without raising any button's <see cref="TaskDialogButton.Click"/>.</summary>
  public void Close() {
    if (this.Peer is not { } peer)
      return;

    _suppressClick = true;
    try {
      peer.ClickButton((int)TaskDialogResult.Cancel);
    } finally {
      _suppressClick = false;
    }
  }

  /// <summary>The platform's dialog, or the composed one where the platform has none or the theme asks for it.</summary>
  private static ITaskDialogPeer CreatePeer(IPlatformBackend backend)
      => (UseOwnerDrawn ?? MessageBox.PrefersOwnerDrawn(backend.Theme) ? null : backend.CreateTaskDialog())
          ?? new TaskDialogForm(backend);

  /// <summary>The result button for an id no button of the page carries (the implicit OK, a Cancel by Escape).</summary>
  private static TaskDialogButton Placeholder(int id) => new((TaskDialogResult)id) { Visible = false };

  private static IPlatformBackend RequireBackend()
      => Application.Current ?? throw new InvalidOperationException(
          "TaskDialog.ShowDialog needs a running backend — call it from inside Application.Run.");

  internal void ClickButton(int id) => this.Peer?.ClickButton(id);

  /// <summary>Adopts a radio button selection, with the reentrancy guard Windows Forms keeps around its events.</summary>
  internal void HandleRadioButtonClicked(TaskDialogRadioButton radio) {
    ++this.RadioButtonEventDepth;
    try {
      radio.HandleClicked();
    } finally {
      --this.RadioButtonEventDepth;
    }
  }

  /// <summary>Replaces the shown page; see <see cref="TaskDialogPage.Navigate"/>.</summary>
  internal void Navigate(TaskDialogPage page) {
    if (this.Peer is not { } peer || _page is not { } current || _destroyed || _result is not null)
      throw new InvalidOperationException("A closed task dialog cannot navigate.");

    if (this.RadioButtonEventDepth > 0)
      throw new InvalidOperationException("A task dialog cannot navigate from within a radio button's CheckedChanged handler.");

    if (_inNavigate)
      throw new InvalidOperationException("A task dialog cannot navigate from within the Destroyed handler of the page it leaves.");

    _inNavigate = true;
    try {
      page.Validate();
      if (_raisedCreated) {
        _raisedCreated = false;
        current.OnDestroyed(EventArgs.Empty);
      }
    } finally {
      _inNavigate = false;
    }

    current.Unbind();
    _page = page;
    ++_navigations;
    var content = page.Bind(this, false);
    peer.Navigate(content);
  }

  void ITaskDialogEvents.OnCreated() {
    if (_page is not { } page || this.Peer is not { } peer)
      return;

    page.ApplyInitialization(peer);
    if (_raisedCreated)
      return;

    _raisedCreated = true;
    page.OnCreated(EventArgs.Empty);
  }

  void ITaskDialogEvents.OnNavigated() => ((ITaskDialogEvents)this).OnCreated();

  void ITaskDialogEvents.OnDestroyed() {
    if (_destroyed)
      return;

    _destroyed = true;
    if (!_raisedCreated)
      return;

    _raisedCreated = false;
    _page?.OnDestroyed(EventArgs.Empty);
  }

  bool ITaskDialogEvents.OnButtonClicked(int id) {
    if (_page is not { } page)
      return false;

    var button = page.FindButton(id);
    var apply = true;
    if (button is not null && !_suppressClick) {
      var navigations = _navigations;
      apply = button.HandleClicked();

      // A handler that navigated has a new page showing; its button belongs to the old one.
      if (_navigations != navigations)
        apply = false;
    }

    // The Help button asks for help instead of closing; the platform then reports OnHelp.
    if (!apply || (button is { IsStandardButton: true, StandardResult: TaskDialogResult.Help }))
      return apply;

    if (_result is not null)
      return false;

    _result = button ?? Placeholder(id);
    return true;
  }

  void ITaskDialogEvents.OnRadioButtonClicked(int id) {
    if (_page?.FindRadioButton(id) is { } radio)
      this.HandleRadioButtonClicked(radio);
  }

  void ITaskDialogEvents.OnVerificationClicked(bool isChecked) => _page?.Verification?.HandleClicked(isChecked);

  void ITaskDialogEvents.OnExpandoButtonClicked(bool expanded) => _page?.Expander?.HandleClicked(expanded);

  void ITaskDialogEvents.OnHelp() => _page?.OnHelpRequest(EventArgs.Empty);

  void ITaskDialogEvents.OnHyperlinkClicked(string href) => _page?.OnLinkClicked(new(href));
}
