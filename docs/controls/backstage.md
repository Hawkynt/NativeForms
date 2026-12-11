# Backstage

> The "File" side of an Office-style ribbon. `Ribbon.ApplicationButton` puts an accent-coloured tab at
> the left end of the tab strip; a press opens a `Backstage` (a view over the whole window with a back
> arrow and a command list down the left and the selected page's content beside it) or, for a
> lighter application, drops an `ApplicationMenu` with the recent files below the commands. Both read
> a `RecentItems` list the application persists.

`Hawkynt.NativeForms.Backstage` · strategy: **owner-drawn** · peer: `ICanvasPeer` (page content: any control)

## Usage

```csharp
var recent = new RecentItems();
recent.Load(File.OpenText(recentPath)); // one line per item, see RecentItems.Save

var openPage = new BackstagePage("Open", BuildOpenPanel(recent));
var save = new BackstageCommand("Save");
save.Click += (_, _) => SaveDocument();

var backstage = new Backstage();
backstage.Items.Add(new BackstagePage("Info", BuildInfoPanel()));
backstage.Items.Add(openPage);
backstage.Items.Add(save);
backstage.Items.Add(new BackstagePage("Settings", BuildSettingsPanel()));
backstage.PageSelected += (_, e) => Debug.WriteLine($"showing {e.Page.Text}");

ribbon.ApplicationButton = new RibbonApplicationButton("File") {
  Backstage = backstage,
  ShortcutKeys = Keys.Alt | Keys.F,
};
```

Without a backstage, the button drops a menu:

```csharp
var menu = new ApplicationMenu { RecentItems = recent };
menu.Items.Add(new ToolStripMenuItem("New"));
menu.Items.Add(new ToolStripMenuItem("Open…"));
menu.RecentItemClicked += (_, e) => OpenDocument(e.Item.Path);
ribbon.ApplicationButton = new RibbonApplicationButton { Menu = menu };
```

## API

### RibbonApplicationButton

| Member | Type | Default | Description |
|---|---|---|---|
| `Text` | `string` | `"File"` | The caption; empty for an image-only button. |
| `Image` | `IImage?` | `null` | An icon before the caption, drawn at the ribbon's Quick Access icon size. |
| `BackColor` | `Color?` | `null` | The tab colour; `null` uses the theme accent. |
| `Enabled` | `bool` | `true` | A disabled button paints greyed out and ignores presses. |
| `Backstage` | `Backstage?` | `null` | Opened by a press; takes precedence over `Menu`. |
| `Menu` | `ContextMenuStrip?` | `null` | Dropped below the button by a press when there is no backstage; a second press closes it. |
| `ShortcutKeys` | `Keys` | `None` | A form-wide chord that presses the button, such as Alt+F. |
| `Click` | event | | Raised on every press, before the backstage or menu opens. |
| `PerformClick()` | method | | Presses the button from code. |

### Backstage

| Member | Type | Description |
|---|---|---|
| `Items` | `BackstageItemCollection` | The list, top to bottom: `BackstageCommand` and `BackstagePage` entries. |
| `SelectedPage` | `BackstagePage?` | The page shown; the first page is selected on the first open. |
| `IsOpen` | `bool` | Whether the backstage is showing. |
| `Open(Form)` / `Close()` | methods | Opening covers the whole client area, on top of every control; closing hides it again and gives the focus back to the control that had it. |
| `SelectPage(page)` | method | Shows a page; its `Content` joins the backstage, and is realized, on its first show. |
| `PageSelected` | event | Raised when a page is shown (`BackstagePageEventArgs.Page`). |
| `Opened` / `Closed` | events | Raised after the backstage opened or closed. |
| `ContentBounds` | `Rectangle` (internal) | Where page content is placed: right of the list, below the page heading. |

`BackstageCommand(text)` raises `Click` and, while `ClosesBackstage` is set (the default), closes the
backstage. `BackstagePage(text, content)` shows `Content`. Both have `Text` and `Enabled`.

### ApplicationMenu

A `ContextMenuStrip` with `RecentItems`, `RecentTitle` (`"Recent"`), `MaxRecentShown` (10) and the
`RecentItemClicked` event. Each time it opens it rebuilds a section below the commands: a separator,
the disabled heading, the pinned entries, another separator, then the rest. Each entry shows the file
name, with the full path as its tooltip.

### RecentItems

| Member | Description |
|---|---|
| `Add(path, when?)` | Records a use: adds the path, or moves the existing entry up with the new time (its pin is kept). Paths compare ignoring case. |
| `SetPinned(path, pinned)` / `Remove(path)` / `Clear()` / `Find(path)` | Edit the list. |
| `MaxCount` | How many unpinned entries are kept (20); pinned entries are never trimmed. |
| `Save(TextWriter)` / `Load(TextReader)` | One line per entry, `pinned⇥time⇥path`, time in round-trip UTC format. Lines that do not parse are skipped on load. |
| `Changed` | Raised after any change. |

`RecentItem` has `Path`, `Pinned`, `LastUsed` (UTC) and `DisplayName` (the file name).

## Keyboard

| Key | Backstage |
|---|---|
| Up / Down | Move through the back arrow and the enabled entries. |
| Enter / Space | Choose the focused entry: the back arrow closes, a command runs, a page shows. |
| Escape | Close. |
| Tab | Into the page content, as anywhere on the form. |

## Notes

- The backstage joins the form on its first open and stays there hidden between visits, so page
  content keeps its state. Each open moves it back to the top of the z-order.
- It covers the client area, that is everything below the title bar, so the ribbon tabs are hidden
  while it is open. It follows the form's size through its anchors.
- Painting is owner-drawn through `IGraphics`/`ITheme`, the same on Win32, GTK 3 and Cocoa, and follows
  the theme (light, dark, high contrast) and the DPI scale. Page content can be any control, native
  widgets included.
- KeyTips are not implemented yet (PRD 7.9); the backstage is reachable through `ShortcutKeys` and
  navigable with the arrows.
