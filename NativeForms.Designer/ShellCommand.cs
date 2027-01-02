using System.Text;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// One command of the designer's shell, shown by the ribbon and by the hamburger menu alike: its text,
/// icon, shortcut and state live here once, and every button or menu item made from it follows them.
/// A command either runs (<see cref="Execute"/>) or drops a menu of choices (<see cref="Choices"/>).
/// </summary>
internal sealed class ShellCommand {
  private readonly Action? _run;
  private readonly List<ToolStripItem> _views = [];

  /// <summary>A command that runs <paramref name="run"/>.</summary>
  public ShellCommand(string text, string icon, Action run) {
    this.Text = text ?? throw new ArgumentNullException(nameof(text));
    this.Icon = icon ?? throw new ArgumentNullException(nameof(icon));
    _run = run ?? throw new ArgumentNullException(nameof(run));
  }

  /// <summary>A command that drops a menu: <paramref name="choices"/> fills each one made.</summary>
  public ShellCommand(string text, string icon, Action<ToolStripItemCollection> choices) {
    this.Text = text ?? throw new ArgumentNullException(nameof(text));
    this.Icon = icon ?? throw new ArgumentNullException(nameof(icon));
    this.Choices = choices ?? throw new ArgumentNullException(nameof(choices));
  }

  /// <summary>The text, with an <c>&amp;</c> before the access key; it may change (Undo Move).</summary>
  public string Text { get; private set; }

  /// <summary>The <see cref="DesignerIcons"/> key.</summary>
  public string Icon { get; }

  /// <summary>The keys that run it from anywhere in the window (the ribbon dispatches them); none by default.</summary>
  public Keys ShortcutKeys { get; init; }

  /// <summary>The shortcut as tooltips and menus show it, for a key the focused view handles itself (Del, Ctrl+Z); else derived from <see cref="ShortcutKeys"/>.</summary>
  public string? ShortcutText {
    get => field ?? (this.ShortcutKeys == Keys.None ? null : FormatKeys(this.ShortcutKeys));
    init;
  }

  /// <summary>What it does, for the tooltip; the text when <see langword="null"/>.</summary>
  public string? Description { get; init; }

  /// <summary>Whether it can run now; always when <see langword="null"/>.</summary>
  public Func<bool>? CanExecute { get; init; }

  /// <summary>Whether it is on, for a command that switches something (a toggle button, a checked menu item); <see langword="null"/> for one that only runs.</summary>
  public Func<bool>? IsChecked { get; init; }

  /// <summary>A note the tooltip adds on a line of its own while it returns one (why the command is off).</summary>
  public Func<string?>? Remark { get; init; }

  /// <summary>Fills a menu of choices, for a command that drops one; <see langword="null"/> for one that runs.</summary>
  public Action<ToolStripItemCollection>? Choices { get; }

  /// <summary>Whether it can run now.</summary>
  public bool Enabled => this.CanExecute?.Invoke() ?? true;

  /// <summary>The tooltip: the description or text, and the shortcut in brackets.</summary>
  public string ToolTip {
    get {
      var text = this.Description ?? StripMnemonic(this.Text);
      if (this.ShortcutText is { } keys)
        text = $"{text} ({keys})";

      return this.Remark?.Invoke() is { Length: > 0 } remark ? text + Environment.NewLine + remark : text;
    }
  }

  /// <summary>The buttons and menu items made from it.</summary>
  public IReadOnlyList<ToolStripItem> Views => _views;

  /// <summary>Runs it when it can.</summary>
  /// <returns>Whether it ran.</returns>
  public bool Execute() {
    if (_run is null || !this.Enabled)
      return false;

    _run();
    return true;
  }

  /// <summary>Changes the text of the command and of everything made from it.</summary>
  public void SetText(string text) {
    ArgumentNullException.ThrowIfNull(text);
    this.Text = text;
    foreach (var view in _views)
      view.Text = text;
  }

  /// <summary>Puts <see cref="Enabled"/>, <see cref="IsChecked"/> and the tooltip into every button and menu item made from it.</summary>
  public void Refresh() {
    foreach (var view in _views)
      this.Update(view);
  }

  private void Update(ToolStripItem view) {
    view.Enabled = this.Enabled;
    view.ToolTipText = this.ToolTip;
    if (this.IsChecked is not { } isChecked)
      return;

    if (view is RibbonToggleButton toggle)
      toggle.Checked = isChecked();
    else if (view is ToolStripMenuItem item)
      item.Checked = isChecked();
  }

  /// <summary>A ribbon button for it, its icon from <paramref name="images"/>; it carries the shortcut. A switch makes a toggle button.</summary>
  public RibbonItem CreateButton(ImageList images, RibbonItemSize size = RibbonItemSize.Large) {
    ArgumentNullException.ThrowIfNull(images);
    if (this.IsChecked is not null) {
      var toggle = new RibbonToggleButton(this.Text, size) { ImageList = images, ImageKey = this.Icon, ShortcutKeys = this.ShortcutKeys };
      toggle.Click += (_, _) => {
        this.Execute();
        this.Update(toggle); // the click flipped it; the command decides
      };
      return this.Track(toggle);
    }

    var button = new RibbonButton(this.Text, size) {
      ImageList = images,
      ImageKey = this.Icon,
      ShortcutKeys = this.ShortcutKeys,
    };
    if (this.Choices is { } choices) {
      var menu = new ContextMenuStrip();
      choices(menu.Items);
      button.DropDownMenu = menu;
    } else
      button.Click += (_, _) => this.Execute();

    return this.Track(button);
  }

  /// <summary>A menu item for it, showing the shortcut; a sub-menu of the choices for a command that drops one.</summary>
  public ToolStripMenuItem CreateMenuItem(ImageList? images = null) {
    var item = new ToolStripMenuItem(this.Text) { ImageList = images, ImageKey = images is null ? null : this.Icon };
    if (this.ShortcutText is { } keys)
      item.ShortcutKeyDisplayString = keys;

    if (this.Choices is { } choices)
      choices(item.DropDownItems);
    else
      item.Click += (_, _) => this.Execute();

    return this.Track(item);
  }

  private T Track<T>(T view) where T : ToolStripItem {
    _views.Add(view);
    this.Update(view);
    return view;
  }

  /// <summary>A shortcut as menus write it: <c>Ctrl+Alt+X</c>, <c>F4</c>, <c>Del</c>.</summary>
  public static string FormatKeys(Keys keys) {
    var text = new StringBuilder();
    if ((keys & Keys.Control) != 0)
      text.Append("Ctrl+");
    if ((keys & Keys.Alt) != 0)
      text.Append("Alt+");
    if ((keys & Keys.Shift) != 0)
      text.Append("Shift+");

    var key = keys & Keys.KeyCode;
    text.Append(key switch {
      Keys.Delete => "Del",
      >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0))).ToString(),
      _ => key.ToString(),
    });
    return text.ToString();
  }

  /// <summary>The text without its access-key marks (<c>&amp;&amp;</c> stays one <c>&amp;</c>).</summary>
  public static string StripMnemonic(string text) {
    ArgumentNullException.ThrowIfNull(text);
    var result = new StringBuilder(text.Length);
    for (var i = 0; i < text.Length; ++i) {
      if (text[i] == '&') {
        if (i + 1 < text.Length && text[i + 1] == '&')
          result.Append('&');
        else
          continue;

        ++i;
        continue;
      }

      result.Append(text[i]);
    }

    return result.ToString();
  }
}
