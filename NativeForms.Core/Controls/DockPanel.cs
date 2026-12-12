using System.Collections.Generic;
using System.Drawing;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>
/// A Visual-Studio-style docking manager (§7.2): a container that hosts movable <see cref="DockContent"/>
/// panes around a central document tab well. It owns the layout tree — nested splitter regions whose
/// leaves are tab groups — and paints every caption bar, tab strip, splitter and auto-hide edge strip
/// itself in the native theme, so the whole arrangement is drawn and hit-tested in one place. Panes can
/// be docked to an edge, tabbed together, split apart with draggable splitters, torn off into floating
/// windows, or collapsed to auto-hide strips that fly out on hover; dragging a caption raises docking
/// overlay guides with a translucent landing preview. The arrangement round-trips through
/// <see cref="SaveLayout"/>/<see cref="LoadLayout(string,System.Func{string,DockContent})"/>.
/// </summary>
/// <remarks>
/// Only the panes actually on screen (docked or in the document well) live in the layout tree; floating,
/// auto-hidden and hidden panes live in side lists, so hidden panes cost nothing and the paint path
/// never measures or allocates in steady state. The drag overlay is a child surface created only while a
/// drag is in flight and torn down on drop, so it allocates nothing at rest.
/// </remarks>
public partial class DockPanel : OwnerDrawnControl {
  internal const int SplitterThickness = 5;
  private const int _MinRegion = 60;
  private const double _EdgeFraction = 0.25;

  private DockNode? _root;
  private DockTabGroupNode? _documentGroup;
  private readonly DockTabGroupNode?[] _edgeGroups = new DockTabGroupNode?[4];

  private List<DockContent>? _contents;
  private List<DockContent>? _autoHide;
  private List<DockFloatWindow>? _floatWindows;

  private DockContent? _active;
  private DockContent? _flyout;

  /// <summary>Creates an empty docking manager.</summary>
  public DockPanel() { }

  /// <summary>The icons <see cref="DockContent.ImageIndex"/> indexes into, or <see langword="null"/>.</summary>
  public ImageList? ImageList {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      this.BindImageListAnimation(field, value);
      field = value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// Which edge each tab group's document-tab strip sits on. <see cref="TabAlignment.Top"/> and
  /// <see cref="TabAlignment.Bottom"/> lay the tabs out in a horizontal row (bottom by default, the
  /// classic document well); <see cref="TabAlignment.Left"/>/<see cref="TabAlignment.Right"/> stack
  /// them in a vertical strip whose width fits the widest caption.
  /// </summary>
  public TabAlignment DocumentTabStripEdge {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.PerformLayout();
      this.Invalidate();
    }
  } = TabAlignment.Bottom;

  /// <summary>Every pane the manager owns, in the order they were added.</summary>
  public IReadOnlyList<DockContent> Contents => (IReadOnlyList<DockContent>?)_contents ?? [];

  /// <summary>The pane with the active caption, or <see langword="null"/> when the panel is empty.</summary>
  public DockContent? ActiveContent => _active;

  /// <summary>Raised after <see cref="ActiveContent"/> changes.</summary>
  public event EventHandler? ActiveContentChanged;

  /// <summary>
  /// Raised before a pane closes, whichever way it is closed: a tab's ×, a middle click on a tab, the
  /// caption's close button, Ctrl+F4, <see cref="Close"/> or <see cref="DockContent.Close"/>. Set
  /// <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> to keep it — to ask "save changes?".
  /// The pane's own <see cref="DockContent.CloseRequested"/> is asked first.
  /// </summary>
  public event EventHandler<DockContentClosingEventArgs>? ContentClosing;

  /// <summary>Raised after a pane has closed and left the panel.</summary>
  public event EventHandler<DockContentEventArgs>? ContentClosed;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  private int CaptionHeight => this.Theme.RowHeight;

  /// <summary>
  /// Whether the document area carries a caption bar of its own. Default <see langword="true"/>.
  /// </summary>
  /// <remarks>
  /// A tool window's caption is what names it, drags it and closes it. The document area has none
  /// of those jobs: it cannot be closed or floated as a group, and its tabs already name what is in
  /// it — so the bar is a strip of chrome saying a word the tabs beneath it repeat. An application
  /// whose documents fill the window can turn it off and get the height back.
  /// </remarks>
  public bool ShowDocumentCaption {
    get;
    set {
      if (field == value)
        return;

      field = value;
      this.PerformLayout();
      this.Invalidate();
    }
  } = true;
  private int TabStripHeight => this.Theme.RowHeight;
  private int AutoHideThickness => this.Theme.RowHeight;

  // --- Public API -------------------------------------------------------------------------------

  /// <summary>
  /// Adds a pane to the manager in the given state. A <see cref="DockState.Docked"/> or
  /// <see cref="DockState.AutoHide"/> pane clings to <paramref name="edge"/>; a
  /// <see cref="DockState.Document"/> pane joins the central well.
  /// </summary>
  public void Add(DockContent content, DockState state = DockState.Document, DockEdge edge = DockEdge.Left) {
    ArgumentNullException.ThrowIfNull(content);
    if (ReferenceEquals(content.DockPanel, this)) {
      content.SetEdgeInternal(edge);
      this.SetContentState(content, state);
      return;
    }

    content.DockPanel = this;
    content.SetEdgeInternal(edge);
    (_contents ??= []).Add(content);
    if (!ReferenceEquals(content.Parent, this))
      this.Controls.Add(content);

    // Adopt from the pane's currently-recorded state into the requested one.
    content.SetStateInternal(DockState.Hidden);
    this.SetContentState(content, state);
  }

  /// <summary>
  /// Docks a pane to one of the four edges, joining the group already on that edge as a new tab —
  /// including one a <see cref="LoadLayout"/> or a drag placed there. Only an edge with no tool group on
  /// it gets a new region, split off the whole layout.
  /// </summary>
  public void DockToEdge(DockContent content, DockEdge edge) {
    ArgumentNullException.ThrowIfNull(content);
    content.SetEdgeInternal(edge);
    this.SetContentState(content, DockState.Docked);
  }

  /// <summary>
  /// Docks <paramref name="content"/> beside <paramref name="target"/>: the target's tab group is split
  /// and the pane gets the new region on <paramref name="side"/>, separated by a splitter — what dropping
  /// it on that arrow of the guide diamond does. The pane leaves wherever it was (a float window
  /// included); an unowned pane is adopted.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="content"/> or <paramref name="target"/> is null.</exception>
  /// <exception cref="ArgumentException">They are the same pane, or <paramref name="target"/> belongs to no or another panel.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="side"/> is not a defined edge.</exception>
  /// <exception cref="InvalidOperationException"><paramref name="target"/> is not docked or in the document well.</exception>
  public void DockBeside(DockContent content, DockContent target, DockEdge side)
      => this.DockNextTo(content, target, side switch {
        DockEdge.Left => DockGuide.Left,
        DockEdge.Top => DockGuide.Top,
        DockEdge.Right => DockGuide.Right,
        DockEdge.Bottom => DockGuide.Bottom,
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, null),
      });

  /// <summary>
  /// Docks <paramref name="content"/> as a new tab of <paramref name="target"/>'s group, taking the
  /// group's state: a document beside documents, a docked tool beside tools.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="content"/> or <paramref name="target"/> is null.</exception>
  /// <exception cref="ArgumentException">They are the same pane, or <paramref name="target"/> belongs to no or another panel.</exception>
  /// <exception cref="InvalidOperationException"><paramref name="target"/> is not docked or in the document well.</exception>
  public void DockAsTab(DockContent content, DockContent target) => this.DockNextTo(content, target, DockGuide.Center);

  private void DockNextTo(DockContent content, DockContent target, DockGuide guide) {
    ArgumentNullException.ThrowIfNull(content);
    ArgumentNullException.ThrowIfNull(target);
    if (ReferenceEquals(content, target))
      throw new ArgumentException("A pane cannot dock relative to itself.", nameof(target));
    if (!ReferenceEquals(target.DockPanel, this))
      throw new ArgumentException("The target pane does not belong to this panel.", nameof(target));
    if (this.FindGroup(target) is null)
      throw new InvalidOperationException("The target pane is not docked or in the document well.");

    if (!ReferenceEquals(content.DockPanel, this))
      this.Add(content, DockState.Hidden, target.DockEdge);

    this.DetachFromCurrent(content);
    this.EnsureChildOfPanel(content);
    if (target.DockState == DockState.Docked)
      content.SetEdgeInternal(target.DockEdge);

    // Looked up after the detach: a pane tabbed with its target leaves the group, the group survives.
    this.DockRelative(content, this.FindGroup(target)!, guide);
    this.SetActive(content);
    this.CommitLayout();
  }

  /// <summary>Adds a pane to the central document well.</summary>
  public void AddDocument(DockContent content) {
    ArgumentNullException.ThrowIfNull(content);
    this.SetContentState(content, DockState.Document);
  }

  /// <summary>
  /// Closes a pane the way its close button does: <see cref="DockContent.CloseRequested"/> and
  /// <see cref="ContentClosing"/> may veto it, and <see cref="ContentClosed"/> follows.
  /// </summary>
  /// <returns><see langword="true"/> when the pane closed; <see langword="false"/> when it does not
  /// allow closing (<see cref="DockContent.AllowClose"/>), a handler kept it, or it is not this panel's.</returns>
  public bool Close(DockContent content) {
    ArgumentNullException.ThrowIfNull(content);
    return content.AllowClose && this.CloseContent(content);
  }

  /// <summary>The pane whose document tab is at <paramref name="point"/> (client coordinates), or
  /// <see langword="null"/> where there is no tab.</summary>
  public DockContent? TabAt(Point point)
      => this.GroupAt(point) is { } group && this.TabIndexAt(group, point) is var i and >= 0 ? group.Contents[i] : null;

  /// <summary>The client rectangle of <paramref name="content"/>'s tab, or <see langword="null"/> when it
  /// has none on screen — a lone pane in its group shows no tab strip, and an auto-hidden, floating or
  /// closed pane none in this panel.</summary>
  public Rectangle? TabBounds(DockContent content) {
    ArgumentNullException.ThrowIfNull(content);
    if (!ReferenceEquals(content.DockPanel, this) || this.FindGroup(content) is not { } group)
      return null;

    var cell = this.TabCell(group, group.Contents.IndexOf(content));
    return cell.IsEmpty ? null : cell;
  }

  /// <summary>Re-docks a docked or auto-hidden pane to a different edge.</summary>
  internal void ReDockToEdge(DockContent content, DockEdge edge) {
    content.SetEdgeInternal(edge);
    var state = content.DockState;
    if (state == DockState.Docked) {
      this.DetachFromCurrent(content);
      this.DockToEdgeInternal(content);
      this.CommitLayout();
    } else if (state == DockState.AutoHide)
      this.CommitLayout();
  }

  // --- State machine ----------------------------------------------------------------------------

  /// <summary>Moves a pane into a new <see cref="DockState"/>, the single writer of pane placement.</summary>
  internal void SetContentState(DockContent content, DockState state) {
    if (!ReferenceEquals(content.DockPanel, this)) {
      // Unowned pane: adopt it, which routes back here once parented. The ownership check reads
      // the content's own back-reference — an O(1) test instead of scanning every content, so a
      // bulk build does not walk the growing list on every add.
      this.Add(content, state, content.DockEdge);
      return;
    }

    if (content.DockState == state && state != DockState.Docked)
      return;

    this.DetachFromCurrent(content);

    switch (state) {
      case DockState.Document:
        this.EnsureChildOfPanel(content);
        this.AddToGroup(this.EnsureDocumentGroup(), content);
        break;
      case DockState.Docked:
        this.EnsureChildOfPanel(content);
        this.DockToEdgeInternal(content);
        break;
      case DockState.AutoHide:
        this.EnsureChildOfPanel(content);
        this.RaiseToTop(content);
        (_autoHide ??= []).Add(content);
        break;
      case DockState.Floating:
        this.MoveToFloat(content);
        break;
      case DockState.Hidden:
      default:
        this.EnsureChildOfPanel(content);
        break;
    }

    content.SetStateInternal(state);
    if (state is DockState.Document or DockState.Docked)
      this.SetActive(content);
    else if (ReferenceEquals(_active, content))
      this.SetActive(this.FirstTreeContent());

    this.CommitLayout();
  }

  /// <summary>Closes a pane after its vetoable <see cref="DockContent.CloseRequested"/> and
  /// <see cref="ContentClosing"/> pipeline; every close path ends here.</summary>
  internal bool CloseContent(DockContent content) {
    if (_contents is null || !_contents.Contains(content))
      return false;
    if (!content.RequestClose())
      return false;
    if (this.ContentClosing is { } closing) {
      var args = new DockContentClosingEventArgs(content);
      closing(this, args);
      if (args.Cancel)
        return false;
    }

    this.DetachFromCurrent(content);
    _contents.Remove(content);
    content.SetStateInternal(DockState.Hidden);
    var wasActive = ReferenceEquals(_active, content);
    content.DockPanel = null;
    if (ReferenceEquals(content.Parent, this))
      this.Controls.Remove(content);

    if (wasActive)
      this.SetActive(this.FirstTreeContent());
    this.CommitLayout();
    this.ContentClosed?.Invoke(this, new DockContentEventArgs(content));
    return true;
  }

  /// <summary>Brings a pane to the front of its tab group and gives it the active caption.</summary>
  internal void ActivateContent(DockContent content) {
    if (this.FindGroup(content) is { } group) {
      var index = group.Contents.IndexOf(content);
      if (index >= 0)
        group.ActiveIndex = index;
    } else if (content.DockState == DockState.AutoHide)
      this.ShowFlyout(content);

    this.SetActive(content);
    this.CommitLayout();
  }

  private void SetActive(DockContent? content) {
    if (ReferenceEquals(_active, content))
      return;

    _active = content;
    this.ActiveContentChanged?.Invoke(this, EventArgs.Empty);
  }

  // --- Detach / attach --------------------------------------------------------------------------

  private void DetachFromCurrent(DockContent content) {
    switch (content.DockState) {
      case DockState.Document:
      case DockState.Docked:
        this.RemoveFromTree(content);
        break;
      case DockState.AutoHide:
        _autoHide?.Remove(content);
        if (ReferenceEquals(_flyout, content)) {
          content.BorderStyle = BorderStyle.None;
          _flyout = null;
        }
        break;
      case DockState.Floating:
        this.MoveFromFloat(content);
        break;
    }
  }

  private void EnsureChildOfPanel(DockContent content) {
    if (!ReferenceEquals(content.Parent, this))
      this.Controls.Add(content);
  }

  /// <summary>Re-adds the pane so its peer sits last in z-order — needed so an auto-hide fly-out or a
  /// re-docked pane paints over its neighbours. A rare, state-transition-only cost.</summary>
  private void RaiseToTop(DockContent content) {
    if (!ReferenceEquals(content.Parent, this))
      return;
    if (this.Controls.Count > 0 && ReferenceEquals(this.Controls[this.Controls.Count - 1], content))
      return;

    this.Controls.Remove(content);
    this.Controls.Add(content);
  }

  // --- Tree operations --------------------------------------------------------------------------

  private DockTabGroupNode EnsureDocumentGroup() {
    if (_documentGroup is { } existing && this.NodeInTree(existing))
      return existing;

    var group = new DockTabGroupNode { IsDocument = true };
    _documentGroup = group;
    if (_root is null)
      _root = group;
    else
      _root = new DockSplitNode(Orientation.Vertical, 1 - _EdgeFraction, _root, group);

    return group;
  }

  private void DockToEdgeInternal(DockContent content) {
    var edge = content.DockEdge;
    var slot = (int)edge;
    if (this.FindEdgeGroup(edge) is { } group) {
      this.AddToGroup(group, content);
      return;
    }

    var fresh = new DockTabGroupNode();
    fresh.Contents.Add(content);
    _edgeGroups[slot] = fresh;

    if (_root is null) {
      _root = fresh;
      return;
    }

    _root = edge switch {
      DockEdge.Left => new DockSplitNode(Orientation.Vertical, _EdgeFraction, fresh, _root),
      DockEdge.Right => new DockSplitNode(Orientation.Vertical, 1 - _EdgeFraction, _root, fresh),
      DockEdge.Top => new DockSplitNode(Orientation.Horizontal, _EdgeFraction, fresh, _root),
      _ => new DockSplitNode(Orientation.Horizontal, 1 - _EdgeFraction, _root, fresh),
    };
  }

  /// <summary>
  /// The tool group on <paramref name="edge"/>: the one this panel put there, else the one the tree's
  /// shape puts there — after a <see cref="LoadLayout"/> or a drag, nothing recorded it. The walk goes
  /// toward the edge at every split along that axis and toward the document well at every split across
  /// it, so it finds the group bordering both the edge and the documents; with no document well a split
  /// across the axis is ambiguous and finds nothing, as does a tree without a single split toward the edge.
  /// </summary>
  private DockTabGroupNode? FindEdgeGroup(DockEdge edge) {
    var slot = (int)edge;
    if (_edgeGroups[slot] is { } known && this.NodeInTree(known))
      return known;

    var along = edge is DockEdge.Left or DockEdge.Right ? Orientation.Vertical : Orientation.Horizontal;
    var leading = edge is DockEdge.Left or DockEdge.Top;
    var documents = _documentGroup is { } d && this.NodeInTree(d) ? d : null;
    var stepped = false;
    var node = _root;
    while (node is DockSplitNode split) {
      if (split.Orientation == along) {
        node = leading ? split.First : split.Second;
        stepped = true;
      } else if (documents is null)
        return null;
      else
        node = ContainsNode(split.First, documents) ? split.First : split.Second;
    }

    if (!stepped || node is not DockTabGroupNode { IsDocument: false } found)
      return null;

    _edgeGroups[slot] = found;
    return found;
  }

  private void AddToGroup(DockTabGroupNode group, DockContent content) {
    // SetContentState detaches the content from its current group before landing it here, and a
    // no-op state change returns earlier — so the content is always new to this group. Appending
    // and taking the last index avoids the two O(n) list scans (Contains + IndexOf) that made
    // building a dock of N documents quadratic.
    group.Contents.Add(content);
    group.ActiveIndex = group.Contents.Count - 1;
  }

  private void RemoveFromTree(DockContent content) {
    if (this.FindGroup(content) is not { } group)
      return;

    group.Contents.Remove(content);
    group.ClampActive();
    if (group.Contents.Count > 0)
      return;

    // Empty group: drop it and collapse its parent split into the surviving sibling.
    for (var i = 0; i < _edgeGroups.Length; ++i)
      if (ReferenceEquals(_edgeGroups[i], group))
        _edgeGroups[i] = null;
    if (ReferenceEquals(_documentGroup, group))
      _documentGroup = null;

    if (this.ParentOf(group) is { } parent) {
      var sibling = ReferenceEquals(parent.First, group) ? parent.Second : parent.First;
      this.ReplaceNode(parent, sibling);
    } else if (ReferenceEquals(_root, group))
      _root = null;
  }

  /// <summary>Splits <paramref name="target"/> to place <paramref name="content"/> on the given side,
  /// or tabs it into <paramref name="target"/> for <see cref="DockGuide.Center"/>. Used by the drag
  /// drop and by programmatic relative docking.</summary>
  private void DockRelative(DockContent content, DockTabGroupNode target, DockGuide guide) {
    if (guide == DockGuide.Center) {
      this.AddToGroup(target, content);
      content.SetStateInternal(target.IsDocument ? DockState.Document : DockState.Docked);
      return;
    }

    var fresh = new DockTabGroupNode { IsDocument = target.IsDocument && guide is DockGuide.Left or DockGuide.Right or DockGuide.Top or DockGuide.Bottom ? false : target.IsDocument };
    fresh.Contents.Add(content);

    var (orientation, firstIsNew, ratio) = guide switch {
      DockGuide.Left => (Orientation.Vertical, true, _EdgeFraction),
      DockGuide.Right => (Orientation.Vertical, false, 1 - _EdgeFraction),
      DockGuide.Top => (Orientation.Horizontal, true, _EdgeFraction),
      _ => (Orientation.Horizontal, false, 1 - _EdgeFraction),
    };

    var split = firstIsNew
        ? new DockSplitNode(orientation, ratio, fresh, target)
        : new DockSplitNode(orientation, ratio, target, fresh);
    this.ReplaceNode(target, split);
    content.SetStateInternal(DockState.Docked);
  }

  private DockTabGroupNode? FindGroup(DockContent content) => FindGroup(_root, content);

  private static DockTabGroupNode? FindGroup(DockNode? node, DockContent content) {
    switch (node) {
      case DockTabGroupNode group:
        return group.Contents.Contains(content) ? group : null;
      case DockSplitNode split:
        return FindGroup(split.First, content) ?? FindGroup(split.Second, content);
      default:
        return null;
    }
  }

  private DockSplitNode? ParentOf(DockNode child) => ParentOf(_root, child);

  private static DockSplitNode? ParentOf(DockNode? node, DockNode child) {
    if (node is not DockSplitNode split)
      return null;
    if (ReferenceEquals(split.First, child) || ReferenceEquals(split.Second, child))
      return split;

    return ParentOf(split.First, child) ?? ParentOf(split.Second, child);
  }

  private void ReplaceNode(DockNode oldNode, DockNode newNode) {
    if (this.ParentOf(oldNode) is { } parent) {
      if (ReferenceEquals(parent.First, oldNode))
        parent.First = newNode;
      else
        parent.Second = newNode;
    } else if (ReferenceEquals(_root, oldNode))
      _root = newNode;
  }

  private bool NodeInTree(DockNode node) => ContainsNode(_root, node);

  private static bool ContainsNode(DockNode? node, DockNode target)
      => node is not null && (ReferenceEquals(node, target)
          || (node is DockSplitNode split && (ContainsNode(split.First, target) || ContainsNode(split.Second, target))));

  private DockContent? FirstTreeContent() {
    DockContent? found = null;
    WalkGroups(_root, g => {
      if (found is null && g.Active is { } active)
        found = active;
    });
    return found;
  }

  private static void WalkGroups(DockNode? node, Action<DockTabGroupNode> visit) {
    switch (node) {
      case DockTabGroupNode group:
        visit(group);
        break;
      case DockSplitNode split:
        WalkGroups(split.First, visit);
        WalkGroups(split.Second, visit);
        break;
    }
  }

  // --- Floating ---------------------------------------------------------------------------------

  private void MoveToFloat(DockContent content) {
    var origin = this.PeerReady ? this.SafeScreenBounds(content) : new Rectangle(80, 80, 320, 240);
    var window = new DockFloatWindow(this, content) { Bounds = origin };
    (_floatWindows ??= []).Add(window);
    window.ShowFloating();
  }

  private void MoveFromFloat(DockContent content) {
    if (_floatWindows is null)
      return;

    for (var i = 0; i < _floatWindows.Count; ++i) {
      if (!ReferenceEquals(_floatWindows[i].Content, content))
        continue;

      var window = _floatWindows[i];
      _floatWindows.RemoveAt(i);
      window.ReclaimContent();
      window.CloseFloating();
      break;
    }
  }

  /// <summary>
  /// Called by a float window the user is closing. The pane is hidden, not closed: it stays owned and
  /// keeps its edge, so <see cref="DockContent.Show"/> returns it to where it was docked before it
  /// floated. A pane that does not allow closing, or whose <see cref="DockContent.CloseRequested"/>
  /// vetoes, keeps its window open.
  /// </summary>
  /// <returns>Whether the window may close.</returns>
  internal bool OnFloatWindowClosing(DockFloatWindow window) {
    var content = window.Content;
    if (_contents is null || !_contents.Contains(content) || content.DockState != DockState.Floating) {
      _floatWindows?.Remove(window);
      window.ReclaimContent();
      return true;
    }

    if (!content.AllowClose || !content.RequestClose())
      return false;

    // Forget the window first, so leaving the floating state does not try to close it a second time.
    _floatWindows?.Remove(window);
    window.ReclaimContent();
    this.SetContentState(content, DockState.Hidden);
    return true;
  }

  /// <summary>The float window hosting <paramref name="content"/>, or <see langword="null"/>.</summary>
  private DockFloatWindow? FloatWindowOf(DockContent content) {
    if (_floatWindows is null)
      return null;

    for (var i = 0; i < _floatWindows.Count; ++i)
      if (ReferenceEquals(_floatWindows[i].Content, content))
        return _floatWindows[i];

    return null;
  }

  /// <summary>The number of floating windows the manager currently owns (for tests and the demo).</summary>
  internal int FloatingWindowCount => _floatWindows?.Count ?? 0;

  private bool PeerReady => this.Peer is not null;

  /// <summary>Whether a pane's content peer is currently shown (active tab or flown out) — for tests.</summary>
  internal bool IsContentShown(DockContent content) => this.GetChildPeerVisible(content);

  /// <summary>The pane currently flown out of its auto-hide strip, or <see langword="null"/> — for tests.</summary>
  internal DockContent? FlyoutContent => _flyout;

  /// <summary>The group a pane lives in, or <see langword="null"/> — for tests.</summary>
  internal DockTabGroupNode? GroupOf(DockContent content) => this.FindGroup(content);

  private Rectangle SafeScreenBounds(DockContent content) {
    try {
      var origin = this.PointToScreen(new Point(Math.Max(0, this.Width / 4), Math.Max(0, this.Height / 4)));
      var size = content.Bounds.Size;
      if (size.Width < 200 || size.Height < 150)
        size = new Size(320, 240);
      return new Rectangle(origin, size);
    } catch (InvalidOperationException) {
      return new Rectangle(80, 80, 320, 240);
    }
  }

  // --- Layout -----------------------------------------------------------------------------------

  /// <summary>Requests a chrome repaint (caption/tabs/splitters/edge strips).</summary>
  internal void InvalidateChrome() => this.Invalidate();

  private void CommitLayout() {
    // While unrealized, defer: OnRealized commits one layout, so a bulk build (adding many
    // documents up front) stays linear instead of re-laying the whole dock tree on each add.
    if (!this.IsRealized)
      return;

    this.PerformLayout();
    this.PushPeerVisibleTree();
    this.Invalidate();
  }

  /// <inheritdoc/>
  private protected override void OnLayout() {
    var inner = this.InnerArea();
    if (_root is not null)
      this.LayoutNode(_root, inner);

    if (_flyout is { } fly)
      fly.Bounds = this.FlyoutBounds(fly, inner);

    this.Invalidate();
  }

  /// <summary>The client area with the auto-hide edge strips reserved out.</summary>
  private Rectangle InnerArea() {
    var rect = new Rectangle(0, 0, this.Width, this.Height);
    if (_autoHide is null || _autoHide.Count == 0)
      return rect;

    var t = this.AutoHideThickness;
    if (this.HasAutoHide(DockEdge.Left)) { rect.X += t; rect.Width -= t; }
    if (this.HasAutoHide(DockEdge.Right)) rect.Width -= t;
    if (this.HasAutoHide(DockEdge.Top)) { rect.Y += t; rect.Height -= t; }
    if (this.HasAutoHide(DockEdge.Bottom)) rect.Height -= t;
    rect.Width = Math.Max(0, rect.Width);
    rect.Height = Math.Max(0, rect.Height);
    return rect;
  }

  private bool HasAutoHide(DockEdge edge) {
    if (_autoHide is null)
      return false;
    for (var i = 0; i < _autoHide.Count; ++i)
      if (_autoHide[i].DockEdge == edge)
        return true;
    return false;
  }

  private void LayoutNode(DockNode node, Rectangle bounds) {
    node.Bounds = bounds;
    switch (node) {
      case DockSplitNode split:
        this.LayoutSplit(split, bounds);
        break;
      case DockTabGroupNode group:
        this.LayoutGroup(group, bounds);
        break;
    }
  }

  private void LayoutSplit(DockSplitNode split, Rectangle bounds) {
    if (split.Orientation == Orientation.Vertical) {
      var avail = Math.Max(0, bounds.Width - SplitterThickness);
      var first = Math.Clamp((int)Math.Round(avail * split.Ratio), 0, avail);
      split.First.Bounds = new Rectangle(bounds.X, bounds.Y, first, bounds.Height);
      split.Splitter = new Rectangle(bounds.X + first, bounds.Y, SplitterThickness, bounds.Height);
      var secondX = bounds.X + first + SplitterThickness;
      this.LayoutNode(split.First, split.First.Bounds);
      this.LayoutNode(split.Second, new Rectangle(secondX, bounds.Y, Math.Max(0, bounds.Right - secondX), bounds.Height));
    } else {
      var avail = Math.Max(0, bounds.Height - SplitterThickness);
      var first = Math.Clamp((int)Math.Round(avail * split.Ratio), 0, avail);
      split.First.Bounds = new Rectangle(bounds.X, bounds.Y, bounds.Width, first);
      split.Splitter = new Rectangle(bounds.X, bounds.Y + first, bounds.Width, SplitterThickness);
      var secondY = bounds.Y + first + SplitterThickness;
      this.LayoutNode(split.First, split.First.Bounds);
      this.LayoutNode(split.Second, new Rectangle(bounds.X, secondY, bounds.Width, Math.Max(0, bounds.Bottom - secondY)));
    }
  }

  private void LayoutGroup(DockTabGroupNode group, Rectangle bounds) {
    var caption = group.IsDocument && !this.ShowDocumentCaption ? 0 : this.CaptionHeight;
    group.CaptionBounds = new Rectangle(bounds.X, bounds.Y, bounds.Width, Math.Min(caption, bounds.Height));

    // The region under the caption is split between the tab strip — on the chosen edge — and content.
    var below = new Rectangle(bounds.X, bounds.Y + group.CaptionBounds.Height, bounds.Width, Math.Max(0, bounds.Height - group.CaptionBounds.Height));
    var edge = this.DocumentTabStripEdge;
    var vertical = edge is TabAlignment.Left or TabAlignment.Right;

    var thickness = 0;
    if (group.Contents.Count > 1)
      thickness = vertical
          ? Math.Min(this.VerticalTabStripWidth(group), below.Width)
          : Math.Min(this.TabStripHeight, below.Height);

    var strip = Rectangle.Empty;
    var content = below;
    if (thickness > 0)
      switch (edge) {
        case TabAlignment.Top:
          strip = new(below.X, below.Y, below.Width, thickness);
          content = new(below.X, below.Y + thickness, below.Width, below.Height - thickness);
          break;
        case TabAlignment.Left:
          strip = new(below.X, below.Y, thickness, below.Height);
          content = new(below.X + thickness, below.Y, below.Width - thickness, below.Height);
          break;
        case TabAlignment.Right:
          strip = new(below.Right - thickness, below.Y, thickness, below.Height);
          content = new(below.X, below.Y, below.Width - thickness, below.Height);
          break;
        default:
          strip = new(below.X, below.Bottom - thickness, below.Width, thickness);
          content = new(below.X, below.Y, below.Width, below.Height - thickness);
          break;
      }

    group.TabStripBounds = strip;
    group.ContentBounds = content;

    // Inset the pane one pixel inside its content so the well's border ring survives the opaque
    // pane surface drawn over it.
    if (group.Active is { } active)
      active.Bounds = group.ContentBounds is { Width: > 2, Height: > 2 } cb
          ? new Rectangle(cb.X + 1, cb.Y + 1, cb.Width - 2, cb.Height - 2)
          : group.ContentBounds;
  }

  /// <summary>The width a vertical (left/right) tab strip needs to fit its widest caption.</summary>
  private int VerticalTabStripWidth(DockTabGroupNode group) {
    var widest = _MinVerticalTabWidth;
    if (this.Backend is { } backend)
      for (var i = 0; i < group.Contents.Count; ++i)
        widest = Math.Max(widest, backend.MeasureText(group.Contents[i].Title, this.Font).Width + 12);

    return Math.Min(_TabMaxWidth, widest);
  }

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    // The theme metrics are known only now, so redo the layout the fallback metrics produced.
    this.PerformLayout();
  }

  /// <inheritdoc/>
  private protected override bool GetChildPeerVisible(Control child) {
    if (child is not DockContent content)
      return child.IsVisibleLocal;
    if (!content.IsVisibleLocal)
      return false;

    return content.DockState switch {
      DockState.Document or DockState.Docked => this.FindGroup(content) is { } g && ReferenceEquals(g.Active, content),
      DockState.AutoHide => ReferenceEquals(_flyout, content),
      _ => false,
    };
  }

  /// <inheritdoc/>
  private protected override void OnChildAdded(Control child) {
    // Panes join through Add(); a stray control dropped straight into Controls is adopted hidden so
    // it never floats loose over the chrome.
    if (child is DockContent content && (_contents is null || !_contents.Contains(content))) {
      content.DockPanel = this;
      (_contents ??= []).Add(content);
      content.SetStateInternal(DockState.Hidden);
    }

    base.OnChildAdded(child);
  }

  // --- Persistence ------------------------------------------------------------------------------

  /// <summary>Serialises the whole arrangement — the split tree, every pane's state, edge, active
  /// flag and floating-window bounds — to a compact, reflection-free string.</summary>
  public string SaveLayout() => DockLayoutSerializer.Save(this);

  /// <summary>Restores an arrangement previously produced by <see cref="SaveLayout"/>.
  /// <paramref name="resolve"/> maps a pane's persistence key back to the live
  /// <see cref="DockContent"/>; a key it cannot resolve is skipped.</summary>
  public void LoadLayout(string layout, Func<string, DockContent?> resolve) {
    ArgumentNullException.ThrowIfNull(layout);
    ArgumentNullException.ThrowIfNull(resolve);
    DockLayoutSerializer.Load(this, layout, resolve);
  }

  // --- Internal accessors for the serializer ----------------------------------------------------

  internal DockNode? RootNode => _root;
  internal IReadOnlyList<DockContent> AllContents => (IReadOnlyList<DockContent>?)_contents ?? [];
  internal IReadOnlyList<DockContent> AutoHideContents => (IReadOnlyList<DockContent>?)_autoHide ?? [];

  /// <summary>Clears every pane and tree node so a layout can be rebuilt from scratch by the loader.</summary>
  internal void ResetForLoad() {
    if (_floatWindows is not null)
      foreach (var window in _floatWindows.ToArray())
        this.MoveFromFloat(window.Content);

    _root = null;
    _documentGroup = null;
    for (var i = 0; i < _edgeGroups.Length; ++i)
      _edgeGroups[i] = null;
    _autoHide?.Clear();
    _flyout = null;
    _active = null;

    // A pane the layout does not place (it was hidden when the layout was saved) ends up hidden, not in
    // a state no group backs; Show brings it back to where it last was.
    if (_contents is not null)
      foreach (var content in _contents)
        content.SetStateInternal(DockState.Hidden);
  }

  /// <summary>The floating panes and their window bounds, for the serializer.</summary>
  internal IReadOnlyList<(DockContent Content, Rectangle Bounds)> FloatingEntries() {
    if (_floatWindows is null || _floatWindows.Count == 0)
      return [];
    var list = new List<(DockContent, Rectangle)>(_floatWindows.Count);
    for (var i = 0; i < _floatWindows.Count; ++i)
      list.Add((_floatWindows[i].Content, _floatWindows[i].Bounds));
    return list;
  }

  /// <summary>Ensures the loader's resolved pane is owned by this panel and parked hidden before it is
  /// woven into the restored tree.</summary>
  internal void EnsureOwnedForLoad(DockContent content) {
    if (_contents is null || !_contents.Contains(content)) {
      content.DockPanel = this;
      (_contents ??= []).Add(content);
    }

    if (!ReferenceEquals(content.Parent, this))
      this.Controls.Add(content);

    content.SetStateInternal(DockState.Hidden);
  }

  /// <summary>Adopts a tree the serializer rebuilt directly, deriving each pane's docked/document
  /// state from its group.</summary>
  internal void ApplyLoadedTree(DockNode? root) {
    _root = root;
    _documentGroup = null;
    for (var i = 0; i < _edgeGroups.Length; ++i)
      _edgeGroups[i] = null;

    WalkGroups(root, group => {
      group.ClampActive();
      if (group.IsDocument)
        _documentGroup ??= group;

      for (var i = 0; i < group.Contents.Count; ++i)
        group.Contents[i].SetStateInternal(group.IsDocument ? DockState.Document : DockState.Docked);
    });

    // The layout string stores no docked edges; derive them from where each edge's group sits, so a
    // later DockToEdge joins that group and DockEdge reads true.
    for (var edge = DockEdge.Left; edge <= DockEdge.Bottom; ++edge)
      if (this.FindEdgeGroup(edge) is { } group)
        for (var i = 0; i < group.Contents.Count; ++i)
          group.Contents[i].SetEdgeInternal(edge);

    // A tool group split off an edge group (the properties under the outline) borders no edge on its
    // own; it sits on the side of the document well that the split separating the two puts it.
    if (_documentGroup is { } documents)
      WalkGroups(root, group => {
        if (!group.IsDocument && SideOfDocuments(root, group, documents) is { } side)
          for (var i = 0; i < group.Contents.Count; ++i)
            group.Contents[i].SetEdgeInternal(side);
      });
  }

  /// <summary>The side of <paramref name="documents"/> that <paramref name="group"/> lies on, decided at the
  /// split that separates them; <see langword="null"/> when no split does.</summary>
  private static DockEdge? SideOfDocuments(DockNode? node, DockTabGroupNode group, DockTabGroupNode documents) {
    while (node is DockSplitNode split) {
      var groupFirst = ContainsNode(split.First, group);
      if (groupFirst != ContainsNode(split.First, documents))
        return split.Orientation == Orientation.Vertical
            ? groupFirst ? DockEdge.Left : DockEdge.Right
            : groupFirst ? DockEdge.Top : DockEdge.Bottom;

      node = groupFirst ? split.First : split.Second;
    }

    return null;
  }

  /// <summary>Adds a pane to the auto-hide strip during a load.</summary>
  internal void AddAutoHideLoaded(DockContent content, DockEdge edge) {
    content.SetEdgeInternal(edge);
    this.RaiseToTop(content);
    (_autoHide ??= []).Add(content);
    content.SetStateInternal(DockState.AutoHide);
  }

  /// <summary>Floats a pane at the given window bounds during a load.</summary>
  internal void AddFloatingLoaded(DockContent content, Rectangle bounds) {
    var window = new DockFloatWindow(this, content) { Bounds = bounds };
    (_floatWindows ??= []).Add(window);
    window.ShowFloating();
    content.SetStateInternal(DockState.Floating);
  }

  internal void FinishLoad() {
    if (_active is null)
      this.SetActive(this.FirstTreeContent());
    this.CommitLayout();
  }
}
