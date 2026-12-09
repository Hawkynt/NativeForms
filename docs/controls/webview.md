# WebView

> Hosts the platform's own browser engine as a child control — WebView2 on Windows, WebKitGTK on GTK — and degrades to a themed placeholder where there is none.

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
| `IsNativeWidget` | `bool` | — | `true` only while a real engine is attached; `false` on the placeholder. |
| `IsDisposed` | `bool` | `false` | Whether `Dispose` was called. |

### Methods

| Name | Description |
|---|---|
| `Navigate(string url)` | Loads an absolute `http`, `https` or `file` address. Anything else — empty, relative, an implicit path such as `C:\page.htm`, `javascript:`, `data:`, `about:` — throws `ArgumentException`. |
| `NavigateToString(string html)` | Shows a document built from `html`. |
| `GoBack()` / `GoForward()` | Moves through the history; a no-op when `CanGoBack` / `CanGoForward` is `false`. |
| `Reload()` | Reloads the current document; a no-op without an engine. |
| `Dispose()` | Tears the engine down and removes the view from its parent. Later commands throw `ObjectDisposedException`; a second `Dispose` does nothing. |

### Events

| Name | Description |
|---|---|
| `Navigating` | Before every top-level navigation, the control's own and the page's (a clicked link, a redirect). Set `Cancel` to stay put; a cancelled navigation raises nothing else. |
| `Navigated` | A navigation finished loading; `Url` already holds its address. |
| `NavigationFailed` | A navigation failed: `Url`, `Error` (`WebViewError`) and the engine's `NativeStatus`. Also raised with `EngineUnavailable` once when the placeholder is realized, and for every later navigation request on it. |
| `DocumentTitleChanged` | `DocumentTitle` changed. |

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
  The engine starts asynchronously; a navigation requested before it is ready is buffered.
- **GTK — WebKitGTK.** `libwebkit2gtk-4.1`, falling back to `libwebkit2gtk-4.0`, loaded on first use; a
  desktop without it runs every other control and gets the placeholder here. WebKit asks about sub-frame
  navigations too, so `Navigating` is also raised for an `<iframe>` load on GTK.
- **macOS.** No engine binding yet: `IsAvailable` is `false` and the placeholder is shown.

Not offered yet: `Print`, `ExecuteScriptAsync`, a zoom factor following `AutoScaleMode`, and `WKWebView` on
macOS — see [PRD §7.7](../PRD.md#77-media--misc).
