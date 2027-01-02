# HelpProvider

> F1 help per control: a help string shown in a small themed popup, or a help page or file opened by the desktop

![HelpProvider in the NativeForms demo](../screenshots/02-input.png)

`Hawkynt.NativeForms.HelpProvider` · strategy: **owner-drawn popup (native theme) for help strings,
the platform's own handler for help targets** · component, no peer of its own; the popup is one
shared `IPopupPeer`, help targets go through `IPlatformBackend.OpenUri`

## Usage

```csharp
var help = new HelpProvider();
help.SetHelpString(nameBox, "Your name as it appears on the invoice.");
help.SetHelpString(addressPanel, "Where the order is shipped."); // covers the fields inside it too

// Or open a help page instead, at a topic per control:
var manual = new HelpProvider { HelpNamespace = "help/index.html" };  // relative to the app folder
manual.SetHelpKeyword(nameBox, "names.html");
manual.SetHelpNavigator(nameBox, HelpNavigator.Topic);
```

`Help` shows the same things on demand:

```csharp
Help.ShowPopup(nameBox, "Your name", nameBox.PointToScreen(new(0, nameBox.Height)));
Help.ShowHelp(this, "https://example.org/manual/", "names.html");
```

## API

| Member | Type | Default | Description |
|---|---|---|---|
| `HelpNamespace` | `string?` | `null` | The help target F1 opens: a web address, a `file:` URI, or a path (relative paths resolve against `AppContext.BaseDirectory`). With a target set, F1 opens it rather than showing the help string. |
| Derived providers | | | Every member of the table is virtual, as in WinForms; F1 and a screen reader ask the overridden `GetShowHelp`, `GetHelpString`, `GetHelpKeyword` and `GetHelpNavigator`. |
| `SetHelpString(Control, string?)` / `GetHelpString` | method | `null` | The text F1 shows in a popup. A non-null string turns `ShowHelp` on. |
| `SetHelpKeyword(Control, string?)` / `GetHelpKeyword` | method | `null` | The topic F1 opens in `HelpNamespace`. A non-null keyword turns `ShowHelp` on. |
| `SetHelpNavigator(Control, HelpNavigator)` / `GetHelpNavigator` | method | `AssociateIndex` | How the keyword is read; only `Topic` changes what opens (see below). Turns `ShowHelp` on. |
| `SetShowHelp(Control, bool)` / `GetShowHelp` / `ResetShowHelp` | method | `false` | Whether F1 on the control shows its help. Off keeps the settings; reset forgets the explicit value. |
| `Tag` | `object?` | `null` | Arbitrary caller data; the toolkit never reads it (every `Component` has it). |
| `CanExtend(object?)` | method | | `true` for any `Control`. |
| `Control.HelpRequested` | event | | Raised by F1 on the focused control; moves up the parent chain until a handler takes it. |
| `Control.QueryAccessibilityHelp` | event | | Raised when a screen reader asks a control for help; the provider answers with the help string, the keyword as the topic and its `HelpNamespace` for every control it shows help for. |
| `Help.ShowPopup(Control, string, Point)` | method | | Shows a help string at a screen point, wrapped at 320 px and painted in the theme; returns whether it showed. |
| `Help.ShowHelp(Control?, string, …)` / `ShowHelpIndex` | method | | Opens a help target, optionally at a navigator and topic; returns whether the platform accepted it. |

## Notes

- **F1 reaches every control.** Each backend looks at F1 in its top-level key hook before the focused
  widget does (GTK's window `key-press-event`, the Win32 message loop, the Cocoa event loop), so a
  native button or list asks for help as well as an owner-drawn control or a text box. F1 runs the
  form's dialog-key chain: a control that claims F1 through `PreviewKeyDown`/`IsInputKey` keeps it,
  an F1 menu shortcut wins, and only then is help requested. An F1 nobody takes goes on to the widget.
- **The request bubbles.** `HelpRequested` starts at the focused control (the form when nothing has
  focus) and moves to the parent until a handler runs. A handler takes the request, as in Windows Forms.
  The provider only observes controls whose `ShowHelp` is on, so a help string on a panel covers every
  field inside it that has none of its own.
- **Screen readers hear it too.** A control the provider shows help for answers
  `QueryAccessibilityHelp` with its help string (`AccessibilityObject.Help`), so the help a sighted user
  gets from F1 is what UI Automation, ATK and VoiceOver read as the control's help; the keyword is the
  topic in `HelpNamespace` (`GetHelpTopic`).
- **Order of answers**, as in Windows Forms: with a `HelpNamespace`, F1 opens it (at the keyword when
  there is one); without one, the help string shows in the popup.
- **The popup** sits just below the control's left edge, wraps at 320 logical pixels, and closes on a
  click anywhere, Escape, or any key pressed on it. It paints with the theme's field background,
  border and text colours.
- **Help targets** open through the platform: `ShellExecuteW` on Windows (the HTML Help viewer for a
  `.chm`), `gtk_show_uri_on_window` on GTK, `-[NSWorkspace openURL:]` on macOS.
- Testable headlessly: `HelpProviderTests` drive F1 through the fake text box and canvas peers, assert
  the popup's position, wrapping and painting, the bubbling, the menu-shortcut and input-key cases, and
  the addresses opened through the fake backend's `OpenUri`.

## Differences from System.Windows.Forms.HelpProvider

- **Navigators.** A help target is opened by the desktop, not driven through HTML Help, so only
  `HelpNavigator.Topic` changes what opens: its keyword names a page relative to the target
  (`names.html`), a fragment in it (`#names`), or an address of its own. Every other navigator opens
  the target itself, and a compiled help file (`.chm`) always opens whole.
- **`ShowHelp` off lets the request through.** Windows Forms keeps observing a control whose help was
  turned off and swallows its F1; here the request goes on to the parent.
- **No `Tag`**, and no "What's This?" mode: help is asked for with F1 only, never by a click with a
  help cursor.
- **The popup position** is below the control rather than at the mouse pointer, because F1 is a key
  and the pointer may be anywhere.
