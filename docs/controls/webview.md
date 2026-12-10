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
| `ZoomFactor` | `double` | `1.0` | How much larger than the engine's own size the content is drawn. 1 already follows the display's DPI (every engine does that by itself). Positive and finite, or `ArgumentOutOfRangeException`; engines clamp to their own range (WebView2: 0.25–5). Applied when the engine attaches. |
| `IsNativeWidget` | `bool` | — | `true` only while a real engine is attached; `false` on the placeholder. |
| `IsDisposed` | `bool` | `false` | Whether `Dispose` was called. |

### Methods

| Name | Description |
|---|---|
| `Navigate(string url)` | Loads an absolute `http`, `https` or `file` address. Anything else — empty, relative, an implicit path such as `C:\page.htm`, `javascript:`, `data:`, `about:` — throws `ArgumentException`. |
| `NavigateToString(string html)` | Shows a document built from `html`. |
| `GoBack()` / `GoForward()` | Moves through the history; a no-op when `CanGoBack` / `CanGoForward` is `false`. |
| `Reload()` | Reloads the current document; a no-op without an engine. |
| `Print()` | Opens the engine's own print UI for the current document. Before a document has loaded (or before realization) it waits and opens once the next document has loaded. A no-op on the placeholder. |
| `ExecuteScriptAsync(string script, CancellationToken token = default)` | Runs `script` in the current document. The `Task<string>` carries the completion value as JSON (`"null"` for `undefined` and for values JSON cannot express) and completes on the UI thread. It faults with `WebViewScriptException` (`Message`, `NativeStatus`) when the script throws or the engine refuses it. On the placeholder it faults with `InvalidOperationException`. It is cancelled by the token, and by `Dispose` or a lost engine before the answer arrives. A script requested before realization runs once the engine is attached, after the buffered navigation. |
| `Dispose()` | Tears the engine down and removes the view from its parent. Later commands throw `ObjectDisposedException`; a second `Dispose` does nothing. |

### Events

| Name | Description |
|---|---|
| `Navigating` | Before every top-level navigation, the control's own and the page's (a clicked link, a redirect). Set `Cancel` to stay put; a cancelled navigation raises nothing else. |
| `Navigated` | A navigation finished loading; `Url` already holds its address. |
| `NavigationFailed` | A navigation failed: `Url`, `Error` (`WebViewError`) and the engine's `NativeStatus`. Also raised with `EngineUnavailable` once when the placeholder is realized, and for every later navigation request on it. |
| `DocumentTitleChanged` | `DocumentTitle` changed. |

`Scale` (and so the form's `AutoScaleMode` scaling) multiplies `ZoomFactor` by the vertical factor, so the page
grows with the layout around it. `AutoScaleMode.Dpi` is the exception: the engine already draws at the display's
DPI, and zooming as well would scale the content twice.

`WebViewError`: `Unknown`, `EngineUnavailable`, `HostNotFound`, `CannotConnect`, `Timeout`, `Certificate`,
`ConnectionLost`, `Aborted`.

`WebViewEnvironment.UserDataFolder` sets where the engine keeps its profile (WebView2); it defaults to
`%LOCALAPPDATA%\<process name>\WebView2` and is read when the first view starts the engine.
`Strings.WebViewUnavailable` localizes the placeholder's notice.

Inherits the common members of [`Control`](control.md).

## Engines

- **Windows — WebView2 (Evergreen).** No SDK package: the COM interfaces are called through their vtables and
  the callbacks are hand-built COM objects, so the binding is trim- and NativeAOT-safe. A `WebView2Loader.dll`
  shipped next to the application is used when present; otherwise the installed runtime is found directly.
  The engine starts asynchronously; a navigation, a script or a zoom requested before it is ready is buffered.
  Scripts use `ExecuteScriptWithResult` where the runtime has it, which reports a thrown exception; an older
  runtime falls back to `ExecuteScript`, where an exception reads as `"null"`. `Print` opens the runtime's print
  preview (`ShowPrintUI`), or calls `window.print()` on a runtime without it.
- **GTK — WebKitGTK.** `libwebkit2gtk-4.1`, falling back to `libwebkit2gtk-4.0`, loaded on first use; a
  desktop without it runs every other control and gets the placeholder here. WebKit asks about sub-frame
  navigations too, so `Navigating` is also raised for an `<iframe>` load on GTK. `Print` runs GTK's print dialog
  (`webkit_print_operation_run_dialog`), the zoom is `webkit_web_view_set_zoom_level`, and scripts go through
  `webkit_web_view_evaluate_javascript` (WebKitGTK 2.40), else `webkit_web_view_run_javascript`, serialized by
  `jsc_value_to_json`.
- **macOS — WKWebView.** WebKit.framework, loaded on first use. A run-time delegate class reports navigations
  (`Navigating` for main-frame navigations only), and key-value observing on `title` reports the title.
  `file:` addresses are loaded with read access to the file's folder. `Print` is `printOperationWithPrintInfo:`
  (macOS 11) shown as a sheet, the zoom is `pageZoom` (macOS 11, else `magnification`), and a script's result
  object is serialized with `NSJSONSerialization`.
