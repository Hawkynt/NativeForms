# WebView

> Hosts the platform's own browser engine as a child control — WebView2 on Windows, WebKitGTK on GTK, WKWebView on macOS — and degrades to a themed placeholder where there is none.

`Hawkynt.NativeForms.WebView` · strategy: **native** (engine) or **owner-drawn** placeholder · peer: `IWebViewPeer` / `ICanvasPeer`

## Usage

```csharp
var view = new WebView { Dock = DockStyle.Fill, Url = "https://example.org/" };
view.Navigating += (_, e) => e.Cancel = !e.Url.StartsWith("https://example.org/", StringComparison.Ordinal);
view.Navigated += (_, e) => form.Text = view.DocumentTitle;
view.NavigationFailed += (_, e) => {
  if (e.Error == WebViewError.EngineUnavailable)
    statusLabel.Text = "No browser engine installed.";
};
form.Controls.Add(view);

view.Navigate("file:///C:/reports/today.htm");
view.NavigateToString("<h1>Generated</h1>");

// From an async UI handler: the await resumes on the UI thread.
var json = await view.ExecuteScriptAsync("document.querySelectorAll('a').length"); // "12"
view.ZoomFactor = 1.25;
view.Print();

// A kiosk page: no navigating away, no context menu, no browser shortcuts, no popups.
var kiosk = new WebView {
  AllowNavigation = false, ContextMenuEnabled = false, ShortcutsEnabled = false, AllowExternalDrop = false,
  Url = "https://example.org/kiosk",
};
kiosk.NewWindow += (_, e) => e.Cancel = true;
kiosk.DocumentCompleted += (_, e) => statusLabel.Text = "Loaded " + e.Url;
kiosk.ProgressChanged += (_, e) => progressBar.Value = (int)e.CurrentProgress;
kiosk.DownloadStarting += (_, e) => e.Cancel = !e.SuggestedFileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);
```

On Windows the UI thread must be a single-threaded apartment: put `[STAThread]` on `Main` (Windows Forms
demands the same). In a multithreaded apartment WebView2 cannot start, and the view shows its placeholder,
reporting `EngineUnavailable` with `NativeStatus` `0x80010106` (`RPC_E_CHANGED_MODE`).

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `IsAvailable` (static) | `bool` | — | Whether the running (or registered) backend has an engine and its runtime is installed. `false` without a backend. |
| `Url` | `string?` | `null` | Before realization, and on the placeholder: the requested address. With an engine: the address last reported by `Navigated`. Setting it is `Navigate`. |
| `DocumentTitle` | `string` | `""` | The loaded document's title. |
| `CanGoBack` / `CanGoForward` | `bool` | `false` | Whether the engine's history has an entry behind / ahead. Always `false` without an engine. |
| `IsBusy` | `bool` | `false` | Whether a document is loading: from a requested or page-started navigation until it loaded, failed or was stopped. Always `false` without an engine. |
| `IsDocumentLoaded` | `bool` | `false` | Whether a document has loaded in the attached engine (from the first `Navigated` on), so scripts and `Print` see it. |
| `ZoomFactor` | `double` | `1.0` | How much larger than the engine's own size the content is drawn. 1 already follows the display's DPI (every engine does that by itself). Positive and finite, or `ArgumentOutOfRangeException`; engines clamp to their own range (WebView2: 0.25–5). Applied when the engine attaches. |
| `AllowNavigation` | `bool` | `true` | Whether the page may navigate on its own (links, forms, scripts, later redirects) and ask for new windows. When `false` only the control's own navigations (`Navigate`, `NavigateToString`, the history, `Reload`) go ahead; the page's are cancelled without raising `Navigating`, and `NewWindow` is not raised. |
| `AllowExternalDrop` | `bool` | `true` | Whether a file dragged in from outside may be dropped. When `false` a dropped file neither opens nor reaches the page; drags inside the page still work. |
| `ContextMenuEnabled` | `bool` | `true` | Whether right-click opens the engine's context menu. |
| `ScriptDialogsEnabled` | `bool` | `true` | Whether `alert`, `confirm` and `prompt` show dialogs. When `false` they return at once (`confirm` → `false`, `prompt` → `null`). |
| `ScrollBarsEnabled` | `bool` | `true` | Whether the page shows scroll bars and scrolls. |
| `ShortcutsEnabled` | `bool` | `true` | Whether the browser shortcuts work: reload (F5, Ctrl+R), print (Ctrl+P), find (Ctrl+F, F3), zoom (Ctrl+plus/minus/0), history (Alt+Left/Right), developer tools. Editing keys always work, and the page still receives every key. |
| `StatusText` | `string` | `""` | What the page shows as its status: the address of the link under the pointer, or what a script wrote to `window.status`. Cleared as a navigation starts. |
| `ObjectForScripting` | `object?` | `null` | The host object a page calls through `window.external`: an `IScriptObject`, which a `[ScriptObject]` partial class gets from the source generator. Each call returns a promise the method's result (or its exception's message) settles. |
| `EngineVersion` (static) | `string?` | — | The engine's version — WebView2's browser version, WebKitGTK's, WebKit.framework's — or `null` without one. |
| `IsNativeWidget` | `bool` | — | `true` only while a real engine is attached; `false` on the placeholder. |
| `IsDisposed` | `bool` | `false` | Whether `Dispose` was called. |

### Methods

| Name | Description |
|---|---|
| `Navigate(string url)` | Loads an absolute `http`, `https` or `file` address. Anything else — empty, relative, an implicit path such as `C:\page.htm`, `javascript:`, `data:`, `about:` — throws `ArgumentException`. |
| `Navigate(string url, byte[]? postData, string? additionalHeaders)` | Loads `url` with a request of the caller's: a POST of `postData` when given, else a GET, carrying `additionalHeaders` (`Name: value` lines separated by CR LF). Without either it is `Navigate(url)`. WebKitGTK cannot give a navigation a body: it posts the body's url-encoded fields as a form (headers go along with a GET only). |
| `NavigateToString(string html)` | Shows a document built from `html`. |
| `GoBack()` / `GoForward()` | Moves through the history; a no-op when `CanGoBack` / `CanGoForward` is `false`. |
| `Reload()` | Reloads the current document; a no-op without an engine. |
| `Stop()` | Stops the load in progress; a no-op without an engine. |
| `Print()` | Opens the engine's own print UI for the current document. Before a document has loaded (or before realization) it waits and opens once the next document has loaded. A no-op on the placeholder. |
| `ExecuteScriptAsync(string script, CancellationToken token = default)` | Runs `script` in the current document. The `Task<string>` carries the completion value as JSON (`"null"` for `undefined` and for values JSON cannot express) and completes on the UI thread. It faults with `WebViewScriptException` (`Message`, `NativeStatus`) when the script throws or the engine refuses it. On the placeholder it faults with `InvalidOperationException`. It is cancelled by the token, and by `Dispose` or a lost engine before the answer arrives. A script requested before realization runs once the engine is attached, after the buffered navigation. |
| `SetMessageChannel(string name, Action<string>? receiver)` | Hands the messages pages send with `window.nativeForms.postChannel(name, text)` to `receiver`; `null` stops. |
| `Dispose()` | Tears the engine down and removes the view from its parent. Later commands throw `ObjectDisposedException`; a second `Dispose` does nothing. |

### Events

| Name | Description |
|---|---|
| `Navigating` | Before every top-level navigation, the control's own and the page's (a clicked link, a redirect). Set `Cancel` to stay put; a cancelled navigation raises nothing else. |
| `Navigated` | A navigation finished loading; `Url` already holds its address. |
| `NavigationFailed` | A navigation failed: `Url`, `Error` (`WebViewError`) and the engine's `NativeStatus`. Also raised with `EngineUnavailable` once when the placeholder is realized, and for every later navigation request on it. |
| `DocumentTitleChanged` | `DocumentTitle` changed. |
| `CanGoBackChanged` / `CanGoForwardChanged` | `CanGoBack` / `CanGoForward` changed, raised after the navigation that changed it. |
| `DocumentCompleted` | Once per top-level document that finished loading, right after `Navigated`, with its `Url`. Not raised for a failed or cancelled navigation. |
| `NewWindow` | The page asks for a new window (`target="_blank"`, `window.open`): `Url` and `Cancel`. No window ever opens; unless cancelled, an `http`, `https` or `file` address loads in this view. |
| `ProgressChanged` | A top-level load's progress: `CurrentProgress` out of `MaximumProgress` (100), 0 as it starts and 100 as it ends. |
| `WebMessageReceived` | A page posted text through `window.nativeForms.postMessage(text)`. Messages on a channel (`SetMessageChannel`) do not come here. |
| `StatusTextChanged` | `StatusText` changed. |
| `DownloadStarting` | The engine is about to download a response it cannot show: `Url`, `SuggestedFileName` and `Cancel`. |

`Navigating` also carries `TargetFrameName`: empty for the main frame, the only one WebView2 and WKWebView report.

The page options other than `AllowNavigation` are one small script the engine runs at the start of every
document (and once in the current document when an option changes): it listens for `contextmenu`, file
`dragover`/`drop` and the shortcut keys, replaces `alert`/`confirm`/`prompt`, and adds a style that hides the
scroll bars. A page with none of these options turned off gets no script at all.

The script bridge — `WebMessageReceived`, `StatusText` and `ObjectForScripting` — adds its part to that script
when first used (subscribing, reading `StatusText`, setting an object) and opens the engine's message channel:
WebView2's `WebMessageReceived` (`window.chrome.webview.postMessage`), a WebKitGTK script message handler and a
`WKScriptMessageHandler` (`window.webkit.messageHandlers.nativeForms`), both named `nativeForms`. `window.external`
is a proxy whose every member sends the call to the host; arguments and results are JSON. A `[ScriptObject]`
class's public instance methods taking and returning strings, Booleans, characters, numbers, enums, their nullable
forms or `object` are callable; overloads are told apart by their argument count. `ScriptValue` converts between
JSON and those types for a hand-written `IScriptObject`.

`Scale` (and so the form's `AutoScaleMode` scaling) multiplies `ZoomFactor` by the vertical factor, so the page
grows with the layout around it. `AutoScaleMode.Dpi` is the exception: the engine already draws at the display's
DPI, and zooming as well would scale the content twice.

`WebViewError`: `Unknown`, `EngineUnavailable`, `HostNotFound`, `CannotConnect`, `Timeout`, `Certificate`,
`ConnectionLost`, `Aborted`.

`WebViewEnvironment.UserDataFolder` sets where the engine keeps its profile (WebView2); it defaults to
`%LOCALAPPDATA%\<process name>\WebView2` and is read when the first view starts the engine.
`Strings.WebViewUnavailable` localizes the placeholder's notice.

Windows Forms' `WebBrowser` members the toolkit carries in another shape come from the compatibility package
`Hawkynt.NativeForms.WinForms` (`WebBrowserCompat`): `ReadyState`, `EncryptionLevel` (`Bit128` for https),
`IsOffline` (always `false`), `GoHome`/`GoSearch` (`WebBrowserCompat.HomePage`/`SearchPage`, Internet Explorer's
pages on Windows unless set), `Navigate` into a new window (a form of its own) or a named frame (a new window when the
page has none), `ShowPrintDialog`, `ShowPrintPreviewDialog` and `ShowPageSetupDialog` (the engine's print UI),
`ShowPropertiesDialog` (a message box), `ShowSaveAsDialog` (the markup, or the text, saved as UTF-8) and `Version`
(the engine's, as a `System.Version`). `Document` (`WebBrowserDocumentCompat`) is the page's DOM as WinForms' `HtmlDocument`,
`HtmlElement`, `HtmlWindow`, their collections and `HtmlHistory`: every object is a number in a registry the
calls' scripts keep in the page (`window.__nfDom`), each call waits for the page's answer (pumping the loop), and
the DOM events arrive over the view's `dom` message channel after the page's own handlers ran — so
`HtmlElementEventArgs.ReturnValue`/`BubbleEvent` and `HtmlElementErrorEventArgs.Handled` cannot cancel anything,
and `HtmlDocument.Stop` (Internet Explorer's `onstop`) is never raised. An object of an earlier document is
detached: it answers defaults. `DocumentText`, `DocumentStream` and `DocumentType` read the page the same way. The importer marks every `[ComVisible(true)]` class `[ScriptObject]` and
partial, so an `ObjectForScripting` keeps working.

Inherits the common members of [`Control`](control.md).

## Engines

- **Windows — WebView2 (Evergreen).** No SDK package: the COM interfaces are called through their vtables and
  the callbacks are hand-built COM objects, so the binding is trim- and NativeAOT-safe. A `WebView2Loader.dll`
  shipped next to the application is used when present; otherwise the installed runtime is found directly.
  The engine starts asynchronously; a navigation, a script or a zoom requested before it is ready is buffered.
  Scripts use `ExecuteScriptWithResult` where the runtime has it, which reports a thrown exception; an older
  runtime falls back to `ExecuteScript`, where an exception reads as `"null"`. `Print` opens the runtime's print
  preview (`ShowPrintUI`), or calls `window.print()` on a runtime without it. The document script is
  `AddScriptToExecuteOnDocumentCreated`; a new-window request is marked handled, so WebView2's own popup never
  opens; downloads come from `ICoreWebView2_4::DownloadStarting`. WebView2 has no load progress, so
  `ProgressChanged` reports only 0 and 100. WebView2 answers no script while one of its callbacks is on the
  stack, so `Navigated`, `DocumentCompleted`, `NavigationFailed`, `DocumentTitleChanged` and the page's messages are
  raised from the message loop: their handlers may read `Document` or `DocumentText`. `Navigating`, `NewWindow` and
  `DownloadStarting` are raised inside the callback, where a script's answer cannot be waited for.
- **GTK — WebKitGTK.** `libwebkit2gtk-4.1`, falling back to `libwebkit2gtk-4.0`, loaded on first use; a
  desktop without it runs every other control and gets the placeholder here. WebKit asks about sub-frame
  navigations too, so `Navigating` is also raised for an `<iframe>` load on GTK. `Print` runs GTK's print dialog
  (`webkit_print_operation_run_dialog`), the zoom is `webkit_web_view_set_zoom_level`, and scripts go through
  `webkit_web_view_evaluate_javascript` (WebKitGTK 2.40), else `webkit_web_view_run_javascript`, serialized by
  `jsc_value_to_json`. The document script is a top-frame user script at document start; `create` answers
  `NewWindow` with no view; progress is `estimated-load-progress`; a response decision for a type WebKit cannot
  show raises `DownloadStarting` (cancelled through `webkit_policy_decision_ignore`). `TargetFrameName` is the
  decision's frame name where WebKit knows it.
- **macOS — WKWebView.** WebKit.framework, loaded on first use. A run-time delegate class reports navigations
  (`Navigating` for main-frame navigations only), and key-value observing on `title` reports the title.
  `file:` addresses are loaded with read access to the file's folder. `Print` is `printOperationWithPrintInfo:`
  (macOS 11) shown as a sheet, the zoom is `pageZoom` (macOS 11, else `magnification`), and a script's result
  object is serialized with `NSJSONSerialization`. The document script is a main-frame `WKUserScript` at
  document start; the delegate is also the UI delegate, answering `NewWindow` with no view; progress is
  `estimatedProgress` by key-value observing; a main-frame response the view cannot show raises
  `DownloadStarting`, and a refused one is cancelled. Without a download delegate WKWebView does not save the file
  either way.
