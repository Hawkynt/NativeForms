using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>The effects a drag-and-drop operation may have, matching <c>System.Windows.Forms.DragDropEffects</c>.</summary>
[Flags]
public enum DragDropEffects {
  /// <summary>The target refuses the data.</summary>
  None = 0,

  /// <summary>The data is copied to the target.</summary>
  Copy = 1,

  /// <summary>The data is moved to the target.</summary>
  Move = 2,

  /// <summary>The target creates a link to the data.</summary>
  Link = 4,

  /// <summary>Every effect: <see cref="Copy"/>, <see cref="Move"/> and <see cref="Link"/>.</summary>
  All = Copy | Move | Link,

  /// <summary>
  /// The target is scrolling, or about to, to bring the drop point into view (OLE's <c>DROPEFFECT_SCROLL</c>); it
  /// combines with the effect of the drop. Passed to and from OLE on Win32; GTK and Cocoa have no scroll effect and
  /// leave it out.
  /// </summary>
  Scroll = unchecked((int)0x80000000),
}

/// <summary>
/// What a drop target implements, matching <c>System.Windows.Forms.IDropTarget</c>: every <see cref="Control"/> is one,
/// its methods raising <see cref="Control.DragEnter"/>, <see cref="Control.DragOver"/>, <see cref="Control.DragLeave"/>
/// and <see cref="Control.DragDrop"/>, so code that forwards a drag to another target calls them.
/// </summary>
public interface IDropTarget {
  /// <summary>The drag entered the target.</summary>
  void OnDragEnter(DragEventArgs e);

  /// <summary>The drag moved over the target.</summary>
  void OnDragOver(DragEventArgs e);

  /// <summary>The drag left the target.</summary>
  void OnDragLeave(EventArgs e);

  /// <summary>The data was dropped on the target.</summary>
  void OnDragDrop(DragEventArgs e);
}

/// <summary>
/// The image the drop description of a drag shows next to the pointer, matching
/// <c>System.Windows.Forms.DropImageType</c>; the values are those of the Windows shell's <c>DROPIMAGETYPE</c>.
/// A drop target sets it with <see cref="DragEventArgs.DropImageType"/>.
/// </summary>
public enum DropImageType {
  /// <summary>No drop description: the drag shows the platform's own feedback.</summary>
  Invalid = -1,

  /// <summary>A red "no" sign: the drop is refused.</summary>
  None = 0,

  /// <summary>A plus sign: the data is copied.</summary>
  Copy = 1,

  /// <summary>A move arrow: the data is moved.</summary>
  Move = 2,

  /// <summary>A link arrow: a link to the data is created.</summary>
  Link = 4,

  /// <summary>A tag icon: the drop changes a label or a property.</summary>
  Label = 6,

  /// <summary>A yellow warning sign: the drop has an effect the user may not expect.</summary>
  Warning = 7,

  /// <summary>The description's text without an icon.</summary>
  NoImage = 8,
}

/// <summary>
/// Describes a drag over a potential drop target. A handler inspects <see cref="Data"/> and answers
/// by setting <see cref="Effect"/> — leaving it <see cref="DragDropEffects.None"/> refuses the drop — and may
/// describe the drop with <see cref="DropImageType"/>, <see cref="Message"/> and <see cref="MessageReplacementToken"/>.
/// </summary>
public sealed class DragEventArgs : EventArgs {
  /// <summary>Describes a drag of <paramref name="data"/> at the screen point (<paramref name="x"/>, <paramref name="y"/>).</summary>
  public DragEventArgs(object data, DragDropEffects allowedEffect, int x, int y)
      : this(data, 0, x, y, allowedEffect, DragDropEffects.None, DropDescription.None) { }

  /// <summary>Describes a drag as Windows Forms' six-argument constructor does, without a drop description.</summary>
  public DragEventArgs(IDataObject? data, int keyState, int x, int y, DragDropEffects allowedEffect, DragDropEffects effect)
      : this(data ?? new DataObject(), keyState, x, y, allowedEffect, effect, DropDescription.None) { }

  /// <summary>Describes a drag as Windows Forms' nine-argument constructor does, with a drop description.</summary>
  public DragEventArgs(
      IDataObject? data,
      int keyState,
      int x,
      int y,
      DragDropEffects allowedEffect,
      DragDropEffects effect,
      DropImageType dropImageType,
      string? message,
      string? messageReplacementToken)
      : this(data ?? new DataObject(), keyState, x, y, allowedEffect, effect, new DropDescription(dropImageType, message, messageReplacementToken)) { }

  internal DragEventArgs(object data, int keyState, int x, int y, DragDropEffects allowedEffect, DragDropEffects effect, DropDescription description) {
    ArgumentNullException.ThrowIfNull(data);
    this.Data = data;
    this.KeyState = keyState;
    this.X = x;
    this.Y = y;
    this.AllowedEffect = allowedEffect;
    this.Effect = effect;
    this.DropImageType = description.Type;
    this.Message = description.Message;
    this.MessageReplacementToken = description.Insert;
  }

  /// <summary>The payload the drag source handed to <see cref="Control.DoDragDrop(object, DragDropEffects)"/>, or a payload translated by a native backend.</summary>
  public object Data { get; }

  /// <summary>
  /// The buttons and keys held, as Windows Forms combines them: 1 left button, 2 right button, 4 Shift,
  /// 8 Ctrl, 16 middle button, 32 Alt.
  /// </summary>
  public int KeyState { get; }

  /// <summary>The effects the drag source permits.</summary>
  public DragDropEffects AllowedEffect { get; }

  /// <summary>
  /// The target's answer: which effect the drop would have here. Effects outside
  /// <see cref="AllowedEffect"/> are ignored.
  /// </summary>
  public DragDropEffects Effect { get; set; }

  /// <summary>The pointer's x-coordinate in screen space.</summary>
  public int X { get; }

  /// <summary>The pointer's y-coordinate in screen space.</summary>
  public int Y { get; }

  /// <summary>
  /// The icon of the drop description the drag shows under the pointer; <see cref="DropImageType.Invalid"/> (the
  /// default) shows none. A description a target sets stays for the rest of its hover, so the next
  /// <see cref="Control.DragOver"/> and the <see cref="Control.DragDrop"/> start with it; leaving the target clears it.
  /// Where the platform draws drop descriptions (Windows' shell drag image) the drag shows it; see docs/backends.md.
  /// </summary>
  public DropImageType DropImageType { get; set; }

  /// <summary>The text of the drop description; <c>%1</c> stands for <see cref="MessageReplacementToken"/>, shown emphasized.</summary>
  public string? Message { get; set; }

  /// <summary>The text that replaces <c>%1</c> in <see cref="Message"/>, such as the name of the folder the data drops into.</summary>
  public string? MessageReplacementToken { get; set; }

  /// <summary>The drop description the handler left, for the next event of the hover.</summary>
  internal DropDescription Description => new(this.DropImageType, this.Message, this.MessageReplacementToken);
}

/// <summary>
/// A drop description (<see cref="DragEventArgs.DropImageType"/>, <see cref="DragEventArgs.Message"/>,
/// <see cref="DragEventArgs.MessageReplacementToken"/>) kept between the events of one target's hover, as Windows Forms
/// keeps its last arguments.
/// </summary>
internal readonly record struct DropDescription(DropImageType Type, string? Message, string? Insert) {
  /// <summary>No description: what a hover starts with, and what leaving a target goes back to.</summary>
  internal static DropDescription None => new(DropImageType.Invalid, string.Empty, string.Empty);

  /// <summary>Whether a target set a description (an image type above <see cref="DropImageType.Invalid"/>).</summary>
  internal bool IsSet => this.Type > DropImageType.Invalid;

  /// <summary>What a handler leaves: its description where it set one, else <paramref name="kept"/>, as Windows Forms only takes a valid one.</summary>
  internal static DropDescription After(DragEventArgs e, DropDescription kept) => e.Description is { IsSet: true } set ? set : kept;
}

/// <summary>How a drag goes on, matching <c>System.Windows.Forms.DragAction</c>.</summary>
public enum DragAction {
  /// <summary>The drag goes on.</summary>
  Continue = 0,

  /// <summary>The drag ends with a drop on the target under the pointer.</summary>
  Drop = 1,

  /// <summary>The drag ends without a drop.</summary>
  Cancel = 2,
}

/// <summary>
/// Describes the feedback a drag source may give, matching <c>System.Windows.Forms.GiveFeedbackEventArgs</c>:
/// the effect the target under the pointer would have, whether the platform's own drag cursors show it, and the image
/// that follows the pointer once the drag leaves the application (#764).
/// </summary>
public sealed class GiveFeedbackEventArgs : EventArgs {
  /// <summary>Feedback for <paramref name="effect"/> without a drag image.</summary>
  public GiveFeedbackEventArgs(DragDropEffects effect, bool useDefaultCursors) : this(effect, useDefaultCursors, null, Point.Empty, false) { }

  /// <summary>Feedback for <paramref name="effect"/> with the drag image <paramref name="dragImage"/>, as Windows Forms' five-argument constructor.</summary>
  public GiveFeedbackEventArgs(DragDropEffects effect, bool useDefaultCursors, IImage? dragImage, Point cursorOffset, bool useDefaultDragImage) {
    this.Effect = effect;
    this.UseDefaultCursors = useDefaultCursors;
    this.DragImage = dragImage;
    this.CursorOffset = cursorOffset;
    this.UseDefaultDragImage = useDefaultDragImage;
  }

  /// <summary>The effect a drop here would have; <see cref="DragDropEffects.None"/> where nothing accepts the data.</summary>
  public DragDropEffects Effect { get; }

  /// <summary>Whether the platform's drag cursors show <see cref="Effect"/>; a source drawing its own feedback clears it.</summary>
  public bool UseDefaultCursors { get; set; }

  /// <summary>
  /// The image that follows the pointer, or <see langword="null"/> for the platform's own. A handler may change it; the
  /// drag carries the change on. The platform shows it once the drag is handed to the operating system (see
  /// <see cref="Control.DoDragDrop(object, DragDropEffects, IImage, Point, bool)"/>).
  /// </summary>
  public IImage? DragImage { get; set; }

  /// <summary>Where the pointer sits in <see cref="DragImage"/>, from its top-left corner.</summary>
  public Point CursorOffset { get; set; }

  /// <summary>Whether Windows draws the image in its default drag-image frame (a layered 96 × 96 window); other platforms ignore it.</summary>
  public bool UseDefaultDragImage { get; set; }

  /// <summary>The drag image this feedback leaves for the rest of the drag.</summary>
  internal DragImage Image => new(this.DragImage, this.CursorOffset, this.UseDefaultDragImage);
}

/// <summary>
/// The image a drag shows next to the pointer (<see cref="GiveFeedbackEventArgs.DragImage"/>), where the pointer sits in
/// it, and whether Windows frames it as its default drag image. Backends read it when they start an operating-system drag.
/// </summary>
internal readonly record struct DragImage(IImage? Image, Point CursorOffset, bool UseDefault) {
  /// <summary>No image of the source's own: the platform's.</summary>
  internal static DragImage None => default;
}

/// <summary>
/// Asks the source of a drag whether to go on, matching <c>System.Windows.Forms.QueryContinueDragEventArgs</c>.
/// </summary>
public sealed class QueryContinueDragEventArgs(int keyState, bool escapePressed, DragAction action) : EventArgs {
  /// <summary>
  /// The buttons and keys held, as Windows Forms combines them: 1 left button, 2 right button, 4 Shift,
  /// 8 Ctrl, 16 middle button, 32 Alt.
  /// </summary>
  public int KeyState { get; } = keyState;

  /// <summary>Whether Escape was pressed.</summary>
  public bool EscapePressed { get; } = escapePressed;

  /// <summary>What happens next: proposed by the toolkit, and changeable by the handler.</summary>
  public DragAction Action { get; set; } = action;
}

/// <summary>
/// The toolkit's drag-and-drop routing engine (PRD §8). In-process drags are driven by the source's
/// mouse stream; operating-system-originated drops are translated by a platform backend and forwarded
/// through <see cref="Backends.ExternalDropBridge"/>. Both routes share the same hit-testing and
/// <see cref="Control.AllowDrop"/> semantics. A file list leaving the source's window is handed over
/// to the operating system through <see cref="Backends.IFileDragSourcePeer"/>, and a
/// <c>VirtualFile[]</c> through <see cref="Backends.IVirtualFileDragSourcePeer"/> — or, on a peer that
/// can only drag paths, written into a temporary folder and handed over as a file list.
/// </summary>
internal static class DragDropSession {
  /// <summary>The control that started the active drag, or <see langword="null"/> when idle.</summary>
  internal static Control? Source { get; private set; }

  private static object? _data;
  private static DragDropEffects _allowed;
  private static Control? _target;
  private static DragDropEffects _effect;
  private static Action<DragDropEffects>? _completed;

  /// <summary>The drop description the current target left, carried into its next event.</summary>
  private static DropDescription _description = DropDescription.None;

  /// <summary>The drag image the source gave, carried through every <see cref="Control.GiveFeedback"/> of the drag.</summary>
  private static DragImage _image;

  /// <summary>The buttons the last pointer event of the drag reported held, for the key state of a key.</summary>
  private static MouseButtons _buttons;

  /// <summary>Where the last pointer event of the drag was, on screen: where a drop a key asks for lands.</summary>
  private static Point _screen;

  /// <summary>The native drag a file list may be handed to when the pointer leaves the window, or <see langword="null"/>.</summary>
  private static Backends.IFileDragSourcePeer? _handover;
  private static string[]? _paths;

  /// <summary>The native drag virtual files may be handed to when the pointer leaves the window, or <see langword="null"/>.</summary>
  private static Backends.IVirtualFileDragSourcePeer? _virtualHandover;

  /// <summary>The virtual files of the drag, for either handover.</summary>
  private static VirtualFile[]? _files;

  /// <summary>
  /// Starts a drag; any drag still in flight is abandoned first (its target gets a leave). A file list
  /// on a peer that can drag files natively is armed for the handover in <see cref="RouteMouseMove"/>,
  /// and so are virtual files on a peer that can drag either them or paths.
  /// </summary>
  internal static void Begin(Control source, object data, DragDropEffects allowedEffects, Action<DragDropEffects>? completed)
      => Begin(source, data, allowedEffects, completed, DragImage.None);

  /// <summary>Starts a drag as <see cref="Begin(Control, object, DragDropEffects, Action{DragDropEffects}?)"/> does, with <paramref name="image"/> as its drag image.</summary>
  internal static void Begin(Control source, object data, DragDropEffects allowedEffects, Action<DragDropEffects>? completed, DragImage image) {
    Abandon();
    Source = source;
    _image = image;
    _data = data;
    _allowed = allowedEffects;
    _target = null;
    _effect = DragDropEffects.None;
    _completed = completed;
    if ((allowedEffects & DragDropEffects.All) == DragDropEffects.None)
      return;

    if (TryGetVirtualFiles(data, out var files)) {
      if (source.Peer is Backends.IVirtualFileDragSourcePeer virtualHandover)
        _virtualHandover = virtualHandover;
      else if (source.Peer is Backends.IFileDragSourcePeer pathHandover)
        _handover = pathHandover;
      else
        return;

      _files = files;
    } else if (source.Peer is Backends.IFileDragSourcePeer handover && TryGetFileList(data, out var paths)) {
      _handover = handover;
      _paths = paths;
    }
  }

  /// <summary>
  /// Routes a pointer move from the drag source: hit-tests the tree under the screen point and
  /// raises enter/over/leave on the drop target it finds. Returns whether the move belonged to
  /// (and was consumed by) an active drag.
  /// </summary>
  internal static bool RouteMouseMove(Control sender, MouseEventArgs e) {
    if (Source is not { } source || !ReferenceEquals(sender, source))
      return false;

    var screen = source.PointToScreen(e.Location);
    _buttons = e.Button;
    _screen = screen;
    var keyState = KeyStateOf(e.Button, e.Modifiers);
    switch (Query(source, keyState, false, DragAction.Continue)) {
      case DragAction.Cancel:
        Abandon();
        return true;

      case DragAction.Drop:
        Finish(screen, keyState);
        return true;
    }

    var root = RootOf(source);
    if ((_handover is not null || _virtualHandover is not null) && !ScreenRectangleOf(root).Contains(screen)) {
      HandOver(source);
      return true;
    }

    var target = FindDropTarget(root, screen);
    if (!ReferenceEquals(target, _target)) {
      _target?.RaiseDragLeave();
      _target = target;
      _effect = DragDropEffects.None;
      _description = DropDescription.None;
      if (target is not null) {
        var args = new DragEventArgs(_data!, keyState, screen.X, screen.Y, _allowed, DragDropEffects.None, DropDescription.None);
        target.RaiseDragEnter(args);
        _effect = args.Effect & _allowed;
        _description = DropDescription.After(args, _description);
      }
    } else if (target is not null) {
      var args = new DragEventArgs(_data!, keyState, screen.X, screen.Y, _allowed, _effect, _description);
      target.RaiseDragOver(args);
      _effect = args.Effect & _allowed;
      _description = DropDescription.After(args, _description);
    }

    // Abandoned by a handler above (a target that started a drag of its own) leaves nothing to report.
    if (ReferenceEquals(Source, source)) {
      var feedback = Feedback(_effect, _image);
      source.RaiseGiveFeedback(feedback);
      if (ReferenceEquals(Source, source))
        _image = feedback.Image;
    }

    return true;
  }

  /// <summary>
  /// Routes a key the drag source receives while its drag is in flight: the source is asked whether to go
  /// on (<see cref="Control.QueryContinueDrag"/>), Escape proposing to cancel. Returns whether the key
  /// belonged to an active drag; the drag consumes it, as the platform's drag loop does.
  /// </summary>
  internal static bool RouteKey(Control sender, KeyEventArgs e, bool down) {
    if (Source is not { } source || !ReferenceEquals(sender, source))
      return false;

    var escape = down && e.KeyCode == Keys.Escape;
    var keyState = KeyStateOf(_buttons, e.Modifiers);
    switch (Query(source, keyState, escape, escape ? DragAction.Cancel : DragAction.Continue)) {
      case DragAction.Cancel:
        Abandon();
        break;

      case DragAction.Drop:
        Finish(_screen, keyState);
        break;
    }

    e.Handled = true;
    return true;
  }

  /// <summary>
  /// Routes the button release that ends the drag: drops onto the current target when it accepted
  /// an effect, otherwise just leaves it. Returns whether the release belonged to an active drag.
  /// </summary>
  internal static bool RouteMouseUp(Control sender, MouseEventArgs e) {
    if (Source is not { } source || !ReferenceEquals(sender, source))
      return false;

    // The release proposes the drop; a handler may cancel it, or keep the drag going without the button.
    _buttons = MouseButtons.None;
    var keyState = KeyStateOf(MouseButtons.None, e.Modifiers);
    switch (Query(source, keyState, false, DragAction.Drop)) {
      case DragAction.Cancel:
        Abandon();
        return true;

      case DragAction.Continue:
        return true;
    }

    Finish(source.PointToScreen(e.Location), keyState);
    return true;
  }

  /// <summary>Ends the drag in flight at <paramref name="screen"/>: a drop on the target that accepted an effect, otherwise a leave.</summary>
  private static void Finish(Point screen, int keyState) {
    var data = _data!;
    var allowed = _allowed;
    var target = _target;
    var effect = _effect;
    var description = _description;
    var completed = _completed;
    Reset(); // idle again before handlers run, so a handler may start the next drag

    if (target is null)
      effect = DragDropEffects.None;
    else if (effect == DragDropEffects.None)
      target.RaiseDragLeave();
    else
      target.RaiseDragDrop(new DragEventArgs(data, keyState, screen.X, screen.Y, allowed, effect, description));

    completed?.Invoke(effect);
  }

  /// <summary>Asks <paramref name="source"/> how its drag goes on, <paramref name="proposed"/> being the default.</summary>
  private static DragAction Query(Control source, int keyState, bool escapePressed, DragAction proposed) {
    var e = new QueryContinueDragEventArgs(keyState, escapePressed, proposed);
    source.RaiseQueryContinueDrag(e);
    return e.Action;
  }

  /// <summary>The Windows Forms key state of buttons and the modifier keys of <see cref="Control.ModifierKeys"/>.</summary>
  internal static int KeyStateOf(MouseButtons buttons, Keys modifiers)
      => KeyStateOf(buttons, ((modifiers & Keys.Shift) != 0 ? KeyModifiers.Shift : 0)
          | ((modifiers & Keys.Control) != 0 ? KeyModifiers.Control : 0)
          | ((modifiers & Keys.Alt) != 0 ? KeyModifiers.Alt : 0));

  /// <summary>The Windows Forms key state (<see cref="QueryContinueDragEventArgs.KeyState"/>) of buttons and modifiers.</summary>
  internal static int KeyStateOf(MouseButtons buttons, KeyModifiers modifiers) {
    var state = 0;
    if ((buttons & MouseButtons.Left) != 0)
      state |= 1;
    if ((buttons & MouseButtons.Right) != 0)
      state |= 2;
    if ((modifiers & KeyModifiers.Shift) != 0)
      state |= 4;
    if ((modifiers & KeyModifiers.Control) != 0)
      state |= 8;
    if ((buttons & MouseButtons.Middle) != 0)
      state |= 16;
    if ((modifiers & KeyModifiers.Alt) != 0)
      state |= 32;

    return state;
  }

  /// <summary>
  /// The source of a drag the operating system is running after a handover, or <see langword="null"/>. Its
  /// platform calls <see cref="QueryNativeDrag"/> and <see cref="GiveNativeFeedback"/> while it runs.
  /// </summary>
  internal static Control? NativeSource { get; private set; }

  /// <summary>Whether <see cref="NativeSource"/> listens to <see cref="Control.QueryContinueDrag"/> or <see cref="Control.GiveFeedback"/>.</summary>
  internal static bool NativeSourceListens => NativeSource?.ListensToDragFeedback == true;

  /// <summary>
  /// The platform drag of a handover asks whether to go on (OLE's <c>IDropSource::QueryContinueDrag</c>):
  /// <see cref="Control.QueryContinueDrag"/> on the source decides, <paramref name="proposed"/> being the
  /// platform's default. Without a source the default stands.
  /// </summary>
  internal static DragAction QueryNativeDrag(int keyState, bool escapePressed, DragAction proposed)
      => NativeSource is { } source ? Query(source, keyState, escapePressed, proposed) : proposed;

  /// <summary>
  /// The platform drag of a handover reports the effect under the pointer (OLE's <c>IDropSource::GiveFeedback</c>,
  /// GDK's <c>action-changed</c>): <see cref="Control.GiveFeedback"/> on the source runs, and the answer is
  /// whether the platform's own drag cursors show it.
  /// </summary>
  internal static bool GiveNativeFeedback(DragDropEffects effect) {
    if (NativeSource is not { } source)
      return true;

    var e = Feedback(effect & DragDropEffects.All, NativeImage);
    source.RaiseGiveFeedback(e);
    if (ReferenceEquals(NativeSource, source))
      NativeImage = e.Image;
    return e.UseDefaultCursors;
  }

  /// <summary>
  /// The drag image of the drag the operating system runs after a handover (<see cref="NativeSource"/>'s): what the
  /// source gave, as its last <see cref="Control.GiveFeedback"/> left it. A backend shows it when the drag starts and
  /// may follow a change after each <see cref="GiveNativeFeedback"/>.
  /// </summary>
  internal static DragImage NativeImage { get; private set; }

  /// <summary>
  /// The feedback arguments of a drag with <paramref name="image"/>: Windows Forms turns the platform's cursors off
  /// while the source gives a drag image of its own, and a handler may turn them back on.
  /// </summary>
  private static GiveFeedbackEventArgs Feedback(DragDropEffects effect, DragImage image)
      => new(effect, image.Image is null, image.Image, image.CursorOffset, image.UseDefault);

  /// <summary>
  /// Hands the drag of a file list or of virtual files to the operating system as the pointer leaves
  /// the window: the in-process target is left, the session goes idle, and the source's peer runs the
  /// native drag, which reports the final effect to the caller of
  /// <see cref="Control.DoDragDrop(object, DragDropEffects, Action{DragDropEffects})"/>. Virtual files
  /// on a peer that can only drag paths are written into a temporary folder first. A peer that
  /// declines — or content that cannot be written — gets the session back unchanged, and is not asked
  /// again for this drag.
  /// </summary>
  private static void HandOver(Control source) {
    _target?.RaiseDragLeave();
    _target = null;
    _effect = DragDropEffects.None;
    _description = DropDescription.None;

    var data = _data!;
    var allowed = _allowed;
    var completed = _completed;
    var handover = _handover;
    var virtualHandover = _virtualHandover;
    var paths = _paths;
    var files = _files;
    var native = allowed & DragDropEffects.All;
    var image = _image;
    void Complete(DragDropEffects effect) {
      if (ReferenceEquals(NativeSource, source)) {
        NativeSource = null;
        NativeImage = DragImage.None;
      }

      completed?.Invoke(effect & native);
    }

    // Idle before the platform runs: a modal drag (Win32) completes inside this call, and its
    // completion handler may start the next drag.
    Reset();
    var outerNative = NativeSource;
    var outerImage = NativeImage;
    NativeSource = source;
    NativeImage = image;
    var started = virtualHandover is not null
        ? virtualHandover.TryBeginVirtualFileDrag(files!, native, Complete)
        : (paths ?? TryMaterialize(files!)) is { } list && handover!.TryBeginFileDrag(list, native, Complete);
    if (started) {
      // The platform consumes the button release, so the press this control saw never ends.
      (source as OwnerDrawnControl)?.ForgetMousePress();
      return;
    }

    NativeSource = outerNative;
    NativeImage = outerImage;
    Source = source;
    _image = image;
    _data = data;
    _allowed = allowed;
    _completed = completed;
  }

  /// <summary>
  /// Writes virtual files into a temporary folder for a peer that can only drag paths; <see langword="null"/>
  /// when their content cannot be produced, which keeps the drag in process rather than unwinding an
  /// application exception into the platform's pointer callback.
  /// </summary>
  private static string[]? TryMaterialize(VirtualFile[] files) {
    try {
      return VirtualFileWriter.Materialize(files);
    } catch (Exception) {
      return null;
    }
  }

  /// <summary>
  /// Routes one final drop delivered by an operating-system backend. Native file-drop protocols do
  /// not all expose the same hover lifecycle (the Win32 shell path, for example, only delivers the
  /// final <c>WM_DROPFILES</c>), so this intentionally synthesizes only the common contract:
  /// <see cref="Control.DragEnter"/> decides whether the target accepts the payload, a rejection is
  /// paired with <see cref="Control.DragLeave"/>, and an accepted payload raises
  /// <see cref="Control.DragDrop"/>. A protocol that reports the whole hover (OLE's
  /// <c>IDropTarget</c>) uses <see cref="ExternalDragOver"/> and its siblings instead.
  /// </summary>
  internal static DragDropEffects RouteExternalDrop(
      Control root,
      object data,
      DragDropEffects allowedEffects,
      Point screenLocation,
      int keyState = 0) {
    var target = FindDropTarget(root, screenLocation);
    if (target is null)
      return DragDropEffects.None;

    var enter = new DragEventArgs(data, keyState, screenLocation.X, screenLocation.Y, allowedEffects, DragDropEffects.None, DropDescription.None);
    target.RaiseDragEnter(enter);
    var effect = enter.Effect & allowedEffects;
    if (effect == DragDropEffects.None) {
      target.RaiseDragLeave();
      return DragDropEffects.None;
    }

    target.RaiseDragDrop(new DragEventArgs(data, keyState, screenLocation.X, screenLocation.Y, allowedEffects, effect,
        DropDescription.After(enter, DropDescription.None)));
    return effect;
  }

  /// <summary>One operating-system drag hovering over a window: its payload and the target it is over.</summary>
  internal sealed class ExternalDrag {
    internal object? Data;
    internal Control? Target;
    internal DragDropEffects Effect;

    /// <summary>The drop description <see cref="Target"/> left, carried into its next event and read by the backend.</summary>
    internal DropDescription Description = DropDescription.None;
  }

  /// <summary>
  /// An operating-system drag entered the window: any stale hover is left, and the target under the
  /// pointer gets <see cref="Control.DragEnter"/>. Returns the effect it accepted.
  /// </summary>
  internal static DragDropEffects ExternalDragEnter(Control root, ExternalDrag drag, object data, DragDropEffects allowedEffects, Point screen, int keyState = 0) {
    ExternalDragLeave(drag);
    drag.Data = data;
    return ExternalDragOver(root, drag, allowedEffects, screen, keyState);
  }

  /// <summary>
  /// An operating-system drag moved within the window: the same enter/over/leave sequence an
  /// in-process drag raises in <see cref="RouteMouseMove"/>. Returns the effect of the target now under
  /// the pointer.
  /// </summary>
  internal static DragDropEffects ExternalDragOver(Control root, ExternalDrag drag, DragDropEffects allowedEffects, Point screen, int keyState = 0) {
    if (drag.Data is not { } data)
      return DragDropEffects.None;

    var target = FindDropTarget(root, screen);
    if (!ReferenceEquals(target, drag.Target)) {
      drag.Target?.RaiseDragLeave();
      drag.Target = target;
      drag.Effect = DragDropEffects.None;
      drag.Description = DropDescription.None;
      if (target is not null) {
        var args = new DragEventArgs(data, keyState, screen.X, screen.Y, allowedEffects, DragDropEffects.None, DropDescription.None);
        target.RaiseDragEnter(args);
        drag.Effect = args.Effect & allowedEffects;
        drag.Description = DropDescription.After(args, drag.Description);
      }
    } else if (target is not null) {
      var args = new DragEventArgs(data, keyState, screen.X, screen.Y, allowedEffects, drag.Effect, drag.Description);
      target.RaiseDragOver(args);
      drag.Effect = args.Effect & allowedEffects;
      drag.Description = DropDescription.After(args, drag.Description);
    }

    return drag.Effect;
  }

  /// <summary>An operating-system drag left the window or was cancelled: its target gets a leave.</summary>
  internal static void ExternalDragLeave(ExternalDrag drag) {
    var target = drag.Target;
    drag.Data = null;
    drag.Target = null;
    drag.Effect = DragDropEffects.None;
    drag.Description = DropDescription.None;
    target?.RaiseDragLeave();
  }

  /// <summary>
  /// An operating-system drag was released over the window: the target that accepted an effect gets
  /// <see cref="Control.DragDrop"/>, one that refused gets a leave, and the hover ends either way.
  /// Returns the effect of the drop.
  /// </summary>
  internal static DragDropEffects ExternalDrop(Control root, ExternalDrag drag, DragDropEffects allowedEffects, Point screen, int keyState = 0) {
    if (drag.Data is not { } data)
      return DragDropEffects.None;

    if (!ReferenceEquals(FindDropTarget(root, screen), drag.Target))
      ExternalDragOver(root, drag, allowedEffects, screen, keyState);

    var target = drag.Target;
    var effect = drag.Effect & allowedEffects;
    var description = drag.Description;
    drag.Data = null;
    drag.Target = null;
    drag.Effect = DragDropEffects.None;
    drag.Description = DropDescription.None;
    if (target is null)
      return DragDropEffects.None;

    if (effect == DragDropEffects.None) {
      target.RaiseDragLeave();
      return DragDropEffects.None;
    }

    target.RaiseDragDrop(new DragEventArgs(data, keyState, screen.X, screen.Y, allowedEffects, effect, description));
    return effect;
  }

  /// <summary>
  /// Ends any in-process drag still in flight without dropping: its current target gets a leave and the
  /// source's mouse stream is its own again. Idle sessions are left untouched.
  /// </summary>
  private static void Abandon() {
    if (Source is null)
      return;

    var target = _target;
    var completed = _completed;
    Reset();
    target?.RaiseDragLeave();
    completed?.Invoke(DragDropEffects.None);
  }

  /// <summary>
  /// Whether <paramref name="data"/> is a file list an operating-system drag can carry: a non-empty
  /// <c>string[]</c> whose every entry is a fully qualified path naming an existing file or directory.
  /// A string array is an ordinary in-process payload too, so anything short of that is not an error —
  /// it just stays in process.
  /// </summary>
  internal static bool TryGetFileList(object data, out string[] paths) {
    paths = [];
    if (data is not string[] { Length: > 0 } candidates)
      return false;

    foreach (var path in candidates)
      if (string.IsNullOrEmpty(path)
          || !Path.IsPathFullyQualified(path)
          || !(File.Exists(path) || Directory.Exists(path)))
        return false;

    paths = candidates;
    return true;
  }

  /// <summary>Whether <paramref name="data"/> is a non-empty <c>VirtualFile[]</c> without null entries.</summary>
  internal static bool TryGetVirtualFiles(object data, out VirtualFile[] files) {
    files = [];
    if (data is not VirtualFile[] { Length: > 0 } candidates)
      return false;

    foreach (var file in candidates)
      if (file is null)
        return false;

    files = candidates;
    return true;
  }

  /// <summary>Returns the session to idle without raising anything.</summary>
  private static void Reset() {
    Source = null;
    _data = null;
    _target = null;
    _effect = DragDropEffects.None;
    _description = DropDescription.None;
    _completed = null;
    _buttons = MouseButtons.None;
    _screen = Point.Empty;
    _handover = null;
    _paths = null;
    _virtualHandover = null;
    _files = null;
    _image = DragImage.None;
  }

  /// <summary>Where <paramref name="control"/> sits on screen — for the root, the window a handover leaves.</summary>
  private static Rectangle ScreenRectangleOf(Control control)
      => new(control.PointToScreen(Point.Empty), control.Bounds.Size);

  /// <summary>The top of <paramref name="control"/>'s parent chain — the window the drag stays within.</summary>
  private static Control RootOf(Control control) {
    while (control.Parent is { } parent)
      control = parent;

    return control;
  }

  /// <summary>
  /// The deepest visible, enabled, realized control under <paramref name="screen"/> that opted in
  /// via <see cref="Control.AllowDrop"/>. Later siblings win, mirroring z-order; the drag source
  /// itself is a legal target.
  /// </summary>
  private static Control? FindDropTarget(Control node, Point screen) {
    if (node.ChildrenOrNull is { } children)
      for (var i = children.Count - 1; i >= 0; --i)
        if (FindDropTarget(children[i], screen) is { } hit)
          return hit;

    if (!node.AcceptsDrops || !node.Visible || !node.Enabled || node.Peer is null)
      return null;

    var origin = node.PointToScreen(Point.Empty);
    return new Rectangle(origin, node.Bounds.Size).Contains(screen) ? node : null;
  }
}
