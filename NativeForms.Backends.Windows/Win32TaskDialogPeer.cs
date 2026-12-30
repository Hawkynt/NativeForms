using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The task dialog Windows draws itself: <c>TaskDialogIndirect</c> from ComCtl32 version 6, fed a
/// <c>TASKDIALOGCONFIG</c> built from the page, driven by <c>TDM_*</c> messages and heard through its
/// callback, as Windows Forms' <c>TaskDialog</c> (MIT, dotnet/winforms) does.
/// </summary>
/// <remarks>
/// The callback is an <see cref="UnmanagedCallersOnlyAttribute"/> static that finds the peer through the
/// <see cref="GCHandle"/> passed as the dialog's reference data. A page's strings and button arrays live in
/// native memory the dialog reads from until the next page shows (<c>TDN_NAVIGATED</c>) or the dialog ends.
/// </remarks>
internal sealed unsafe partial class Win32TaskDialogPeer : ITaskDialogPeer {
  private ITaskDialogEvents? _events;
  private GCHandle _self;
  private nint _owner;
  private nint _hwnd;
  private Page? _page;
  private Page? _leaving;
  private ExceptionDispatchInfo? _error;

  /// <summary>
  /// Whether this Windows offers <c>TaskDialogIndirect</c> (ComCtl32 version 6 is bound). The export is
  /// looked up in the <c>comctl32.dll</c> <c>LoadLibraryW</c> returns with the version 6 context pushed
  /// (<see cref="Win32CommonControls.Enter"/>): the calling thread's own context, a <c>LibraryImport</c> or
  /// <c>NativeLibrary.TryLoad</c> may give the unthemed version 5, which lacks it.
  /// </summary>
  internal static bool IsAvailable {
    get {
      if (_available is { } known)
        return known;

      var cookie = Win32CommonControls.Enter();
      try {
        var module = NativeMethods.LoadLibraryW("comctl32.dll");
        _taskDialogIndirect = module != 0 ? NativeMethods.GetProcAddress(module, "TaskDialogIndirect") : 0;
      } finally {
        Win32CommonControls.Leave(cookie);
      }
      _available = _taskDialogIndirect != 0;
      return _available.Value;
    }
  }

  private static bool? _available;

  /// <summary>Version 6's <c>TaskDialogIndirect</c>, once <see cref="IsAvailable"/> found it.</summary>
  private static nint _taskDialogIndirect;

  public int Show(TaskDialogContent content, IWindowPeer? owner, ITaskDialogEvents events) {
    _events = events;
    _owner = (owner as Win32ControlPeer)?.Handle ?? 0;
    _self = GCHandle.Alloc(this);
    try {
      _page = this.Build(content);
      int button;
      // void*: .NET Framework marshals no pointer to a structure that holds pointers itself.
      var show = (delegate* unmanaged[Stdcall]<void*, int*, int*, int*, int>)_taskDialogIndirect;
      // The dialog's own controls are created inside the call: version 6 stays pushed for all of it.
      var cookie = Win32CommonControls.Enter();
      int hr;
      try {
        hr = show(_page.Config, &button, null, null);
      } finally {
        Win32CommonControls.Leave(cookie);
      }
      _error?.Throw();
      Marshal.ThrowExceptionForHR(hr);
      return button;
    } finally {
      _leaving?.Dispose();
      _page?.Dispose();
      _leaving = _page = null;
      _hwnd = 0;
      _self.Free();
    }
  }

  public void Navigate(TaskDialogContent content) {
    if (_hwnd == 0)
      return;

    // The page shown so far stays readable until the dialog reports the new one.
    _leaving?.Dispose();
    _leaving = _page;
    _page = this.Build(content);
    NativeMethods.SendMessageW(_hwnd, NativeMethods.TDM_NAVIGATE_PAGE, 0, (nint)_page.Config);
  }

  public void ClickButton(int id) => this.Send(NativeMethods.TDM_CLICK_BUTTON, id, 0);

  public void ClickRadioButton(int id) => this.Send(NativeMethods.TDM_CLICK_RADIO_BUTTON, id, 0);

  public void ClickVerification(bool isChecked) => this.Send(NativeMethods.TDM_CLICK_VERIFICATION, isChecked ? 1 : 0, 0);

  public void SetButtonEnabled(int id, bool enabled) => this.Send(NativeMethods.TDM_ENABLE_BUTTON, id, enabled ? 1 : 0);

  public void SetButtonShield(int id, bool shield) => this.Send(NativeMethods.TDM_SET_BUTTON_ELEVATION_REQUIRED_STATE, id, shield ? 1 : 0);

  public void SetRadioButtonEnabled(int id, bool enabled) => this.Send(NativeMethods.TDM_ENABLE_RADIO_BUTTON, id, enabled ? 1 : 0);

  public void SetText(TaskDialogTextElement element, string text) {
    if (_hwnd == 0)
      return;

    if (element == TaskDialogTextElement.Caption) {
      NativeMethods.SetWindowTextW(_hwnd, text);
      return;
    }

    var target = element switch {
      TaskDialogTextElement.Heading => NativeMethods.TDE_MAIN_INSTRUCTION,
      TaskDialogTextElement.ExpandedInformation => NativeMethods.TDE_EXPANDED_INFORMATION,
      TaskDialogTextElement.Footnote => NativeMethods.TDE_FOOTER,
      _ => NativeMethods.TDE_CONTENT,
    };

    // TDM_SET_ELEMENT_TEXT copies the text and fits the dialog to it.
    fixed (char* chars = text)
      NativeMethods.SendMessageW(_hwnd, NativeMethods.TDM_SET_ELEMENT_TEXT, target, (nint)chars);
  }

  public void SetIcon(bool footnote, TaskDialogStandardIcon standardIcon, IImage? image) {
    if (_hwnd == 0 || _page is not { } page)
      return;

    // The dialog takes either handles or resource ids for an icon, decided when the page was built.
    nint icon;
    if (footnote ? page.HandleFooterIcon : page.HandleMainIcon) {
      icon = image is null ? 0 : CreateIcon(image);
      page.Own(icon);
    } else
      icon = image is null ? (nint)(ushort)standardIcon : 0;

    this.Send(NativeMethods.TDM_UPDATE_ICON, footnote ? NativeMethods.TDIE_ICON_FOOTER : NativeMethods.TDIE_ICON_MAIN, icon);
  }

  public void SetProgressBar(TaskDialogProgressBarState state, int minimum, int maximum, int value, int marqueeSpeed) {
    if (_hwnd == 0 || state == TaskDialogProgressBarState.None)
      return;

    var marquee = state is TaskDialogProgressBarState.Marquee or TaskDialogProgressBarState.MarqueePaused;
    this.Send(NativeMethods.TDM_SET_MARQUEE_PROGRESS_BAR, marquee ? 1 : 0, 0);
    if (marquee) {
      this.Send(NativeMethods.TDM_SET_PROGRESS_BAR_MARQUEE, state == TaskDialogProgressBarState.Marquee ? 1 : 0, marqueeSpeed);
      return;
    }

    this.Send(NativeMethods.TDM_SET_PROGRESS_BAR_RANGE, 0, (minimum & 0xFFFF) | ((maximum & 0xFFFF) << 16));
    this.Send(NativeMethods.TDM_SET_PROGRESS_BAR_POS, value, 0);
    this.Send(NativeMethods.TDM_SET_PROGRESS_BAR_STATE, state switch {
      TaskDialogProgressBarState.Paused => NativeMethods.PBST_PAUSED,
      TaskDialogProgressBarState.Error => NativeMethods.PBST_ERROR,
      _ => NativeMethods.PBST_NORMAL,
    }, 0);
  }

  private void Send(uint message, nint wParam, nint lParam) {
    if (_hwnd != 0)
      NativeMethods.SendMessageW(_hwnd, message, wParam, lParam);
  }

  /// <summary>What a page shows that <c>TASKDIALOGCONFIG</c> has no field for: disabled buttons, shields, the progress bar.</summary>
  private void ApplyInitialState(TaskDialogContent content) {
    foreach (var button in content.Buttons) {
      if (!button.Enabled)
        this.SetButtonEnabled(button.Id, false);
      if (button.Shield)
        this.SetButtonShield(button.Id, true);
    }

    foreach (var radio in content.RadioButtons)
      if (!radio.Enabled)
        this.SetRadioButtonEnabled(radio.Id, false);

    if (content.ProgressBarState is { } state)
      this.SetProgressBar(state, content.ProgressBarMinimum, content.ProgressBarMaximum, content.ProgressBarValue, content.ProgressBarMarqueeSpeed);
  }

  [UnmanagedCallersOnly]
  private static int Callback(nint hwnd, uint notification, nint wParam, nint lParam, nint data) {
    if (GCHandle.FromIntPtr(data).Target is not Win32TaskDialogPeer peer)
      return NativeMethods.S_OK;

    try {
      return peer.OnNotification(hwnd, notification, wParam, lParam);
    } catch (Exception e) {
      // An exception cannot cross the native frames: end the dialog and rethrow it from Show.
      peer._error ??= ExceptionDispatchInfo.Capture(e);
      NativeMethods.EndDialog(hwnd, (int)TaskDialogResult.Cancel);
      return NativeMethods.S_FALSE;
    }
  }

  private int OnNotification(nint hwnd, uint notification, nint wParam, nint lParam) {
    if (_events is not { } events || _error is not null)
      return NativeMethods.S_OK;

    switch (notification) {
      case NativeMethods.TDN_CREATED:
        _hwnd = hwnd;
        this.ApplyInitialState(_page!.Content);
        events.OnCreated();
        break;
      case NativeMethods.TDN_NAVIGATED:
        _leaving?.Dispose();
        _leaving = null;
        this.ApplyInitialState(_page!.Content);
        events.OnNavigated();
        break;
      case NativeMethods.TDN_BUTTON_CLICKED:
        return events.OnButtonClicked((int)wParam) ? NativeMethods.S_OK : NativeMethods.S_FALSE;
      case NativeMethods.TDN_HYPERLINK_CLICKED:
        events.OnHyperlinkClicked(new string((char*)lParam));
        break;
      case NativeMethods.TDN_DESTROYED:
        events.OnDestroyed();
        _hwnd = 0;
        break;
      case NativeMethods.TDN_RADIO_BUTTON_CLICKED:
        events.OnRadioButtonClicked((int)wParam);
        break;
      case NativeMethods.TDN_VERIFICATION_CLICKED:
        events.OnVerificationClicked(wParam != 0);
        break;
      case NativeMethods.TDN_HELP:
        events.OnHelp();
        break;
      case NativeMethods.TDN_EXPANDO_BUTTON_CLICKED:
        events.OnExpandoButtonClicked(wParam != 0);
        break;
    }

    return NativeMethods.S_OK;
  }

  /// <summary>Lays a page out in native memory as <c>TASKDIALOGCONFIG</c>.</summary>
  private Page Build(TaskDialogContent content) {
    var page = new Page(content);
    var config = page.Config;
    config->cbSize = (uint)sizeof(NativeMethods.TASKDIALOGCONFIG);
    config->hwndParent = _owner;
    config->pszWindowTitle = page.String(content.Caption);
    config->pszMainInstruction = page.String(content.Heading);
    config->pszContent = page.String(content.Text);
    config->pfCallback = (delegate* unmanaged[Stdcall]<nint, uint, nint, nint, nint, int>)CallbackPointer;
    config->lpCallbackData = GCHandle.ToIntPtr(_self);

    var flags = 0;
    if (content.IconImage is { } image) {
      config->mainIcon = page.Own(CreateIcon(image));
      flags |= NativeMethods.TDF_USE_HICON_MAIN;
      page.HandleMainIcon = true;
    } else
      config->mainIcon = (ushort)content.Icon;

    // Standard buttons are the dialog's common buttons, the others its own array; a standard result
    // the flags cannot express (none today) would be dropped.
    var custom = 0;
    foreach (var button in content.Buttons)
      if (button.StandardResult == 0)
        ++custom;
      else
        config->dwCommonButtons |= CommonButtonFlag(button.StandardResult);

    if (custom > 0) {
      var buttons = page.Array(custom);
      var i = 0;
      foreach (var button in content.Buttons) {
        if (button.StandardResult != 0)
          continue;

        if (button.IsCommandLink)
          flags |= NativeMethods.TDF_USE_COMMAND_LINKS;

        var text = button.IsCommandLink && !string.IsNullOrEmpty(button.Description) ? button.Text + "\n" + button.Description : button.Text;
        buttons[i++] = new() { nButtonID = button.Id, pszButtonText = page.String(text) };
      }

      config->cButtons = (uint)custom;
      config->pButtons = buttons;
    }

    config->nDefaultButton = content.DefaultButtonId;

    if (content.RadioButtons.Count > 0) {
      var radios = page.Array(content.RadioButtons.Count);
      for (var i = 0; i < content.RadioButtons.Count; ++i)
        radios[i] = new() { nButtonID = content.RadioButtons[i].Id, pszButtonText = page.String(content.RadioButtons[i].Text) };

      config->cRadioButtons = (uint)content.RadioButtons.Count;
      config->pRadioButtons = radios;
      config->nDefaultRadioButton = content.CheckedRadioButtonId;
      if (content.CheckedRadioButtonId == 0)
        flags |= NativeMethods.TDF_NO_DEFAULT_RADIO_BUTTON;
    }

    if (content.VerificationText is { } verification) {
      config->pszVerificationText = page.String(verification);
      if (content.VerificationChecked)
        flags |= NativeMethods.TDF_VERIFICATION_FLAG_CHECKED;
    }

    if (content.ExpandedInformation is { } information) {
      config->pszExpandedInformation = page.String(information);
      config->pszExpandedControlText = page.String(content.ExpandedButtonText);
      config->pszCollapsedControlText = page.String(content.CollapsedButtonText);
      if (content.Expanded)
        flags |= NativeMethods.TDF_EXPANDED_BY_DEFAULT;
      if (content.ExpandedAfterFootnote)
        flags |= NativeMethods.TDF_EXPAND_FOOTER_AREA;
    }

    if (content.Footnote is { } footnote) {
      config->pszFooter = page.String(footnote);
      if (content.FootnoteIconImage is { } footImage) {
        config->footerIcon = page.Own(CreateIcon(footImage));
        flags |= NativeMethods.TDF_USE_HICON_FOOTER;
        page.HandleFooterIcon = true;
      } else
        config->footerIcon = (ushort)content.FootnoteIcon;
    }

    if (content.ProgressBarState is { } state)
      flags |= state is TaskDialogProgressBarState.Marquee or TaskDialogProgressBarState.MarqueePaused
          ? NativeMethods.TDF_SHOW_MARQUEE_PROGRESS_BAR
          : NativeMethods.TDF_SHOW_PROGRESS_BAR;

    if (content.AllowCancel)
      flags |= NativeMethods.TDF_ALLOW_DIALOG_CANCELLATION;
    if (content.AllowMinimize)
      flags |= NativeMethods.TDF_CAN_BE_MINIMIZED;
    if (content.SizeToContent)
      flags |= NativeMethods.TDF_SIZE_TO_CONTENT;
    if (content.RightToLeftLayout)
      flags |= NativeMethods.TDF_RTL_LAYOUT;
    if (content.EnableLinks)
      flags |= NativeMethods.TDF_ENABLE_HYPERLINKS;
    if (content.CenterOwner && _owner != 0)
      flags |= NativeMethods.TDF_POSITION_RELATIVE_TO_WINDOW;

    config->dwFlags = flags;
    return page;
  }

  /// <summary>The common button flag of a standard result (<c>IDOK</c> … <c>IDCONTINUE</c>).</summary>
  internal static int CommonButtonFlag(int result) => result switch {
    1 => NativeMethods.TDCBF_OK_BUTTON,
    2 => NativeMethods.TDCBF_CANCEL_BUTTON,
    3 => NativeMethods.TDCBF_ABORT_BUTTON,
    4 => NativeMethods.TDCBF_RETRY_BUTTON,
    5 => NativeMethods.TDCBF_IGNORE_BUTTON,
    6 => NativeMethods.TDCBF_YES_BUTTON,
    7 => NativeMethods.TDCBF_NO_BUTTON,
    8 => NativeMethods.TDCBF_CLOSE_BUTTON,
    9 => NativeMethods.TDCBF_HELP_BUTTON,
    10 => NativeMethods.TDCBF_TRYAGAIN_BUTTON,
    11 => NativeMethods.TDCBF_CONTINUE_BUTTON,
    _ => 0,
  };

  /// <summary>An <c>HICON</c> of an image the core holds the pixels of; 0 for any other.</summary>
  private static nint CreateIcon(IImage image)
      => image is AnimatedImage { Width: > 0, Height: > 0 } decoded
          ? Win32NotifyIconPeer.CreateIcon(decoded.Width, decoded.Height, decoded.FramePixels(0))
          : 0;

  /// <summary>One page in native memory: the config, its strings and arrays, and the icons it made.</summary>
  private sealed partial class Page(TaskDialogContent content) : IDisposable {
    private readonly List<nint> _strings = [];
    private readonly List<nint> _arrays = [];
    private readonly List<nint> _icons = [];

    internal TaskDialogContent Content { get; } = content;

    internal NativeMethods.TASKDIALOGCONFIG* Config { get; } = (NativeMethods.TASKDIALOGCONFIG*)NativeMemory.AllocZeroed((nuint)sizeof(NativeMethods.TASKDIALOGCONFIG));

    internal bool HandleMainIcon { get; set; }

    internal bool HandleFooterIcon { get; set; }

    /// <summary>A NUL-terminated copy of <paramref name="text"/>, or null for an empty one.</summary>
    internal char* String(string? text) {
      if (string.IsNullOrEmpty(text))
        return null;

      var block = Marshal.StringToHGlobalUni(text);
      _strings.Add(block);
      return (char*)block;
    }

    internal NativeMethods.TASKDIALOG_BUTTON* Array(int count) {
      var block = (nint)NativeMemory.AllocZeroed((nuint)(count * sizeof(NativeMethods.TASKDIALOG_BUTTON)));
      _arrays.Add(block);
      return (NativeMethods.TASKDIALOG_BUTTON*)block;
    }

    internal nint Own(nint icon) {
      if (icon != 0)
        _icons.Add(icon);

      return icon;
    }

    public void Dispose() {
      foreach (var block in _strings)
        Marshal.FreeHGlobal(block);

      foreach (var block in _arrays)
        NativeMemory.Free((void*)block);

      foreach (var icon in _icons)
        NativeMethods.DestroyIcon(icon);

      _strings.Clear();
      _arrays.Clear();
      _icons.Clear();
      NativeMemory.Free(this.Config);
    }
  }
}
