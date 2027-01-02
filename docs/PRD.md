# NativeForms — Product Requirements & Implementation Checklist

> A fast, tiny, trim/AOT-compatible UI toolkit with a Windows Forms-shaped API. Windows, buttons,
> labels and text boxes are real platform widgets (Win32, GTK, Cocoa) driven via P/Invoke; every other
> control is owner-drawn in the host platform's own visual style. Shipping platforms are Windows and
> Linux; the macOS (Cocoa) backend is implemented but still under construction (§10 M9,
> [backends.md](backends.md)).

This document is the **authoritative, living checklist**. Every control and feature is tracked here
with `[ ]` / `[x]` boxes. When code and this document disagree, this document wins unless it is being
revised in the same change. Keep boxes honest: a box is `[x]` only when implemented **and** covered
by a test (and, for visuals, verified on the target platform). Beyond the box, a feature counts as
**finished** only when it is also shown in the demo gallery and documented under `docs/` — §11
tracks that coverage per feature.

Status legend: `[ ]` not started · `[~]` partial · `[x]` done & tested · `native` = wraps a native
widget · `owner` = we draw it ourselves in the native theme.

---

## 1. Vision & goals

1. **Source-level WinForms familiarity.** Public API mirrors `System.Windows.Forms` in a distinct
   namespace (`Hawkynt.NativeForms`) — porting is largely a namespace swap. We match names, members
   and semantics where they make sense; we do **not** aim for 100% binary compatibility.
2. **Native where it pays, owner-drawn to match.** *Today* the native-peer set is deliberately
   narrow — the window plus the text-bearing primitives (`Form`, `Button`, `Label`, `TextBox`,
   `RichTextBox`), where the OS owns caret, IME, selection and accessibility. Everything else is
   drawn by Core against the platform's **theme colors, metrics and fonts**, which is what lets one
   implementation of a `DataGridView` or `CalendarView` behave identically on every backend. Widening
   that native set for controls that have a faithful platform counterpart is a tracked goal, not a
   claim — see §12.
3. **Trim & NativeAOT compatible.** No reflection-based serialization, no `TypeDescriptor`
   data-binding, no runtime code-gen. `IsAotCompatible=true` on every library; the analyzers must
   stay green.
4. **Bytes, not megabytes.** Aggressive memory discipline (see §4). A small form should cost
   kilobytes of managed state, not megabytes.
5. **Pattern-agnostic.** First-class support for **MVVM, MVC and MVP** and every data-binding flavor
   (one-way, two-way, to-source, one-time; scalar and list binding; converters, default values, null-replace values).
6. **One binary, every platform** — or trim to a single platform for the smallest footprint. The
   app chooses which backends it registers.

### Non-goals
- Binary/ABI compatibility with real WinForms (drop-in DLL replacement).
- The full `System.Drawing.Common` GDI+ surface. We define our own minimal drawing abstraction.
- A designer hosted inside Visual Studio. The standalone designer, which reads and writes
  `.Designer.cs`, is in scope: see §17 (epic #115). `.resx` resources are in scope too (owner
  decision on #177): the designer reads and writes them losslessly and localizes forms with them, see
  §17.9 (epic #179).
- Web/mobile targets.

---

## 2. Architecture layers

```
Hawkynt.NativeForms                (Core: controls, layout, events, App)   [platform-agnostic]
 ├─ .ComponentModel                (ObservableObject, RelayCommand, bindings)
 ├─ .Drawing                       (owner-draw abstraction: IGraphics, ITheme, geometry)
 └─ .Backends                      (IPlatformBackend + peer interfaces)
Hawkynt.NativeForms.Backends.Windows   (Win32/user32/comctl32/uxtheme via [LibraryImport])  SHIPPING
Hawkynt.NativeForms.Backends.Gtk       (GTK 3 via [LibraryImport])                          SHIPPING
Hawkynt.NativeForms.Backends.MacOS     (Cocoa/AppKit via objc_msgSend)                      UNDER CONSTRUCTION
Hawkynt.NativeForms.Generators         (Roslyn generator, packed as an analyzer in Core)     SHIPPING
Hawkynt.NativeForms.Design             (tool side: .Designer.cs code model, Roslyn)          UNDER CONSTRUCTION
Hawkynt.NativeForms.Designer           (the designer app, dotnet tool nativeforms-designer)   UNDER CONSTRUCTION
```

- **Core** never calls a native API. It creates **peers** through `IPlatformBackend` and drives the
  message loop through `IPlatformBackend.Run`.
- **Peers** are the native side of a control (`IControlPeer`, `IWindowPeer`, `IButtonPeer`, …). They
  buffer state before realization and flush it when the native widget is created.
- **Owner-drawn controls** (`.Drawing`) render onto an `IGraphics` surface the backend exposes for
  a "canvas" peer, using an `ITheme` that reports the OS accent color, control background,
  selection color, font, and standard metrics so custom controls look native.

### AOT/interop rules (enforced, not aspirational)
- `[LibraryImport]` source-generated P/Invoke only — never `[DllImport]`.
- Native callbacks (WndProc, GTK signal handlers) are `[UnmanagedCallersOnly]` static methods passed
  as function pointers; managed state is recovered via static maps or `GCHandle`, never captured
  closures or marshalled delegates.
- No `System.Reflection`, `TypeDescriptor`, `Activator.CreateInstance(Type)`, or dynamic in Core or
  backends. Binding uses compiled delegates (see §6).

---

## 3. Patterns: MVVM / MVC / MVP

| Pattern  | How NativeForms supports it                                                                                                                                                                                                                        |
| -------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **MVVM** | `ObservableObject` view-models, `RelayCommand`/`RelayCommand<T>` (`ICommand`), and `PropertyBinding<T>` two-way binding between VM properties and control properties, `BindingExtensions.Bind` lambda sugar, converters, fallbacks, chained paths. |
| **MVC**  | Controls raise events; a controller mediates model↔view. Provided by the plain event surface + one-way `PropertyBinding` from model to view.                                                                                                       |
| **MVP**  | Views expose interfaces (`interface IFooView`); a presenter drives them. NativeForms controls are interface-friendly (events + properties); `[ ]` ship a small `IView`/passive-view sample.                                                        |

- [x] `ObservableObject` (INotifyPropertyChanging/Changed, `SetProperty`)
- [x] `RelayCommand`, `RelayCommand<T>`
- [x] `PropertyBinding<T>` (OneWay / TwoWay / OneWayToSource / OneTime), reflection-free
- [x] `BindingList<T>` replacement: `ObservableList<T>` (IList<T> + granular `ListChanged`), reflection-free
- [x] Lambda binding sugar over `PropertyBinding<T>` (`BindingExtensions.Bind`, exact PRD shape,
      discard-safe lifetime rooted in the source's `PropertyChanged` list); plain delegates only, no
      `Expression<>` trees
- [x] WinForms string bindings without reflection (#469): `Control.DataBindings` (lazy, in the sparse
      store), `Binding` (`Format`/`Parse`, `FormattingEnabled`, `FormatString`, `FormatInfo`, `NullValue`,
      `DataSourceNullValue`, `ControlUpdateMode`, `DataSourceUpdateMode` `OnValidation` through the
      validation events / `OnPropertyChanged` / `Never`, `ReadValue`/`WriteValue`, `BindingComplete`),
      `BindingContext` with `CurrencyManager` (`Position`, `Current`, `PositionChanged`, `EndCurrentEdit`,
      `CancelCurrentEdit`, `Refresh`) and `PropertyManager`; a binding to a `BindingSource`, a list (its
      current item), a plain object, a `DataTable`/`DataView` column or a nested path
      (`"Customer.Address.City"`). Names resolve through `BindableMember` — generated by `[Bindable]`
      with the `INotifyPropertyChanged` and `XxxChanged` conventions, or passed compiled as
      `Binding.MemberPath` — never through reflection or `TypeDescriptor` (`DataBindingsTests`,
      `BindableMemberGeneratorTests`)
- [x] `BindingSource.DataMember` and `DataGridView.DataMember` over a `DataSet` pick its table, and a detail
      source over a master's `DataTable` rows follows a relation (#626): the names resolve through the list's
      `ITypedList` descriptors, which the data set writes itself — no reflection, and Core stays free of
      System.Data. A grid over a binding source of a table generates the table's columns; `DataGridView.DataSource`
      takes any `object`, as WinForms code assigns it (`DataSetDataMemberTests`)
- [x] A binding path through a `DataSet` resolves by name (#716): `DataBindings.Add("Text", set, "Menu.Beverages")`,
      relations included (`"Menu.MenuSizes.Size"`), and a column of a `DataTable`, a `DataView` or a binding source over
      one, without `MemberPath`: a name the item does not resolve comes from its list's `ITypedList` descriptors, matched
      ignoring case, never through reflection. Every binding of a path, named or compiled, follows the currency
      `BindingContext[set, "Menu"]` returns; an unknown table or column throws at the `Add`, on an empty table too
      (`DataSetBindingPathTests`)
- [x] List metadata in descriptor terms (#716): `ListBindingHelper` (`GetList`, `GetListName`, `GetListItemType`,
      `GetListItemProperties`), `BindingManagerBase.GetItemProperties`/`GetListName`, and on `BindingSource`
      `GetItemProperties`, `GetListName`, `ApplySort` by descriptor or descriptions, `SortProperty`,
      `SortDirection`, `SortDescriptions`, the `Supports…` flags, `ResetAllowNew` and `GetRelatedCurrencyManager`
      (`ICurrencyManagerProvider`); the descriptors wrap a self-describing list's own or the items' `BindableMember`s,
      never `TypeDescriptor`; the importer carries them over unguarded (`ListBindingHelperTests`,
      `WinFormsConversionTests`)
- [x] The binding plumbing a project extends or watches (#716): `BindingContext` `Add`/`AddCore`, `Remove`/`RemoveCore`,
      `Clear`/`ClearCore`, `CollectionChanged`/`OnCollectionChanged` and `UpdateBinding`; `BindingsCollection`
      `Add`/`AddCore`, `Remove`/`RemoveAt`/`RemoveCore`, `Clear`/`ClearCore`, `CollectionChanging`/`CollectionChanged`
      and `ShouldSerializeMyAll`; public `ControlBindingsCollection`, `PropertyManager` and `BindingManagerBase`
      constructors with `UpdateIsBinding` and the `onCurrentChangedHandler`/`onPositionChangedHandler` fields;
      `CurrencyManager` `ItemChanged`, `ListChanged`, `MetaDataChanged`, `CheckEmpty`, `listposition`, `finalType`;
      `BindingNavigator` `BeginInit`/`EndInit` and `OnRefreshItems()`; every data binding member WinForms code uses
      maps or is out of scope with its reason (`BindingCollectionsTests`, `WinFormsMappingTests`, `WinFormsConversionTests`)
- [x] The items of a drop-down no item owns share one `BindingContext` (#716): `ToolStripDropDown.BindingContext` and
      `BindingContextChanged` (so `ContextMenuStrip`'s) — the one set, else the owner item's, else one the drop-down
      makes on first use; joining or leaving an owner item, or setting one, rebinds the items
      (`ToolStripItemDataBindingsTests`)
- [x] `ToolStripItem.DataBindings`, `BindingContext` and `BindingContextChanged` (#626): a strip item is an
      `IBindableComponent`; its common properties bind by name, it follows its strip's context (a drop-down's items
      the owning item's) and rebinds when it moves or the strip's context changes; the state lives in the item's
      lazy settings, so an item that never binds pays nothing (`ToolStripItemDataBindingsTests`); the importer
      carries `DataBindings.Add`/`Clear`/`Remove` on strip items over with compiled members
      (`DataBindingsImportTests`)
- [x] `ICommand` wiring: `ToolStripItem.Command`, `SplitButton.Command` and `ButtonBase.Command`
      (`Button`, `CheckBox`, `RadioButton`; + `CommandParameter` and the `CommandChanged`,
      `CommandParameterChanged`, `CommandCanExecuteChanged` events, #442) — `Enabled` follows
      `CanExecute`/`CanExecuteChanged`
- [~] List/selection binding: `ListBox.DataSource` + reflection-free `DisplaySelector`/`ImageSelector`
      done; `DataGridView.DataSource`/`Columns` + reflection-free `ValueSelector`/`ImageSelector`
      (cell-level, now with setter-based editing) done; `ComboBox.ValueSelector`/`SelectedValue`
      done; `ListView.SetDataSource` (snapshot + row factory) done

---

## 4. Performance & footprint budget

Targets (measured by the `NativeForms.Benchmarks` project; treat as CI-guarded goals). The allocation budgets hold on
.NET 10 and later; older runtimes lack the span overloads they rest on, so the suite leaves them out on .NET Framework:

- [x] `Control` instance overhead budget enforced by an allocation test (`AllocationBudgetTests`,
      `GC.GetAllocatedBytesForCurrentThread`), in three tiers: unrealized control **< 512 B**,
      owner-drawn single surface **< 768 B**, hosted-editor composite **< 1024 B**. The third tier is
      not a relaxation but a measurement: a shell that hosts a native `TextBox` pays for the editor
      (~296 B alone), the child collection holding it and the delegates wiring its text/key events
      back, so `SearchBox` (864 B), `NumericUpDown` (936 B), `DomainUpDown` (952 B), `FolderPicker`
      (936 B) and `FilePicker` (984 B) all sit above 768 B by construction. The blanket 768 B claim
      was never true for that family and never asserted for it; all five are now pinned. `FilePicker`
      is the family's ceiling with ~40 B of headroom — it subscribes to three editor events
      (text, key, focus-loss) where `SearchBox` needs two — so the next field added to a picker
      needs a re-measure, not a nudge to the limit.
- [x] **Trim/AOT can't regress**: per-platform NativeAOT publish in CI runs with
      `-p:TreatWarningsAsErrors=true`, so any IL2xxx/IL3xxx warning fails the build. Demo AOT binary is
      **~1.6 MB** self-contained (whole app + runtime); size reported in CI every run.
- [x] **Every package, as a consumer meets it**: `NativeForms.AotSmoke` references core, the three
      backends and the flags, is published with NativeAOT (warnings as errors) on each OS and run — a
      window to first paint, an off-screen render read back, the flag images decoded — so a package
      that trims or compiles ahead of time wrongly fails CI rather than a consumer.
- [x] **Wide library targets, newest-only applications**: the packages build for .NET Framework 4.5
      and 4.7, .NET Standard 2.0/2.1, .NET Core 3.1 and .NET 5 to 11 (macOS backend: no .NET
      Framework), with FrameworkExtensions.Backports below .NET 10; the apps target .NET 11 only.
      Below .NET 5 callbacks go through kept-alive delegates, below .NET 8 `[LibraryImport]` becomes
      `[DllImport]`, and without default interface members the defaults are generated
      (`NativeForms.DownLevel.Generators`). The suite runs on .NET 11, and on .NET 10 everywhere and
      .NET Framework 4.8.1 on Windows less the tests that drive an application (gallery accessibility
      trees, startup harness; on .NET Framework also the Cocoa tests and the virtual-file tests, which
      call COM through function pointers). See [backends.md](backends.md#runtimes).
- [x] Append to a bound `ObservableList<T>` with no listener allocates **0 bytes** (null-conditional
      short-circuits the event args) — asserted.
- [x] Empty `Form` realized: **< 8 KB** managed allocation (measured ~920 B, asserted).
- [~] Zero per-frame managed allocation in steady state — `PaintAllocationTests` sweeps 44
      owner-drawn controls incl. open menus (not *every* one: `SegmentedControl`, `RangeSlider`,
      `InfoBar`/`Toast`, `NavigationView`, `TokenBox`, `ZoomPanel`, `PropertyGrid`, `CodeTextBox`,
      `Breadcrumb` and `ColorPicker` — the §7.9/§7.10 additions — are not in it). Per-frame sort-map
      closure and per-cell display-text recomputation in the grid were found and removed (display
      text now cached per row, invalidated on data/selector changes; past 4096 rows a column keeps a window of
      4096 texts rather than a slot for every row, #715). The sweep counts through `AllocationMeter`, which
      re-runs a frame a garbage collection paused: a background collection's pause retires the thread's
      allocation context, and `GC.GetAllocatedBytesForCurrentThread` then reports its unused rest (up to
      8 KB) as allocated although the frame allocated nothing (`AllocationMeterTests`). Every other
      zero-allocation assertion in the suite counts through it too; only the non-zero byte budgets
      (`AllocationBudgetTests` construction tiers, the million-row grid's two screens) read the counter directly.
- [x] No boxing on the event hot path; `EventHandler` slots are null until subscribed.
- [~] Startup (cold) to first window shown, measured on the Linux/GTK AOT self-contained build via
      the demo's `--measure-startup`: **~90 ms** floor, of which the toolkit itself is negligible —
      backend registration ~0 ms, a bare form constructs in ~0.3 ms, and the whole gallery (hundreds
      of controls across nine tabs) adds only ~40 ms. The floor is **`gtk_init`** (the X connection,
      theme CSS and fontconfig on the first GTK call), a GTK cost the toolkit cannot shrink; the
      **< 50 ms** target is a Win32-class figure, unreachable under `gtk_init` on GTK. Construction
      and realize allocate the budgeted kilobytes; no toolkit hotspot remains to remove.
- [x] **Startup and memory budgets** (#277, [performance.md](performance.md)): `NativeForms.Benchmarks startup`
      launches the demo and the designer-generated fixture forms of `NativeForms.StartupProbe` (100 and
      1 000 controls) as fresh processes, in JIT and NativeAOT builds, and reads cold start to first paint
      (observed by the first `OnPaint` of an owner-drawn strip docked to the top edge), working set and managed heap after it. The
      medians are held against per-profile JSON budgets (`desktop`, `low` = 1 core / 512 MiB, `tiny` =
      1 core / 256 MiB, per operating system) with a tolerance per metric; the heap is read after
      a collection, as the collector's heap size without free space, since `GC.GetTotalMemory` counts surviving objects
      twice on the macOS runtime (#1087, `ManagedHeapTests`), and a slow runner widens the timing limit by what fixed
      reference work takes on it (#705). A
      regression exits 1 and names the metric. A budgeted metric that was not reported fails too, and a crashed or silent run exits 2.
      Budget file, verdicts, report parsing and command line are unit-tested (`StartupBudgetTests`), and
      the fixtures are pinned to the designer's output (`StartupFixtureTests`).
- [x] Cocoa peers share what they need once (#1087): one action target, one table source and one map from a view to its
      peer serve every control, so a promoted widget holds its peer and one map entry per view, without a target, a
      delegate or an observer of its own. Each still reports its own events only, also after a text box changed between
      one line and several, and a disposed control leaves nothing behind, also when AppKit gives its address to the
      next one (`CocoaPeerMapTests`; `CocoaRuntimeServicesTests`, on macOS).
- [x] Cocoa peers own their native objects (#1138): a disposed control, form or drop-down releases its view, window,
      delegate, formatter and tracking targets once, after it took them off the screen and unhooked them, and so does a
      text box that swaps its view for another kind. A release waits until no event of AppKit is running, so a control
      may be disposed in its own event, also when that handler turns the loop or shows a dialog. The loop drains an
      autorelease pool per turn. A form closed right after it was shown stays closed (`CocoaLifetimeTests`, `CocoaPeerMapTests`; the "views:" and "dispose:" checks of
      `CocoaRuntimeServicesTests`, on macOS, which fail when views stay alive).
- [x] Constrained runs on Linux: each process of a profile with limits runs in a transient systemd scope
      (`MemoryMax`, `MemorySwapMax=0`, `CPUQuota`), through `systemd-run --user` or `sudo -n systemd-run
      --uid`. The runtime sees one processor under `low` and `tiny` (verified under Xvfb, cgroup applied).
- [x] Startup budgets run in CI on all three legs (`startup budgets` job of `ci.yml`: `desktop` everywhere,
      `low` and `tiny` under cgroups on Linux with `--cgroup require`), in JIT and NativeAOT builds, with the
      results JSON and tables as artifacts and in the step summary.
- [x] Backend linking: `NativeForms.TrimProbe` (GTK-only) publishes without the Windows/macOS
      assemblies (asserted in nightly CI); AOT probe 1.4 MB vs 2.4 MB all-backends demo.
- [x] Data structures: Span at the pixel/text seams, LINQ eliminated from all paint/input/
      layout paths (one cold-path exception message kept), gesture-scoped transients audited —
      pooling rejected as unwarranted at current sizes.
- [x] `NativeForms.Benchmarks` (dependency-free Stopwatch harness: construction ns+bytes,
      realize, paints/s, 100k-row scroll) + nightly job with 2× regression thresholds and JSON
      artifact; trim job alongside.
- [x] **Scale is linear**, benchmarked and gated: building a form of 2000 controls ~0.5 ms (was
      quadratic — every add re-laid the whole form; now the base lays out only for a docked child),
      scrolling an AutoScroll panel of 2000 children ~0.3 ms/notch (was quadratic — each child
      re-derived the content extent; now one viewport per pass), binding a 50k-row `DataGridView`
      ~6 ms (virtualized), realizing 2000 controls ~1 ms. Linear-scale gates fail the nightly job if
      the build or scroll paths regress to quadratic.

Design rules that serve the budget: buffered-then-flushed peer state (no shadow trees), lazy child
realization, `Rectangle`/`Point`/`Size` value types for geometry, and no reflection metadata cache.

---

## 5. Owner-draw & theming (the "looks native even when we draw it" layer)

- [x] `IGraphics` surface: lines, rects, text (native font, aligned), images/icons, clip stack.
      Backed by **GDI** (Win32), **Cairo/Pango** (GTK) and **CoreGraphics/CoreText** (Cocoa), the last
      of which draws text in the colour and the weight it was asked for — CoreText reads neither off
      the context, so both are stated on the string's attributes and the font's traits — and outlines a
      rectangle on the pixel grid rather than across it, since a stroke centred on an integer edge
      lands as two rows at half coverage and a one-pixel frame stops being visible.
  - [x] An outline lies inside its bounds at every thickness, on every backend (#1084): `DrawRectangle` and the straight
        edges of `DrawRoundedRectangle` cover exactly the outermost pixels, read back from Cairo, GDI and CoreGraphics
        (`FramePixelTests`). Owner-drawn frames, faces and rings are therefore drawn over the full `Width` × `Height`,
        so no column or row of background shows beyond them (`OwnerDrawnFrameTests` paints every owner-drawn control).
        The compatibility package's `Graphics.DrawRectangle` centres a wide pen on the outline as GDI+ does
  - [x] The underline and the strikeout of a font are drawn on every backend, each alone and both together, in painted
        text and on the native widgets (#1245). On GTK they are Pango attributes (`GtkFontLines`): labels with and without
        a mnemonic, captions of buttons, check boxes, radio buttons and group boxes, links, text boxes, lists and combo
        boxes keep them when the text changes and lose them with the next plain font. Repainting allocates nothing, with
        or without lines (`NativeBitmapSurfaceTests`; `GtkFontLineTests` on a display).
- [x] Colour emoji in any control's `Text`, on both rendering paths and both platforms. GTK gets it for
      free (`pango_cairo_show_layout` is colour-glyph-capable and picks up the system emoji font). On Win32
      the native widgets get it from the OS, and the owner-drawn path diverts the strings that need it to
      Direct2D, since GDI cannot emit COLR/CPAL layers — §13. Strings without a colour glyph are untouched:
      the scan that decides costs one pass and no allocation.
- [x] `ITheme`: accent, window/control/field background, text/disabled/selection colors, default font,
      row height, scrollbar size — queried from the OS (`GetSysColor`/`SPI_GETNONCLIENTMETRICS` on
      Win32; `GtkStyleContext`/`gtk-font-name` on GTK; `NSColor`'s semantic colours and
      `systemFontOfSize:` on Cocoa); `DefaultTheme` fallback for headless/tests. Every entry is opaque,
      which on Cocoa means compositing the translucent semantic colours onto the window's own first: a
      control that averages two entries — a scrollbar trough is the control background half-way to the
      border — reads their channels, and `separatorColor`'s are all zero.
- [x] `ICanvasPeer` + `OwnerDrawnControl`: one paintable/focusable native surface per backend, so
      every custom control is written once and runs on any backend. Mouse/key/focus + paint plumbed.
  - [x] No flicker over hosted native children on Win32: a surface excludes its hosted child windows
        from the paint DC (not its helper windows), and a form window clips its children (#137)
  - [x] Overlapping child windows clip their siblings on Win32, so the one drawn on top is the one
        that receives the clicks (auto-hide fly-outs, a group box's stock frame) (#138)
- [x] Decoder-free `IImage` (32-bit ARGB) so controls show icons without an image library.
- [x] Light/dark mode + high-contrast follow-the-OS: `IPlatformBackend.ThemeChanged`
      (WM_THEMECHANGED family / GtkSettings notify / KVO on `NSApp`'s `effectiveAppearance`),
      theme-cache invalidation, realized owner-drawn controls repaint, `ITheme.IsHighContrast`.
- [x] Application-supplied theme (#121): `Application.Theme` (settable, `null` = the backend's) and
      `Application.ThemeChanged`; assigning repaints realized owner-drawn controls through the same
      path as a desktop change, reassigning the same instance re-announces it, and a desktop change
      keeps the application's theme. Backends stay sealed. Pinned by `ApplicationThemeTests`.
  - [x] Forward explicit light/dark choices to the backend before realization and on changes. Clear
        overrides on return to system colours, desktop following and loop exit (#317, `ThemeResourceTests`).
  - [ ] Verify native Aqua and Dark Aqua window chrome, menus and dialogs on macOS (#317).
  - [x] Theme resources (#274): the versioned `*.nftheme` JSON format (`ThemeResource`) — `basedOn`
        system/light/dark/high contrast plus only the differing colours, default font and metrics;
        `ThemeResource.Load(stream)` → `ITheme` through a hand-written `Utf8JsonReader` loop (no
        reflection, no serializer); `Save`/`ToJson`/`FromTheme` write differences only; translucent
        colours, unknown keys, newer versions and bad metrics are refused; built-in `DarkTheme` and
        `HighContrastTheme` bases. `ThemeResourceTests`
  - [x] Follow the OS (#274): `Application.FollowSystemTheme(light, dark)` picks the light or dark resource
        from the desktop theme's background and switches on `ThemeChanged` without a restart; a
        high-contrast desktop always wins; assigning `Theme` stops following
  - [x] WinForms color mode and default font (#769): `Application.SetColorMode(SystemColorMode)` (`Classic`,
        `System`, `Dark`) over the desktop following, the desktop's own theme on the mode's side and
        `DefaultTheme`/`DarkTheme` on the other; `ColorMode`, `SystemColorMode`, `IsDarkModeEnabled`;
        `SetDefaultFont` for every control without a font of its own, before the first form opens.
        `ApplicationColorModeTests`, `WinFormsColorModeTests`
  - [x] Per-subtree theme (#201): `Control.ThemeOverride`, ambient like `Font` (nearest wins), for owner-drawn
        paint, native widget colours and unset colour fallbacks; setting it repaints the subtree, a realized
        control moved under one adopts it. `Application.SystemTheme` / `SystemThemeChanged` expose the
        desktop's own theme while the application themes itself. `ThemeOverrideTests`
  - [x] Native widgets take the application theme's colours when none are set (#122): field
        colours for editors and lists, control colours for captions, buttons and the window;
        explicit or inherited colours win; nothing is pushed under the backend's own theme; a
        run-time switch re-applies. Pinned by `NativeThemeColorTests`, and on Win32 through the
        `WM_CTLCOLOREDIT` round trip by `Win32NativeThemeColorTests`.
  - [x] GTK widgets wear the application's theme (#1198): faces, check and radio glyphs, the parts of a combo box and its
        open list, editors, lists, group boxes, sliders, bars and links, whatever the desktop's theme draws; for
        `Application.Theme` and `ThemeOverride`, at run time too, and a control's own colours win. The desktop's settings and
        GTK's own dialogs stay as they are. `GtkWidgetThemeTests`, `NativeThemeColorTests`
  - [ ] Win32 buttons wear the application's theme (#1208): the face and caption of a native push button, check box, radio
        button and group box are drawn in the theme's colours, as their painted twins are, for `Application.Theme` and
        `ThemeOverride`, at run time too; without a theme of the application the visual style draws them as before. The
        windows stay the stock ones (input, screen readers) and no setting of the desktop is touched. The arrow of a combo
        box and the scroll bars of editors and lists keep the desktop's look. `Win32WidgetThemeTests`, `WidgetFaceTests`.
        Open: a picture on Windows of every native widget under `DarkTheme` (seen under Wine so far)
- [x] Reduced motion: `SystemInformation.ClientAreaAnimation` (Win32 `SPI_GETCLIENTAREAANIMATION`, GTK
      `gtk-enable-animations`, macOS `accessibilityDisplayShouldReduceMotion`) via the default-implemented
      `IPlatformBackend.ClientAreaAnimation`; true when unknown or before any backend is registered (#84)
- [x] The rest of WinForms' `SystemInformation` (#769): the window, menu and icon metrics, the `SPI_GET*` switches,
      the `Get…ForDpi` methods, `ScreenOrientation`, `BootMode`, `Arrange…`, `Network`, `UserInteractive`, and
      `PowerStatus` with `PowerLineStatus`/`BatteryChargeStatus`; `OSFeature`/`FeatureSupport` (by object, by name without
      reflection, by `SystemParameter`) and `SecurityIDType`. Through `IPlatformBackend.GetSystemMetric` and
      `GetSystemMetricForDpi`: Win32 natively, GTK animations, font smoothing, network and the Linux power supplies,
      macOS animations and the power line; otherwise the Windows defaults (`SystemInformationSettingsTests`, converted
      unguarded in `WinFormsSystemInformationTests`)
- [x] Lite rendering mode (#276): `Application.RenderingMode` = `Full` | `Lite`.
      - Lite has no animations: the animation clock is held, animated images show their first frame,
        tooltips do not fade.
      - It skips decorative anti-aliasing: Win32 skips GDI+ smoothing, GTK sets the Cairo antialias to
        none, Cocoa calls `CGContextSetShouldAntialias(false)`, and text is untouched.
      - Every owner-drawn paint goes through a wrapper that flattens gradients and skips shadows, with
        zero allocation per paint.
      - Tint caches are smaller.
      - No extra buffer is added where GTK/AppKit already buffer; Win32 keeps its only buffer.
      - `AutoRenderingMode` + `LiteModeTriggers` (remote session, reduced motion) choose Lite automatically
        from `IPlatformBackend.IsRemoteSession`: Win32 `SM_REMOTESESSION`, GTK SSH or network `DISPLAY`
        heuristics, none on Cocoa.
      - The backend hears the mode via `IPlatformBackend.SetLiteRendering`.
      - Pinned by `LiteModeTests`.
- [x] Lite-mode screenshots: the demo takes `--lite` (and `--auto-lite`), and the Windows CI leg shoots the
      gallery a third time in Lite mode (`windows-screenshots-lite`)
- [ ] Lite-mode strips on the GTK autopilot and macOS probe legs
- [~] DPI: `GetDpiScale` + `Control.LogicalToDevice` groundwork done; GTK pins native
      widget text to the owner-drawn 96-DPI font-map baseline so labels match native
      controls on HiDPI screens; per-monitor rescale-on-move pending.
- [x] Double-buffered Win32 canvas (memory-DC blit; GTK cairo-buffered by design),
      invalidation regions honored end-to-end, `HitTest` helper; steady-state repaint allocates
      0 bytes (asserted) after de-allocating the GDI/Pango paint paths (cached brushes/pens/
      fonts/layouts, reused graphics + event args).
- [x] Text never paints outside its rectangle: GDI `DrawTextW` clips (pinned by a real-DIB pixel
      test), Cairo/Pango and CoreText push a clip only when the measured text overflows (Cairo
      pixel test on Linux). `IGraphics.DrawText(…, TextTrimming.Ellipsis)` and
      `IGraphics.Ellipsize` shorten to the longest grapheme-whole prefix + "…" via the shared,
      memoized `TextTrim` search — default interface members, so every backend agrees (#89).
- [x] `IGraphics.FillGradient` (vertical/horizontal, alpha interpolated, optional radius) and
      `IGraphics.DrawShadow` (offset, blur, opacity) — default interface members composed from exact
      per-row spans and stacked translucent rounded layers, so the geometry is identical on every
      backend; real-GDI pixel tests pin both (#82).
- [x] `DrawEllipse`/`FillEllipse` and `Draw`/`FillRoundedRectangle` (GDI `RoundRect`,
      Cairo arc paths, CoreGraphics `CGContextAddArcToPoint`) — ToggleSwitch pill is one rounded rect.
- [x] Anti-aliased curves and slants on Win32 (#81): ellipses, rounded rectangles and slanted lines go
      through the GDI+ flat API (`[LibraryImport]`, `SmoothingModeAntiAlias`, `PixelOffsetModeHalf`), so
      their edge pixels blend by coverage as on Cairo; rectangles and horizontal/vertical lines stay on
      GDI, pixel-exact. GDI drawing remains the fallback when GDI+ cannot start. Pinned by
      `Win32SmoothShapeTests` (blended edges, exact sides, clip and viewport origin honoured).
- [x] Path primitives (#66): `DrawPolyline`/`DrawPolygon`/`FillPolygon` over `ReadOnlySpan<Point>`
      (nonzero winding), `DrawBezier`, and `DashStyle` (`Dash`, `Dot`, `DashDot`, `DashDotDot`, in
      multiples of the thickness) on `DrawLine` and every stroke, the phase running on across corners.
      Default interface members compose them allocation-free from lines and rectangles; GDI+, Cairo and
      Core Graphics draw them as native anti-aliased paths. Pinned headlessly by `PathPrimitiveTests`
      and on real surfaces by `Win32SmoothShapeTests` and `GtkPathPrimitiveTests`.
- [x] Paths of several figures (#470): `IGraphics.FillPath(Color, ReadOnlySpan<Point>,
      ReadOnlySpan<int> figureLengths, FillMode = Alternate)` fills closed figures as one shape by the
      even-odd (`Alternate`, a figure inside another is a hole, as in a GDI+ `GraphicsPath`) or nonzero
      (`Winding`) rule. The default member composes it allocation-free from rectangles; GDI+
      (`GdipFillPath`), Cairo (`cairo_set_fill_rule`) and Core Graphics (`CGContextEOFillPath`) fill it
      natively, and the headless recorder logs it as one `fillpath` operation. Pinned by
      `PathPrimitiveTests`, `GtkPathPrimitiveTests` and `Win32SmoothShapeTests`.
- [x] Pattern fills (#572): `IGraphics.FillPath(in PixelPattern, ReadOnlySpan<Point>, ReadOnlySpan<int>
      figureLengths, FillMode)` fills a path with a picture: a `PixelPattern` (a `ref struct` over straight-alpha
      ARGB pixels, a `Matrix3x2` from its pixels to the surface's, and a `PatternWrap` with GDI+'s `WrapMode`
      names and values: tiled, mirrored every other tile in x, y or both, or clamped). The default member fills
      it allocation-free from rectangles, one per run of equal colour sampled at the pixel centres; GDI+ fills
      it with a texture brush over the pinned pixels, Cairo with a surface pattern (`CAIRO_EXTEND_REPEAT` or
      `NONE`), Core Graphics with a tiled image under the path's clip; the headless recorder logs one
      `fillpattern` operation and keeps the pattern; the mirrored, Lite and designer-zoom surfaces forward it.
      `IImage.TryCopyPixels(Span<int>)` (additive, default `false`) reads an image's pixels back on every backend
      and from a bitmap surface. Pinned by `PatternFillTests` and, on GDI+, Cairo and Core Graphics, by
      `NativePatternFillTests`.
- [x] `SystemIcons` (#733): `Application`, `Asterisk`, `Error`, `Exclamation`, `Hand`, `Information`, `Question`,
      `Shield`, `Warning`, `WinLogo` as the platform's own 32-pixel icons through `IPlatformBackend.GetSystemIcon` —
      Win32 `LoadIconW`/`DrawIconEx`, the GTK icon theme, Cocoa alert and application icons — shared per backend, a
      themed glyph where the platform has none; mapped from `System.Drawing.SystemIcons` (`SystemIconsTests`, real
      icons under xvfb, on Windows and on macOS; `WinFormsConversionTests`)
- [x] `IImage.ExtractAssociatedIcon(filePath)` (#733) as `Icon.ExtractAssociatedIcon`: full path, null/empty/missing
      file throw as in Windows Forms; `IPlatformBackend.GetFileIcon` — Win32 `ExtractAssociatedIconW`, GTK GIO
      `standard::icon` through the icon theme, Cocoa `iconForFile:` — at 32 pixels (`ExtractAssociatedIconTests`, real
      icons under xvfb, on Windows and on macOS; `WinFormsConversionTests`)
- [x] Off-screen bitmap surface (#66): `IPlatformBackend.CreateBitmapSurface(width, height,
      background)` returns an `IBitmapSurface` — an `IImage` with an `IGraphics` over a backend bitmap,
      drawn through the ordinary `DrawImage` path and read back with `CopyPixels(Span<int>)` as ARGB
      (for PNG export by the application's encoder). Win32: 32 bpp DIB section + memory DC; GTK: Cairo
      image surface; Cocoa: `CGBitmapContextCreate`; headless: a recording surface; the default
      member throws `NotSupportedException`. Decided: a surface is always opaque — filled with an
      opaque background, read back with alpha 255 — because GDI writes alpha 0 into a DIB; so
      `DrawText` (ClearType too) works on every backend. Pinned by `BitmapSurfaceTests` (headless) and
      `NativeBitmapSurfaceTests` (real Cairo on Linux; the same assertions on GDI and CoreGraphics
      under the Windows and macOS runners).
- [x] Native-style primitives drawn via theme (`GlyphRenderer`): push button face, check/radio,
      progress fill, sort arrow, row marker, combo arrow, header cell, focus ring, selection
      highlight — adopted across the owner-drawn controls; scrollbars via the shared renderers.
- [x] **The platform's visual style draws the parts** (#129): `IGraphics.DrawThemePart(ThemePart,
      ThemePartState, Rectangle)` asks the backend to draw these parts as its stock controls do:
      check box, radio, scroll-bar arrows/track/thumb, tree glyph, header item, combo button, spin
      buttons, progress track/fill. It is a default interface member answering `false`, so a backend
      without a renderer keeps the toolkit's own drawing.
      - **Win32 with visual styles on** (XP, Vista/7, 10/11, whichever style the desktop runs): parts
        come from uxtheme via `OpenThemeDataForDpi` at the surface's own DPI.
      - **Win32 under the classic theme**, or with styles off for the app (`STAP_ALLOW_CONTROLS`
        clear, or a ComCtl32 below 6): `DrawFrameControl`/`DrawEdge`, the 2000-era faces.

      The check glyph's size follows the style (`ITheme.CheckBoxSize`), so painted and stock check
      boxes line up at any DPI. Pinned pixel for pixel against `DrawThemeBackground`/`DrawFrameControl`
      by `Win32VisualStylesTests`, and by `ThemePartTests` headlessly.
  - [x] **Every part drawn by hand** (#763): the parts also cover push button (with the default
        button), group box, text field (focused, read-only), vertical progress track and fill, track-bar
        tracks and thumbs (plain and pointing up, down, left, right), tab item and pane, scroll-bar size
        box and grippers; Win32 maps each to its uxtheme class, part and state, and to `DrawFrameControl`
        or `DrawEdge` under the classic theme where one exists. `ThemeParts.Draw(theme, part, state,
        bounds)` draws the platform part, else the toolkit's rendering from `ITheme`, allocation-free, so
        code that paints a part by hand (the WinForms control renderers) matches the controls beside it
        on every backend (`ThemePartDrawTests`, `Win32VisualStylesTests`).
  - [x] **Win32 binds the themed ComCtl32 version 6 without an application manifest** (#602): the
        backend activates a Common-Controls 6.0 activation context (shell32's manifest resource) on each
        UI thread before it creates a window, as Windows Forms' `EnableVisualStyles` does, so a converted
        or unmanifested application gets themed buttons, group boxes and edits. Pinned by
        `Win32CommonControlsTests` (`BCM_GETIDEALSIZE`, which only a version 6 button answers, in the
        manifest-less test host and on a second UI thread).
  - [x] **An application theme paints its own chrome** (#425): while `Application.Theme` is set to a
        theme that is not the backend's own, every part with a theme-colour equivalent is declined
        (`ThemeParts.TryDrawThemePart`, the one gate every call site goes through) and painted from
        `ITheme`, so a part and its caption share a theme: the grid's header cells fill from
        `HeaderBackground` like the filler beside them. With no application theme, or the backend's
        own instance assigned, the platform parts stay. A checked Ribbon toggle is a selection chip
        (`SelectionBackground`, `Accent` outline, `SelectionText` caption). `ApplicationThemePartTests`
- [x] **Native children on painted surfaces show the surface behind them** (#129). A stock check box,
      radio button, label or link label sits on whatever its owner-drawn parent paints there: a
      gradient, a tab body, a picture. A flat system colour is not painted over it.
      - The surface answers the child's `WM_CTLCOLOR*` by painting itself into the child's DC
        (shifted to the child, clipped to it) and handing back a hollow brush.
      - It also answers `WM_PRINTCLIENT`, so `PrintWindow` and the themed controls' own parent
        painting work too.
      - A child with a back colour of its own keeps its brush, and editors keep their field.
      - The clip matters under the classic theme: stock statics and buttons paint with their
        parent's DC (`CS_PARENTDC`), and an unclipped surface covered their siblings.
      - A promoted `GroupBox` leaves its frame and caption to the stock widget, so the surface's
        printed background does not show them twice.
      - Pinned by `Win32ParentBackgroundTests` and `NativeGroupBoxPromotionTests`.
- [~] Shared icon+text content layout helper (`ContentLayout` + `TextImageRelation`): pure
      geometry, matrix-tested; adopted by CheckBox/RadioButton/GroupBox caption/PictureBox/IconLabel,
      by `Label` — which leaves its native widget for the painter rather than dropping the image, and
      is the first caller to lay out a *mnemonic-aware* caption through it, underline and all — and by
      the native Button peers (platform limit documented: a Win32 button renders image-only or
      text-only, not both). Item-cell adoption is still pending.

---

## 6. Data binding internals — `[ ]` planned beyond the primitive

- [x] `PropertyBinding<T>` primitive (delegates, no reflection).
- [x] **Lambdas everywhere**: every binding/configuration surface accepts plain `Func<>`/`Action<>`
      lambdas — `ValueSelector`, `ImageSelector`/`ImageIndexSelector`/`ImagesSelector`,
      `CellStyleSelector`, `ReadOnlyCellSelector`, `EnabledSelector`, `DisplaySelector`,
      `TooltipSelector` — never string member names, never `Expression<>` trees (none exist in Core;
      enforced by the no-reflection rule, exercised by the binding and column-type tests).
- [x] Source-generated `[Bindable]`/property-accessor generator so `DataSource`+`DisplayMember`
      resolve member getters at **compile time** (keeps list binding reflection-free/AOT-safe). The
      generated `GetMemberAccessor` is a `switch` from name to a static lambda reading that property, and
      the control surface is `ComboBox.SetDataSource<T>(items, displayMember, valueMember)` /
      `ListBox.SetDataSource<T>(items, displayMember)` constrained to `T : IBindableMembers` — a static
      abstract interface member, so the lookup is reached from the type argument without ever naming a
      `Type`. A name the model does not have throws at the call that named it, rather than binding blank
      the way the reflection-based libraries this shape is borrowed from do. Diagnostic `NFG004` covers a
      `[Bindable]` class that is not a non-nested partial.
- [x] `ObservableList<T>` with granular change events — add/remove/replace/reset, plus `Move`
      (`ListChangeType.Moved` carrying `OldIndex` + `Index`) and the read-only `IReadOnlyObservableList<T>`
      view for consumers that observe but do not mutate.
- [x] Format/parse converters: `PropertyBinding<TSource, TTarget>` delegate pairs, two-way.
- [x] Binding fallbacks (`BindingFallback<T>`): default value when the source read throws,
      null-replacement when it yields `null` — source→target path, per binding, reflection-free.
- [~] Validation hooks: `ObservableObject.SetError`/`GetError`/`ErrorsChanged` + per-binding
      `onError` callback done; full `INotifyDataErrorInfo` + built-in control error visuals
      deliberately out (display is the app's callback)
- [x] Binding to nested paths via chained typed selectors (`BindingPath.Chain`, re-subscribes on middle-object swap; one-way).
- [x] Routed commands (`RoutedCommand`, `CommandBinding`, `InputBinding`, `ApplicationCommands`, `CommandRequery`; `RoutedCommandTests`, #485): they
      go from the focus or a target outwards to the form, text boxes answer the editing ones, keys and clicks start them, and
      `Enabled` follows on idle without a repaint when nothing changed. No field on `Control`.
- [x] Binding along a path of any length from the data context, another object or another control, both ways, with the update on each
      change, on validation or on demand (`BindPath`, `PathBindingTests`, #484); `SetDataSource(source, selectFirst)`, and the selection stays on
      its item when an `ObservableCollection<T>` changes.

---

## 7. Control inventory & checklist

Per control, the sub-boxes are the acceptance criteria. `native`/`owner` marks the intended
strategy (may differ per platform; note exceptions inline).

### 7.1 Foundation
- [x] `Application` (`Run`, `Exit`, backend selection)
- [x] `Application.Exit` closes the open forms as Windows Forms does (#620): every open form hears
      `FormClosing` with `CloseReason.ApplicationExitCall` (an MDI container's children first, with
      `MdiFormClosing`); one cancel keeps them all open and the loop running, and `Exit(CancelEventArgs)`
      tells the caller. Otherwise every form closes (`FormClosed` with the same reason) and the loop ends.
      Only the forms of the running loop's backend take part: one a finished loop left open cannot veto.
- [x] An application that ends itself early or from elsewhere does end (#705): `Exit` or `Close` in the main form's
      `Load` returns from `Run` without starting a loop, a dialog that closes itself or sets its `DialogResult` in `Load`
      returns from `ShowDialog` (`Modal` is already true there), `Exit` on a worker thread asks and closes the forms on
      the loop's thread, and a verdict `FormClosing` refused is forgotten, so the close box answers `Cancel` afterwards.
      Owned forms close with `ApplicationExitCall` on Win32 too; a macOS loop started after a quit keeps its dialogs
      open (`ApplicationExitTests`, `GtkApplicationExitTests`, `Win32ApplicationExitTests`, the gallery's shoot run).
- [x] GTK: a window peer let go inside the window's "destroy" signal disconnects its handlers before it frees the
      handle they find it by (#705, `GtkApplicationExitTests`).
- [x] `Application.Run(form)` ends with that form alone, as in Windows Forms (#620): a form shown beside it
      closes without ending the loop, on every backend (the core hands each window peer its `SetQuitsOnClose`).
      `Form.QuitsOnClose` now matters on the main form only: `false` keeps the loop running after it closes,
      until `Application.Exit` (`ApplicationExitTests`).
- [x] The end of the desktop session reaches the forms (#1009): `FormClosing` with `CloseReason.WindowsShutDown` asks each
      open form up to the first that cancels, `FormClosed` with the same reason follows when the session ends, and the
      loop ends. Win32 `WM_QUERYENDSESSION`/`WM_ENDSESSION`, the GNOME and Xfce session managers over D-Bus on GTK,
      KDE Plasma's over XSMP and the desktop portal for a sandboxed application (#1026), `applicationShouldTerminate:`
      with the quit event's reason on Cocoa. `CloseReason.TaskManagerClosing` is a bare `WM_CLOSE` on Win32 and is never reported elsewhere
      (`SessionEndTests`, `Win32SessionEndTests`, `GtkSessionEndTests`, `GtkXsmpSessionEndTests`, `CocoaSessionEndTests`, the macOS probe;
      `docs/backends.md`).
- [x] `ApplicationContext`, `Application.Run()`, `Run(ApplicationContext)`, `ExitThread` and `ThreadExit` as in
      Windows Forms (#733): the loop runs until the context's `ThreadExit`; closing `MainForm` calls
      `OnMainFormClosed`, which ends it unless a derived context moves `MainForm` on; `Run()` without a form runs
      until `ExitThread` or `Exit`, which end the loop through the context; `Application.ThreadExit` follows the
      loop; disposing the context disposes its main form. The core ends the loop on every backend, so no window
      peer quits by itself (`ApplicationContextTests`, `ApplicationExitTests`; on a real Win32 or GTK loop
      `NativeApplicationContextTests`). The importer keeps a WinForms `ApplicationContext` as it is
      (`WinFormsConversionTests`; corpus `potplayer-tray`).
- [x] Unhandled UI-thread exceptions (#609): an exception escaping an event handler the loop dispatched
      (a form's `Load` or `Shown`, a window or timer procedure on Win32, a signal or source handler on GTK,
      a callback or posted action on Cocoa) goes to `Application.ThreadException`, or without a subscriber
      to the `ThreadExceptionDialog` (Details / Continue / Quit, the Windows Forms layout and texts); the
      loop goes on and a form whose `Load` threw still shows. `Application.SetUnhandledExceptionMode`
      (thread and application scope, `Automatic` letting an attached debugger stop at the throw),
      `Application.OnThreadException`; the importer maps `ThreadExceptionDialog` and
      `UnhandledExceptionMode`. `ApplicationThreadExceptionTests`, `NativeThreadExceptionTests`
- [x] Exceptions never unwind through native frames (#578): every callback GTK 3 or Cocoa calls into
      (`[UnmanagedCallersOnly]`: signal, source, class, delegate and accessibility callbacks) and every Win32 site that
      reported through `ThreadException` ends in one boundary, `Application.OnNativeCallbackException`. When the mode
      catches, it goes to `ThreadException` as before. Under `UnhandledExceptionMode.ThrowException` the exception is
      kept and the loop it was thrown in ends: the innermost modal dialog closes, or the main loop quits. Then
      `ShowDialog`, `DoEvents` or `Application.Run` rethrows it with its original stack, so it reaches the code that
      started the loop, as in Windows Forms. `NativeCallbackBoundaryTests` checks every callback of the GTK and Cocoa
      backends; behaviour headless (`ApplicationThreadExceptionTests`) and on the GTK loop (`NativeThreadExceptionTests`).
- [x] The remaining WinForms `Application` members (#769): `CommonAppDataPath`, `LocalUserAppDataPath`,
      `UserAppDataPath` (created when missing), `CommonAppDataRegistry`/`UserAppDataRegistry` (WinForms package,
      Windows only), `CurrentCulture`, `CurrentInputLanguage`, `Restart` (cancelled by a form that refuses to close),
      `EnterThreadModal`/`LeaveThreadModal` around the outermost `ShowDialog`, message box or common dialog,
      `RegisterMessageLoop`/`UnregisterMessageLoop`, `RaiseIdle`, a public `FilterMessage`, `AllowQuit`,
      `UseVisualStyles`, `HighDpiMode`, `SafeTopLevelCaptionFormat` and `SetSuspendState` (Win32 `powrprof`, GTK
      logind, not on macOS). `ApplicationWinFormsMembersTests`, `WinFormsApplicationMembersTests`.
      `VisualStyleState` (WinForms package): client and non-client areas until set; `VisualStyleRenderer.IsSupported`
      follows the client area as in WinForms (`ApplicationVisualStyleStateTests`).
- [x] Message filters (#578): `Application.AddMessageFilter`/`RemoveMessageFilter` with
      `IMessageFilter.PreFilterMessage(ref Message)`; the first filter that answers true swallows the message.
      `Message` carries `HWnd`, `Msg`, `WParam`, `LParam` and `Result` (`Message.Create`). Win32 offers every
      message its loops (`Run`, a modal dialog, `DoEvents`) take from the queue, before any toolkit routing. GTK
      (a GDK event handler ahead of `gtk_main_do_event`) and Cocoa (the loop, ahead of `sendEvent:`) synthesize
      the common input messages from their events: `WM_KEYDOWN`/`WM_KEYUP` (`WM_SYSKEY…` with Alt), `WM_CHAR`
      (`WM_SYSCHAR`), `WM_MOUSEMOVE`, the left, right, middle and X button down/up/double-click messages,
      `WM_MOUSEWHEEL` and `WM_MOUSEHWHEEL`, with Windows' `wParam`/`lParam` packing; a swallowed message drops the
      whole platform event. Without a filter nothing is synthesized. `MessageFilterTests` (headless),
      `GtkMessageFilterTests` (real GTK).
- [x] `WndProc` on owner-drawn controls (#578): `protected virtual void WndProc(ref Message m)` receives the
      message model of the message filters for the control's own input on every backend: `WM_KEYDOWN`/`WM_KEYUP`
      (`WM_SYSKEY…` with Alt), `WM_CHAR` (`WM_SYSCHAR`), `WM_MOUSEMOVE`, the left, right, middle and X button
      down/up/double-click messages and `WM_MOUSEWHEEL`, after the form's dialog keys and a drag in flight, before
      the control's own handling. `base.WndProc(ref m)` runs that handling at once, so an override that does not
      call it swallows the input; no allocation, no new `Control` field. The importer keeps a WinForms `WndProc`
      override on a control that becomes owner-drawn when every message it tests `m.Msg` against is one of
      those, and reports it under `#if WINFORMS_ORIGINAL` otherwise (another message, a range or a computed
      test). `DefWndProc` on an owner-drawn control skips the control's handling, as `DefWindowProc` would.
      `WndProcTests` (headless), `WinFormsCustomControlTests`,
      runtime corpus `HotkeyPad.cs`.
- [x] `WndProc` and `DefWndProc` on forms and native controls (#578): `Control.WndProc(ref Message m)` and
      `Control.DefWndProc(ref Message m)` are protected virtuals on every control. On Win32 a form or native control
      gets every message its window receives (the form's window procedure, the native control's subclass) before
      the toolkit's handling. `base.WndProc` runs the toolkit's handling and the platform's, and `DefWndProc` the
      platform's own procedure only (`DefWindowProc`, `DefSubclassProc`); either leaves its answer in `m.Result`.
      GTK 3 and Cocoa have no window messages. There a form or native control gets the input messages the message
      filters synthesize for it (the same set and packing), after the filters. `base.WndProc` and `DefWndProc` both
      let the platform handle the event, and an override that calls neither swallows it. An owner-drawn control keeps
      the input model of its canvas on every backend. On GTK and Cocoa the controls that receive messages are found
      by handle in a static table, climbing from a widget inside a control to the control, so no `Control` field is
      added and a control pays only while it is realized; Win32 peers know their control. The importer keeps
      a form's or native control's `WndProc` and its `DefWndProc` calls. It reports, without guarding, an override
      that tests messages outside the input set, because those arrive only on Win32. `WindowMessageTests`
      (headless), `Win32WndProcTests` (Windows), `GtkMessageFilterTests` (real GTK), `WinFormsCustomControlTests`,
      runtime corpus `NoPasteBox.cs`.
- [x] `NativeWindow` (#1030, `NativeWindowTests`): watches the messages of a control's handle before its `WndProc`, the
      last window assigned first, on every backend the set of [backends.md](backends.md); it creates no window.
- [x] What custom controls inherit from WinForms' `Component` and drop-downs (#1030, `ComponentMembersTests`,
      `ToolStripDropDownLookTests`, `SuiteCompatTests`): `Events` (an `EventHandlerList` made on first use, no `Control`
      field) and `DesignMode`, `Invalidate(bool)`, the `(IContainer)` constructors, WinForms' `MouseEventArgs` order; a
      drop-down's renderer, colours, font, size, name and enabled state, `IToolStrip.Renderer` and `RenderMode`; in the
      compatibility package `Control.DropDownParent`, `DragEventArgs.DataObject` and `Graphics.DrawImage(image, points)`.
- [x] `Control` base (Bounds/Location/Size/Left/Top/Width/Height, Visible, Enabled, Text, Parent,
      Controls, Click/TextChanged, realize/peer lifecycle)
- [x] `ControlCollection`
- [x] Backend abstraction (`IPlatformBackend`, peer interfaces, `BackendRegistry`)
- [x] `Timer` (WinForms-shaped, `ITimerPeer`: WM_TIMER on Win32, `g_timeout` on GTK, fireable
      headless fake; deferred arm until a backend runs) — drives marquee/caret/tooltip/autorepeat
  - [x] macOS: a busy loop leaves one tick waiting, not all it missed, and a waiting key or mouse button goes before it,
        as with `WM_TIMER` (#1094, `CocoaTimerTests`, `CocoaRuntimeServicesTests`)
- [x] Popup surface (`IPopupPeer : ICanvasPeer`: WS_POPUP + capture light-dismiss on Win32,
      `GTK_WINDOW_POPUP` + seat/GTK grabs; `ShowAt`/`Hide`/`Dismissed`; `Control.PointToScreen`)
      — hosts ComboBox drop-downs, menus, tooltips, calendar fly-outs; `Control.CreatePopup()` hands
      application code the same owned, light-dismiss surface (#52)
- [x] `Component`/`IContainer` designer-free model (Timer/ToolTip/NotifyIcon/ContextMenuStrip are components; `Container` disposes in reverse order; every component, and `ImageList`, carries a caller `Tag`, #463)
- [x] `Cursor`/`Cursors` + ambient `Control.Cursor` (WM_SETCURSOR / gdk named cursors; LinkLabel hand);
      `Cursor.FromBytes` builds a custom bitmap pointer from a `.cur` (hotspot honoured), an `.ani`
      (first frame) or any still image, realized natively (`gdk_cursor_new_from_pixbuf` / `CreateIconIndirect`);
      `Cursor.Position` reads the pointer in screen coordinates (`GetCursorPos` / GDK seat pointer /
      `NSEvent.mouseLocation`) via `IPlatformBackend.GetCursorPosition`
  - [x] WinForms' remaining cursor members (#769): `new Cursor(Stream)`/`(string)`, `HotSpot`, `Size`, `Tag`,
        `Dispose()`, `==`/`!=`; `Position` settable (`SetCursorPos` / `gdk_device_warp` / `CGWarpMouseCursorPosition`
        through `IPlatformBackend.SetCursorPosition`), `Clip` (`ClipCursor` on Win32, kept elsewhere), `Hide()`/`Show()`
        (a transparent cursor over every open form, counted); `Cursors.NoMove2D`/`NoMoveHoriz`/`NoMoveVert`, the
        `Pan…` shapes and `UpArrow` as core-drawn bitmap cursors; `Draw`/`DrawStretched` in the compatibility package;
        the HCURSOR members, `new Cursor(Type, string)` and `CursorConverter` out of scope with their reasons
        (`CursorMembersTests`, converted unguarded in `WinFormsCursorMembersTests`).
- [x] Focus model — `Focus()`/`Focused`/`CanFocus`, `TabIndex`/`TabStop` (defaults follow the
      control kind), WinForms event order (Enter→GotFocus / LostFocus→Leave with container-chain
      crossing), `Form.ActiveControl` + initial focus, Tab/Shift+Tab navigation through nested
      containers, `IsInputKey` claims (and `PreviewKeyDown` with `IsInputKey` from outside the control,
      #51), form-wide menu shortcuts + Alt-mnemonic bar activation
  - [x] Win32 push buttons, check boxes and radio buttons report the focus (#1048): `Focused`, `Enter`/`GotFocus`,
        `LostFocus`/`Leave`, `Form.ActiveControl` and focus-change validation follow them; a fast double click clicks
        twice, Tab leaves them on a form and in a drop-down, a press on a radio button selects it on the release, and a
        button keeps the focus when it becomes the default or gets another picture (`Win32ButtonFocusTests`,
        `Win32DropDownHostedControlTests`)
  - [x] Dialog keys on focused native widgets (#1061): one route from every widget's peer to the form's or the
        drop-down's dialog keys, the form's preview and `KeyDown`, before the widget acts. Enter clicks the focused
        button when it goes down and reaches the `AcceptButton` from anything else, Escape the `CancelButton`,
        Tab/Shift+Tab leave a native list, combo box, track bar and link in the core's order; an open list, a
        multi-line box and a `PreviewKeyDown` claim keep theirs. A Win32 track bar and link and a GTK list and combo
        box report the focus (`WidgetKeyTests`; the same steps in real windows in `GtkDialogKeyTests`,
        `Win32DialogKeyTests` and, on Windows and macOS, the gallery's shoot run)
  - [x] `KeyPress` and `KeyUp` on focused native widgets (#1075): a button, check box, radio button, list, combo box,
        track bar and link raise them after `KeyDown` on every backend, the form first with `KeyPreview`. As in Windows
        Forms the character follows a `KeyDown` that was only handled, `SuppressKeyPress` drops it, a key the dialog took
        types none, and a Tab's `KeyUp` goes to the control it went to. A button clicks when Space goes up. Shift+Enter and Shift+Escape click the dialog buttons, F4 and Alt+Down open
        the list of a native combo box on every backend, the arrows of a GTK list go on from a `SelectedIndex` set by
        code, and a scroll bar takes the focus as in Windows Forms, no tab stop, its keys scrolling (GTK's and AppKit's own
        bars take none) (`WidgetKeyTests`; the steps in real windows as above;
        `Win32ScrollBarFocusTests`, `ScrollBarTests`)
  - [x] Characters on focused widgets as in Windows Forms (#1092). A character goes through `IsInputChar` first: a control
        that takes none (button, check box, radio button, link, track bar, scroll bar, switch) hands it to
        `ProcessDialogChar` up its parents, so the plain letter activates the mnemonic, the innermost container's first,
        starting after the focused control, before any `KeyPress`; Space never does. Text boxes, editors, lists, combo
        boxes, grids, trees and a custom owner-drawn control keep every character, and a menu or tool strip takes a letter
        only from Alt or while the keyboard is on it. A check box's or radio button's mnemonic focuses it as well. A button
        raises `Click` for Space before its `KeyUp`; `Handled` there comes too late to stop it, the form's preview does not.
        A `KeyChar` a handler assigned reaches the widget on every backend, and a letter typed on a GTK list or combo box
        selects the next item starting with it instead of opening GTK's search box (`DialogCharacterTests`,
        `WidgetKeyTests`, `GtkTypeAheadTests`; the steps in real windows as above)
  - [x] Letter search in the painted `ListBox` and `CheckedListBox` (#1130): a typed character selects the next item starting
        with it, ignoring case and wrapping, from the caret on; each character searches on its own however quickly they
        follow, as the native `LISTBOX` and `COMBOBOX` do and the combo box did already. `MultiExtended` selects only that
        item, `MultiSimple` and `None` move the caret, no match changes nothing, and Space toggles in `MultiSimple` instead
        (`ListBoxLetterSearchTests`)
  - [x] Letter search in `ListView`, `TreeView` and `TreeListView` (#1130), as measured on the native controls: characters less
        than a second apart form one text and the first item starting with it is selected, ignoring case and wrapping, the
        current one included; one character, or the same one repeated, goes to the next item instead. No match changes
        nothing and the text goes on. The tree searches the visible nodes (`ByKeyboard`) and leaves out spaces; the list
        view searches by index, takes a space after the first character (Space then toggles nothing), selects only the
        found item and asks `SearchForVirtualItem` in `VirtualMode`. Not while a label is edited (`LetterSearchTests`)
  - [x] A native GTK list with nothing selected keeps nothing selected when it gets the focus, by code, Tab or a click, and
        raises no `SelectedIndexChanged` for it; the first arrow key then selects its first row (#1130)
        (`GtkListFocusTests`)
- [x] Tab order and page switching: Tab/Shift+Tab walk the flattened order; `Ctrl+Tab`/`Ctrl+Shift+Tab`
      cycle the innermost enclosing `TabControl`'s pages from anywhere inside them, and are not swallowed
      when there is none; `SelectNextControl(control, forward, tabStopOnly, nested, wrap)` (on any container) drives the
      same traversal from code.
- [~] Keyboard — public `KeyDown`/`KeyUp`/`KeyPress` on every `Control`, raised before the control's own
      `OnKey…` handling (a `Handled` handler keeps the key from the control): owner-drawn surfaces raise
      all three, hosted-editor composites (editable `ComboBox`, `SearchBox`, up-downs, path pickers) and a
      native `TextBox` raise `KeyDown` (#71), a native `TextBox` and the editable `ComboBox` and up-downs all
      three (sub-box below); mnemonics/accelerators via the
      form dialog-key chain done; a native `TextBox` now previews its keys through that chain over the
      peer key seam (Enter → `AcceptButton`, Escape → `CancelButton`, Tab/Shift+Tab navigation, menu
      shortcuts), with `AcceptsReturn`/`AcceptsTab` keeping the key for a multiline editor. The other
      native widgets offer their keys the same way and raise all three events (#1061, #1075).
  - [x] Key members of WinForms (#769): `KeyEventArgs(Keys keyData)`, `SuppressKeyPress` (sets `Handled`; the
        character is dropped on owner-drawn controls everywhere and on a Win32 `TextBox` through its `WM_CHAR`),
        a settable `KeyPressEventArgs.KeyChar` the later handlers and `OnKeyPress` see,
        `PreviewKeyDownEventArgs.KeyValue`, and `KeysConverter` (WinForms' shortcut text and terms, converted from
        dotnet/winforms) (`KeyEventMembersTests`, converted unguarded in `WinFormsKeyMembersTests`).
  - [x] The control characters Windows types on owner-drawn controls on GTK too: Enter `\r`, Backspace `\b`, Tab `\t`,
        Escape and Ctrl+letter reach `KeyPress` (#755; `GtkKeyMappingTests`, seen in a real window under Xvfb).
  - [~] Typed characters in native text controls (`TextBox`, `MaskedTextBox`, `RichTextBox` and the
        hosted editor of the editable `ComboBox` and the up-downs): `KeyDown` → `KeyPress` → `KeyUp`, as
        in WinForms. `KeyPress` fires once per typed character — an input method's committed text once
        per character, and the control characters Windows types (Enter `\r`, Backspace `\b`, Escape,
        Ctrl+letter); `Handled` keeps the character out of the box, an assigned `KeyChar` is inserted in
        its place. Paste, drop and the program's own writes raise no `KeyPress`. A composite raises the
        events as itself; a key the box took (dialog keys) types nothing. Win32 over `WM_CHAR` (an IME result
        arrives as `WM_IME_CHAR` → `WM_CHAR`), GTK over the editor's
        `insert-text`, Cocoa over `insertText:` of the box's text view and field editor. Tested headless, on
        GTK (real `GtkEntry`/`GtkTextView`/rich view: filter, selection kept, Enter/Backspace, paste) and on
        Win32 (`WM_CHAR`); Cocoa is built, not run. Open: a test for the assigned `KeyChar`, which needs the
        settable `KeyPressEventArgs.KeyChar`.
  - [x] `Keys` carries every Windows Forms OEM key with its VK value and alias (`OemQuestion`/`Oem2`,
        `OemSemicolon`/`Oem1`, … `OemBackslash`/`Oem102`); GTK and macOS map the US punctuation
        symbols (shifted ones through the other level) onto them, and menu shortcuts show the key cap
        (`Ctrl+/`).
- [~] Mouse events on `Control`: `MouseMove`/`MouseEnter`/`MouseLeave` ride the shared pointer
      channel for every control (native widgets and owner-drawn surfaces alike);
      `MouseDown`/`MouseUp`/`MouseWheel`/`MouseDoubleClick`/`DoubleClick` fire for owner-drawn controls
      (double-click detected in core from press timing + slop). Native widgets consume their own
      button/wheel events, so those do not surface for them — the same platform limit as native key
      preview. Event slots ride the lazy pointer relay, so an unhooked control keeps its footprint.
- [x] Property-changed, lifecycle and input events of WinForms' `Control` (#436): `BackColorChanged`,
      `ForeColorChanged`, `FontChanged`, `CursorChanged` (ambient: fanned out to inheriting descendants),
      `EnabledChanged`/`VisibleChanged` (effective value; showing a container reaches the children that
      come into view, hiding does not — the WinForms rule), `RightToLeftChanged` (resolved direction),
      `DockChanged`, `MarginChanged`, `PaddingChanged`, `TabIndexChanged`, `TabStopChanged`,
      `ContextMenuStripChanged`, `ClientSizeChanged` (after `SizeChanged`), public `ParentChanged`,
      `ControlAdded`/`ControlRemoved` (after parenting, `ParentChanged` and the ambient changes a
      reparent causes), `Layout` (`LayoutEventArgs` with the cause, ahead of the engine,
      `PerformLayout(Control, string)`), `Paint` (after an owner-drawn `OnPaint` and in `DrawTo`; not
      raised for native widgets on any backend), `MouseClick` (`Click` → `MouseClick` → `MouseUp`,
      owner-drawn), `MouseHover` (once per entry after 400 ms, every control), `SystemColorsChanged`,
      `DpiChangedBeforeParent`/`DpiChangedAfterParent`, and the ambient `DataContext` with
      `DataContextChanged` and `BindDataContext` as a binding root; `TextBox` gets
      `AcceptsTabChanged`/`BorderStyleChanged`/`MultilineChanged`/`ReadOnlyChanged`, `ToolStripItem`
      `TextChanged`/`EnabledChanged`/`VisibleChanged`. No event when the value stays. Handlers live in
      one `SparseEventList` per control, created on the first subscription — no field per event, the
      §4 budgets unchanged (`ControlChangedEventsTests`, `AllocationBudgetTests`).
- [x] Focus-change validation (#437), the WinForms model: `CausesValidation` (+`CausesValidationChanged`),
      `Validating` (`CancelEventArgs`) / `Validated`; the control the focus leaves is validated, with its
      containers up to the one it shares with the target, when the focus arrives on a control whose
      `CausesValidation` is set — a field left for a Cancel button waits and is validated on the next move.
      `Form.AutoValidate`/`UserControl.AutoValidate` (+`AutoValidateChanged`, `Inherit` = the enclosing
      container's, `EnablePreventFocusChange` at the top): a cancel puts the focus back and the target
      announces nothing (`EnablePreventFocusChange`), lets it go (`EnableAllowFocusChange`), or no focus
      change validates (`Disable`). `ValidateChildren(ValidationConstraints)` (tab order, each container's
      controls first, every control even after a failure) and `Validate()`/`Validate(bool)` on `Form` and
      `UserControl` always validate; a modeless form validates before it closes and presets
      `FormClosing`'s `Cancel`; `Button`/`RadioButton.PerformClick` validates the active control first,
      a click whose press was refused the focus is dropped (`Click` and `MouseClick`, on every
      painted control and platform widget; a `LinkLabel` still raises `LinkClicked`, as in Windows Forms, #537), and a click on a `Button`/`RadioButton`
      that takes no focus (a macOS push button) validates like `PerformClick`. `ToolStripControlHost` forwards `CausesValidation`,
      `Validating`, `Validated`, raised with the item as the sender like all its events (#537). The form runs it from the peers' focus notifications, so Win32, GTK and
      Cocoa share it; Win32 combo and list boxes now report their focus too. The flag is an attached entry
      only when off, the events ride the `SparseEventList`, the arguments are reused: no `Control` field, a
      Tab press allocates nothing (`ControlValidationTests`, `GtkFocusValidationTests`, `FocusModelTests`).
- [x] Windows Forms default sizes (#606): every control with a WinForms counterpart starts at that
      counterpart's `DefaultSize` (dotnet/winforms), so a designer file that sets no `Size` shows the control
      as WinForms does: `Button` 75×23, `CheckBox`/`RadioButton` 104×24, `Label`/`LinkLabel` 100×23,
      `TextBox`/`MaskedTextBox` 100×23, `RichTextBox` 100×96, `ComboBox` 121×23, `ListBox`/`CheckedListBox`
      120×96, `ListView`/`TreeView` 121×97, `Panel`/`GroupBox`/`FlowLayoutPanel`/`TableLayoutPanel`/`TabControl`/
      `TabPage` 200×100, `SplitContainer` 150×100, `Splitter` 3×3, `UserControl` 150×150, `ProgressBar` 100×23,
      `TrackBar` 104×45, `DateTimePicker` 200×23, `NumericUpDown`/`DomainUpDown` 120×23, `PictureBox` 100×50,
      `DataGridView` 240×150, `PropertyGrid` 130×130, `WebView` 250×250 (WinForms' `WebBrowser`). Font-derived
      WinForms heights are their Segoe UI 9 pt values. A GTK button drops the theme's vertical padding and
      minimum size and keeps two pixels of horizontal padding, so the caption of a default 75×23 button fits
      as in WinForms rather than being elided or cut (#621, `GtkNativeSizingTests`); a caption too long for its button
      ends in an ellipsis, also after its text, image or image position changes (#1247, `GtkButtonCaptionTests`). A container that still has only its default size counts
      as not sized yet, as 0×0 did before, and so does everything inside it: its first size (a designer `Size`
      after the `Controls.Add` calls, a dock, a default-sized tab control sizing its pages and later being
      docked) moves no anchored child, and a size assigned equal to the default starts the anchor baseline; a `SplitterDistance` set before the form sizes a split container is clamped
      by that first real size (`DefaultSizeTests`, `AnchorDockTests`, `SplitContainerTests`).
- [x] `BackgroundImage` and `BackgroundImageLayout` (`ImageLayout`: `None`/`Tile`/`Center`/`Stretch`/`Zoom`,
      default `Tile`) with `BackgroundImageChanged`/`BackgroundImageLayoutChanged` (#440). Laid out as WinForms'
      `ControlPaint` lays it out (converted from its MIT source) and painted over `BackColor` behind the
      content: owner-drawn surfaces through `OwnerDrawnControl.PaintBackground` (panels, group boxes, tab
      pages, user controls, labels, buttons (on the face, as are the toggle-look check and radio buttons),
      check boxes, radio buttons, picture boxes under the image,
      split containers, list views with WinForms' untiled default, tool/menu/status strips); a promotable
      control moves to the canvas while it has one; a `Form` hands it to its window, which paints it behind
      the children on Win32 (`WM_ERASEBKGND`), GTK (client layout `draw`) and Cocoa (content view
      `drawRect:`). Tiling is a loop of draws limited to the repainted area, allocation-free
      (`PaintAllocationTests`). `ToolStripItem.BackgroundImage`/`BackgroundImageLayout` paint in the item's
      slot under the highlight; `ListView.BackgroundImageTiled` is a switch over the layout (`Tile`/`None`) and the
      list view paints `Control.BackgroundImage` (#524 gave it its own property, now folded in). Both live in the
      lazy `AppearanceState` (an item's in a part of its own), so the §4 budgets are unchanged
      (`BackgroundImageTests`, `DesignBackgroundImageMembersTests`). `UseWaitCursor` is the compat member
      of `Hawkynt.NativeForms.WinForms` (set on the control and every child, as WinForms does).
- [x] Help, accessibility and drag-feedback members of WinForms' `Control` (#441): `QueryAccessibilityHelp`
      (`QueryAccessibilityHelpEventArgs`) behind `AccessibleObject.Help`/`GetHelpTopic`, answered by
      `HelpProvider` and read by UI Automation's help text (Win32), the ATK description (GTK) and
      `accessibilityHelp` (macOS) of owner-drawn controls; F1 bubbling to the form as WinForms raises it;
      `GiveFeedback`/`QueryContinueDrag` (`GiveFeedbackEventArgs`, `QueryContinueDragEventArgs`, `DragAction`)
      on the source of every in-process drag (moves, keys — Escape cancels — and the release; the answer
      cancels, drops or keeps dragging) and of a drag handed to OLE (`Win32DropSource`, an `IDropSource`
      installed for a listening source) or GDK (`action-changed` → `GiveFeedback`); `MouseCaptureChanged`
      when a press's capture ends (release, handover, `WM_CAPTURECHANGED`/`grab-broken-event` →
      `ICanvasPeer.CaptureLost`); `ChangeUICues` (`UICues`, `UICuesEventArgs`) broadcast over the form when
      its window's cues change (`WM_UPDATEUISTATE`, GtkWindow `focus-visible`/`mnemonics-visible`) with
      `ShowFocusCues`/`ShowKeyboardCues`. A Win32 window starts with both cues hidden, as a WinForms form
      does (`WM_CHANGEUISTATE` `UIS_SET` at creation unless `SPI_GETKEYBOARDCUES`), and the message loop
      shows them on the first Tab (focus rectangles) and Alt/F10 (underlines) with `UIS_CLEAR`; an
      owner-drawn `TabControl` reports `DrawItemState.Focus` only while focus cues show and redraws when
      they change (#632, `Win32UICuesTests`, `TabControlWinFormsTests`); `LiveSetting` (`AutomationLiveSetting`) on `Label`, `LinkLabel`
      and `ToolStripStatusLabel` announcing text changes (`IControlPeer.NotifyLiveRegion`: UIA live region
      via `IAccPropServices` + `EVENT_OBJECT_LIVEREGIONCHANGED` on native Win32 controls, a UIA notification
      from a canvas, ATK `notification`/`announcement`, `NSAccessibilityAnnouncementRequestedNotification`).
      All mapped by the importer; handlers in the sparse event list, the live setting an attached value
      (`QueryAccessibilityHelpTests`, `DragFeedbackTests`, `Win32DropSourceTests`, `MouseCaptureChangedTests`,
      `ChangeUICuesTests`, `LiveSettingTests`, `DesignAssistanceMembersTests`, `AllocationBudgetTests`).
- [x] `Font`/`ForeColor`/`BackColor` (ambient chain, one lazy `AppearanceState`, peer forwarding
      + owner-drawn adoption), `Padding` (+`DisplayRectangle`), `Margin`, `Anchor`, `Dock`
      (flag-packed, zero-cost defaults)
- [x] `AttachedProperty<T>` (#512): values a package attaches to any control from outside (the state behind
      C# extension properties), kept as key/value slots in the same lazy `AppearanceState`; no `Control`
      field, and reading one a control never got allocates nothing (`AllocationBudgetTests`, 10 000 controls).
- [x] `Control.MaximumSize` (#428): 0 = unbounded per axis, negative throws, caps auto-size results;
      stored in the lazy `AppearanceState` so it adds no per-instance bytes; on a `Form` it is the
      resize limit. `Control.GetPreferredSize(Size)` (base: current size)
- [x] `Control.MinimumSize` (#438): 0 = no floor per axis, negative throws; every bounds write is capped
      by `MaximumSize` and then raised to `MinimumSize` (Windows Forms `ApplyBoundsConstraints` order, the
      minimum wins), so a layout pass offering 50 × 20 to a control with a (100, 30) floor gives it
      100 × 30; assigning either limit re-clamps the current size; `Scale` scales both before the
      bounds; lazy `AppearanceState`, no `Control` bytes; `Form`'s resize limit moved onto it
- [x] Assigning a size limit is not a size given (#651): the re-clamp leaves a container at its
      `DefaultSize` waiting for its first real size, so a designer file that sets `MinimumSize` before
      `Size` (a user control still at 150 × 150) keeps its anchored children where it put them
      (`ControlMinimumSizeTests`)
- [x] `Control.AutoSize`/`AutoSizeChanged`, `AutoSizeMode` (`GrowOnly`/`GrowAndShrink`, protected
      `GetAutoSizeMode`/`SetAutoSizeMode`) and `PreferredSize` (#438), the Windows Forms `DefaultLayout`
      rules: `GetPreferredSize` fits the proposal and the answer into `MinimumSize`/`MaximumSize`; the
      container's pass gives an undocked auto-sized child its preferred size last (growing away from its
      anchored edges), a Top/Bottom docked one its preferred height, a Left/Right one its width; a
      container prefers its children's extent plus padding/frame/caption (`Panel`, `GroupBox`, `Form`,
      `UserControl`; `FlowLayoutPanel` by its flow, one line when given no width; `TableLayoutPanel` by
      its tracks); an auto-sized container's own pass asks its container for the refit, so a child
      moving right by 50 widens a `GrowAndShrink` panel by 50 in the same call and the passes stay
      bounded. Two flag bits in the existing state word, no new `Control` field (`AllocationBudgetTests`).
      The WinForms importer maps `AutoSize`/`AutoSizeChanged`/`AutoSizeMode`, `MinimumSize` and the
      form's `MinimumSizeChanged`/`MaximumSizeChanged` natively on every type #438 lists (the
      unsupported `LinkLabel.AutoSize` included); the designer catalog offers them where Windows Forms
      does and keeps `AutoSize` hidden elsewhere, and a `.Designer.cs` that sets them round-trips
- [~] Layout engine: anchoring (per-edge deltas against the container's display rectangle),
      docking (Controls-order edge claiming + Fill remainder, hidden docks release their space
      until shown again, #356), `Suspend`/`ResumeLayout`,
      free adoption by every plain container, TLP in-cell Dock/Anchor done; generalized
      `AutoSize` and flow-row cross-axis anchoring pending

### 7.2 Top-level & containers
- [x] **Nested child realization** — `IContainerPeer` (window + every canvas peer) hosts children;
      `Control.RealizeSelf` realizes recursively with parent-relative coordinates; late
      `Controls.Add` realizes immediately; `Remove`/`Clear` dispose the peer tree and the control
      re-realizes from buffered state
  - [x] Native handle for interop — `Control.Handle` (HWND / `GtkWidget*` / `NSView*`; the top-level
        window for a `Form`), `IsHandleCreated`, `HandleCreated` (after the subtree is flushed) and
        `HandleDestroyed` (while the handle is still valid) with `protected virtual` raisers, fired
        again on a peer re-creation; reading `Handle` never forces realization. Backends answer
        through the default-implemented `IControlPeer.NativeHandle` (#44)
  - [x] `IContainerPeer.RemoveChild` — `Controls.Remove`/`Clear` tell the container peer to drop its
        bookkeeping entry (GTK canvas child list, Win32 id→peer map) before the child's peer tree is
        disposed, so no container re-realizes, routes input to, or re-adds a gone peer
- [~] `Form` (native) — title, client area, close event, Show *(realize/show done; below pending)*
  - [x] Realize + show + close event
  - [x] A modeless form whose window closed releases its peer tree after `FormClosed`, as `ShowDialog` does
        after its loop: no stale widget is written to later (a theme change crashed the GTK suite in
        `gtk_widget_override_color`), and `Show` opens a new window (#649, `FormLifecycleTests`,
        `GtkClosedFormTests`)
  - [x] Win32 client area erases in the dialog face (`COLOR_BTNFACE`, `SystemColors.Control`) when no
        `BackColor` is set, the colour the stock labels and group boxes on it assume, also around a
        `BackgroundImage`; a set `BackColor` still wins (#603, `Win32FormBackgroundTests`)
  - [x] `StartPosition` (core-side against `GetScreenSize`/owner), `FormBorderStyle` (live
        Win32 style toggling, GTK resizable/decorated/type hints), `WindowState` with peer
        write-back sync, `MinimizeBox`/`MaximizeBox` (GTK advisory)
  - [x] `RestoreBounds`: the bounds while normal, the ones the form returns to while minimized or
        maximized (bounds set meanwhile become them; an MDI child's from its frame). Every backend reports
        the new state before the new bounds — Win32 from `IsIconic`/`IsZoomed` on `WM_MOVE`, GTK from
        `gdk_window_get_state` on `configure-event` (not while a state set in code is pending), macOS from
        `isMiniaturized`/`isZoomed` before a changed frame, which also reports a user's zoom and un-zooms
        on `WindowState = Normal` (#770, `FormRestoreBoundsTests`)
  - [x] `FormStartPosition.WindowsDefaultLocation`/`WindowsDefaultBounds`: the core cascades successive forms
        down the primary working area one caption and frame apart, starting over at the corner when the next
        would leave it; the default size is three quarters of the working area (Wine's `CW_USEDEFAULT` rule)
        (#770, `FormDefaultStartPositionTests`)
  - [x] `MinimumSize`/`MaximumSize` (WM_GETMINMAXINFO / geometry hints; both on `Control` since #438,
        with `MinimumSizeChanged`/`MaximumSizeChanged` on the form) + `Resize`/`SizeChanged`
        (on every `Control`, with `protected virtual OnResize`/`OnSizeChanged`)
        with echo-free peer write-back; `AcceptButton`/`CancelButton` Enter/Escape routing via the
        dialog-key chain, from owner-drawn controls and native widgets (§7.1)
  - [x] `Move`/`LocationChanged` on every `Control` (`protected virtual OnMove`/`OnLocationChanged`,
        raised before the size events, also for a user-dragged window) and `Form.ResizeBegin`/`ResizeEnd`
        around the user's move/size gesture through `IWindowPeer.MoveSizeStarted`/`MoveSizeEnded`
        (Win32 `WM_ENTERSIZEMOVE`/`WM_EXITSIZEMOVE`; default no-op where the window manager does not
        announce the gesture) (#59). GTK infers the gesture from `configure-event`s while the primary
        button is held and polls for its release, ignoring changes it requested itself (X11) (#162)
  - [x] Responsive breakpoints (#264): `Form.Breakpoints` (named minimum widths in logical pixels,
        optional `MinDpiScale`/`Orientation`), `ActiveBreakpoint` + `BreakpointChanged`, a reflection-free
        override table (`AddBreakpointOverride` with getter/setter delegates, base values captured and
        restored) applied inside one `SuspendLayout`/`ResumeLayout`, the `ApplyBreakpoint` hook, and
        hysteresis (`BreakpointHysteresis`, 4 px) so a width oscillating at a threshold does not flap.
        Tested for visibility, dock, size, `NavigationView.PaneDisplayMode`, `Ribbon.Minimized`, table-layout
        column styles (`BreakpointTests`);
        the demo's main form uses one, so the NativeAOT publish covers it
    - [ ] Designer: author per-breakpoint overrides and emit them into `.Designer.cs`
    - [ ] Verify on macOS that live resize switches during the drag (Cocoa delivers size changes; not watched yet)
  - [~] `Form.ResizeBegin`/`ResizeEnd` on macOS (#162)
    - [x] The gesture logic: `CocoaMoveSizeGesture` starts a move on `windowWillMove:` and a resize on
          `windowWillStartLiveResize:`, only with the primary button held. A move ends on the left mouse-up
          or a poll that finds the button released, and a resize on `windowDidEndLiveResize:`. Each end is
          reported once. Covered by headless tests
    - [ ] The AppKit wiring: a runtime `NSWindowDelegate` (`CocoaWindowDelegate`), the loop's mouse-up
          observation and `pressedMouseButtons` poll, and `windowDidMove:`/`windowDidResize:` raising
          `BoundsChangedByUser`. Implemented and compiles; not run on a Mac
  - [~] `ShowDialog()` modal + `DialogResult` (nested native loops, owner disable/transient,
        `AcceptButton`/`CancelButton` properties; Enter/Escape routing blocked on §7.1 focus model)
  - [x] Owners as `IWin32Window`, as in Windows Forms (#733): every `Control` is one; `Form.ShowDialog(owner)`,
        `Form.Show(owner)`, `CommonDialog.ShowDialog(owner)`, `MessageBox.Show(owner, …)` and
        `TaskDialog.ShowDialog(owner, …)` take a control (its top-level form, an MDI child's frame) or any window by
        `Handle`; file and folder dialogs open over the owner's window on Win32 (`hwndOwner`, `IFileDialog::Show`) and
        GTK (transient parent); mapped for the import (`Win32WindowOwnerTests`, `WinFormsConversionTests`)
  - [x] Owners of the colour, font and print dialogs, and on Cocoa of every dialog (#746): `hwndOwner` on Win32,
        transient parent on GTK; on Cocoa the message box, file, folder and print panels are sheets waited for in a modal
        session, the shared colour and font panels child windows. `DialogOwnerTests` (headless), `GtkDialogOwnerTests` and
        `Win32DialogOwnerTests` (real dialogs), `CocoaSheetTests` and the macOS gallery probe
  - [x] The Cocoa colour and font panels answer `Cancel` when nothing was changed, also for a named colour and a font that
        is not installed, and `OK` with a change of the font (#1026). `CocoaSheetTests` and the macOS gallery probe
  - [x] The Cocoa font panel opens with the given underline, strikethrough and text colour and answers the chosen ones
        with `ShowEffects` and `ShowColor`, `Apply` raised for each change; without the flags they are left alone (#1047).
        macOS gallery probe
  - [x] MDI (#351): `IsMdiContainer` docks an `MdiClient` behind the form's other controls; `MdiParent`,
        `IsMdiChild`, `MdiChildren`, `ActiveMdiChild`, `ActivateMdiChild`, `MdiChildActivate`,
        `LayoutMdi(MdiLayout)` (Cascade, TileHorizontal, TileVertical, ArrangeIcons),
        `MdiChildrenMinimizedAnchorBottom`, `CloseReason.MdiFormClosing`. Children realize onto a canvas inside the
        workspace and draw their caption and frame through `IGraphics`/`ITheme` (drag, edge resize, caption buttons,
        double-click maximize) — one implementation on Win32, GTK and Cocoa. Platform MDI rules: activation brings
        to the front (`IContainerPeer.BringChildToFront`), the maximized state moves with the activation and to a
        newly opened child, closing the active child activates the one behind it, the container's close asks every
        child first; Ctrl+F4/Ctrl+F6/Ctrl+Tab; Load once per show; a workspace also stands alone on any container
        (`MdiFormTests`). Demo page "MDI"; GTK checked under Xvfb (stacking, frames, maximized-child menu buttons)
    - [x] Menus: the active child's menu bar merges into the container's (its items appended, the child's bar
          hidden while it is hosted), `MenuStrip.MdiWindowListItem` lists the children (numbered, active checked,
          choosing one activates and restores it), a maximized child hands its window icon and
          minimize/restore/close buttons to the container's menu bar
    - [ ] Merge through the general menu-merge engine (`MergeAction`/`MergeIndex`, #458/#460) once it lands;
          until then every child item is appended
    - [ ] Win32 and Cocoa: a manual pass on the real platforms (built and unit-tested only)
  - [x] `Form.TopLevel` off (#770): the form goes into another control like a panel (a docking layout's pane, a
        wizard page), realized onto a canvas in its parent and painted in its back colour, without caption or frame
        on any backend; `Show` makes it visible, `Load` once per realization when shown, `Close` asks `FormClosing`,
        leaves the parent and raises `FormClosed`; turning it on inside another control throws. With it
        `Control.TopLevelControl`, `GetTopLevel`, `SetTopLevel` (a form only), and popups of a form without a window
        of its own (hosted, MDI child) owned by the window it sits in (`FormTopLevelTests`)
  - [x] Icon (raw-ARGB `SetIcon`, decoder-free), `TopMost`, `Opacity` (compositor-dependent on Linux)
  - [x] `Owner` — an owned window stays above its owner (Win32 `GWLP_HWNDPARENT`, GTK transient-for);
        self-ownership and cycles throw (#138)
  - [x] WinForms window members (#455): `ControlBox`, `HelpButton` + `HelpButtonClicked` (context help
        through `HelpRequested`), `Icon` (`IImage`), `ShowIcon`, `ShowInTaskbar` (hidden owner on Win32,
        skip-taskbar hint on GTK), `SizeGripStyle`, `TransparencyKey` (`LWA_COLORKEY`),
        `FormScreenCaptureMode` (`WDA_*`), `MaximizedBounds`, the DWM chrome members
        `FormBorderColor`/`FormCaptionBackColor`/`FormCaptionTextColor`/`FormCornerPreference` with their
        `…Changed` events, `KeyPreview` (the form sees every key first, native text boxes included),
        `MainMenuStrip` (its shortcuts and mnemonics first, F10), `ActiveForm`, `Activated`/`Deactivate`,
        `Shown` (once, after `Load` and the first paint), `DpiChanged`, `InputLanguageChanging`/`Changed`,
        `MinimumSizeChanged`/`MaximumSizeChanged`/`MaximizedBoundsChanged` and `FormClosed` with
        `FormClosedEventArgs.CloseReason`. Optional `IWindowPeer` members, so a backend without the
        capability keeps the value and ignores it (`docs/backends.md`). Headless tests
        (`FormWindowSettingsTests`), live window tests (`NativeFormChromeTests`), designer catalog and
        round trip (`FormWindowMembersDesignTests`); the WinForms mapping lists them all as native
- [x] `Panel` (owner) — background, `BorderStyle` (None/FixedSingle/Fixed3D), real nested
      children, `AutoScroll` (see the dedicated box below)
- [~] `GroupBox` (native frame, or owner-drawn — §12) — themed frame + caption, caption image (icon before the text in the
      frame gap), real nested children, `FlatStyle` (`Standard`/`System` promote, `Flat`/`Popup` paint; mapped from
      WinForms, #454) done; child inset/layout convenience pending
  - [x] Caption mnemonic (#1130): Alt with the letter, or the plain letter from a control that takes no characters, focuses
        the first tab stop inside the group in tab order, nested ones included, also while the focus is already inside. A
        group without one keeps the focus where it is, the letter taken. The caption drops the `&` and underlines
        the letter, `&&` stays an ampersand (`GroupBoxMnemonicTests`, `GtkGroupBoxCaptionTests`)
- [~] `TabControl` / `TabPage` (owner, themed header strip; pages host real nested children)
  - [x] Tab headers with **icon + text** (`ImageList` + per-page `ImageIndex`), accent underline
        on the active tab, hover feedback
  - [x] `Alignment` Top/Bottom/Left/Right — horizontal strips (top/bottom) measure tab widths from
        the captions; vertical strips (left/right) stack tabs as themed rows with horizontal captions
        (no rotated-text primitive, a documented WinForms deviation). Overflow scroll arrows follow
        the flow axis on every edge
  - [x] `SelectedIndex`/`SelectedTab`, `SelectedIndexChanged`, keyboard nav (Ctrl+Tab wrap,
        arrows), content area auto-applied to pages on resize/switch
  - [x] Optional per-tab close button (`ShowCloseButtons`): each tab paints an × the caption makes
        room for; a click raises cancelable `TabClosing` then removes the page and raises `TabClosed`
  - [x] Windows Forms parity (#453): cancelable `Deselecting` → `Selecting`, then `Deselected` →
        `Selected` → `SelectedIndexChanged` (WinForms order, once shown; a cancel stops every later
        event); `Multiline` wraps the tabs into rows (columns on a side strip) with the selected row next
        to the page; `SizeMode` Normal/Fixed/FillToRight with DPI-scaled `ItemSize`; `ItemPadding`
        (WinForms' `TabControl.Padding`, caption spacing); `Appearance` Normal/Buttons/FlatButtons in the
        theme's button style; `DrawMode.OwnerDrawFixed` + `DrawItem` (reused `IGraphics`-based
        `DrawItemEventArgs`, allocation-free); `HotTrack`; `ShowToolTips` + `TabPage.ToolTipText`;
        public `GetTabRect`. Owner-drawn on every backend, as the strip always was.
        `RightToLeftLayout` mirrors the strip and the pages (#456). An owner-drawn tab is framed after
        its `DrawItem`, and `State` carries `Focus` only while focus cues show, as in Windows (#470);
        `TabCount` (`TabPages.Count`) for runtime code (#765, `TabControlWinFormsTests`)
- [x] `SplitContainer` (owner) — horizontal/vertical orientation, live splitter drag +
      `SplitterMoved`, min-size clamps (deferred until the container has a size, so a distance set
      before the form is shown survives), keyboard splitter movement; `BorderStyle`, `IsSplitterFixed`,
      `SplitterIncrement`, cancelable `SplitterMoving` (`SplitterCancelEventArgs`) and `SplitterMoved` with the
      position (`SplitterEventArgs`), all mapped from WinForms (#454); a `SplitterDistance` set in code raises
      `SplitterMoved` too (#538)
  - [x] Leftovers (#770): `SplitterRectangle` (the bar in client coordinates, empty while a panel is collapsed),
        `OnSplitterMoving`/`OnSplitterMoved` public as in WinForms; `BeginInit`/`EndInit` dropped on import (no
        `ISupportInitialize`); `ScrollBar.UpdateScrollInfo` (protected: pushes the range again and repaints),
        `ScrollBar.ScaleScrollBarForDpiChange` and every control's `ImeModeChanged` dropped
        (`SplitContainerWinFormsTests`, `ScrollBarTests`, `WinFormsSplitScrollBarLeftoversTests`)
- [x] `Splitter` (owner) — the classic bar docked beside a sibling docked to the same edge: a live drag
      resizes that sibling within `MinSize`/`MinExtra`, `SplitPosition`, `SplitterMoving`/`SplitterMoved`
      (`SplitterEventArgs`, `SplitX`/`SplitY` changeable while moving), Escape cancels a drag, arrow keys after
      a click, the thickness kept across a dock change; WinForms' `Splitter` imports as it is (#454)
- [x] `TableLayoutSplitter` (owner) — a bar in a cell of a `TableLayoutPanel` that drags the columns or rows beside it
      (#1188, WPF's `GridSplitter`): percent tracks share anew and keep that ratio on a resize, other tracks change by the
      distance; `ResizeDirection`, `ResizeBehavior`, `DragIncrement`, `KeyboardIncrement`, `SplitterMoved`; track limits
      hold, Escape restores, the arrow keys move it; at the edge of a cell it lies over the content
      (`TableLayoutSplitterTests`, both `CellLayout`s)
- [x] `DockPanel` / `DockContent` (owner) — Visual-Studio-style docking manager: a lazy layout tree of
      splitter regions whose leaves are tab groups, a central document well, panes docked to any edge
      (tabbed + splittered), `Floating` panes in real top-level windows (secondary windows no longer
      quit the loop — `IWindowPeer.SetQuitsOnClose`), `AutoHide` edge strips that fly out on hover,
      drag-to-redock with the diamond overlay guides + translucent landing preview (transient overlay
      surface, allocation-free at rest), `Ctrl+Tab` document switching, closable tabs (a × on the active
      and hovered tab, offered to the platform as `ThemePart.TabCloseButton`; middle click; Ctrl+F4;
      vetoable `ContentClosing`/`ContentClosed` on every close path; public `Close`/`TabAt`/`TabBounds`
      (#140)), caption close/float/pin
      buttons, a `DocumentTabStripEdge` (`TabAlignment`) placing the tab strip on any edge — horizontal
      rows on top/bottom, vertical strips on left/right — and reflection-free `SaveLayout`/`LoadLayout`
      round-trip. Floating windows are owned by the panel's form, so they never sink behind it (#138).
      Closing a float window hides its pane instead of moving it into the document well, and
      `DockContent.Show()` returns a hidden pane to the place it was docked before (#60).
      `DockToEdge` joins the group already on that edge, also after `LoadLayout` (which derives each
      docked pane's edge from the tree, a pane split off an edge group included: it takes the side of the
      document well it lies on, #202), and `DockBeside`/`DockAsTab` dock relative to another pane (#61).
      A pane the loaded layout leaves out (hidden when it was saved) is hidden after the load, and
      `Show()` returns it to its last place (#202).
      A float window dragged by its caption over the panel raises the guides and docks when released on
      a button; anywhere else it only moves (Win32 and GTK on X11, through `Form.ResizeBegin`/`ResizeEnd`;
      the macOS wiring is not yet run on a Mac) (#59, #162). A caption or tab carried outside the panel
      tears the pane off into a float window, unless `AllowFloat` is off (#58). The window follows the
      rest of the same drag, and releasing that drag over the panel docks the pane back (#162; runtime-tested
      on GTK/X11 with XTest; not runtime-tested on Win32 or macOS; does not follow on Wayland).
      Empty manager ≈544 B, empty
      pane ≈368 B, populated repaint 0 B/frame
- [x] `FlowLayoutPanel` (all four `FlowDirection`s, `WrapContents`, `Control.Margin`,
      AutoScroll interplay) and `TableLayoutPanel` (absolute/percent/auto-size styles, spans,
      auto-placement, cell borders, in-cell Dock/Anchor for explicitly assigned children,
      `Controls.Add(control, column, row)` via `TableLayoutControlCollection`, `GrowStyle` auto-grow
      (`AddRows`/`AddColumns` with WinForms' placement, `FixedSize` throwing `ArgumentException` from the layout of
      a table too small for its controls, #538), `CellPaint` per cell with reused `IGraphics`-based args (#454)) done
  - [x] Table cells as in Windows Forms (#1083): the toolkit's defaults stay (a child without `Anchor`/`Dock` fills its
        cell, a hidden child keeps its cell, an unstyled track shares the space left); `TableLayoutPanel.CellLayout =
        WindowsForms` (or an overridden `DefaultCellLayout`) keeps a child's own size top left, leaves hidden children
        out, auto-sizes unstyled tracks, gives children without an assigned `Margin` the one they have in WinForms and
        scales absolute tracks. No field on `Control`, no allocation per layout. The importer writes it for every table
        the original creates, in the designer, in code and in derived classes, so children, styles and visibility
        changed at run time follow it too. Acceptance: 432 tables measured on real WinForms (`tests/table-cells`) agree
        in every cell rectangle, track and preferred size (`TableLayoutWinFormsCellsTests`, `WinFormsTableCellsImportTests`)
  - [x] Child margins as in Windows Forms (#1139): the toolkit's default stays (none); `ChildSpacing = ContainerSpacing.WindowsForms`
        on `Panel` (so flow, table, user control, tab page), `GroupBox` and `Form` (or an overridden `DefaultChildSpacing`)
        gives children without an assigned `Margin` the one they start with in WinForms, for the flow, the auto-size and
        a read of `Margin`; a group box then counts its frame line within its `Padding` and its caption twice when auto-sized. A state bit, no field. The
        importer writes it for every flow panel and group box and for auto-sized panels, user controls and forms, writes a
        group box's default `Padding` of 3, and reports reads of `Margin`. Acceptance: 189 containers and the margins of 36
        controls measured on real WinForms (`tests/container-margins`) agree (`ContainerMarginTests`,
        `WinFormsContainerSpacingImportTests`)
  - [x] Converted containers and strips look like the original (#1165): the toolkit's defaults stay, the importer writes values
        that give the look of WinForms, and opts in where no value can. Acceptance: 401 containers and strips and the
        margins of 30 strip items measured on real WinForms (`tests/container-margins`) agree (`ContainerMarginTests`)
    - [x] `Padding` of a `ToolStrip`, `MenuStrip` or `StatusStrip` insets its items, grip, overflow button, hosted controls
          and springs, moves the hit test and the menus with them, and adds to an auto-sized height and to the size in a
          `ToolStripPanel`; it had no effect before (`StripPaddingTests`)
    - [x] Item margins and default paddings of strips: `ToolStripBase.ChildSpacing` (or an overridden `DefaultChildSpacing`)
          gives items without an assigned `Margin` the one of WinForms, rows and grip its size, and a status bar's right
          `Padding` the size grip; `MenuStrip` and `StatusStrip` honour an item's `Margin`. The importer sets it and writes
          the default `Padding` for every strip the original creates, not for a former `MainMenu`, `ToolBar` or `StatusBar`
          (`ContainerMarginTests`, `WinFormsStripSpacingImportTests`)
    - [x] The grip a tool strip starts with in WinForms: the importer writes `GripStyle = Visible` (an overridden
          `DefaultGripStyle` in a derived strip), as the items start 7 pixels further right behind it
    - [x] Padded flows from the right or the bottom: WinForms puts the children off by the left (top) padding once more, away
          from the edge they start at; the importer writes the same padding with all of it on the right (bottom), which gives
          those places, and reports a panel whose direction or padding is only known at run time
          (`ContainerMarginTests`, `WinFormsLayoutLooksImportTests`)
    - [x] Flow breaks of a panel that does not wrap: WinForms ignores them, the toolkit honours them; the importer leaves
          those of a panel out whose `WrapContents` is only ever `false`, and reports one that switches
    - [x] A `GroupBox` without a `Text`: with `ChildSpacing = WindowsForms` it keeps a text line above its children, with the
          frame through its middle, as WinForms does; the toolkit's default stays the frame line's pixel
    - [x] Child order: `ChildOrder = WindowsForms` on a `Panel`, `GroupBox` or `Form` puts the first child on top and docks a
          `Fill` child at its turn, under the docked ones before it; `BringToFront` then makes a child the first one. The
          toolkit's default stays (last on top, `Fill` takes the rest). A state bit, no field. The importer writes it
          where it shows (`ContainerChildOrderTests`, `WinFormsChildOrderImportTests`)
    - [x] Win32: such a container stacks its child windows in the order of `Controls`, `BringToFront` included, under the
          form's size grip. A child whose window is rebuilt keeps its place (`Win32SiblingOrderTests`, `AccessibilityTreeTests`)
    - [x] GTK: such a container is read in the order of `Controls` although its last child is painted first: the child at an
          index, its index and `children-changed` agree, the child at a point is the topmost one, and no accessible object
          outlives its control (`GtkChildOrderAccessibilityTests`)
    - [x] macOS: such a container answers `accessibilityChildren` in the order of `Controls` although its last child is the
          lowest view; the hit test stays AppKit's and finds the topmost one, no view outlives its control
          (`SiblingOrderTests`, `AccessibilityTreeTests`, the `views:` checks of `CocoaRuntimeServicesTests`)
    - [x] The stacking and the reading order are the same on Windows, macOS and GTK (`SiblingOrderTests`,
          `AccessibilityTreeTests`)
    - [x] Win32 without `ChildOrder`: the last child on top as on GTK and macOS, `BringToFront` and `SendToBack` as they are
          named, also after adding, removing, moving, hiding and between native and painted siblings (#1174). Only children that
          overlap are stacked anew, so apart ones keep their reading order; where some overlap, the container tells UI
          Automation the order of `Controls` (`SiblingOrderTests`, `Win32SiblingOrderTests`, `AccessibilityTreeTests`)
  - [x] Layout engine and settings (#770): `Control.LayoutEngine` (each container reports its built-in engine; a
        subclass's own `LayoutEngine` gets the pass, `true` lays the parent out again) and `InitLayout` on every join;
        `TableLayoutPanel.LayoutSettings`/`FlowLayoutPanel.LayoutSettings` as views of the panel
        (`TableLayoutSettings`, `FlowLayoutSettings`); style collections `Insert`/`Remove`/`IndexOf`/`Contains`/set
        indexer; `ControlCollection.IsReadOnly`/`CopyTo(Array, int)`; the import maps `System.Windows.Forms.Layout`
        to the NativeForms namespace (`LayoutEngineTests`, `WinFormsLayoutEngineTests`)
- [x] `Panel.AutoScroll` — themed scrollbars (shared `ScrollBarRenderer`), wheel + thumb drag,
      children scrolled by moving their `Bounds` (`AutoScrollPosition`, #549). Hiding
      overflow releases the scrollbars and clamps the offset and child peer bounds (#356)
- [x] Windows Forms `ScrollableControl` members (#439) on `Panel` — and so `UserControl`, `FlowLayoutPanel`,
      `TableLayoutPanel`, `TabPage` and a `SplitContainer`'s panels — and on `Form`: `AutoScrollMargin`,
      `AutoScrollMinSize` (turns `AutoScroll` on), `HorizontalScroll`/`VerticalScroll` (`HScrollProperties`/
      `VScrollProperties`: `Visible`, `Enabled`, `Minimum`, `Maximum`, `Value`, `SmallChange`, `LargeChange`; manual
      bars while `AutoScroll` is off), `Scroll` (`ScrollEventArgs` with `OldValue` and `ScrollOrientation`),
      `ScrollControlIntoView`, `ScrollToControl`, `SetAutoScrollMargin`, `SetDisplayRectLocation`, `HScroll`/`VScroll`,
      `DockPadding`, and `Control.AutoScrollOffset`. Extent, bars and scroll-into-view follow WinForms'
      `ApplyScrollbarChanges`/`ScrollToControl` (MIT, converted into one `ScrollState` engine, made lazily);
      focus moving onto a control scrolls every auto-scrolling container around it. A form's bars are an
      `HScrollBar`/`VScrollBar` it owns outside `Controls` (platform widgets where offered) (`AutoScrollTests`, `PanelScrollTests`, `AllocationBudgetTests`)
  - [x] Children move with the content as in Windows Forms (#549): `Location` and `LocationChanged`, the corner of
        `DisplayRectangle` and a `BackgroundImage` follow `AutoScrollPosition`; docked, anchored, flowed, gridded,
        mirrored and scaled children keep their place in the content (`ScrolledChildrenTests`)
  - [x] A bar that comes or goes with the size of a child places docked and anchored children beside it in the same pass (#481,
        `AutoScrollTests`)
  - [x] The wheel scrolls the container around the control under the pointer (#549): a turn a control has no use for
        climbs its parents, over platform widgets too, until one scrolls or a handler sets `Handled`
        (`WheelScrollTests`, `GtkWheelScrollTests`)

### 7.3 Buttons & simple inputs
- [x] Button, CheckBox and RadioButton mnemonic parsing, literal mode, painted captions and
      Alt activation (#358). Test focus in a GTK text box and native captions with literal
      ampersands and underscores. Alt on a label focuses its next tab stop.
- [ ] Check native access keys on Windows and macOS, including AppKit's Return key default.
- [~] `Button` (native, with an owner-drawn half — §12) — click, text *(done: click/text/bounds/enable/visible)*
  - [~] [x] `DialogResult` (click walks to the owning Form, closes modal); [x] default/accept styling
        — `Form.AcceptButton` marks the button on its peer (`IButtonPeer.SetDefault`), painted by the
        platform (Win32 `BS_DEFPUSHBUTTON`, GTK `gtk_widget_grab_default` when the window chain is
        ready — theme-dependent emphasis) and by the painted half as the accent frame; [x] `FlatStyle`
        — `Standard`/`System` are the platform's own button and keep the widget (this toolkit never
        draws over one, so the two are the same thing here); `Flat` and `Popup` are faces no platform
        button offers, so they join the image gate: flat carries no frame, popup grows one under the
        pointer, and a press frames either, since a pressed rectangle that only changed colour says
        nothing
  - [x] Image (`Image`/`ImageAlign`/`TextImageRelation`). An image on its own stays on the widget —
        every platform centres a bare bitmap on a button (GTK `gtk_button_set_image`, Win32
        `BM_SETIMAGE`/`BS_BITMAP`, AppKit's image cell). An image **with a caption beside it** is
        asked of the backend (`IPlatformBackend.ButtonRendersImageWithText`) rather than ruled on
        here, because the answer differs and the widget is the faster path wherever it can say yes:
        GTK places the image beside the label and AppKit has `imagePosition`, so both keep the
        widget; a classic Win32 `BUTTON` drops the caption outright, so only there does the face fall
        back to the owner-drawn half. The painted half carries what the widget was doing for it —
        focus ring, pressed face, default-button emphasis, mnemonic underline, Space on the key
        release, Enter through the form's dialog keys, a press cancelled by sliding off the face, the `DialogResult` walk — and the swap
        runs both ways on a live control, invisibly to the application. `FlatStyle.Flat`/`Popup` are
        painted everywhere, since no platform button offers either
  - [x] A click that repeats while the button is held (#1195): `RepeatInterval` (0, the default, clicks once at the release)
        and `RepeatDelay` (500 ms), WPF's `RepeatButton`. The first click comes at the press, by mouse or Space; the repeat
        rests while the pointer is off the button and ends with a dialog, a lost mouse or focus, or a disabled button.
        Painted everywhere; a button without it keeps its size in memory (`ButtonRepeatTests`)
- [x] `CheckBox` (native, or owner-drawn — §12) — `Checked` + `CheckedChanged`, click/Space toggle, themed checkmark;
      image + text via `ContentLayout`; tri-state `CheckState`/`ThreeState`/`CheckStateChanged`
      (`Indeterminate` reads as `Checked`, the Windows Forms rule; the click cycle only reaches it with
      `ThreeState`, but a box assigned it directly still clears on the next click rather than trapping
      the user). The mixed mark is a filled square, not a dimmed check, which would read as disabled.
      Each backend keeps its own indicator: `BS_AUTO3STATE`, `gtk_toggle_button_set_inconsistent`,
      `allowsMixedState`. The core takes the step of the click cycle and puts the widget right where it
      went another way: Win32 agrees, AppKit clears a checked box first, and GTK has no such cycle and
      paints inconsistent as presentation only, so its peer takes the third step itself
  - [x] A click on the native box is the painted one's (#1061): `CheckedChanged`, `CheckStateChanged`, then `Click`
        and `Command`; none of it when validation refused the click, and the widget goes back; a state set from code
        raises no `Click` (`WidgetKeyTests`, `GtkDialogKeyTests`, `Win32DialogKeyTests`)
- [~] `RadioButton` (native, or owner-drawn — §12) — themed ring + accent dot, grouping by container, click/Space,
      `CheckedChanged`, image + text via `ContentLayout` done
  - [x] Group keyboard (#574): the arrow keys move the focus to the previous/next radio button of the
        same parent in tab order, wrapping and skipping what cannot take focus, and click it (selects it
        unless `AutoCheck` is off); `TabStop` defaults to `false` and follows `Checked` on an automatic
        button, so Tab enters a group on its checked button, or on its first when nothing is checked, and
        selects nothing on arrival. The promoted widget offers its keys to the core first, as every widget does
        (§7.1), so painted, native and mixed groups walk
        alike; the designer's tab order numbers every radio button
- [x] `ButtonBase` (#442), shared by `Button`, `CheckBox` and `RadioButton`: `TextAlign`, `AutoEllipsis`,
      `UseMnemonic`, `Image` or `ImageList` + `ImageIndex`/`ImageKey` (setting one clears the other, as in
      WinForms), `ImageAlign`/`TextImageRelation` (`Overlay` places image and caption by their own
      alignments; the other four stack them into a block anchored by `TextAlign`), `FlatStyle` and the flat
      colours `FlatBorderColor`/`FlatBorderSize`/`FlatMouseOverBackColor`/`FlatMouseDownBackColor`/
      `FlatCheckedBackColor` (WinForms' `FlatAppearance`, kept by the compatibility package as a view onto
      them), and `Command`. The rarely set members live in one lazily created part, so a default button
      allocates nothing more. The widget stays wherever it can draw the face; a flat or popup style, a
      caption aligned away from the widget's place and an ellipsised caption are painted (§12)
  - [x] A `BackColor` of the button's own fills its face in every `FlatStyle` but `System`, also with `Appearance.Button`, and moves toward
        `ForeColor` under the pointer and while pressed; such a button is painted, and gets its widget back when the colour is
        cleared. An inherited colour leaves the face alone (#1197, `ButtonBaseTests`)
  - [x] The import gives a button only the colour Windows Forms shows: one that `UseVisualStyleBackColor` hides and the
        default `SystemColors.Control` are left out and reported, and code-behind that turns the switch on again calls
        `ResetBackColor()`; what cannot be decided needs attention (#1197, `WinFormsButtonColourTests`)
  - [x] `CheckBox`/`RadioButton`: `Appearance.Button` (a toggle button in the platform's button style,
        pressed while checked, painted) + `AppearanceChanged`; `AutoCheck` (off: the click raises `Click`
        and runs the command only; a manual radio is left out of the group's automatic unchecking);
        `CheckAlign` (the glyph at any of nine places, the caption in the rest); `FlatStyle.Flat`/`Popup`
        draw a flat glyph in the flat colours. A native check box stays only while all of these are at
        their defaults (both widgets check themselves, so `AutoCheck = false` paints it too); the swap runs
        both ways
- [x] `Label` (native, with an owner-drawn half for the case no platform static can express)
  - [x] Text
  - [x] `AutoSize` (canvas-free `IPlatformBackend.MeasureText`), `TextAlign`, `BorderStyle`
  - [x] Fixed-width wrapping (#357) and measured `PreferredHeight`. Check GTK layout line count
        and headless resize, explicit breaks and mnemonic text. Interactive labels deliver a
        click on left press and release inside and restore the static after the last handler.
  - [x] `AutoSize` under a width constraint (#428): docked Top/Bottom/Fill, anchored Left+Right or
        capped by `Control.MaximumSize.Width`, `GetPreferredSize` wraps the caption with the paint's
        rule and the height is the wrapped line count × line height (explicit breaks count, empty text
        is one line); the layout engine measures the docked/anchored width in the same pass.
        Unconstrained labels stay on one line
  - [ ] Verify wrapped native label alignment on Win32 and Cocoa.
  - [x] Auto-sized width as in Windows Forms (#653): `IPlatformBackend.MeasureLabelText`, on Win32 the
        `DrawTextEx` measure with the glyph-overhang margins `TextRenderer` keeps (Segoe UI 9 pt `label1`
        38 × 15, `Win32LabelTextMeasureTests`; headless `LabelTests`)
  - [x] `DefaultSize` 100×23 (`Control.DefaultSize`, Windows Forms semantics), so a docked label is visible
  - [x] `Padding` insets the caption: a padded label moves to its painted half (no platform static can
        inset text), and back when the padding is cleared
        (Win32 style bit; GTK documented no-op), mnemonic rendering (`&x` underline, GTK `_x`
        translation)
  - [x] Mnemonic activation focuses the next control in tab order, or `MnemonicTarget` wherever it is (#489, `FocusModelTests`)
  - [x] `Image` + `ImageAlign` + `TextImageRelation`, on every backend and looking the same on each.
        No platform static renders a bitmap and a caption in one widget — Win32's `SS_BITMAP` is
        image-only, GTK swaps in a `GtkImage`, Cocoa in an `NSImageView` — so the image is the label's
        promotion gate (§12): a label carrying one gives up the widget and is painted through the same
        `ContentLayout` geometry `Button`, `CheckBox` and `GroupBox` use, mnemonic underline included.
        The gate is the image alone rather than image-with-a-caption, because the image-only case the
        three widgets *do* offer is three different placements — the same control would look different
        on each backend, which is the one thing this toolkit does not do. The swap runs both ways and
        is invisible to the application; `AutoSize` measures the block rather than the caption
  - [x] `AutoEllipsis`, `ImageList`/`ImageIndex`/`ImageKey` and the `AutoSizeChanged`/`TextAlignChanged`
        events (#443). The static ellipsizes a cut caption itself (Win32 `SS_ENDELLIPSIS`, GTK
        `PANGO_ELLIPSIZE_END`, Cocoa tail truncation); the painted half cuts the last line that fits,
        memoized so a repaint allocates nothing. While the caption is cut a lazily created tip shows
        the whole text. A list image is painted like an own `Image`, which wins over the list
  - [x] `FlatStyle` (#443), kept and round-tripped; every style looks the same on a label, as in Windows Forms
- [x] `LinkLabel` (native `SysLink`/`GtkLinkButton` for the plain single link, or owner-drawn — §12)
  - [x] A `Label` with link ranges (#443): the `Links` collection (`LinkLabel.Link` with `LinkData`,
        `Name`, `Enabled`, `Visited`; ordered, overlap rejected), `LinkArea`, `LinkBehavior`,
        `LinkColor`/`ActiveLinkColor`/`VisitedLinkColor`/`DisabledLinkColor` (empty = theme),
        `LinkVisited`, and `LinkClicked` with `LinkLabelLinkClickedEventArgs` (link + button)
  - [x] Tab/Shift+Tab and the arrows move between links before leaving the label; Enter/Space activate
  - [x] Every `Label` member: `TextAlign`, `AutoSize`, `AutoEllipsis`, `BorderStyle`, images, `UseMnemonic`
        (ranges count the raw text, as in Windows Forms); the run layout is cached, so a repaint
        allocates nothing
- [~] `TextBox` (native: Win32 EDIT / GTK GtkEntry + GtkTextView-in-ScrolledWindow)
  - [x] Public `BorderStyle` (`None` = frameless editor for application composites, live via
        `SetHasFrame`; packed into an existing flags byte, so no footprint) — the internal
        `FramelessTextBox` is retired and the toolkit's composites use it too (#106)
  - [x] Single-line editing, `TextChanged` (echo-guarded two-way sync, once per user edit). While a
        change is reported the peer gives the edit's start; the Win32 peer measures it against the text
        before the edit, which it now refreshes after every user edit, not only after a core push (#565,
        `Win32TextBoxEditStartTests`)
  - [x] `Multiline` (vertical scrollbar; live flip recreates the widget and re-flushes buffered
        text/selection, same control id so `WM_COMMAND` routing survives). A line break is `\n` in
        the core on every backend; the Win32 peer translates to and from the `\r\n` an `EDIT` breaks
        on, caret indices included, so `Lines` and `SelectionStart` mean one thing everywhere
  - [x] `PlaceholderText` (single-line cue banner: `EM_SETCUEBANNER` /
        `gtk_entry_set_placeholder_text`). The Win32 half needs ComCtl32 version 6, which the backend
        binds itself (#602) and an application manifest can declare as well (`NativeForms.Demo/app.manifest`)
  - [x] `PasswordChar`/`UseSystemPasswordChar`, `ReadOnly`, `MaxLength` (GTK: entry only —
        GtkTextView has no native limit, documented), `CharacterCasing` (core-side, all backends)
  - [x] Selection API (`SelectionStart`/`SelectionLength`/`SelectedText`), buffered → live
  - [x] `TextAlign` (left/centre/right; a `ContentAlignment` whose column counts, packed into the
        existing flags byte): Win32 rebuilds the `EDIT` with `ES_CENTER`/`ES_RIGHT`, GTK
        `gtk_entry_set_alignment`/text-view justification, Cocoa `setAlignment:` (#350)
  - [x] Owner-drawn grey placeholder for multiline, on both backends: GTK paints the hint after the
        `GtkTextView`'s own draw while the buffer is empty, and Win32 paints it after the `EDIT`'s own
        `WM_PAINT` — out of the subclass the keys already come through, into the `EM_GETRECT`
        formatting box so the hint starts exactly where the first typed character will. It survives
        focus on both, which a cue banner would not; the two backends would otherwise disagree about a
        property neither exposes. Verified in pixels on both: the Windows tier counts what an empty
        multiline box drew into its own client area against what one with no placeholder drew, since
        an EDIT that is empty is not necessarily blank — it may be carrying a caret, and a yes/no would
        read that as the hint
  - [~] `ITextBoxPeer.KeyDown` seam exists (Win32 EDIT subclass, GTK pre-connected
        `key-press-event`, headless fake) — wired for `SearchBox` and now for
        `NumericUpDown`/`DomainUpDown` (Enter commits the pending edit, Up/Down step from inside the
        editor). Grid-editor Enter/Escape is still pending (the undo API is done, see below)
        (`AcceptsReturn`/`AcceptsTab` are done — see §7.1).
  - [x] WinForms `TextBoxBase`/`TextBox` gaps (#444): `Lines` (WinForms splitting: `""` is no lines,
        a trailing break a trailing empty line), `Modified` (user edits set it, a programmatic `Text`
        clears it), `WordWrap` (Win32 `ES_AUTOHSCROLL` rebuild, GTK `GTK_WRAP_WORD_CHAR`, Cocoa
        container tracking), `ScrollBars` (default `None`, as in WinForms: the multiline box no longer
        always shows a vertical bar; Win32 `WS_HSCROLL`/`WS_VSCROLL`, GTK scroll policy with
        `EXTERNAL` for a hidden bar, Cocoa `setHasVerticalScroller:`), `HideSelection` (Win32
        `ES_NOHIDESEL`, GTK parks the selection while unfocused; Cocoa keeps its inactive-colour
        selection, documented), `ShortcutsEnabled` (the core swallows the editing shortcuts on every
        backend; Win32 and GTK also keep the native context menu shut) and the changed events
        `AcceptsTabChanged`, `BorderStyleChanged`, `HideSelectionChanged`, `ModifiedChanged`,
        `MultilineChanged`, `ReadOnlyChanged`, `TextAlignChanged`. The rare state lives in the
        control's attached-value slot and two freed bools moved into the flags word, so the
        allocation budgets hold
  - [x] WinForms `TextBoxBase` clipboard and undo methods (#562): `Copy`, `Cut`, `Paste`,
        `Paste(string)`, `Undo`, `CanUndo`, `ClearUndo`, `ScrollToCaret`, `DeselectAll` on `TextBox`,
        `MaskedTextBox` and `RichTextBox`. The core reads and writes the backend clipboard and shapes a
        paste as a user edit (`CharacterCasing`, the room `MaxLength` leaves, the first line in a
        single-line box, the mask); a password box copies nothing, a `ReadOnly` one neither cuts nor
        pastes, while `Paste(string)` is the program's own write and works there too. The widget makes
        the edit itself where it can (`ITextBoxPeer.ReplaceSelection`: Win32 `EM_REPLACESEL` with undo,
        GTK rich buffer delete + insert, so formatting stays) and undoes through its own buffer on Win32
        (`EM_UNDO`/`EM_CANUNDO`/`EM_EMPTYUNDOBUFFER`); GTK 3 and Cocoa get the core's single-level buffer
        in the lazy extras slot (a typed run is one step, a second `Undo` redoes, assigning `Text`
        forgets it) and Ctrl+Z reaches it. `ScrollToCaret` is `EM_SCROLLCARET`,
        `gtk_text_view_scroll_mark_onscreen`, `scrollRangeToVisible:`. `MaskedTextBox` copies in
        `CutCopyMaskFormat` and keeps no undo, as in WinForms. `CodeTextBox` gained `Paste(string)` and
        `DeselectAll`. `ToolStripTextBox` forwards follow with #561
  - [x] Auto-complete (#444): `AutoCompleteMode` (`Suggest`/`Append`/`SuggestAppend`),
        `AutoCompleteSource` (`CustomSource`, `FileSystem`, `FileSystemDirectories`) and
        `AutoCompleteCustomSource`. One core engine (`AutoCompletion`, shared-ready for
        `ComboBox`) and an owner-drawn suggestion popup on every backend: Down/Up hover a
        suggestion into the box, Enter takes it, Escape restores what was typed, a click commits;
        Append fills in the rest of the first match selected, and never after a deletion.
        Single-line only, like WinForms
  - [x] WinForms `TextBoxBase` line and position members (#766): `TextLength`, `GetLineFromCharIndex`,
        `GetFirstCharIndexFromLine` (-1 past the last line, negative throws), `GetFirstCharIndexOfCurrentLine`,
        `GetPositionFromCharIndex`, `GetCharIndexFromPosition`, `GetCharFromPosition`, `PreferredHeight`,
        `ContainsNavigationKeyCode`, with WinForms' bounds (a `RichTextBox` also places the end of the text, a
        `MaskedTextBox` is one line). Lines as displayed where the platform wraps: Win32 `EM_LINEFROMCHAR` /
        `EM_EXLINEFROMCHAR` / `EM_LINEINDEX`, GTK display lines of the text view; positions from `EM_POSFROMCHAR` /
        `EM_CHARFROMPOS`, the GTK view's cells and the entry's Pango layout. Cocoa and the headless peer count the
        line breaks and the core measures positions with the backend's text measure, without wrapping. The
        importer maps `TextBoxBase` to `TextBox` (`TextBoxLinePositionTests`, `GtkTextBoxPositionTests`)
  - [x] Source changes (#766): `AutoCompleteCustomSource` is settable (the box shares the assigned
        collection; `null` leaves an empty one), and `AutoCompleteStringCollection` raises
        `CollectionChanged` / `OnCollectionChanged` as WinForms does: the string added or removed, a
        replacement as remove + add, `AddRange` and `Clear` as one `Refresh`
  - [x] `ImeMode` enum (#766): the WinForms names and values, so imported code that carries a mode compiles;
        the input method stays the platform's on every backend, and the import still drops `Control.ImeMode`
        assignments
- [x] `MaskedTextBox` (core mask engine over the native TextBox: 0/9/L/?/A/a/&/C + literals +
      escapes, `PromptChar`, transactional whole-text validation with revert, `MaskCompleted`,
      `MaskedTextChanged`, raw-text extraction; whole-text transitions documented — no per-key
      caret steering yet)
  - [x] WinForms mask options (#444): `#` and the culture placeholders `. , : / $` (laid out again
        when `Culture` changes), case markers `> < |`, insert mode by default with `InsertKeyMode`
        and the Insert key toggling `IsOverwriteMode` (`IsOverwriteModeChanged`), deletes shifting the
        later characters left, `TextMaskFormat`/`CutCopyMaskFormat` (default `IncludeLiterals`, as in
        WinForms — `Text` now leaves the prompts out; the grid editor keeps the full rendering),
        `AllowPromptAsInput`, `AsciiOnly`, `BeepOnError` (`IPlatformBackend.Beep`: `MessageBeep`,
        `gdk_display_beep`, `NSBeep`), `HidePromptOnLeave`, `RejectInputOnFirstFailure` (a lenient
        paste skips what does not fit), `ResetOnPrompt`, `ResetOnSpace`, `SkipLiterals`,
        `MaskChanged`, and `ValidatingType` + `TypeValidationCompleted` on leaving the box: the type
        is parsed without reflection — the common `IParsable<T>` types by a switch, any other through
        `SetValidatingType<T>()`; `Cancel` cancels `Validating` (#537), so it follows `CausesValidation` and
        `AutoValidate` and keeps the form open; an incomplete mask is not valid (`ControlValidationTests`)
  - [x] `FormatProvider` and `MaskedTextProvider` (#766): validation parses with the provider when one is
        set, else with `Culture`; `MaskedTextProvider` is a copy of the box's state as the .NET
        `System.ComponentModel.MaskedTextProvider` (mask, culture, prompt and password characters, options,
        what was entered), `null` without a mask
- [~] `RichTextBox` (native: Win32 RICHEDIT50W via CHARFORMAT2/PARAFORMAT2/EM_STREAM, GTK
      GtkTextView named tags; core `RichDocument` + `RtfSerializer` RTF subset as the
      platform-neutral round-trip) — character styles, `SelectionColor`/size, paragraph
      alignment, bullets, auto-links + `LinkClicked` (`EN_LINK` via `WM_NOTIFY` routing),
      `Rtf` get/set, zoom, paragraph indents and tab stops, `SelectionFont`/back color/offset done; `LoadFile`/`SaveFile`,
      `PlaceholderText` pending (GTK: literal-text bullets and code-point offsets documented)
      `Rtf` get/set, zoom, paragraph indents done; `LoadFile`/`SaveFile`, `PlaceholderText`
      `Rtf` get/set, zoom, `LoadFile`/`SaveFile` done; `PlaceholderText`, paragraph indent
      pending (GTK: literal-text bullets and code-point offsets documented)
  - [x] WinForms view members (#444): `ScrollBars` (`RichTextBoxScrollBars`, forced kinds via
        `ES_DISABLENOSCROLL` / `GTK_POLICY_ALWAYS` / non-autohiding scrollers), `RightMargin` (Win32
        `EM_SETTARGETDEVICE`, GTK right padding from the box width, Cocoa container width),
        `ShowSelectionMargin` (`ES_SELECTIONBAR`; a left gutter on GTK and Cocoa), `BulletIndent`
        (`PARAFORMAT2.dxOffset`; Cocoa head indent; GTK's literal bullets carry none),
        `AutoWordSelection` (`ECO_AUTOWORDSELECTION`; no counterpart on GTK or Cocoa),
        `EnableAutoDragDrop` (default off as in WinForms: `ES_NOOLEDRAGDROP`, GTK refuses drops, Cocoa
        unregisters its drag types), `SelectionProtected` + `Protected` (`CFE_PROTECTED`/`EN_PROTECTED`,
        a non-editable GTK tag, a guarded attribute on Cocoa), `SelectionChanged` (all three),
        `HScroll`/`VScroll` and `ContentsResized` (Win32 and GTK; not raised on Cocoa yet).
        `ImeChange` is dropped from the import: only Rich Edit 1.0 ever sent it
  - [x] Paragraph indents (#766): `SelectionIndent`, `SelectionHangingIndent`, `SelectionRightIndent` in
        pixels, read from the paragraph the selection starts in and written to every paragraph it touches;
        Win32 `PARAFORMAT2` (`dxStartIndent`, `dxOffset`, `dxRightIndent`), GTK `left-margin`/`indent`/
        `right-margin` tags, Cocoa `NSParagraphStyle` head, first-line and tail indents; the RTF subset carries
        them as `\li`, `\fi`, `\ri`
  - [x] Tab stops (#766): `SelectionTabs` in pixels, sorted, at most 32 (more throws, `null` clears), read from the
        paragraph the selection starts in and written to every paragraph it touches, also before realization; Win32
        `PARAFORMAT2` `rgxTabs`, a GTK `tabs` tag (a pixel `PangoTabArray`), Cocoa `NSTextTab` left stops; the RTF
        subset carries them as `\tx` (reading `\tb` and the kind and leader words around them)
  - [x] Character formats (#766): `SelectionFont` (family, size and the styles every selected character shares;
        the first character's family and size over several, as a `Font` value rather than `null`), `SelectionBackColor` (the box's back color where there is no highlight,
        `Color.Empty` when mixed) and `SelectionCharOffset` (pixels, ±2000), read from the selection and also
        before realization; Win32 `CHARFORMAT2` (`CFM_FACE`, `CFM_BACKCOLOR`, `CFM_OFFSET`) through
        `EM_SETCHARFORMAT`/`EM_GETCHARFORMAT`, GTK `family`/`background`/`rise` tags, Cocoa `NSFontManager`
        conversions, `NSBackgroundColorAttributeName` and `NSBaselineOffsetAttributeName`; the RTF subset carries
        them as a font table with `\f`, `\highlight` (read also as `\cb`) and `\up`/`\dn`, and reads `\plain`
  - [x] `SelectedRtf` (#766): the selection as RTF and RTF pasted over it (`SFF_SELECTION` / `ST_SELECTION` on
        Win32, AppKit's range reader and writer on Cocoa, the tagged stretch on GTK, `RichDocument.Slice`/`Replace`
        for the headless peer and before realization); plain text and `null` as in WinForms
        (`RichTextBoxSelectedRtfTests`, `RichDocumentRangeTests`)
  - [x] `LanguageOption` with `RichTextBoxLanguageOptions` (#766): default `AutoFont | DualFont` as in WinForms;
        Win32 `EM_SETLANGOPTIONS` / `EM_GETLANGOPTIONS`, buffered until realized; GTK and Cocoa keep the value,
        since Pango and Core Text choose fallback fonts themselves
  - [x] `LinkClickedEventArgs.LinkStart`/`LinkLength` (#766): the clicked link's place in `Text`,
        from the `ENLINK` character range (Win32), the link tag's extent (GTK) and the link
        attribute's effective range (Cocoa); the `(string)` constructor keeps an empty range
  - [x] Edit history (#766): `CanRedo`, `Redo`, `UndoActionName`, `RedoActionName` ("Typing", "Delete",
        "Drag and Drop", "Cut", "Paste", "Unknown" as WinForms names the Rich Edit `UNDONAMEID`s). Win32 asks the
        rich edit (`EM_CANREDO`, `EM_REDO`, `EM_GETUNDONAME`, `EM_GETREDONAME`); GTK and Cocoa answer from the
        core's one-level buffer, which can redo the edit an `Undo` took back until the next edit
  - [x] `Find` (#766): all seven WinForms overloads with `RichTextBoxFinds` (`MatchCase`, `WholeWord`,
        `Reverse`, `NoHighlight`), the `EM_FINDTEXT` range rules (an empty range searches everything) and the
        character-set scan; searched in the core over `Text`, so every backend answers alike
  - [x] `SelectionType` with `RichTextBoxSelectionTypes` (#766): `Empty`, `Text`, `Text | MultiChar` by the
        selected length, as `EM_SELECTIONTYPE` answers; the text holds no embedded objects, so the object kinds
        never appear. The core's answer on every backend
  - [x] Out of scope for the import, with the reason in `docs/winforms-api-coverage.md` (#766):
        `CreateRichEditOleCallback`, `OnImeChange`, `DrawToBitmap`, `RichTextBoxSelectionAttribute`,
        `RichTextBoxWordPunctuations`, `ImeContext`, `ImeModeConversion`
  - [x] `CanPaste(format)` (#766): whether `Paste()` puts something in for a format name — the text formats
        (`Text`, `UnicodeText`, `Rtf`) while the clipboard holds text, never in a read-only box; the WinForms
        `DataFormats.Format` argument (`DataFormats.GetFormat`) waits for the data-object members of #764
  - [x] `LoadFile`/`SaveFile` with `RichTextBoxStreamType` (#766): path and stream overloads over `Rtf`/`Text`, so each
        backend's own RTF engine reads and writes; RTF checked by its `{\rtf` opening, plain text UTF-8 (BOM, UTF-8,
        Latin-1 when reading), Unicode plain text UTF-16 LE; WinForms' enum values and exceptions
        (`RichTextBoxFileTests`)
  - [x] `RichTextShortcutsEnabled` (#766): turned off, Ctrl+L/E/R/J are swallowed before the editor and the
        `KeyDown` handlers, as WinForms' `ProcessCmdKey` does; they align paragraphs in the Win32 rich edit, and
        GTK and Cocoa have no such shortcuts of their own

### 7.4 Lists & selection
- [x] `ListBox` (native, or owner-drawn — §12) — items, per-item icons, wheel/keyboard scroll, `DataSource` binding,
      `SelectionMode` (None/One/MultiSimple/MultiExtended: Ctrl/Shift click + keyboard, sorted
      `SelectedIndices`, anchor ranges, caret via `FocusedIndex`); `FindString`/`FindStringExact` with
      `NoMatches`, `BeginUpdate`/`EndUpdate` and a settable `TopIndex` (painted and platform lists) as in
      WinForms (#765, `ListBoxFindUpdateTests`);
      WinForms' `SelectedIndexCollection`/`SelectedObjectCollection` (`Add`/`Remove`/`Clear` select, `Contains`,
      `IndexOf`, `CopyTo`, `IsReadOnly`) and `CheckedListBox`'s `CheckedIndexCollection`/`CheckedItemCollection`
      (#765, `ListBoxSelectionCollectionTests`); `PreferredHeight`, `IndexFromPoint(Point)`, an overridable `Sort()`,
      `DefaultItemHeight` and custom tab stops (`UseCustomTabOffsets`/`CustomTabOffsets` in dialog units)
      (#765, `ListBoxMiscMembersTests`)
- [x] `CheckedListBox` (owner) — per-item check state over the ListBox engine (`ItemCheck`
      veto-able before the flip, `CheckOnClick`, Space toggles selection, shared `CheckGlyph`
      with CheckBox, check states survive item mutation); the three WinForms check states (#765):
      `GetItemCheckState`/`SetItemCheckState` with `Indeterminate` (counted as checked, unchecked by a
      toggle), `ItemCheckEventArgs` in `CheckState` with WinForms' constructor order (also for `ListView` and
      the grid's `CellItemCheck`), `Items.Add(item, CheckState)`/`Add(item, bool)` (`CheckedListBoxCheckStateTests`)
- [x] List-control appearance and owner drawing (#446) — `DrawMode` (`OwnerDrawFixed`/`OwnerDrawVariable`)
      with `DrawItem`/`MeasureItem` over `IGraphics`-based `DrawItemEventArgs`/`MeasureItemEventArgs`
      (bounds, index, `DrawItemState`, font, colours, `DrawBackground`, `DrawFocusRectangle`; args reused,
      no per-paint allocation; public WinForms constructors for a subclass's own args, `Dispose`, drawing code's GDI+
      `Graphics` handed in as its surface — #765, `DrawMeasureItemEventArgsTests`), `ItemHeight`; `ListBox` `MultiColumn`/`ColumnWidth` (columns flow and scroll
      sideways), `HorizontalExtent`/`HorizontalScrollbar`, `IntegralHeight`, `ScrollAlwaysVisible`,
      `UseTabStops`, `BorderStyle`, `Sorted` (culture order, selection follows); `CheckedListBox.ThreeDCheckBoxes`;
      `ComboBox` `DropDownHeight`/`DropDownWidth`, `IntegralHeight`, `MaxLength`, `FlatStyle`, `Sorted`,
      `AutoCompleteSource` (`ListItems`/`CustomSource`/`FileSystem`/`FileSystemDirectories`) +
      `AutoCompleteCustomSource` (assignable, #765), `SelectionChangeCommitted` (user picks only), `TextUpdate`,
      `DropDownStyleChanged`; `DomainUpDown.Sorted`. Native widgets step aside to the owner painter only for
      settings they cannot honour (§12); importer maps every member and the handler signatures
- [~] `ComboBox` (native drop-down list, or owner field + popup in native theme — §12) — `DropDownList` and `DropDown`
      (hosted native TextBox editor), `DefaultSize` 121×23 growing to the measured line height when
      shorter (docked without a height), **items with icons** (shared ListBox row painter, pixel-
      identical rows), `PlaceholderText`, full keyboard model (Alt+Down/F4, closed-arrow
      selection, prefix cycling open and closed), light-dismiss popup sized by
      `MaxDropDownItems`, `DataSource` + `DisplaySelector`/`ValueSelector`/`SelectedValue`
      (lambda-shaped DisplayMember/ValueMember), `AutoCompleteMode`
      (`Suggest`/`Append`/`SuggestAppend`: the drop-down narrows to the matching items, the rest of the
      first match is filled into the field and left selected, and the list re-fits itself in place
      rather than re-showing, which would hand the pointer grab round). Candidates come from
      `AutoCompleteSource` (items by default; committing one sets `SelectedIndex`). A deletion never completes, told from
      an insertion by comparing against what was *typed* rather than what the field shows, because
      typing over a selected completion shortens the field. WinForms' `PreferredHeight` and the protected
      `OnSelectedItemChanged` (#765, `ComboUpDownSelectedItemTests`). Done; `Simple` style pending;
      `OnSelectedIndexChanged` declared on `ListControl` as in WinForms, overridden by `ComboBox` and `ListBox`
      (#765, `ListControlSelectedIndexChangedTests`); `ListControl`'s protected members for subclasses — `AllowSelection` (a `ListBox` with `SelectionMode.None`
      says no), `DataManager`, `FilterItemOnProperty` (both overloads, through the `[Bindable]` lookup),
      `RefreshItem`/`RefreshItems`, `SetItemCore`/`SetItemsCore` (#765, `ListControlProtectedMembersTests`)
- [~] `ListView` (owner, native metrics) — Details/List/LargeIcon/SmallIcon/Tile views, columns,
      per-item icons (`Large`/`SmallImageList` + `ImageIndex`), sub-items, groups (flattened
      header rows), checkboxes (`ItemCheck` veto + corner overlay in icon views), MultiExtended
      selection (ListBox engine parity), in-place sorting (`ColumnClick`, `Sorting`,
      `ItemSorter`, stable `ObservableList.Sort`), label editing (hosted TextBox, F2), header
      sort arrows, virtualized paint in every view, `GetItemAt` client hit-testing (every view,
      groups, header, scroll bar, virtual rows), `ItemDrag` (`ItemDragEventArgs`: a left press on an
      item that travels 4 px; empty space stays a rubber band, and a press on an already-selected item
      defers its click to release so a multi-selection drags whole) done; the Windows Forms options
      (#451): `GridLines`, `HeaderStyle`, `AllowColumnReorder` + `ColumnReordered` and
      `ColumnHeader.DisplayIndex`, divider resize with `ColumnWidthChanging`/`ColumnWidthChanged`,
      `HotTracking`/`HoverSelection`/`Activation`, `ItemMouseHover`, item tool tips, `LabelWrap`,
      `AutoArrange`/`ArrangeIcons`, `Alignment`, `BorderStyle`, `Scrollable`, `HideSelection`,
      `StateImageList`, `GroupImageList`, `TileSize`, background image (tiled or not), collapsible
      groups with subtitle/footer/task link (`GroupCollapsedStateChanged`, `GroupTaskLinkClick`),
      `OwnerDraw` with `DrawItem`/`DrawSubItem`/`DrawColumnHeader` (reused `IGraphics` args,
      `DrawDefault`), `ItemSelectionChanged`, the virtual-mode events (`CacheVirtualItems`,
      `SearchForVirtualItem` via `FindItemWithText`, `VirtualItemsSelectionRangeChanged`) and
      `ColumnHeader.ImageIndex`/`ImageKey`/`Tag` with change repaint done, all mapped by the import;
      `RightToLeftLayout` pending (#456); `ColumnHeader.Name`/`Index`/`ListView` and WinForms'
      `ColumnHeaderCollection` shapes on `Columns` (the `Add`/`Insert` overloads with width, alignment,
      key and image; `IndexOfKey`/`ContainsKey`/`RemoveByKey`), so runtime column code converts
      unguarded (#765, `ColumnHeaderCollectionTests`); `ListViewItem.Name`/`Index`/`ListView`/`Bounds`/
      `Position` (in the icon views a move to the cell nearest the point, `ListViewItemPositionTests`)/`Focused`/`EnsureVisible()`/`Remove()`/`Clone()` and the list's `FocusedItem`, `TopItem`, `GetItemRect`,
      `Clear()` and `BeginUpdate`/`EndUpdate` as in WinForms (#765, `ListViewItemMembersTests`); WinForms'
      `SelectedIndexCollection` (`Add`/`Remove`/`Clear` select and deselect), `SelectedListViewItemCollection`,
      `CheckedIndexCollection` and `CheckedListViewItemCollection` with their lookups (#765,
      `ListViewSelectionCollectionTests`); `ListViewGroup.Name`/`ListView`/`Items`,
      `HeaderAlignment`/`FooterAlignment` (painted), the key and alignment constructors and `Groups.Add(key, headerText)`
      (#765, `ListViewGroupMembersTests`); `LabelEditEventArgs(int)` and `ColumnWidthChangingEventArgs(int, int, bool)`
      (#765, `ListViewEventArgsConstructorTests`); `AutoResizeColumn`/`AutoResizeColumns` with
      `ColumnHeaderAutoResizeStyle`, `ColumnHeader.AutoResize`/`ImageList`/`Clone` and the widths -1 and -2 fitted
      when the list can measure (#765, `ListViewAutoResizeTests`); the item's `Cells`
      (WinForms' `SubItems`, the importer renames them) of `ListViewSubItem`s with `Text`/`Name`/`Tag`/`Bounds` and
      the keyed `ListViewSubItemCollection`, and WinForms' constructors from text arrays, cells, icons and groups
      (`ListViewItem(string, string)` rewritten to the label with `ImageKey`) (#765, `ListViewItemCellsTests`); WinForms'
      `ListViewItemCollection` shapes on `Items` (`Add`/`Insert` with key and icon, `IndexOfKey`/`ContainsKey`/`RemoveByKey`,
      `Find`) and `Items[key]`/`Columns[key]`/`Groups[key]` rewritten to `ItemByKey`/`ColumnByKey`/`GroupByKey` (#765, `ListViewItemCollectionTests`, `ListViewGroupMembersTests`);
      the item's and cells' `ForeColor`/`BackColor`/`Font` (painted), `UseItemStyleForSubItems`, `IndentCount`, `ImageList`,
      `ListViewSubItem.ResetStyle` and the colour constructors (#765, `ListViewItemStylesTests`);
      `GetItemRect(int, ItemBoundsPortion)`, `HitTest` with `ListViewHitTestInfo`/`ListViewHitTestLocations`,
      `FindNearestItem` and the item's `GetBounds`/`GetSubItemAt`/`FindNearestItem` (#765, `ListViewHitTestTests`);
      the owner-draw `DrawText(ContentAlignment)`, WinForms' `DrawText(TextFormatFlags)` from the compatibility package and
      `DrawListViewSubItemEventArgs.SubItem` (#765, `ListViewDrawTextTests`);
      `ListViewItemSorter`, `RedrawItems`, `ArrangeIcons(ListViewAlignment)` and the painted `InsertionMark`
      (#765, `ListViewSorterInsertionMarkTests`)
- [~] `TreeView` (owner) — nodes with expand/collapse (themed +/− glyphs, cancelable
      Before/After pipeline), per-node icons (`ImageIndex`/`SelectedImageIndex` via `ImageList`,
      lazily materialized), checkboxes (`AfterCheck`, shared `CheckGlyph`), full keyboard nav
      (arrows walk rows, Right into child, Left to parent, +/−/*/Space), `EnsureVisible`,
      virtualized paint over the lazily re-flattened visible-node list (100k nodes bounded), drag
      reorder/reparent (`AllowReorder`, `ItemDrag`/`NodeDragOver`/`NodeDrop`, above/onto/below
      insertion marker, translucent drag image `ShowDragImage`, own-subtree guard, hover auto-expand),
      lazy child population on first expand via a per-node delegate (`SetChildLoader`, virtual trees),
      `GetNodeAt` client hit-testing (so a drop target resolves the node under the pointer), per-node
      `ForeColor`/`BackColor` and `ToolTipText` with `ShowNodeToolTips` (#67) done; the Windows Forms
      options (#452): tree-wide `ImageIndex`/`ImageKey`/`SelectedImageIndex`/`SelectedImageKey` behind
      the per-node ones, `StateImageList` with `TreeNode.StateImageIndex`/`StateImageKey` (the first two
      images standing in for the check box), `FullRowSelect`, `HideSelection`, `HotTracking`, `Indent`,
      `LineColor`, `PathSeparator` with `TreeNode.FullPath`, `Scrollable`, `BorderStyle`, `DrawMode`
      (`OwnerDrawText`/`OwnerDrawAll`) with `DrawNode` (one reused `IGraphics` args object, `DrawDefault`),
      `NodeMouseClick`/`NodeMouseDoubleClick` (any button, right clicks do not select), `NodeMouseHover`
      and `ItemDrag` with the mouse button (`ItemDragEventArgs`, left and right drags) done, all mapped by
      the import; `RightToLeftLayout` mirrors the tree (#456); `TreeNode.Name` with the keyed
      `TreeNodeCollection` (`this[string]`, `IndexOfKey`, `ContainsKey`, `RemoveByKey`, `Find`, the keyed
      `Add`/`Insert` overloads) and `Contains`/`CopyTo`/`IsReadOnly`/settable `this[int]`, so runtime code
      and designer-written node names convert unguarded (#765, `TreeNodeKeyTests`); the WinForms
      constructors with image indices and children (`TreeNode(string, int, int)`, `(string, TreeNode[])`,
      `(string, int, int, TreeNode[])`), so designer-written nested nodes compile (#765,
      `TreeNodeConstructorTests`); the node's own navigation and state (`Index`, `FirstNode`/`LastNode`,
      `NextNode`/`PrevNode`, `NextVisibleNode`/`PrevVisibleNode`, `GetNodeCount`, `Remove()`, `IsSelected`,
      `IsVisible`, `Bounds`, `BeginEdit()`/`EndEdit(bool)`/`IsEditing`) as in WinForms (#765,
      `TreeNodeNavigationTests`); `TreeNode.NodeFont` (painted, and carried over from designer-written
      nodes), `TreeNode.ContextMenuStrip` (opened by a right-click on the node's row) and `Clone()`; the
      node's Win32 `Handle`/`FromHandle` and binary `Serialize`/`Deserialize` are out of scope with their
      reason (#765, `TreeNodeFontMenuCloneTests`); `TreeViewAction` on `TreeViewEventArgs`/`TreeViewCancelEventArgs` (`ByMouse`,
      `ByKeyboard`, `Unknown`, `Expand`, `Collapse`) with the WinForms constructors, also on `TreeListView` (#765,
      `TreeViewActionTests`); `HitTest` with `TreeViewHitTestInfo`/`TreeViewHitTestLocations`, `TopNode`,
      `VisibleCount`, `GetNodeCount` and `BeginUpdate`/`EndUpdate` on the tree (#765, `TreeViewHitTestTests`); `Sort()`, `Sorted` and `TreeViewNodeSorter`, a node added to a
      sorted tree going to its place (#765, `TreeViewSortTests`)
- [~] `TreeListView` (owner) — TreeView × ListView-Details hybrid done: hierarchy in the first
      column + selector-driven sub-item columns (`TreeListViewColumn`), shared engine pieces
      factored (`ITreeNodeHost`, `TreeRowList`, `TreeNavigation`, `HeaderRowPainter`,
      `ExpandGlyph` — glyphs pixel-identical to TreeView), per-node icons, full keyboard parity,
      virtualized at 100k nodes, `SetDataSource` with reflection-free children selector +
      cycle-bounding depth guard, horizontal scrolling when the columns are wider than the control
      (`HorizontalOffset`/`MaxHorizontalOffset`, a bar along the bottom, shifted wheel, and the
      header and hit-testing travelling with the columns), frozen columns pinned at the left
      (`TreeListViewColumn.Frozen`, the leading run only); column sorting, interactive column
      resize, label editing pending
- [~] `DataGridView` (owner) — **flagship owner-drawn control**:
  - [x] `AutoSizeRowsMode.AllCells` (#359) grows wrapped rows from the formatted cell text,
        column width and font. Test bounds, painting, hit testing, resizing and scrolling.
        Use it in the migration report and the resource editor's wrap mode.
  - [x] Column types (single `DataGridViewColumn` + `Kind` enum + per-kind selectors, one
        allocation-free paint switch): [x] text, [x] image, [x] image+text, [x] check (toggle via
        setter, read-only-gated), [x] button (per-cell enabled à la
        `DataGridViewDisableButtonColumn`), [x] link, [x] multi-image (per-icon click index),
        [x] progress (shared `GlyphRenderer` fill), [x] combo (popup list),
        [x] numeric up-down (hosted editor), [x] date-time picker (CalendarCore popup),
        [x] time picker (hosted `TimePicker`, `TimeSelector`/`TimeSetter`, per-column window and
        layout, TSV paste conversion),
        [x] masked text (hosted MaskedTextBox + per-column `Mask`), [x] domain up-down,
        [x] color (swatch + native ColorDialog edit), [x] list box (taller scrollable popup list,
        single pick via `ValueSetter` or a whole set via `SelectionMode` +
        `CheckedItemsSelector`/`CheckedItemsSetter`), [x] checked list box (popup checked list,
        vetoable `CellItemCheck`, set commit, joined closed-cell summary); radio/rating/tree cells
        deliberately out
  - [x] Read-only story: grid `ReadOnly`, column `ReadOnly`, per-cell `ReadOnlyCellSelector`
        row predicate — any level wins, WinForms semantics
  - [~] Per-row/cell presentation via lambdas (the `System.Windows.Forms.Extensions` attribute
        goodies, reflection-free): [x] row back-color/height/hidden/selectable predicates,
        [x] cell style/display-text/tooltip selectors, [x] clickable cells
        (`CellClick`/`CellDoubleClick`/`CellContentClick` with model row indices — stable under
        sorting — on the release, #715), [x] per-column `SortMode` + `SortComparison` over an index indirection
        (`Items` never mutated), [x] themed sort arrows, [x] `ColumnHeaderMouseClick` ahead of the
        built-in sort, both on the release (#715), and a cancellable `FilterButtonClick` with the header bounds ahead of the built-in
        filter menu (#64), [x] the WinForms mouse events (#450): `CellMouseDown`/`Up`/`Click`/`DoubleClick`/
        `Move`/`Enter`/`Leave` over data and header cells, `RowHeaderMouseClick`/`DoubleClick`,
        `ColumnHeaderMouseDoubleClick`, `CellContentDoubleClick`, and the column and row divider double
        clicks that size to the contents unless handled (`AutoResizeColumn`/`AutoResizeRow`;
        `DataGridViewMouseEventsTests`), [x] the WinForms paint events (#450): `CellPainting` over data and header cells
        (`Handled`, `PaintBackground`/`PaintContent`/`Paint`, header cells' parts apart (#715), the by-reference `CellStyle`), `RowPrePaint` (`PaintParts`,
        `Handled`, the `Paint…` methods) and `RowPostPaint`, the new row's included and `ClipBounds` the invalidated area
        (#715), one reused argument instance each
        (`DataGridViewPaintEventsTests`), [x] the WinForms notification events (#450): `CellEnter`/`CellLeave`/`RowEnter`/
        `RowLeave`, `CellToolTipTextNeeded`, `CellContextMenuStripNeeded`/`RowContextMenuStripNeeded` with the column's
        `ContextMenuStrip`, `Scroll`, the settings' `…Changed` events and `ColumnAdded`/`ColumnRemoved`/`ColumnWidthChanged`/
        `ColumnNameChanged`/`ColumnDisplayIndexChanged` (`DataGridViewNotificationEventsTests`), [x]
        `ColumnHeaderTextChanged`/`ColumnAlignmentChanged` and `Columns.CollectionChanged`, the handlers in the grid's
        sparse event list (#762, `DataGridViewNotificationEventsTests`), [x] the column and row
        `…Changed` events (#450): `AutoSizeColumnModeChanged`, `ColumnStateChanged`, `RowStateChanged`, `RowHeightChanged`
        and their siblings (`DataGridViewBandEventsTests`), [x] full merged rows
        (`FullRowTextSelector`: one full-width cell, skipped by navigation/selection/editing)
  - [~] Virtualized rows (millions of rows, constant memory) [x] done — holds with all
        presentation selectors active (bounded-ops test at 100k); [x] column resize (header
        divider drag + `AllowUserToResizeColumns` + per-column `AutoSizeMode` over the visible
        window); [x] frozen columns (leading pinned run over a clipped scrolled run), [x] frozen rows
        (#450: `DataGridViewRow.Frozen` pins the leading display rows; `DataGridViewFrozenRowsTests`), [x] WinForms'
        cell-valued virtual mode (#450: `CellValueNeeded`, `CellValuePushed`, `NewRowNeeded`; a million rows scrolled to
        the end ask for the visible rows only and repaint without allocating; combo and domain cells edit there, #715;
        `DataGridViewVirtualCellsTests`)
  - [~] [x] `DataSource`/`ObservableList<object?>` one-way binding via reflection-free `ValueSelector`,
        [x] cell editing (hosted editors, F2/double-click/typing, commit/cancel semantics incl.
        scroll-out commit), [x] validation (`CellValidating` veto) done; [x] formatting beyond
        selectors (`DataGridViewCellStyle.Format`/`FormatProvider`/`NullValue`, #448), and `DataSourceNullValue`, what
        an emptied cell stores (#715, `DataGridViewDataSourceNullValueTests`); [x] the WinForms
        editing pipeline (#449): `CellFormatting` (value and by-reference style), `CellParsing`
        (`ParsingApplied` stores through `ValueSetter`), `CellValueChanged`, `CellValidated`, `DataError`
        on a throwing setter, `EditingControlShowing` (with the by-reference `CellStyle` the editor then
        takes), `DataGridViewColumn.ValueType` as `CellParsing`'s
        `DesiredType` (the text converted to it; unbound text cells edit without setters),
        `CurrentCellChanged`/`CurrentCellAddress`,
        `StandardTab` cell-to-cell Tab, the editing pencil (`ShowEditingIcon`) and cell and row error
        glyphs and tooltips (`ErrorTextSelector`, `RowErrorTextSelector`, `…ErrorTextNeeded`,
        `ShowCellErrors`/`ShowRowErrors`; `DataGridViewEditingPipelineTests`); [x] `DataMember`
        picks a member's list of the data source (#469, `DataGridViewDataMemberTests`); [x] row management (#449):
        typing into the new row adds its item (`NewItemFactory`, else an `object?[]` row when unbound;
        `DefaultValuesNeeded`, `UserAddedRow`, `CancelRowEdit`), Delete-key deletion (`AllowUserToDeleteRows`, `UserDeletingRow`/
        `UserDeletedRow`), per-row resize from the row headers (`AllowUserToResizeRows`), `RowCount`,
        `RowsAdded`/`RowsRemoved`, `DataSource` list sources and `DataBindingComplete` (`DataGridViewRowManagementTests`);
        [x] `Rows` (`Add`, `Insert`, `Remove`, `RemoveAt`, `Clear`, the new row counted as in WinForms, bound grids
        refused or removing from the bound list), `CurrentRow`, `CurrentCell`, `grid[column, row]` and unbound
        columns reading their cell of an `object?[]` row (#449, `DataGridViewRowCollectionTests`); [x] a row's own
        `Height`, `Visible`, `ReadOnly`, `Resizable`, `ErrorText`, `Tag` and `DefaultCellStyle`, kept with its item
        (#449, `DataGridViewRowStateTests`); [x] frozen rows (#450); [x] `Columns` as a `DataGridViewColumnCollection`: by `Name`
        (`Columns["Id"]`, `Contains`, `Remove`), `Add(name, headerText)`, `AddRange`, `DataGridViewColumn.Index`
        (#449, `DataGridViewColumnCollectionTests`);
        [x] sorting events and view (#449): `SortCompare`, `Sorted`, `ScrollBars`,
        `AutoSizeColumnsMode`, `AutoSize` (`DataGridViewSortingAndViewTests`);
        [x] selection modes and clipboard (#449): `SelectionMode` (cell, full-row, full-column,
        row-header and column-header selection, Ctrl/Shift cell rectangles, Left/Right, `SelectAll`/Ctrl+A,
        `ClearSelection`, `IsCellSelected`, `SelectedCellAddresses`) and `ClipboardCopyMode` header text
        and row header cells (`DataGridViewSelectionModeTests`); [x] `SelectedRows`/`SelectedCells`/`SelectedColumns` in the WinForms
        order over row and cell views, `DataGridViewColumn.Name` (`DataGridViewSelectedCollectionsTests`);
        [x] column `Visible`, `ToolTipText`, `Tag`, the check column's `ThreeState`/`TrueValue`/`FalseValue`/`IndeterminateValue`
        and the button and link caption (`Text`, `UseColumnTextForValue`), and `DataPropertyName` through the items'
        `[Bindable]` lookup (#449, `DataGridViewColumnMembersTests`); [x] combo box column choices from `Items` or
        `DataSource`, a cell holding the `ItemValueSelector` member of its choice and showing its text, `DisplayMember`/`ValueMember`
        by name, `Sorted`, `MaxDropDownItems`, `DropDownWidth`, `DisplayStyle`/`DisplayStyleForCurrentCellOnly`
        (#449, `DataGridViewComboBoxColumnChoicesTests`); [x] a `BindingSource` data source is followed:
        its list changes add, remove and repaint rows (#449, `DataGridViewBindingSourceFollowTests`); [x] `AutoGenerateColumns`
        with WinForms' rules from the `[Bindable]` member list or a `DataTable`'s columns, `GenerateColumnsFor<T>`
        (#449, `DataGridViewAutoGenerateColumnsTests`); [x] the combo column's `AutoComplete` (typing in the open popup
        moves to the first choice starting with the typed text) and the text column's `MaxInputLength` capping its editor
        (#715, `DataGridViewInputLimitsTests`); [x] the image column (#715): kind `Image` shows the cell's value or the
        column's `Image`, laid out by `ImageLayout` (`Normal`, `Stretch`, `Zoom`), a click on it is a content click, and
        `Description` names it for assistive technology (`DataGridViewImageColumnTests`); [x] a cell's own `Style`, `Tag`,
        `ContextMenuStrip`, `ErrorText`, `ToolTipText` and `ReadOnly` and a row's own `ContextMenuStrip`, kept with the row
        item, with `CellStyleChanged`, `CellContextMenuStripChanged`, `CellErrorTextChanged`, `CellToolTipTextChanged`,
        `CellStateChanged` and `RowContextMenuStripChanged` (#715, `DataGridViewCellSettingsTests`); [x] a cell's and a
        row's `InheritedStyle`, the style chain resolved as WinForms does, the new row's own styles included (#715,
        `DataGridViewCellSettingsTests`); [x] a row's own
        `MinimumHeight` with `RowMinimumHeightChanged`, a virtual or bound grid's `RowHeightInfoNeeded`/`RowHeightInfoPushed`,
        and `IsCurrentRowDirty` with the virtual grid's `RowDirtyStateNeeded` (#715, `DataGridViewRowHeightInfoTests`);
        [x] a text cell edits in a `DataGridViewTextBoxEditingControl`, WinForms' `IDataGridViewEditingControl` over a
        `TextBox` (#715, `DataGridViewEditingControlTests`); [x] a combo box cell's edit hands out a
        `DataGridViewComboBoxEditingControl` whose selection follows the popup's pick (#715,
        `DataGridViewComboBoxEditingControlTests`); [x] the editing controls' `ApplyCellStyleToEditingControl`,
        `EditingControlWantsInputKey`, `EditingPanelCursor` and `RepositionEditingControlOnValueChange`,
        `IsCurrentCellInEditMode`, `NotifyCurrentCellDirty`, `Rows.SharedRow`, `DataGridViewRowCancelEventArgs.Row`,
        `AutoResizeRowHeadersWidth` and a cell's `EditType`/`IsInEditMode` (#715, `DataGridViewCorpusMembersTests`);
        [x] `HitTest` with `HitTestInfo`, `GetCellDisplayRectangle`/`GetRowDisplayRectangle`/`GetColumnDisplayRectangle`,
        `DisplayedRowCount`/`DisplayedColumnCount`, `FirstDisplayedScrollingRowIndex`/`…ColumnIndex`/`…ColumnHiddenWidth`,
        `FirstDisplayedCell`, `HorizontalScrollingOffset`/`VerticalScrollingOffset`, `InvalidateCell`/`Row`/`Column` and
        `UpdateCellValue`/`UpdateCellErrorText`/`UpdateRowErrorText`/`UpdateRowHeightInfo` (#715, `DataGridViewDisplayTests`);
        [x] `BeginEdit(bool)`, `EndEdit`, `CommitEdit(context)` (stores and keeps editing), `RefreshEdit`,
        `AreAllCellsSelected`, `GetCellCount`, the `AutoResizeColumns`/`AutoResizeRows`/`AutoResizeColumnHeadersHeight`
        overloads, `Sort(IComparer)` and `AutoGenerateColumnsChanged` (#715, `DataGridViewCommandsTests`);
        [x] a cell is the WinForms cell class of its column's kind (`DataGridViewTextBoxCell`, `…CheckBoxCell`,
        `…ComboBoxCell`, `…ButtonCell`, `…LinkCell`, `…ImageCell`), reading its kind settings from the column, and a combo
        box cell's own `Items` are its choices (#715, `DataGridViewCellTypesTests`, `WinFormsCellTypesImportTests`);
        [x] the element states: `State`/`Displayed`/`InheritedState` of rows, columns and cells, the row and column
        collections' `GetRowCount`/`GetRowsHeight`/`Get…Row` and `GetColumnCount`/`GetColumnsWidth`/`Get…Column`, the
        cell and column `Selected` setters, a cell's `Size`, `ContentBounds`, `EditedFormattedValue` and inherited
        lookups, `SetValues` and the row copies (#715, `DataGridViewStateQueriesTests`);
        [x] a row event's `Row`, `DataGridViewCellValidatingEventArgs.FormattedValue`, a style's `IsFormatProviderDefault`
        and the cell collection's `Contains`/`IndexOf`/`CopyTo` (#715, `DataGridViewEventArgsMembersTests`); the rest of
        the WinForms grid API is out of scope by kind, each with its reason in the API coverage report: accessible
        objects (#269), advanced border styles, the element base classes, constructing or mutating views, protected
        members of cells and rows, a derived grid's key and selection internals, flat styles and link colours;
        [x] `DataGridViewColumn.HeaderCell` and `DataGridViewRow.HeaderCell`,
        views with the header's value, tip, style, menu and tag, the sort glyph, the row header's painted value, and
        `ColumnHeaderCellChanged`/`RowHeaderCellChanged` (#715, `DataGridViewHeaderCellTests`); [x] `RowStateChanged`,
        `ColumnStateChanged` and `CellStateChanged` report `Selected` for what a selection change deselected and selected
        (#715, `DataGridViewSelectedStateTests`)
  - [~] [x] full-row selection, [x] keyboard nav (Up/Down/PageUp/PageDown/Home/End), [x] header rendering
        in native theme, [x] sorting, [x] `MultiSelect` (Ctrl/Shift, display-order ranges),
        [x] clipboard copy and [x] Excel-style TSV paste (`GetClipboardText`, per-cell setter
        conversion + validation veto, `PasteCompleted`) done
  - [~] [x] alternating row styles, [x] per-cell styles (`CellStyleSelector`, see the lambda
        presentation box) done, [x] the alternating row colour derives from the theme while unset
        (field background toward the text, none in high contrast; #126,
        `DataGridViewAlternatingRowColorTests`); [ ] DPI + dark mode verification pending
  - [x] Cell styles with WinForms inheritance (cell → row/`RowTemplate` → alternating → rows default →
        column → grid → theme; colours, selection colours, font, alignment, wrap, padding, format,
        null value) resolved without allocating on the paint path; header styles with
        `EnableHeadersVisualStyles`, `BackgroundColor`, `GridColor`, `BorderStyle`, `CellBorderStyle`,
        header border styles, header height/width size modes with edge drag, every `…Changed` event;
        imported from WinForms incl. the designer's style locals (#448, `DataGridViewCellStyleTests`,
        `WinFormsCellStyleImportTests`)
  - [x] WinForms' default look (#607): row headers on at 41 px (96 dpi) with the current-row marker
        placed as WinForms places it, the new row with its star (`AllowUserToAddRows`, `NewRowIndex`;
        editable since #449), the first cell current on realization, a current-cell highlight under
        `SelectionMode` (`RowHeaderSelect` default, `CellSelect`, `FullRowSelect`) and a focus ring,
        rows and headers only as wide as the columns over `BackgroundColor` (theme `Border` =
        `ControlDark`), `GridColor` from the new `ITheme.WindowFrame`, a `FixedSingle` frame in the text
        colour, a 23 px header row whose captions wrap under `AutoSize`, rows a font line + 9 px tall
        (`DataGridViewDefaultLookTests`)
  - [~] [x] Row headers (`ShowRowHeaders`/`RowHeaderWidth`, current-row marker), [x] column
        auto-size modes, [x] column drag-reorder (`DisplayIndex` indirection, model `Columns`
        untouched)
  - [x] Vertical virtualization (paints only the visible row range); [x] interactive vertical +
        horizontal scrollbars embedded via the shared renderer (structurally synced with
        `TopRow`/`HorizontalOffset`), auto-shown on overflow

### 7.5 Range & date
- [x] `TrackBar` (native, or owner-drawn — §12) — Min/Max/Value, `TickFrequency` ticks, horizontal/vertical, themed
      groove + accent fill + thumb, track paging + thumb scrub, Win32 key directions; `AutoSize` (#438)
      fixes the thickness at scroll-bar size × 8 / 3 (Windows Forms `PreferredDimension`) through the
      bounds constraint and swaps width and height on a turn; off by default so a bar keeps its size
- [x] `NumericUpDown` / `DomainUpDown` (owner spinner + hosted native TextBox editor) — decimal
      clamping/`Increment`/`DecimalPlaces`, domain matching + `Wrap`, themed spin buttons with
      timer-driven autorepeat (shared `AutoRepeat` engine); commit points documented (no focus
      model yet); `AutoSize` (#438): `PreferredHeight` (text line + field frame) + `Padding.Vertical`,
      the editor follows the field on every layout pass
  - [x] Windows Forms spinner members (#447): `ReadOnly`, `TextAlign` and `BorderStyle` on the native editor
        (the buttons and arrow keys still step a read-only spinner; `None` also drops the column outline),
        `UpDownAlign` (shared `SpinnerRenderer` column at either edge), `InterceptArrowKeys`,
        `NumericUpDown.Hexadecimal` (32-bit pattern parsing, `0x` prefix) and `Accelerations` (sorted table,
        button and keyboard spins, ended at either end of the range), a read-only `DomainUpDown` selecting by
        typed letter; packed into one flags byte, the table created on first use; allocation-free repaint
        (`UpDownWinFormsMembersTests`, `PaintAllocationTests`)
  - [x] `DomainUpDown.OnSelectedItemChanged(object, EventArgs)`, WinForms' non-virtual shape, calling the toolkit's
        `OnSelectedItemChanged(EventArgs)` (#765, `ComboUpDownSelectedItemTests`)
- [x] `HScrollBar`/`VScrollBar` (native, or owner-drawn — §12) — proportional thumb, channel paging, arrow autorepeat,
      Win32 `Maximum − LargeChange + 1` semantics, `Scroll` vs `ValueChanged` split, `DefaultSize`
      17×80 / 80×17; assigning an unchanged `SmallChange`/`LargeChange`/`Maximum`/`Value` pushes nothing to
      a native bar, so mirroring scroll state every frame does not redraw it (#117)
  - [x] Unify the two internal scrollbar renderers (`Drawing.ScrollBarRenderer` used by
        `Panel.AutoScroll` vs the `ScrollBar` control's own) into one implementation. They were the same
        arithmetic under two names: a container's extent/viewport/offset triple converts exactly into the
        Windows Forms quartet (`minimum = 0`, `maximum = extent - 1`, `largeChange = viewport`), so the
        thumb length and the position-to-pixel mapping now live in one place and the container-shaped
        calls convert and delegate. What legitimately differed — minimum thumb length, thumb inset,
        whether there are stepper buttons — is a `ScrollBarMetrics` profile, so neither caller's rendering
        changed: the pinned paint output is byte-identical.
- [x] `MonthCalendar` (owner) — `CalendarCore` engine (title + nav arrows, `FirstDayOfWeek`
      header, 6×7 grid with leading/trailing greying, today accent, single + Shift/drag range
      selection capped by `MaxSelectionCount`, `Min`/`MaxDate` clamps, full keyboard set incl.
      Ctrl+Page year paging, wheel month paging)
  - [x] Title drill-down (month → months of the year → years of the decade → decades of the
        century and back), shared by the `DateTimePicker` drop-down: per-level paging arrows and
        wheel, `Min`/`MaxDate` greying/bouncing at every level, keyboard (Ctrl+Up/Ctrl+Down,
        arrows, Home/End, PageUp/PageDown, Enter), allocation-free drilled-out repaint
  - [x] Windows Forms calendar members (#457): `BoldedDates`/`AnnuallyBoldedDates`/`MonthlyBoldedDates`
        with `Add…`/`Remove…`/`RemoveAll…`/`UpdateBoldedDates`, `CalendarDimensions` (up to 12 month pages,
        page-aware hit-testing, leading days on the first page and trailing days on the last, automatic size),
        `ScrollChange`, `ShowToday` (clickable today row, on by default), `ShowTodayCircle`, `ShowWeekNumbers`
        (ISO for Monday-first weeks), `TitleBackColor`/`TitleForeColor`/`TrailingForeColor` in a lazily created
        appearance object; allocation-free repaint with all of them on (`MonthCalendarWinFormsMembersTests`)
  - [x] Own `BackColor`/`ForeColor` (#529): `BackColor` fills the body (unset: the theme's field background),
        `ForeColor` draws the days and the today row; the title and trailing colours win where set;
        allocation-free repaint (`MonthCalendarWinFormsMembersTests`, `PaintAllocationTests`)
- [x] `CalendarView` (owner) — Outlook-style appointment scheduler, distinct from the `MonthCalendar`
      picker: `Day`/`WorkWeek`/`Week`/`Month` (`CalendarViewMode`) with a time grid (configurable
      `TimeScale`, shaded `WorkDayStart`/`WorkDayEnd`, "now" line) or a month day grid with chips +
      "+n more" overflow; reflection-free `SetAppointments<T>(…, Func<T,Appointment>)` binding into a
      start-sorted snapshot; side-by-side overlap column packing; click select (`SelectionChanged`),
      double-click/Enter `AppointmentActivate`, empty-time drag `TimeRangeSelected` (`DateRangeEventArgs`),
      drag-to-move/edge-resize of a movable appointment with a live snapped ghost and a north-south
      resize cursor — cancelable `AppointmentMoving` then `AppointmentMoved` (`AppointmentMoveEventArgs`),
      the app applies + re-binds, per-entry lockable via `Appointment.Movable` (locked entries show a
      padlock and refuse to drag), Escape cancels; an edge drag follows the pointer's day column so a
      start/end can be dragged onto another day; multi-day timed spans clamped per overlapping day
      with continuation chevrons — only a real (non-clamped) edge resizes, an off-view edge stays put;
      keyboard/wheel navigation; virtualized (only visible days laid out, bounded for
      100k), cached layout so populated repaints allocate zero — including a live drag preview — (empty
      ≈ 624 B, `Appointment` ≈ 48 B)
- [x] `ColorPicker` (owner) — a colour swatch that drops down a 40-colour standard palette
      (light-dismiss `IPopupPeer`); `SelectedColor`/`SelectedColorChanged`, keyboard-reachable, greys
      when disabled, and embeddable in a `RibbonHostItem`/`ToolStripControlHost`
- [x] Calendar per-day delegates on `MonthCalendar`/`DateTimePicker`/`CalendarCore`:
      `DayBackgroundProvider` (shade holidays), `DateSelectable` (predicate blocking picks), and
      `DayTooltipProvider` (per-day hover tooltip, shown by `MonthCalendar`)
- [~] `DateTimePicker` (owner field + popup calendar sharing `CalendarCore`) — Long/Short/Time/
      Custom invariant formats, `ShowCheckBox`/`Checked` greying, closed Up/Down day stepping,
      Alt+Down/F4, commit/cancel semantics, drop-down title drill-down done; per-part focus on the
      closed field pending
  - [x] Windows Forms picker members (#457): `ShowUpDown` (shared `SpinnerRenderer` column stepping the day,
        no calendar), `DropDownAlign` (`LeftRightAlignment`), `CalendarFont`, `CalendarForeColor`,
        `CalendarMonthBackground`, `CalendarTitleBackColor`, `CalendarTitleForeColor`,
        `CalendarTrailingForeColor` (lazily created appearance shared with the drop-down's `CalendarCore`),
        `FormatChanged` (`DateTimePickerWinFormsMembersTests`)
- [x] `TimePicker` (owner field + shared `Drawing.SpinnerRenderer` column) — `TimeSpan` `Value`,
      `Min`/`MaxTime` window, `ShowMinutes` (hours-only)/`ShowSeconds`/`Use24HourClock` layouts,
      per-part caret (click, Left/Right) with the spinner buttons, Up/Down and the wheel stepping the
      part under it, wrap-without-carry, timer-driven autorepeat via the shared `AutoRepeat` engine
  - [x] Double-click opens the analog `ClockFace` in a light-dismiss popup (the `IPopupPeer`
        mechanism `DateTimePicker` uses): staged hour → minute → seconds dial matching the field's
        precision, live preview into the field clamped to `Min`/`MaxTime`, picking the final part
        commits (OK/Enter too), Escape/outside-click cancel-and-revert
- [x] `ClockFace` (owner dial, reusable stand-alone or popup-hosted like `CalendarCore`) — themed
      analog picker: 12-hour ring + AM/PM toggle or two-ring 00–23 dial, minute/seconds rings snapping
      to a single unit, `Precision` (Hours/Minutes/Seconds) with picking the final part committing,
      click/drag/keyboard, stage machine with `Committed`/`Cancelled` callbacks,
      allocation-free repaint at every stage (cached strings, shared trig table, cached hand endpoint)
- [x] `ProgressBar` (native when horizontal, or owner-drawn — §12) — determinate (Min/Max/Value, accent fill), `Style.Marquee`
      (timer-driven sweep, allocation-free per tick), `Step`/`PerformStep`, vertical orientation

### 7.6 Menus, toolbars, status
- [~] `MenuStrip` / `ToolStripMenuItem` — owner-drawn via popup peers on all backends (one
      `MenuDropDown` engine drives menus, context menus, drop-down buttons, overflow); the
      native menu bar mapping (Win32 `HMENU`, `GtkMenuBar`, NSMenu) is a tracked follow-up
  - [x] Items with **icon + text**, separators, nested cascading submenus
  - [x] Top-level command items (no drop-down) run on click-release, mnemonic and Enter (#146)
  - [x] Win32 cascades hand the mouse capture between levels (`ExpectGrabHandoff`/`Regrab`), so a
        submenu opens on hover without a held button and its parent stays open when it closes (#136)
  - [x] Checked and radio-checked items (`CheckOnClick`, `CheckedGroup`)
  - [~] Keyboard: mnemonics rendered + activated while the bar/menu has focus; shortcut keys
        (`Keys` chords) displayed and dispatched via `ProcessShortcut`; form-wide routing and
        Alt bar activation blocked on the §7.1 focus model
    - [x] `RestoreFocus` (#761): the bar takes the focus for a menu (Alt+letter, F10, a click) and, when the menu
          closes or a command on the bar ran while it still has the focus, gives it back through the overridable
          `RestoreFocus()` to the control that had it (`MenuStripRestoreFocusTests`)
    - [x] The item's key hooks (#761): `ProcessCmdKey(ref Message, Keys)` sees every chord the menu bar dispatches,
          drop-downs included (a menu item clicks on its own `ShortcutKeys`, so an override can take any chord);
          `ProcessDialogKey` sees a key on the item the keyboard is on, in an open menu or on the bar, before the
          menu moves or clicks; `ProcessMnemonic` its mnemonic (bar letters, Alt+letter, typed in the open menu);
          `IsInputKey`/`IsInputChar` keep a key or character from the menu. The bases take nothing and the menu
          does the WinForms default (`ToolStripItemKeyTests`)
  - [x] `ICommand` wiring (auto enable/disable via `CanExecute`)
  - [x] The Windows Forms constructors: caption, icon and `Click` handler, with a `ShortcutKeys` overload, and
        caption, icon and drop-down items (#468, `MenuStripTests`)
  - [x] `ToolStripDropDown`/`ToolStripDropDownMenu` (#461): every drop-down item's `DropDown` (assignable, a
        shared `ContextMenuStrip` too) and `ContextMenuStrip`'s base; `DropDownOpening` and the cancelable
        `Opening` run before the drop-down is measured, so items added there show in the same opening (an item
        with a handler offers its drop-down before it has children); `Opened`, cancelable `Closing` and
        `Closed` with `ToolStripDropDownCloseReason` (a cancelled light dismissal shows the level again),
        `ItemClicked`/`DropDownItemClicked` before the click, `DropDownOpened`/`DropDownClosed`; `AutoClose`
        (off: no grab, only `Close()` closes), `DefaultDropDownDirection` (submenu side), `Show` with a
        direction, `DropShadowEnabled` (Win32 `CS_DROPSHADOW` class, Cocoa `hasShadow`; GTK as the compositor
        draws it), `ShowCheckMargin`/`ShowImageMargin`; `MenuStrip.MenuActivate`/`MenuDeactivate`
  - [x] `ToolStripItem.Highlighted`/`PerformHighlight` (#762): raised as the pointer, the keyboard or `Select()` puts the
        highlight on an item, on a strip, the menu bar or in an open drop-down, where `Selected`/`SelectedChanged` now
        work too (`MenuItemCapabilityTests`)
  - [x] Owner-drawn menu items (#762): `ToolStripMenuItem.OwnerDraw` with `MeasureItem` (as the drop-down opens) and
        `DrawItem` (every paint, clipped, allocation-free) in drop-downs and on the menu bar, which grows to its tallest
        item (#1020)
  - [x] Item fonts (#1020): `ToolStripItem.Font` measures and draws the caption and the shortcut text of a row in a
        drop-down and of an item on the menu bar; a font taller than the themed row makes the row, or the bar, taller
        (`MenuItemCapabilityTests`)
  - [x] Copies of owner-drawn items (#1020): `CloneMenu` and `MergeMenu` of the compatibility package have the original
        measure and draw its copies, through `PerformMeasureItem`/`PerformDrawItem` (`WinFormsMenuCloneTests`)
  - [x] Multi-column drop-downs (#762): `Break` starts a column, `BarBreak` one behind a line; Left/Right move between
        them. A drop-down using neither these nor owner draw keeps no layout
  - [x] Right-to-left drop-downs (#762): `ToolStripDropDown.RightToLeft`, inherited from the owner item, its strip or
        drop-down, or a context menu's `SourceControl`; rows, columns, arrow keys, submenu side and opening side mirror
- [x] `ContextMenuStrip` — `Control.ContextMenuStrip` + right-click at the cursor on both
      owner-drawn and native-widget controls (peer `ContextMenuRequested` from WM_CONTEXTMENU /
      a GTK button-3 press, plus the Menu / Shift+F10 keyboard request)
  - [x] `SourceControl` (#761): the control the menu last opened for (right-click, keyboard request or
        `Show(control, …)`; a show at a screen point keeps it); `ToolStripMenuItem.IsMdiWindowListEntry` tells the MDI
        window list's generated entries from the menu's own items (`ContextMenuSourceControlTests`)
- [x] `ToolStrip` (owner) — icon+text buttons, toggles (`CheckOnClick`), separators,
      `ToolStripDropDownButton`/`ToolStripSplitButton` (checkboxes + icons in their drop-downs via
      `ToolStripMenuItem`), `ToolStripControlHost` hosting a real `Control` (combo/date/time/colour
      pickers), overflow chevron popup, `ImageList`, `DefaultSize` 100×25 growing to its item row
      when shorter (docked without a height); `MenuStrip` 200×24 and `StatusStrip` 200×22 alike; that
      growth is `AutoSize` (#438, on by default as in Windows Forms; off keeps the given height) on all
      three, and `ToolStripItem.AutoSize`/`Size` lay an item out at its designed width when off
      — hosts are placed by the layout pass (realize, resize, item/font/theme change), before the form
      loads and never while painting, so a host that resizes itself when placed settles in one pass
      instead of repainting the bar forever on Win32 (#459)
    - [x] Item layout members (#761): the tool strip places every item on it through the overridable
          `SetBounds(Rectangle)` (code calling it moves the slot until the next pass); a changed slot raises
          `OnBoundsChanged`, then `OnLayout` (`"Bounds"`) and `LocationChanged`, from two slot arrays that take turns
          (no copy, no allocation per pass); `DefaultSize` (empty: measured) is the `Size` until one is set;
          `SetVisibleCore` is what `Visible`/`Available` set; `Anchor`/`Dock` are kept with their WinForms defaults
          (`ToolStripItemBoundsTests`)
    - [x] `ToolStrip.OverflowButton` (#761): a `ToolStripOverflowButton` (a drop-down button the strip owns, not
          one of its `Items`) whose `Bounds`/`Placement` follow the chevron, whose `ShowDropDown()` opens the
          overflow, which the renderer's overflow background is painted for, and whose drop-down is a
          `ToolStripOverflow` (`ToolStripOverflowButtonTests`)
  - [x] Split and drop-down buttons (#461): `ToolStripSplitButton.ButtonClick` on the main zone only (the
        arrow only opens the drop-down), `ButtonDoubleClick` (a quick second click, once a handler listens),
        `DefaultItem`/`DefaultItemChanged`, `DropDownButtonWidth`; `ToolStripDropDownButton.ShowDropDownArrow`
    - [x] Runtime members converted code calls (#761): `ToolStripDropDownItem.ShowDropDown()`/`HideDropDown()`
          (an item on a `ToolStrip` or `MenuStrip`), the `OnDropDownShow`/`OnDropDownHide` hooks (before
          `DropDownOpened`/`DropDownClosed`), `DropDownDirection` (honoured by both strips) and
          `DropDownLocation`; the split button's `ButtonBounds`/`SplitterBounds`/`DropDownButtonBounds`,
          `ButtonPressed`/`ButtonSelected`/`DropDownButtonPressed`/`DropDownButtonSelected`,
          `ResetDropDownButtonWidth()`
    - [x] What a derived strip or item overrides or sets (#761): `DefaultAutoToolTip`, `DefaultDisplayStyle` and
          `DefaultShowItemToolTips` are protected virtual as in WinForms; the split button's `OnButtonDoubleClick` is
          public; `ToolStripItem.Owner` is settable (moves the item to the end of that strip, `null` takes it off);
          `ToolStripComboBox.AutoCompleteCustomSource` is assignable (`ToolStripOverridableDefaultsTests`)
  - [x] `ToolStripLabel` (#461), its own item instead of a status label: no hover or pressed look, and a link
        mode (`IsLink`, `LinkBehavior`, `LinkColor`/`ActiveLinkColor`/`VisitedLinkColor`, `LinkVisited`, hand
        cursor) on tool and status strips; `ToolStripStatusLabel` derives from it and adds `BorderSides` in a
        `Border3DStyle`; status-strip panels raise `Click`
  - [x] Item accessibility (#761): `AccessibilityObject`, made on the first request by the overridable
        `CreateAccessibilityInstance` as a `ToolStripItem.ToolStripItemAccessibleObject` (name, description, role, state,
        slot, "Press"/"Open" or `AccessibleDefaultActionDescription`; the default action clicks or opens it), a child of
        its strip's element (separators and hosted controls left out), named by `AccessibleName`, the caption or, icon-only, the
        `ToolTipText`; the accessibility settings share one lazy part, so the item's settings shrank;
        `OnRequestCommandExecute` runs the `Command` after a click and can hold it back (`ToolStripItemAccessibilityTests`)
  - [x] `ToolStripComboBox` and `ToolStripTextBox` — `ToolStripControlHost`s around the toolkit's
        `ComboBox` and native `TextBox` with the WinForms surface (`Items`, `SelectedIndex`,
        `DropDownStyle`, `Text`, `TextBoxTextAlign`, `ReadOnly`, `MaxLength`, their events; the host
        forwards `TextChanged`/`Key*`/`Enter`/`Leave`/focus events), WinForms default widths (121/100),
        listed in the overflow with the control's text (#350)
    - [x] The WinForms importer maps both (`WinFormsMapping`, no longer guarded by
          `#if WINFORMS_ORIGINAL`; `TextBox.TextAlign`/`TextBoxTextAlign` through the
          `HorizontalAlignment` enum map) and the designer replays them inside a strip with their
          literal entries, `Text`, `HostWidth` and settings (#350)
    - [x] The hosted controls' members forwarded (#559): on `ToolStripTextBox` `Lines`, `TextLength`,
          `Modified`, `WordWrap`, `HideSelection`, `ShortcutsEnabled`, the auto-completion trio and the
          `AcceptsTab`/`BorderStyle`/`HideSelection`/`Modified`/`Multiline`/`ReadOnly`/`TextBoxTextAlign`
          `…Changed` events; on `ToolStripComboBox` `DropDownHeight`/`DropDownWidth`, `IntegralHeight`,
          `FlatStyle`, `MaxLength`, `Sorted`, `AutoCompleteSource`/`AutoCompleteCustomSource`, the
          field's selection (`SelectionStart`/`SelectionLength`/`SelectedText`, `Select`, `SelectAll`),
          `FindString`/`FindStringExact`, `GetItemHeight`, `BeginUpdate`/`EndUpdate` (also new on
          `ComboBox`) and `DropDownStyleChanged`/`TextUpdate`. No state of their own; every WinForms row
          of both items maps, and the designer replays the settings and the custom completion lists
          (`ToolStripHostedItemTests`, `ComboBoxOwnerDrawTests`, `WinFormsConversionTests`)
    - [x] The editing members (#761): `ToolStripTextBox.CanUndo`/`Undo`/`ClearUndo`/`Copy`/`Cut`/`Paste`/
          `DeselectAll`/`ScrollToCaret`, and `ToolStripComboBox.SelectionChangeCommitted` (so an
          `OnSelectionChangeCommitted` override converts to a handler)
    - [x] The character and line queries (#766): `ToolStripTextBox.GetLineFromCharIndex`/
          `GetFirstCharIndexFromLine`/`GetFirstCharIndexOfCurrentLine`/`GetPositionFromCharIndex`/
          `GetCharIndexFromPosition`/`GetCharFromPosition` forward to the hosted `TextBox`
          (`ToolStripTextBoxCharQueryTests`)
    - [x] `ToolStripTextBox.AutoCompleteCustomSource` is assignable (#766), as on `TextBox` and
          `ToolStripComboBox`: the hosted box shares the collection, `null` leaves an empty one (`ToolStripHostedItemTests`)
- [x] `StatusStrip` — `ToolStripStatusLabel` (incl. `Spring`; `&` shown as typed, `ToolStripItem.UseMnemonic`), embedded progress item (shared
      renderer), size grip, hosted controls via `ToolStripControlHost` (`HostWidth` slot, inset 2 px,
      pushed right by springs, hidden with their item) (#105); hosts are placed by the layout pass, before
      the form loads and never while painting, so a composite host that keeps its own size (a zoom
      control with a text box) settles in one pass instead of repainting forever on Win32; `HostWidth = 0`
      takes the control's own width (#426)
  - [x] Layout-style hooks (#761): `StatusStrip.OnSpringTableLayoutCore()`, the overridable spring step of the
        `Table` layout (an override that skips the base keeps every panel at its measured width), and
        `ToolStripDropDownMenu.LayoutStyle` (default `Flow`, kept; the menu engine always stacks the rows)
        (`StripLayoutStyleHookTests`)
  - [x] `ToolStripProgressBarItem` `Style` (`Marquee` sweeps on one clock per strip, at the shortest
        `MarqueeAnimationSpeed`, only while one sweeps on a realized strip), `Step`/`PerformStep`/`Increment`;
        hosted by `ToolStrip` too (#461)
  - [x] `ToolStripItemCollection` `Add` overloads of Windows Forms: `Add(text)`, `Add(image)`, `Add(text, image)` and
        `Add(text, image, onClick)` return the item the owning strip's `CreateDefaultItem` makes (a `ToolStripButton`
        on a `ToolStrip` or a plain `ToolStripDropDown`, a `ToolStripMenuItem` on a `MenuStrip`, a `ContextMenuStrip`
        or a menu item's drop-down, a `ToolStripStatusLabel` on a `StatusStrip`, a `ToolStripSeparator` for `"-"`);
        `Add(item)` returns its index; `AddRange(ToolStripItemCollection)` moves another strip's items; mapped for
        the import (`ToolStripItemCollectionAddTests`, `WinFormsConversionTests`)
    - [x] The Windows Forms constructors (#761): items with a caption and an icon, a click handler, a `Name`, a
          drop-down's items (`ToolStripDropDownButton`, `ToolStripSplitButton`, the protected `ToolStripDropDownItem`
          and `ToolStripItem` ones) and a label's link flag; the hosts' and the gauge's name constructors,
          `ToolStripControlHost(control, name)`, `ToolStrip(params items)`, and `ToolStripItemCollection(owner, items)`,
          which lists items without taking them off their strip (`ToolStripItemConstructorTests`)
  - [x] Strip layout and rendering (#458): `ToolStripBase` is the shared base of `ToolStrip`, `MenuStrip` and
        `StatusStrip` (`Items`, `AllowMerge`, `AllowItemReorder`, `CanOverflow`, `GripStyle`/`GripMargin`,
        `ImageScalingSize`, `LayoutStyle`, `RenderMode`/`Renderer`, `ShowItemToolTips`, `Stretch`,
        `TextDirection`; `ItemAdded`/`ItemRemoved`/`ItemClicked`, `BeginDrag`/`EndDrag`, `LayoutCompleted`,
        `LayoutStyleChanged`, `RendererChanged`, `PaintGrip`). `ToolStrip` lays out all five
        `ToolStripLayoutStyle`s (the stack layouts follow the WinForms split-stack algorithm: right-aligned
        items from the far end, `Overflow` `Always`/`Never`/`AsNeeded`, the chevron drop-down lists what does
        not fit, `CanOverflow = false` drops it instead; `Flow` wraps, `Table` is one column), draws a dotted
        grip (default `Hidden`, unlike WinForms' `Visible`) and drags items with Alt held when
        `AllowItemReorder` is set
    - [x] `LayoutSettings` and `CreateLayoutSettings(ToolStripLayoutStyle)` on every strip (#770): a `Flow` strip
          hands out `FlowLayoutSettings`, a `Table` strip (and the status strip) `TableLayoutSettings`, the stacks
          `null`; the same object until the style changes, made by the overridable `CreateLayoutSettings`.
          `ToolStrip` flows in all four `FlowDirection`s, with `WrapContents` and per-item flow breaks, and lays a
          table out by `ColumnCount`/`RowCount` (WinForms' 0/0 default: one column), column and row styles
          (absolute, auto-size, percent of what is left), pinned cells and spans; `CellBorderStyle` and `GrowStyle`
          are kept; menu and status strips keep their own arrangement. Assigning another strip's or panel's settings
          copies them. The state sits in an attached slot
          and an item's cell in its rarely-made settings, so a strip that never asks pays nothing
          (`ToolStripLayoutSettingsTests`, runtime sample `StripGrid.cs`)
    - [x] `DefaultDropDownDirection` on every strip (#761): set, or resolved as in WinForms (below a horizontal
          strip, above one docked at the bottom, right of a vertical one, left of one docked right, mirrored
          right to left); an item without a `DropDownDirection` of its own opens that way
    - [x] Strip queries converted code calls (#761): `GetItemAt(x, y)`/`GetItemAt(Point)` (tool, status and menu
          strips; a menu bar's items now report their `Bounds`), `GetNextItem(start, direction)` (wrapping,
          skipping separators and unavailable items), `IsDropDown`, an overridable `DefaultGripMargin`;
          on `ToolStrip` `DisplayedItems`, `GripDisplayStyle` and `IsCurrentlyDragging`
    - [x] Strip members a custom strip or layout uses (#761): an overridable `DefaultDock` (`None`: a strip stays
          where its bounds put it; a derived strip returning another dock is docked from its construction),
          `MaxItemSize` (the item area less the grip), `ResetMinimumSize()`, `SetItemLocation(item, location)`
          (through the item's `SetBounds`; another strip's item throws) and `SetDisplayedItems()`, called after
          each `ToolStrip` layout pass
    - [x] `ToolStripRenderer` is an abstract base with the WinForms `Draw…`/`OnRender…` pairs and their event
          args; `ToolStripProfessionalRenderer` (the toolkit look, `ToolStripManager.Renderer`'s default) and
          `ToolStripSystemRenderer` (bevelled) paint from `ITheme`. A strip refills one set of render args per
          part, so painting allocates nothing; `RenderMode = Custom` throws, a custom renderer sets it
      - [x] Public render-argument constructors (#761): `ToolStripRenderEventArgs(g, strip)` /
            `(g, strip, bounds, backColor)`, the item, text, image (own or given), separator, arrow and grip
            arguments, filled from the strip or item as a paint pass would, so converted code can call a
            renderer itself; `ConnectedArea` (always empty: drop-downs are painted by the menu engine); the
            text arguments' `Text`, `TextFont`, `TextRectangle` and `TextDirection` are settable, so a renderer
            can adjust the caption before painting it
      - [x] `ToolStripItemTextRenderEventArgs.TextFormat` and the `TextFormatFlags` constructor (#770):
            `TextFormatFlags` (WinForms' names and values) lives in the core (`Hawkynt.NativeForms.Drawing`), the
            compatibility package's `TextRenderer`, `ControlPaint` and visual styles take that one; the
            `ContentAlignment` constructor and a strip's paint pass fill `TextFormat` from the alignment (right to
            left for an item set to it), and the stock renderers place a caption other than the item's own by
            it, ending it in an ellipsis for an ellipsis flag. Converted strip-renderer code keeps its flags and
            hands the arguments the surface, not the package's `Graphics`
      - [x] `ProfessionalColorTable` (#761): the 57 WinForms colours as overridable properties, each derived
            from the theme (`Application.Theme`, or the desktop's with `UseSystemColors`); `ProfessionalColors`
            reads the same values statically. `ToolStripProfessionalRenderer(ProfessionalColorTable)` paints
            button, overflow, strip background, border, grip and separator from the table it was given
            (gradients begin → middle → end, `RoundedEdges` leaving the border's corners out); without one it
            keeps the theme look, and `ColorTable` hands out the theme's table
      - [x] Menu and status strips from the table (#761): a menu strip runs `MenuStripGradientBegin` →
            `MenuStripGradientEnd` across (right to left from the right edge, solid when vertical) and has no
            border; a status strip runs `StatusStripGradientBegin` → `StatusStripGradientEnd` the same way and
            draws its top line in `StatusStripBorder`, through `DrawToolStripBorder` as in WinForms
      - [x] The rest of the WinForms renderer shape (#761): `DrawMenuItemBackground`, `DrawImageMargin`,
            `DrawItemCheck`, `DrawLabelBackground`, `DrawToolStripStatusLabelBackground` and
            `DrawStatusStripSizingGrip` with their `OnRender…` overrides; a `Render…` event per part raised after it
            paints (handlers kept sparse, none stored until subscribed); `Initialize(ToolStrip)` when a renderer
            takes a realized tool strip over and `InitializeItem` for each of its items and every item added later;
            `Offset2X`/`Offset2Y` and `ScaleArrowOffsetsIfNeeded`. The menu bar paints its background, items and
            captions, the status bar its background, labels and sizing grip, and the tool strip its labels through
            the renderer; drop-down rows are still painted by the menu engine
      - [x] `ToolStripRenderer.CreateDisabledImage` (#761): the image's own `DisabledImage` (the greyed variant the
            backend realises from its pixels), the image itself when it has none
    - [x] `ToolStripManager.Merge`/`RevertMerge` (both overloads, the latter reapplying later merges), `Renderer`,
          `RenderMode`, `RendererChanged`; merging follows the WinForms rules (`MergeAction` `Append`, `Insert`,
          `Replace`, `Remove`, `MatchOnly` matched by text then `MergeIndex`, recursing into drop-downs) and
          works between any two `IToolStrip`s that allow it, `ToolStripDropDown` included
      - [x] By name and by rule (#761): `FindToolStrip` (a strip on an open form, nested ones too), `Merge(source,
            targetName)` and `RevertMerge(targetName)`, `IsValidShortcut` (WinForms' rule), `IsShortcutDefined` (menu
            items of open forms, drop-downs included), `VisualStylesEnabled` (kept, announced, always the theme
            look); `ToolStripBase.Orientation`; WinForms' `ToolStripManagerRenderMode` imports as `ToolStripRenderMode`
    - [x] `IGraphics.DrawTextRotated` for `Vertical90`/`Vertical270` text (Win32 escapement font, Cairo and
          CoreGraphics rotation; a level fallback for other surfaces)
  - [x] Item appearance and events (#460): `DisplayStyle`, `Alignment`, `ImageAlign`/`TextAlign`/
        `TextImageRelation`, `ImageScaling` (whole-factor crisp scaling to `ImageScalingSize`),
        `ImageTransparentColor` (keyed once per image), `BackColor`/`ForeColor`/`Font`, `Margin`/`Padding`,
        `TextDirection`, `RightToLeft`, `AutoToolTip` (WinForms defaults per kind), `DoubleClickEnabled`,
        `Name` (with the `Items[key]`/`ContainsKey`/`IndexOfKey`/`RemoveByKey`/`Find` lookups), `Owner`/
        `OwnerItem`, `Selected`/`Pressed`/`Bounds`/`Placement`, `MergeAction`/`MergeIndex`, `Available` vs
        `Visible` (the latter also false while the strip is hidden), `CommandParameter`, the accessibility
        trio, and the `MouseDown`/`Up`/`Move` (item coordinates), `MouseEnter`/`Leave`/`Hover`,
        `DoubleClick`, `Paint`, `LocationChanged`, `OwnerChanged`, `SelectedChanged`, `AvailableChanged`,
        `BackColorChanged`/`ForeColorChanged`, `DisplayStyleChanged`, `RightToLeftChanged`,
        `Command…Changed` and `QueryAccessibilityHelp` events. All settings sit in one lazy part per item;
        an item added to another strip moves there
    - [x] What an item hears from its strip (#761): a change of the strip's `Enabled`, `BackColor`, `ForeColor`,
          `RightToLeft` or `Font` reaches each item (`OnParentEnabledChanged`, `OnParentBackColorChanged`,
          `OnParentForeColorChanged`, `OnParentRightToLeftChanged`, `OnOwnerFontChanged`), which raises its own
          event where it inherits the setting; `OnFontChanged`; the item's `Renderer`
    - [x] The importer maps every member above (`WinFormsMapping`; `AllowClickThrough` dropped because every
          backend's canvas takes the first click) and the designer replays the item settings inside a strip
    - [x] Item drag and drop (#761): `AllowDrop` makes the item a drop target of its own on tool, menu and status
          strips (`DragEnter`/`DragOver`/`DragLeave`/`DragDrop` and their `On…` overrides instead of the strip's;
          the strip turns into a target without its own `AllowDrop`); `DoDragDrop(data, effects[, completed])` starts
          a drag the strip carries, with the item hearing `GiveFeedback`/`QueryContinueDrag`. Items of an open
          drop-down take no drops: the menu engine's popup is no control the drag engine hits (`ToolStripItemDragDropTests`)
      - [x] The drag-image overload (#770): `ToolStripItem.DoDragDrop(data, effects, IImage, Point, bool)` gives the
            strip-carried drag the image as `Control`'s does (#764); the item's `GiveFeedback` carries it
    - [x] Item members around the settings (#761): `ResetBackColor`/`ForeColor`/`Font`/`Image`/`DisplayStyle`/
          `Margin`/`Padding`/`RightToLeft`/`TextDirection`, overridable `DefaultMargin`/`DefaultPadding`,
          `CanSelect` (not a separator, not a plain label), `GetCurrentParent()`/`Parent`, `OnParentChanged`,
          `ShowKeyboardCues`, and `DismissWhenClicked` (an item that returns false keeps its menu open)
    - [x] Item geometry for converted code (#761): `Width`/`Height` (the slot once laid out, else `Size`; setting
          them sets `Size`), `ContentRectangle` (inside the two-pixel edge, in item coordinates as in WinForms),
          `IsOnDropDown` (in a drop-down or the overflow) and `IsOnOverflow`; a drop-down opens at a screen point
          (`Show(Point)`, `Show(Point, direction)`, `Show(int, int)`, on its owner item's form or the active one),
          at client coordinates (`Show(Control, int, int)`), again where it last was (`Show()`), and `Visible`
          reads and sets whether it is open
    - [x] Item disposal (#761): `ToolStripItem` is `IDisposable` — `Dispose()` (once) runs the overridable
          `Dispose(bool)`, which takes the item off its strip, then raises `Disposed`; `IsDisposed` reports it. A
          drop-down item disposes the drop-down it made itself (`ToolStripDropDown.IsAutoGenerated`), not one code
          assigned; a host disposes its control (`ToolStripItemDisposeTests`)
    - [x] Runtime members converted code calls (#761): item `Invalidate()`/`Invalidate(Rectangle)` (the
          slot on the strip), `Select()` (keyboard-style highlight, `SelectedChanged`), `GetPreferredSize`
          (the strip's measured size); `ToolStripControlHost.Focused`, `OnSubscribeControlEvents`/
          `OnUnsubscribeControlEvents` (constructor / `Dispose`); `ToolStripDropDownItem.HasDropDown` and
          an overridable `CreateDefaultDropDown`; a settable `ToolStripDropDown.OwnerItem`; settable
          `ArrowRectangle`/`Direction` on the arrow args; `StatusStrip.SizeGripBounds`
    - [x] `ToolStripControlHost.ControlAlign` and `OnHostedControlResize` (#761): a hosted control that keeps a
          smaller size than its slot (tool and status strips) sits at `ControlAlign` (default `MiddleCenter`); a
          control resizing itself, not placed by the strip, calls the overridable `OnHostedControlResize`, whose
          base lays the strip out again (`ToolStripControlHostAlignTests`)
    - [x] Controls hosted in a drop-down (#1037): a `ToolStripControlHost` in a `ToolStripDropDown` or
          `ContextMenuStrip` shows its control in the popup, which takes the mouse, the keyboard and Tab; the popup
          follows the control's size, Escape and a press outside close it as `AutoClose` says and give the focus
          back; the form stays active and `AutoClose = false` leaves the focus in the owner
          (`DropDownHostedControlTests`, `GtkDropDownHostedControlTests`, `Win32DropDownHostedControlTests`, and the
          `--shoot` probe on Win32 and Cocoa)
- [x] `ToolStripContainer` / `ToolStripPanel` (#349) — tool strips docked into edge panels, in rows, movable
      between rows and panels
  - [x] `ToolStripPanel` with `ToolStripPanelRow` rows: strips side by side at the offsets they ask for (pushed
        along by the one before, springing back when it leaves; a too-short row closes its gaps from the end, then
        shrinks its last strips into their overflow), rows stacked across, the panel as thick as its rows (nothing
        while empty); `Orientation` (from the dock, flipping `RowMargin`) turns its tool strips; `Join` (first row,
        by row, at a point), `PointToRow`, moving a strip in code rafts it, `BeginInit`/`EndInit` join designer-placed
        strips at their locations; a tool strip shows its grip in a panel; `Locked`, `Rows` and
        `ToolStripPanelRowCollection`; `Renderer`/`RenderMode`/`RendererChanged` with
        `DrawToolStripPanelBackground`, `ToolStripPanelRenderEventArgs.Handled` and `InitializePanel`
        (`ToolStripPanelTests`)
  - [x] `ToolStripContainer`: a `ToolStripPanel` on each edge (top and bottom the whole width, left and right
        between them, vertical) around a `ToolStripContentPanel` filling the rest; an edge panel without strips
        takes no room, `*ToolStripPanelVisible` hides one; the container takes no controls of its own;
        `ToolStripContentPanel` raises `Load` once, paints through its `Renderer` (`RenderMode` `System` by
        default) with `DrawToolStripContentPanelBackground`, `ToolStripContentPanelRenderEventArgs.Handled` and
        `InitializeContentPanel` (`ToolStripContainerTests`)
  - [x] Moving strips by the grip (rafting): the move cursor over the grip; a drag moves the strip along its row
        (pushing the next one, swapping past its middle), into another row or a new one, and on release into
        another panel within 10 px of the pointer, which turns it; `BeginDrag`/`EndDrag`; locked panels neither
        give nor take strips (`ToolStripPanelDragTests`)
  - [x] `ToolStripManager.SaveSettings`/`LoadSettings` (form, optional key): each named strip's panel, location,
        visibility and (with `AllowItemReorder`) item order in a plain file under `LocalUserAppDataPath`, no
        reflection (`ToolStripManagerSettingsTests`)
  - [x] Import and designer: `ToolStripContainer`, `ToolStripContentPanel`, `ToolStripPanel` and `ToolStripPanelRow`
        map to the toolkit's; the designer's `ContentPanel.Controls`/`TopToolStripPanel.Controls`… paths fill the
        container's panels in the converted form and on the design surface; the container and the panel are in the toolbox
        (`WinFormsToolStripContainerTests`)
- [~] `ToolTip` — owner-drawn controls with Initial/AutoPop delays via `Timer` + popup done;
      `OwnerDraw` + `Popup` (size/cancel) + `Draw` (with standard-part helpers) done, owner-drawn tips
      use the toolkit surface on native widgets too, `UseFading` fades toolkit tips in over 150 ms on
      `FrameClock` and shows them at once under reduced motion (#84); the Windows Forms options (#463):
      `ToolTipTitle` with `ToolTipIcon` (title row with a status disc), `IsBalloon` (rounded frame and stem
      under the pointer), `BackColor`/`ForeColor` (also on the owner-draw args), `StripAmpersands`,
      `AutomaticDelay`, `ReshowDelay`, `UseAnimation` and `Enabled` (WinForms' `Active`) done, styled tips on
      the toolkit surface over native widgets too, all mapped by the import (`ShowAlways` dropped: tips always
      show) (`ToolTipWinFormsTests`); native-widget controls and per-item tips in lists/trees/grids pending
  - [x] Tips shown from code (#769): the six `Show(text, window, …)` overloads (under the pointer or at the
        window's centre, or at a point relative to the window; for a duration or until hidden; only while the
        window's form is active), `Hide(window)`, `RemoveAll`, `StopTimer`, `CanExtend`, on the toolkit surface on
        every backend (`ToolTipShowTests`, converted unguarded in `WinFormsToolTipShowTests`)
- [x] `HelpProvider` (#354) — `SetHelpString`/`SetHelpKeyword`/`SetHelpNavigator`/`SetShowHelp`
      (+ `ResetShowHelp`, `CanExtend`) and `HelpNamespace`; F1 raises `Control.HelpRequested` on the
      focused control, bubbling to the parent until a handler takes it, through the form's dialog-key
      chain (an input-key claim or an F1 menu shortcut wins)
  - [x] F1 with a help string shows it in a themed popup below the control, wrapped at 320 px, closed by
        a click, Escape or any key (`Help.ShowPopup`); with a `HelpNamespace` it opens the help target
        instead, at the keyword for `HelpNavigator.Topic` (`Help.ShowHelp`/`ShowHelpIndex`)
  - [x] Help targets open through `IPlatformBackend.OpenUri`: `ShellExecuteW` (Win32),
        `gtk_show_uri_on_window` (GTK), `-[NSWorkspace openURL:]` (Cocoa); relative paths resolve against
        the application folder, a `.chm` opens whole
  - [x] F1 is taken at each backend's top-level key hook (GTK window `key-press-event`, Win32 message
        loop, Cocoa event loop) so native widgets ask for help too; checked live on GTK under Xvfb
        (demo autopilot), Win32 and Cocoa by build only
  - [x] WinForms import maps `HelpProvider`, its four setters, `HelpNamespace` and `HelpNavigator`
        instead of guarding them under `#if WINFORMS_ORIGINAL`; designer toolbox lists it (Help icon)
- [x] `ErrorProvider` (#347) — `SetError`/`GetError`/`Clear`, `Icon` (standard red disc or an `IImage`),
      `BlinkStyle`/`BlinkRate` (five blinks ending lit, WinForms phases), `SetIconAlignment`/`SetIconPadding`;
      an owner-drawn icon beside the control in its parent, outside its bounds, that follows it on move,
      resize, hide and reparent, is skipped by flow/table/anchor layout and Tab, shows the message as a
      tip, and publishes it with the control's accessible description; `RightToLeft` mirrors the alignment
      (#463) (`ErrorProviderTests`)
  - [x] Bound to data as in WinForms (#769): `ErrorProvider(Control)`, `ContainerControl`, `DataSource`,
        `DataMember`, `BindToDataAndErrors`, `UpdateBinding` show the current item's `IDataErrorInfo` (or
        `ObservableObject`) errors beside the bound controls, following position, item and binding changes;
        `HasErrors`, `CanExtend`. `ErrorProviderDataBindingTests`, `WinFormsErrorProviderMembersTests`

### 7.7 Media & misc
- [x] `PictureBox` (owner) — `Image`, `SizeMode` (Normal/Stretch/Center/Zoom letterbox), `BorderStyle`
  - [x] Loading and placeholders (#464) — `ImageLocation` (path, `file:` URI or http(s) URL, decoded by
        `ImageDecoder`), loaded on the first paint or by `Load()`/`Load(url)` (synchronous, throws) and
        `LoadAsync()`/`LoadAsync(url)`/`CancelAsync()` (background, `LoadProgressChanged` and
        `LoadCompleted` on the UI thread); `WaitOnLoad`; `InitialImage` while loading and `ErrorImage`
        after a failure, centered at their own size; `PictureBoxSizeMode.AutoSize` sizes the box to the
        image plus its border; `SizeModeChanged`. State on one lazy part, events on the sparse list
        (`PictureBoxLoadingTests`, `PaintAllocationTests`, `DesignPictureBoxMembersTests`)
- [x] `ImageList` (icon storage shared by list/tree/combo/tab/toolbar) — pre-realization ARGB
      storage, lazy per-backend materialization with per-index caching (`ImageList.GetImage`),
      one `ImageSize` for all entries, dispose drops native bitmaps but keeps pixels, badge overlays
      (`AddBadged`, §7.9); wired into ListBox/ListView/TreeView/TreeListView/ComboBox/TabControl
      via `ImageIndex`-style members (`ImageKey` string lookup not offered — indices only)
  - [x] Windows Forms construction (#567): `ImageList` is a `Component`; `ImageList()` makes the 16 × 16
        default and `ImageList(IContainer)` hands the list to the container that disposes it (the
        designer's `new ImageList(this.components)`); `ImageSize` is settable, sizing later images and
        resampling stored ones when changed after; `ToolStrip`/`MenuStrip`/`StatusStrip.ImageList` serve
        items without a list of their own (`ImageListTests`, `ImageListVariantTests`, `ComponentModelTests`)
  - [x] Windows Forms' `Images` collection (#765): `ImageList.Images` is an `ImageList.ImageCollection` over
        the same entries: `Add(IImage)`/`Add(key, IImage)`/`Add(IImage, Color)`/`AddRange`/`AddStrip` copy an
        image in from its pixels, resampled to `ImageSize`; `this[int]`/`this[string]` hand out a new image of
        the running backend, assigning replaces an entry and keeps its key; `Count`, `Empty`, `Keys`,
        `IndexOfKey`, `ContainsKey`, `RemoveAt`, `RemoveByKey`, `SetKeyName`, `Clear`, enumeration; removing or
        replacing repaints the controls drawing from the list; `Contains`/`IndexOf`/`Remove` of an image throw
        as in WinForms. Code-behind using them converts unguarded (`ImageListImagesTests`, runtime sample
        `ImageLists.cs`)
  - [x] `ImageList.Draw(g, Point, index)`, `Draw(g, x, y, index)` and `Draw(g, x, y, width, height, index)` paint an
        entry as WinForms code does; converted GDI+ drawing code hands in its `Graphics`' surface (#765,
        `ImageListDrawTests`, runtime sample `ImageListDraw.cs`)
  - [x] `TransparentColor` and `ColorDepth` (#463): an opaque pixel of the transparent colour realizes
        transparent, and depths below 32 bits reduce an entry when it is realized (alpha as a mask, 5 bits
        per channel, the six-level cube, the 16 standard colours); the stored pixels stay as added, so
        setting either after the images were added (designer order) applies too; both mapped by the
        import (`ImageListColorTests`)
  - [x] Per-DPI variants (#185): `AddPng(key, png, scale)` / `AddVariant` store 1x/1.25x/1.5x/2x art of one
        logical image; drawing picks the variant closest to the drawn size (unscaled on a match, the
        larger on a tie), and controls that drew at `ImageSize` draw at `ImageSize` × the display scale
        once the list carries variants
  - [x] Crisp icon scaling: `ImageList.Scaling` (`ImageScaling.Crisp`, the default, or `Smooth`). Under
        `Crisp` an entry drawn at a size no variant has — in the surface's device pixels — is drawn from a
        copy the list makes once at exactly that size: enlarged with xBRZ (2×–6×, converted from
        Hawkynt's C# Framework Extensions, `THIRD-PARTY-NOTICE.Xbrz.txt`) and area-averaged down where
        the factor overshoots, never bilinearly stretched; at most `RescaledPerEntry` copies per entry.
        The ribbon, tool strip, status strip, menus and the image-bearing buttons and labels draw icons
        through it; an image set directly on a control is enlarged by whole factors, nearest-neighbour.
        `Smooth` leaves the stretching to the surface, for thumbnails. Pinned by `XbrzTests`,
        `ImageListRescaleTests` and `GtkIconCrispnessTests`.
  - [x] Lists and grids on the same path: `ListView` image-list icons (every view) go through
        `ImageList.Draw` at the box's device size; a direct `ListViewItem.Image`, `ListBox`/`ComboBox` row
        icons and `DataGridView` cell, multi-image and badge icons are placed like any directly set icon.
        The rule: an image list decides by its `Scaling`; a directly set image is an icon (`Crisp`)
        unless its owner says it shows pictures — `DataGridViewColumn.ImageScaling = Smooth` fills the
        box with the smooth filter, and an explicit `ImageSize` with `KeepImageAspectRatio = false`
        still stretches. Check boxes and sort arrows are vector glyphs and need no rescaling. Pinned by
        `GtkIconCrispnessTests` (1× pixel-exact, 2× xBRZ/nearest, the copy made once, the smooth column).
  - [x] Every other image on the same rule. Icons (crisp): image lists in `TreeView`, `TreeListView` (and
        their drag images), `TabControl`, `Accordion`, `Breadcrumb`, `NavigationView`, `DockPanel`
        captions, `PropertyGrid`, `CulturePicker` flags, the ribbon, strips and menus through
        `ImageList.Draw`; `ComboBox` image-list icons at the icon box's device size under the list's
        `Scaling` (they were taken at `ImageSize` and doubled nearest-neighbour); directly set icons
        through the shared placement — `Button`/`CheckBox`/`RadioButton`/`Label`/`IconLabel`/`GroupBox`/
        `Expander`/`MenuButton`/drop-down buttons, `ProgressTile.Image`, `GraphNode.Icon` (16 units × the
        zoom), `CodeCompletionItem.Image`, and the custom icon of `MessageBox.Show(…, IImage)` (a
        `PictureBox` told it shows an icon). The designer's zoomed surface (`TransformedGraphics`)
        forwards the icon's scaling and multiplies `DeviceScale` by the zoom, so at 200 % an image list
        hands over its 2× copy. Native widgets that draw an icon themselves: a GTK button's image and a
        custom GTK cursor get a copy of the window's scale factor in pixels, nearest-neighbour, at that
        device scale (rebuilt on `notify::scale-factor`); every AppKit icon (`NSButton`/label image,
        `NSCursor`, status item) carries a doubled representation at the same point size; Win32
        `BUTTON`/`STATIC` bitmaps and custom cursors are handed over as they are and never resampled. Pictures (smooth): `PictureBox`,
        `ZoomPanel`, `DataGridViewColumn.ImageScaling = Smooth`, `ImageList.Scaling = Smooth`.
        Rendered content (smooth, drawn at its logical size): `ColorPicker` gradients, the
        `CodeTextBox` minimap. Vector glyphs, drawn at device resolution and never an image: the
        `CodeTextBox` gutter (breakpoint, bookmark, diagnostics, change bar, fold boxes), completion
        kind glyphs, `MessageBox` standard icons, check marks, sort arrows. Left to the shell: window
        icons (`gtk_window_set_icon`, `WM_SETICON`) and the Win32 tray icon, which the desktop scales.
        A `Label` with an image is always painted, so the GTK label peer never shows one. Pinned by
        `GtkIconCrispnessTests` (1× pixel-exact, 2× nearest/xBRZ, cached copies, smooth pictures),
        `TransformedGraphicsIconTests` and `CocoaIconRepresentationTests` (macOS).
  - [x] Template images (#185): `SetTemplate` marks an alpha mask that is filled with `Tint` (default the
        theme's text colour), `SelectionText` when selected and `DisabledText` when disabled, cached per
        (index, colour, size) in a bounded ring (`TintCacheCapacity`); a theme change (snapshot or
        `Application.Theme` assignment) drops the cache; a warm repaint allocates nothing
  - [x] Every image-bearing control passes its state: ToolStrip, StatusStrip, menus, Ribbon (items, QAT,
        fields, collapsed groups), TreeView, TreeListView, ListView, ComboBox, TabControl, Accordion,
        NavigationView, Breadcrumb, DockPanel captions and auto-hide tabs (PropertyGrid draws no images)
- [~] `NotifyIcon` (tray) — Win32 `Shell_NotifyIconW` with message-only callback window done;
      GTK throws (GtkStatusIcon deprecated; StatusNotifier/D-Bus is the tracked follow-up)
  - [x] Notifications (#463): `ShowBalloonTip` (both overloads) with `BalloonTipText`/`Title`/`Icon` and
        `BalloonTipShown`/`Clicked`/`Closed` — the shell balloon (`NIF_INFO`) on Win32, a desktop
        notification over `org.freedesktop.Notifications` (GIO D-Bus) on GTK, `NSUserNotificationCenter`
        on Cocoa; `MouseDown`/`MouseMove`/`MouseUp` with the screen position, `ContextMenuStrip` on a
        right release, `Icon` as an `AnimatedImage`; all mapped by the import (`NotifyIconWinFormsTests`,
        `GtkNotificationTests`, `Win32NotifyIconDataTests`)
- [x] `WebView` (native host, #134) — WebView2 on Win32 (hand-written COM vtables, no SDK; shipped
      loader or installed Evergreen runtime), WebKitGTK 4.1/4.0 on GTK and WKWebView on macOS, all loaded lazily; `Url`,
      `Navigate`, `GoBack`/`GoForward`/`CanGoBack`/`CanGoForward`, `Reload`, `DocumentTitle`, `Navigated`,
      `NavigationFailed`, `DocumentTitleChanged`, static `IsAvailable`, themed placeholder reporting
      `EngineUnavailable`, `WebViewEnvironment.UserDataFolder`; see [controls/webview.md](controls/webview.md)
- [x] `WebView.Navigating` — cancelable, before every top-level navigation (#134)
- [x] `WebView.NavigateToString` (#134)
- [x] `WebView` on macOS — `WKWebView` peer (WebKit.framework through the Objective-C runtime; run-time
      navigation delegate, title by key-value observing) (#134)
- [x] `WebView.Print()` — the engine's own print UI, waiting for a loaded document (#134)
- [x] `WebView.ExecuteScriptAsync` returning JSON — completes on the UI thread, faults with
      `WebViewScriptException`, cancelled by its token, `Dispose` or a lost engine (#134)
- [x] `WebView.ZoomFactor` following `AutoScaleMode` (DPI is left to the engine, which already follows it) (#134)
- [x] `WebView` Windows Forms `WebBrowser` options and events (#465) — `AllowNavigation` (the page's own
      navigations and new windows refused, the control's go ahead), `AllowExternalDrop`, `ContextMenuEnabled`,
      `ScriptDialogsEnabled`, `ScrollBarsEnabled`, `ShortcutsEnabled` (one document script per engine:
      WebView2 `AddScriptToExecuteOnDocumentCreated`, WebKitGTK user script, `WKUserScript`), `DocumentCompleted`,
      `NewWindow` (no window ever opens; uncancelled loads here), `ProgressChanged`, `DownloadStarting`,
      `Navigating.TargetFrameName`, `Stop`; the WinForms importer maps every `WebBrowser` member (`ScriptErrorsSuppressed`,
      `DocumentText` and `Refresh` through translate rules)
- [x] `WebView` navigation state and requests (#544) — `IsBusy`, `IsDocumentLoaded`, `CanGoBackChanged` /
      `CanGoForwardChanged` (raised when the value changed), `Navigate(url, postData, additionalHeaders)` (WebView2
      `NavigateWithWebResourceRequest`, WKWebView `NSMutableURLRequest`, WebKitGTK headers on a `WebKitURIRequest`
      and the body as a self-submitting form of its url-encoded fields); `WebBrowser`'s `ReadyState`,
      `EncryptionLevel`, `IsOffline`, `GoHome`/`GoSearch`, `Navigate` into a new window or a named frame and with a
      request, `ShowPrintDialog`/`ShowPrintPreviewDialog`/`ShowPageSetupDialog` (the engine's print UI),
      `ShowPropertiesDialog`, `ShowSaveAsDialog` and the three enums from the compatibility package; overrides of
      `OnEncryptionLevelChanged` and `OnFileDownload` run from `Navigated` and `DownloadStarting`
      (`WebViewNavigationStateTests`, `WebViewRequestTests`, `WinFormsWebBrowserTests`, the request scenario on
      WebKitGTK and WebView2)
- [x] `WebView` script bridge (#544) — `WebMessageReceived` (`window.nativeForms.postMessage` over WebView2's
      `WebMessageReceived`, a WebKitGTK script message handler and a `WKScriptMessageHandler`), `StatusText` /
      `StatusTextChanged` (the link under the pointer, `window.status`), `ObjectForScripting` (`window.external`
      calls answered by promises) with `IScriptObject`, the `[ScriptObject]` source generator and `ScriptValue`,
      `EngineVersion` (WebView2, WebKitGTK, WebKit.framework); `WebBrowser.Version` from the compatibility package;
      the importer marks `[ComVisible(true)]` classes `[ScriptObject]` partial; the bridge opens only when used
      (`WebViewScriptBridgeTests`, `WinFormsWebBrowserTests`, `WinFormsTierTests`, the bridge scenario on WebKitGTK
      and WebView2)
- [x] `WebBrowser`'s HTML document (#544) — `HtmlDocument`, `HtmlElement`, `HtmlElementCollection`, `HtmlWindow`,
      `HtmlWindowCollection`, `HtmlHistory`, `HtmlElementEventArgs`, `HtmlElementErrorEventArgs`,
      `HtmlElementInsertionOrientation` and `WebBrowser.Document` / `DocumentText` / `DocumentStream` / `DocumentType`
      from the compatibility package: a numbered object registry in the page, calls waiting for the page's answer,
      DOM events over the `WebView.SetMessageChannel` channel (`window.nativeForms.postChannel`), objects of an
      earlier document detached; `DomDocument`/`DomElement`/`DomWindow`/`DomHistory` out of scope (MSHTML COM
      objects); `ReturnValue`, `BubbleEvent`, `Handled` and `HtmlDocument.Stop` have no effect, as the engines deliver
      events after the page's handlers ran (`WinFormsHtmlDocumentTests`, `WebViewScriptBridgeTests`,
      `WinFormsTierTests`, the DOM scenario on WebKitGTK and WebView2)
- [x] `PropertyGrid` (owner) — category grouping, per-type editors reusing the real pickers, and the
      source-generated `PopulateGrid` of §16; see [controls/propertygrid.md](controls/propertygrid.md)

### 7.8 Dialogs (native common dialogs)
- [x] `MessageBox.Show` (buttons/icons mapped; `MessageBoxW` / `GtkMessageDialog`)
  - [x] WinForms' remaining message box members (#769): the icon aliases `Hand`, `Stop`, `Exclamation`,
        `Asterisk`; `CancelTryContinue` with `DialogResult.TryAgain`/`Continue` on every backend; the Help overloads
        (`helpFilePath` with keyword, navigator or parameter, with or without an owner, and `displayHelpButton`)
        through the owner-drawn box's Help button, which opens the help or raises `HelpRequested` and keeps the box
        open (`MessageBoxWinFormsTests`, converted unguarded in `WinFormsMessageBoxTests`).
- [x] `ThreadExceptionDialog` (owner layout over native buttons) — see §7.1, unhandled UI-thread exceptions (#609)
- [~] `OpenFileDialog` / `SaveFileDialog` — WinForms filter syntax, `FilterIndex`, `Multiselect`
      (`IFileDialog` with the `GetOpenFileNameW` family as the classic fallback / `GtkFileChooserDialog`);
      `FilterIndex` write-back pending
- [x] `FolderBrowserDialog` (`IFileOpenDialog` folder picker, `SHBrowseForFolderW` seeded through its
      callback / GTK select-folder), `Description` shown as the title while `Title` is empty
- [x] `ColorDialog`, `FontDialog` (`ChooseColorW`/`ChooseFontW` / GTK choosers with Pango
      round-trip)
- [x] The full option sets of the common dialogs (#462): every `CommonDialog`, `FileDialog`,
      `OpenFileDialog`, `SaveFileDialog`, `FolderBrowserDialog`, `ColorDialog` and `FontDialog` member the
      WinForms designer offers (`Tag`, `HelpRequest`, `FileOk`, `Apply`, the checks, prompts and
      presentation options), native per backend where the platform has the option and run by the core
      inside the dialog where it has not; dialogs are components in the designer's tray. Per-backend
      matrix in [backends.md](backends.md#common-dialog-options); `DialogOptionsTests`
  - [x] The members WinForms code calls on the dialogs (#769): `Reset()` on every dialog, a project's own
        `CommonDialog` through `RunDialog(nint)` with the owner's native handle, `FileDialog.FileNames` on the base,
        `SafeFileName(s)`, `OpenFile()` (open and save), `ClientGuid` and `CustomPlaces` (Win32 shell dialog, GTK
        shortcut folders), `ColorDialog.CustomColors` (Win32); the Win32 hook procedures, `Instance`, `Options` and
        the `Events` keys out of scope with their reason (`CommonDialogMembersTests`, `WinFormsCommonDialogTests`)
- [x] `TaskDialog` (#589): the Windows Forms API — `ShowDialog(page)` / `ShowDialog(owner, page)`,
      `TaskDialogPage` with caption, heading, text, icon (standard, shield bars, image), standard and
      custom buttons or command links, default button, radio buttons, verification box, expander,
      footnote, progress bar (incl. marquee), `AllowCancel`/`AllowMinimize`/`SizeToContent`, `Created`/
      `Destroyed`/`HelpRequest`/`LinkClicked`, `Click` with `AllowCloseDialog`, live updates and
      `Navigate`; native `TaskDialogIndirect` on Win32, composed from toolkit controls in the platform
      theme on GTK/macOS (and Win32 under a dark theme); importer maps it by namespace.
      `TaskDialogTests`, `TaskDialogFormTests`, `Win32TaskDialogTests`, `WinFormsTaskDialogImportTests`
- [x] `PrintDocument` (#353) — `BeginPrint`/`EndPrint`/`QueryPageSettings`/`PrintPage`, `PrintPageEventArgs`
      (`Graphics` as `IGraphics`, `MarginBounds`, `PageBounds`, `HasMorePages`, `Cancel`), `DocumentName`,
      `OriginAtMargins`, `PrinterSettings` (`PrinterName`, `Copies`, `FromPage`/`ToPage`, `PrintRange`,
      `Collate`, `Duplex`, print to file), `DefaultPageSettings` (`PaperSize`, `Landscape`, `Margins`),
      `Print()`; page units are hundredths of an inch; each page is recorded once and replayed onto the
      preview and the printer (`StartDocW` on a printer DC / `GtkPrintOperation` / a PDF through
      `NSPrintOperation`); see [controls/printing.md](controls/printing.md); `PrintDocumentTests`, `GtkPrintingTests`
- [x] `PrintDialog` and `PageSetupDialog` (#353) — `PrintDlgExW`/`PrintDlgW`/`PageSetupDlgW`,
      `GtkPrintUnixDialog`/`GtkPageSetupUnixDialog`, `NSPrintPanel`/`NSPageLayout`; a cancelled dialog
      changes nothing and returns `Cancel`, as does a backend without printing; on Win32 also from a thread that is no
      STA, over an owner or none (#1026); `PrintDialogTests`, `Win32PrintingTests`, `Win32DialogOwnerTests`
- [x] `PrintPreviewControl` (owner) and `PrintPreviewDialog` (#353) — `Zoom`/`AutoZoom`, `Columns`/`Rows`,
      `StartPage` + `StartPageChanged`; cached page recordings repainted without allocation; a two-page
      document shows two pages; `PrintPreviewTests`
- [x] Printer capabilities (#767) — `PrinterSettings.CanDuplex`/`IsPlotter`/`LandscapeAngle`/`MaximumCopies`/
      `SupportsColor`, `PaperSizes`/`PaperSources`/`PrinterResolutions` (quality levels first) and
      `InstalledPrinters` as WinForms' nested collections, `CreateMeasurementGraphics`; `PageSettings.PaperSource`/
      `PrinterResolution` travel with the job; `PaperSource`/`PaperSourceKind`, `PrinterResolution`/
      `PrinterResolutionKind`, every `PaperKind`, `PrinterUnit`/`PrinterUnitConvert` (converted from dotnet/winforms).
      `IPrintSystem.GetCapabilities`: `DeviceCapabilitiesW` and the `DEVMODEW` on Win32, the toolkit's defaults
      elsewhere; `IsDirectPrintingSupported` in the compatibility package; the `DEVMODE`/`DEVNAMES` handles and
      `MarginsConverter` are out of scope with their reason (`PrinterCapabilitiesTests`, `Win32PrintingTests`,
      `WinFormsConversionTests`, `WinFormsMappingTests.ApiCoverage`)
- [x] Print controllers (#767) — `PrintDocument.PrintController` (a `StandardPrintController` until set) runs in
      Windows Forms' order around the document's events; `PreviewPrintController` keeps the pages
      (`GetPreviewPageInfo`, `PreviewPageInfo` with an image drawn at the screen's resolution, `UseAntiAlias`); a
      controller of the application's own may hand the handlers its own surface; `PrintControllerWithStatusDialog`
      shows the page under way and cancels the run; a failed run reaches the controller as cancelled
      (`PrintControllerTests`, `PrintDocumentTests`, `WinFormsMappingTests.ApiCoverage`)
- [x] The WinForms import maps the printing components (#353) — `PrintDocument`, `PrintDialog`,
      `PageSetupDialog`, `PrintPreviewDialog`, `PrintPreviewControl` with their designer members;
      `System.Drawing.Printing` becomes `Hawkynt.NativeForms.Printing`; a `PrintPage` handler drawing with
      GDI+ is converted as a paint handler is (#1168), and kept only for a member without a counterpart
- [x] `SynchronizingObject` of `System.Timers.Timer`, `FileSystemWatcher` and `Process` (#1168): the import hands the control
      in as the compatibility package's `SynchronizeInvoke`; the events come on the UI thread, without reflection
      (`WinFormsSynchronizeInvokeTests`, `WinFormsConversionTests`)

### 7.9 Modern extras (controls users expect today; owner-drawn, native-themed)
- [x] `ToggleSwitch` (owner) — themed pill + thumb, accent when on, optional caption, click/Space (snap, no animation yet)
- [x] `SplitButton` / `DropDownButton` (owner) — shared `DropDownButtonBase` over the MenuDropDown engine; SplitButton gates its main action through `ICommand`
- [x] `Expander` (owner) — collapsible header (themed triangle + caption, click/Space) +
      content whose child peers hide while collapsed; height restores on expand. Docked children lie
      below the header (`ExpanderTests`)
- [x] `Accordion` / `AccordionPane` (owner) — Outlook-style stack of collapsible panes hosting real
      nested children; `Single`/`Multiple` `ExpandMode`, `SelectedIndex`/`SelectedPane` +
      `SelectedIndexChanged`, cancelable `PaneExpanding` plus `PaneExpanded`/`PaneCollapsed`,
      keyboard header navigation (Up/Down/Home/End, Enter/Space), open panes sharing the height the
      headers leave, and collapsed panes vetoed through the child-peer seam so reopening restores
      exactly the body that was there
- [x] `Ribbon` / `RibbonTab` / `RibbonGroup` / `RibbonItem` (owner) — Office-style tab strip over
      groups drawn as labelled boxes with a bottom caption strip; `Large` items (icon over caption,
      full group height) and `Small` items stacked three per column; `RibbonButton`,
      `RibbonToggleButton` and `RibbonHostItem` (hosts a real `Control`), all deriving from
      `ToolStripItem` so `ICommand` wiring and mnemonics come for free; group overflow collapsing
      right-to-left into a drop-down button that opens the group's own layout in a flyout, keyboard
      tab switching, and per-ribbon font-keyed width caches
  - [x] `Minimized` collapses the ribbon onto its tab strip (the control shrinks its own `Height` and
        raises `PreferredHeightChanged` so a plain container re-flows the content below); double-click
        a tab toggles it; while minimized a tab click floats that tab's groups as a transient
        light-dismiss flyout (reusing the `IPopupPeer` engine) anchored under the strip
  - [x] `RibbonGridButton` + `GridPicker` (owner) — Office-style table-size chooser: a themed cell
        grid, an accent-highlighted hovered `Rows`×`Columns` block, a live "C × R Table" caption,
        `RangeSelected`, keyboard navigation (arrows/Enter/Escape), zero per-frame paint allocation;
        the button opens the picker in a popup under itself, and the picker is reusable standalone
        through one shared `GridPickerCore`
  - [x] Quick Access Toolbar (`QuickAccessItems`): icon-only `RibbonButton` commands painted at the
        right of the tab strip, hover-highlit, hit-tested ahead of the tabs, reachable from any tab
  - [x] Hover tips (#202): a Quick Access button shows its `ToolTipText` (else its caption) and a group
        item its `ToolTipText` after the tooltip delay; leaving or pressing hides it
  - [x] A group `RibbonButton` with a `DropDownMenu` is a drop-down button (#202): the click opens the
        menu under it (under the tab strip from a flyout), a second click closes it
  - [x] A collapsed group is as wide as its caption needs (#202), so the caption under the drop-down
        button is never clipped; a group no wider expanded than collapsed does not collapse
  - [x] Contextual tab groups (`ContextualTabGroups`): a colour-coded family (`Text` + `Color`) whose
        tabs show only while the group's `Visible` is set — filtered out of the strip paint, hit-test
        and keyboard nav otherwise, and marked in the group colour while shown; hiding the group that
        holds the selection hands it to the nearest shown tab. (The Office-style banner spanning the
        group's tabs is a future refinement; the colour marker stands in for it.)
  - [x] The grid picker never grows past its `MaxColumns`/`MaxRows` — the cell hit-test rejects
        out-of-grid points, the arrow keys `Math.Min`-cap, and `SetSelection` clamps
  - [x] Two-line caption wrapping on large items: a caption past `_MaxLargeCaptionWidth` wraps at the
        space split that makes the wider line narrowest, keeping the column compact; the two lines are
        cached (one lazy object per wrapping item, off the per-instance budget) so the paint path stays
        allocation-free
  - [x] The tab-click flyout shows only item glyphs — a hosted control never re-parents into the
        popup; its slot paints a recessed placeholder box instead, while the live control stays put
        under the expanded ribbon
  - [x] Owner-drawn fields — `RibbonComboBox` (drop-down list: `Items`, `SelectedIndex`/`SelectedItem`,
        `SelectedIndexChanged`) and `RibbonSpinner` (`Minimum`/`Maximum`/`Value`/`Increment`/
        `DecimalPlaces`, `ValueChanged`), both with a caption and a `FieldWidth`, on a shared
        `RibbonFieldItem` base. A field always takes one stacked row — a hosted native control is taller
        than a small row on GTK and was clipped — paints in the theme, opens its list through the popup
        engine (chained to the flyout it sits in, with the grab handed over and back), and takes typed
        input: digits, the culture's decimal separator, a minus sign only where the range allows one;
        Enter, a click elsewhere, focus loss or the flyout closing commits, rounded and clamped, an
        unparsable entry reverts and Escape cancels. The edit state lives on the ribbon (one lazily
        created object for all fields and the group flyout), so a combo box costs ~32 B and a spinner
        ~96 B over a toolbar button and `RibbonButton` stays inside its budget
  - [x] A collapsed group opens its own layout in a flyout under its button — the Office behaviour —
        instead of a menu, because a field has no menu-row form. All three surfaces (the ribbon, the
        group flyout, the minimized tab flyout) paint and hit-test through the same group code, so a
        field behaves alike on each, and a collapsed group inside the tab flyout opens its flyout
        chained to it. Buttons still run and close the flyout behind them; a field leaves it open for
        the next value. A `RibbonHostItem` is not moved into either flyout — re-parenting a live native
        widget into a non-activating popup breaks its focus and input on both backends — so its slot
        paints a placeholder there instead of vanishing; the owner-drawn fields are the way to keep a
        value editable in a collapsed group
  - [x] Application button and backstage (#184): `Ribbon.ApplicationButton` (`RibbonApplicationButton`:
        caption and/or image on an accent tab at the left of the strip, the other tabs shifted right,
        hover, disabled state, form-wide `ShortcutKeys`) opens a `Backstage` — an owner-drawn view over the
        whole client area, back arrow and accent command list down the left (`BackstageCommand` raises
        `Click` and closes, `BackstagePage` raises `PageSelected`), page content realized on its first
        show, Escape/back arrow restore the window and the focus, Up/Down/Enter navigation — or else drops
        an `ApplicationMenu` (`ContextMenuStrip` with a recent section rebuilt on every open,
        `RecentItemClicked`). Pinned by `RibbonBackstageTests` and `RibbonDpiTests` (150 %)
  - [x] `RecentItems` — path, pinned, last-used time; pinned first, then most recent; unpinned trimmed to
        `MaxCount`; `Save`/`Load` as tab-separated lines without reflection, damaged lines skipped
  - [ ] Recent items as a second column beside the commands in `ApplicationMenu` (today a section below
        them, through the shared menu engine)
  - [ ] KeyTips (deferred)
- [x] `SearchBox` — hosted native TextBox + magnifier glyph + clear (×) with `SearchCleared`, and
      `SearchCommitted` on Enter from either surface: the seam this waited for is
      `ITextBoxPeer.KeyDown`, which claims Enter back from the hosted editor before the editor sees it,
      so the key commits the search rather than reaching the form's `AcceptButton`
- [x] Badge/overlay support on `ImageList` images (`AddBadged`: integer alpha-over composition, corner anchoring)
- [x] `CulturePicker` (owner + popup, #188) — every culture from `CultureInfo.GetCultures` (neutral and
      specific; `CultureTypes`, the `Cultures` filter delegate or an explicit `AvailableCultures` list),
      each row with flag, English name, native name, code and an RTL badge on right-to-left languages,
      a globe for a neutral culture; type-ahead search across all three names; `SelectedCulture` +
      `SelectedCultureChanged`; `MultiSelect` with check boxes, `CheckedCultures` + `CheckedCulturesChanged`.
      Under `InvariantGlobalization` the list degrades to code-only entries instead of throwing. Pinned by
      `CulturePickerTests`
- [x] Optional asset package `Hawkynt.NativeForms.Flags` — flag-icons (MIT) SVG flags rasterized once to
      square 16/24/32 px PNGs (271 regions) with the licence shipped alongside; `FlagImages.CreateImageList()`
      keys them by region and attaches 24/32 px as the 150 %/200 % variants (#188)
- [x] `FilePicker` / `FolderPicker` (owner-drawn shell + hosted native TextBox) — shared `PathPickerBase`
      over the existing common dialogs: `SelectedPath`, `PathChanged`, `ReadOnlyText`, `PlaceholderText`,
      `PerformBrowse()`, and a `PathExists` evaluated only at commit points (Enter via
      `ITextBoxPeer.KeyDown`, focus loss, dialog result, assignment) so the paint path never stats the
      filesystem; a broken path is framed in the warning colour. `FilePicker` adds `Mode` (Open/Save),
      WinForms `Filter`/`FilterIndex`, `Multiselect` + `SelectedPaths`, `InitialDirectory`, `Title` —
      asks for the *folder* rather than the file in Save mode, since naming a file that does not
      exist yet is the point of saving, and in Open mode refuses a typed directory outright (the
      committed value is a file, never a folder — the mirror of `FolderPicker`, which stands behind a
      directory)
- [x] `IconLabel` (owner) — image **and** text in one caption through the shared `ContentLayout`
      (`TextImageRelation`, `TextAlign`, `ImageAlign`, `AutoSize`, ambient font/fore colour, RTL
      mirroring). It predates `Label` learning the same trick and is now the always-painted sibling:
      `Label` keeps the platform widget whenever it can and only leaves it for an image, which is the
      right default for a caption but means its rendering strategy depends on its content. `IconLabel`
      never has a widget to lose, so a caller who wants one answer on every backend regardless of what
      the label happens to be showing asks for this one
- [x] `ProgressTile` (owner) — Explorer-style tile: icon, caption, optional `SecondaryText` and a
      usage bar reusing `GlyphRenderer.DrawProgressBar`, switching to `WarningColor` past
      `WarningThreshold`; `Clickable` gates focus/hover/`Click`, `Selected` paints the selection face;
      `Compact` gives a short one-row layout (icon left, caption over the bar down the content height).
      Named for its shape, not for drives: Core is platform-agnostic and the paint path may not touch
      the filesystem, so both captions are caller-supplied strings and nothing is `DriveInfo`-bound
- [x] `Breadcrumb` (owner) — Explorer navigation bar: `BreadcrumbItem` segments (`Text`, `Tag`,
      `ImageIndex`/`ImageKey`) laid left to right, chevron separators, hover-highlit and clickable.
      `TrimOnClick` trims the path to a clicked segment (navigate-up) before `ItemClicked`; when the
      segments outgrow the width the leading ones fold behind a "…" chip, the last segment always kept.
      A `SubItemsProvider` delegate (folder walk) drops down a segment's children on its chevron —
      virtual namespaces (archives, remote trees) supported — with a configurable `PathSeparator`.
      `Editable` turns an empty-space click into a hosted `TextBox` path field: Enter reparses through a
      `PathParser` delegate and raises `PathEntered`, Escape reverts, and an `AutoCompleteSource`
      delegate drops down a suggestion list that filters as you type (arrow/Enter/click to pick,
      Tab to complete-and-stay, a second Tab to leave the field)
- [x] `Popup` (component, #1196) — non-visual `Component` floating any `Control` (`Child`) on an
      `IPopupPeer` (`HostsControls = true`) relative to a `PlacementTarget` (`Bottom`, `Top`, `Left`,
      `Right`, `Center`, `Relative`, `RelativePoint`), the pointer (`Mouse`, `MousePoint`), or screen
      coordinates (`Absolute`, `AbsolutePoint`), shifted by `HorizontalOffset`/`VerticalOffset`; flips
      to the opposite side with room and clamps to `Screen.WorkingArea` at screen edges; `StaysOpen`
      controls light-dismiss on outside clicks and Escape without menu item-click rules; `IsOpen`
      (deferred when set before realization), `Show()`/`Close()`, `Opened`/`Closed` (`PopupComponentTests`)

### 7.10 App-shell & advanced controls (shipped — the pieces a file explorer / image editor / media player / coding IDE / browser shell / settings app needed)
- [x] `PropertyGrid` (owner) — two-column name/value editor grouped by category, with per-row typed
      inline editors (text, checkbox/bool, numeric, dropdown/enum, colour, browse); reflection-free
      (delegate/selector-driven rows), expandable categories, a description strip, `SelectedObject` via
      a supplied row model, and `PropertyValueChanged`. Used by settings, the IDE and file properties.
      Colour rows: `#RRGGBB` unless translucent, an empty colour crossed out as `Strings.NoColor`.
      The description strip scales with the DPI and word-wraps the description; `Password` (fixed mask,
      masked editor) and `Custom` ("…" button → `PropertyGridRow.EditValue`) editors, and enum rows with
      display names via a `Func<TEnum, string>` (#48)
  - [x] Long names end in an ellipsis with the full name as a hover tip, `SelectedRowChanged` fires
        once per change, and `RowFilter` hides rows (and emptied categories) without rebuilding them (#125)
  - [x] `SelectedRow` is settable (expands, reveals; foreign row → `ArgumentException`) and
        `EnsureVisible(row)` scrolls minimally; the rows scroll by wheel and arrow keys (`TopIndex`) (#127)
  - [x] `PropertyGridRow.ErrorText` (inline marker + description strip) and `Validate`; a refused commit
        or a throwing `Set` keeps the editor open on the rejected text and records why (#128)
  - [x] WinForms members (#466): `PropertySort` (no sort, alphabetical, categorized, both) with
        `PropertySortChanged`, `HelpVisible`, a sort toolbar (`ToolbarVisible`, `LargeButtons`), a commands
        pane of `PropertyGridCommand` links (`CommandsVisibleIfAvailable`), `CanShowVisualStyleGlyphs`, the
        view/line/category/help/commands/selection colours, `ExpandAllGridItems`/`CollapseAllGridItems`,
        `SelectedObject(s)` through `IGridEditable` (implemented by the `[GridEditable]` generator, which also
        reads `System.ComponentModel`'s display attributes) with `SelectedObjectsChanged`, and
        `SelectedRowChanged` carrying the old and new row; the importer maps them all and marks a project
        class selected into a grid `[GridEditable]`
  - [x] Rows that open (#1009): a value with parts (`Size`, `Point`, `Rectangle` and their `F` kinds, `Padding`,
        `Font`), an object that describes itself (`IGridEditable`, `ICustomTypeDescriptor`, `[Bindable]`) or a
        row with `CreateGridItems` opens into child rows by glyph, arrow keys or `Expanded`; `GridItems` and
        `Parent` walk them, a child of a value type writes the whole value back through the parent's `Validate`,
        merged selections merge the children too, and `ExpandAllGridItems`/`CollapseAllGridItems` reach every
        level. The values read and write WinForms' texts (`10, 20`; `Segoe UI, 9pt, style=Bold`). The generator
        adds get-only objects that describe themselves; the importer marks the classes with an
        `ExpandableObjectConverter` `[GridEditable]` and turns a written `GridItem` into `PropertyGridRow`
        (`PropertyGridExpandTests`, `PropertyGridGeneratorTests`, `PropertyGridImportTests`)
- [x] `CodeTextBox` / syntax-highlighting editor (owner) — a multiline text surface with a line-number
      gutter, current-line highlight, tab/indent handling, and a pluggable delegate tokenizer for
      colouring (keyword/string/comment spans); optional autocomplete popup reusing the light-dismiss
      `IPopupPeer`. The IDE's centrepiece; `RichTextBox` only covers basic RTF.
      Editor hooks (#51): caret/selection from code (`SelectionStart`/`SelectionLength`/`SelectedText`,
      `Select`, `SelectAll`, `ScrollToCaret`, line/offset mapping); the caret's client position
      (`CaretBounds`, `GetPositionFromCharIndex`); `Copy`/`Cut`/`Paste` with their shortcuts; undo/redo
      (`Undo`/`Redo`/`CanUndo`/`CanRedo`/`ClearUndo`, Ctrl+Z/Ctrl+Y, typing coalesced per run);
      `StatefulTokenizer` carrying state across lines, cached per line and recomputed below an edit;
      `CodeToken` with an explicit `Color` beyond the six kinds
  - [x] Rich completion items (#51): `CodeCompletionItem` (`Text`, `Kind`, `Detail`, `Documentation`,
        `InsertText`, `Image`) through `RichCompletionProvider`, plain strings mapped to `Text` items; a
        built-in glyph per `CodeCompletionKind` drawn in theme colours; the selected item's documentation
        in a strip under the list; the popup width measured from the widest text + detail, clamped and
        DPI-scaled; `InsertText` committed on accept; allocation-free repaint
  - [x] Text markers and adornments (#190): `TextMarker` (`Squiggle`/`Background`/`Border`/
        `Strikethrough`/`Underline`, colour, tooltip, tag, `TrackingMode` collapse or remove) held in a
        `TextSegmentCollection<T>` (augmented red-black tree converted from AvalonEdit, MIT) that shifts,
        grows and clips them with every edit in O(log n); a paint queries only the visible lines' markers;
        `GutterMarker` glyphs (error, warning, information, breakpoint, bookmark, changed-line bar) that
        stay with their line, in a marker margin with `GutterMarkerClick`; `MouseHoverOffset` after the
        hover delay, `ShowToolTip`/`HideToolTip`, marker tooltips; `GetCharIndexFromPosition`
  - [x] Asynchronous providers with cancellation (#189): `CompletionSource`, `SemanticRangesSource` and
        `HoverSource` run on an immutable `TextSnapshot` (`TextVersion`, `CurrentSnapshot`) under a
        `CancellationToken`; a newer request or an edit cancels the older one, results are posted back
        through the backend loop and dropped when stale; semantic ranges (debounced, re-asked when stale)
        are merged over the tokenizer's colours and follow edits until replaced; completion trigger
        kinds and `CompletionTriggerCharacters`; the synchronous delegates keep working
  - [x] Code folding (#193): `FoldingSection`s from `FoldingRangesSource` (async), `FoldingProvider` or the
        `Braces`/`Indentation` fallback (strings and comments skipped, Allman headers, definition detection);
        a fold margin with toggle glyphs and a hover scope line; folded rows draw a boxed placeholder (tooltip
        = folded text, click unfolds) and keep the real line numbers; caret, scrolling and hit testing work
        on visible rows; Ctrl+M,M / Ctrl+M,O / Ctrl+M,L; editing inside a fold expands it, destroying its
        start removes it; folded state survives provider updates
  - [x] Multiple carets and rectangular selection (#194): `Carets`/`SetCarets`/`AddCaret`/`CollapseCarets`,
        Ctrl+click, Ctrl+Alt+Up/Down, Alt+drag and Alt+Shift+arrows (`SelectRectangle`) with virtual space
        padded on typing; typing, Enter, Tab, Backspace, Delete, cut, copy and paste at every caret as one
        undo step that restores the carets; one pasted line per caret when the counts match; carets and
        overlapping selections merge; `ApplyEdits` batches replacements into one change and undo step
  - [x] Find and replace (#191): a find bar (Ctrl+F) and replace row (Ctrl+H) at the top-right with native
        text boxes; match case, whole word, regex (.NET `Regex`, timeout reported) and in selection
        (scope follows edits); F3/Shift+F3, Alt+Enter selects every match as carets, replace one, replace
        all as one undo step with `$1` substitution; matches highlighted as markers with `3 of 17`; an
        invalid pattern shows the parser's message; `Find`/`FindNext`/`Replace`/`ReplaceAll`/
        `SelectAllMatches` for hosts with their own UI; bar texts in `Strings`
  - [x] Bracket matching, auto-closing pairs and smart indentation (#192): the bracket beside the caret
        and its partner boxed (unmatched in red; `BracketPairs` configurable, strings and comments skipped
        by token kind), Ctrl+] jumps; `AutoClosingPairs` with type-over, Backspace deleting an empty pair
        and wrapping a selection, quotes not paired inside strings or after a word; Enter after `{`
        indents and moves `}` down, a typed `}` outdents, `IndentationStrategy` overrides
  - [x] Minimap (#196): `ShowMinimap` strip of token-coloured line blocks scaled to fit, rendered into an
        off-screen `IBitmapSurface` redrawn per changed line; viewport outline (click centres, drag
        scrolls); marker ticks for diagnostics and find hits
  - [x] Signature help and quick info (#197): async `SignatureHelpSource` (on `(`/`,`, Ctrl+Shift+Space,
        updates as the caret moves; `1 of 2`, current parameter bold, Up/Down cycle overloads, closes on
        `)`, Escape or leaving the argument list) and `QuickInfoSource` (paragraphs of styled runs, code
        blocks, separators; on hover or Ctrl+K,I) in passive, themed, DPI-scaled, word-wrapped popups
  - [x] Code-action lightbulb (#198): async `CodeActionsSource` asked 300 ms after the caret, selection
        or text settles; a lightbulb in the marker margin on the caret line; Ctrl+., Alt+Enter or a click
        on the bulb opens a menu grouped by kind (fixes, refactorings, other) with glyphs and nested
        submenus; the selected entry's diff (removed/added lines) previews beside it; Enter applies the
        action's edits as one undo step; edits arriving after the text changed are discarded and re-queried
  - [x] View options (#195): `WordWrap` (at the viewport or `WordWrapColumn`, after spaces, a hook in
        the gutter for wrapped rows, caret movement by row), `ShowWhitespace` (dots and tab arrows; tabs
        advance to `TabWidth` stops), `ShowLineEndings` (CRLF/LF/CR boxes), `IndentGuides`, `ColumnRulers`,
        `ZoomPercent` (Ctrl+wheel, Ctrl+Plus/Minus, Ctrl+0), `HighlightCurrentLine` kept; DPI-aware
  - [x] Linked editing and snippets (#199): `BeginLinkedEdit(ranges, primary)` edits every range together
        (outlined, with an "Enter to apply, Esc to cancel" hint), Enter commits (`LinkedEditCommitted`),
        Escape restores the originals, `LinkedEditChanged` can mark conflicting ranges (red outline);
        `InsertSnippet` with `$1`/`${1:default}` tab stops, linked mirrors, `$0` final caret, Tab/Shift+Tab
        navigation; each keystroke is one undo step across all ranges through `ApplyEdits`
  - [x] `ReadOnly` (#204): typing, Enter, Tab, Backspace, Delete, cut, paste, undo, redo, replace,
        completion and code actions leave the text alone; the caret still moves and selects, copy and
        find still work
- [x] `ZoomPanel` / zoomable-pannable canvas (owner) — a scrollable viewport that scales and pans its
      content (mouse-wheel zoom, drag-pan, fit/actual-size), optional rulers; the image editor's working
      surface and a document/media viewport. `PictureBox` only displays; `Panel.AutoScroll` only scrolls
- [x] `Ruler` (owner) — a standalone horizontal/vertical ruler beside any surface (#182): `Units` (pixels,
      logical pixels, mm, cm, inch, point via `PixelsPerInch`), `Zoom`, `Origin` (scroll offset), a
      `MajorStep` of 1/2/5 × 10ⁿ chosen for the zoom so labels never overlap, minor ticks, DPI-scaled
      thickness, theme font and header colours, RTL-mirrored horizontal ruler
  - [x] Pointer hairline (`Position`) and a shaded selection span (`HighlightStart`/`HighlightLength`)
  - [x] Guide `Markers`; a drag raises `GuideDragStarted`/`GuideDragged`/`GuideDropped` in surface
        coordinates, and dragging a marker moves it
  - [x] `ZoomPanel` paints its rulers through `Ruler`; its paint is call-for-call identical to the former
        private painter (recorded golden), and a ruler repaint allocates nothing
- [x] `ShapeBox` (owner, #488) — a rectangle, an ellipse or a path in the mini-language of WPF and SVG, filled with a colour or a linear
      or radial gradient, outlined with thickness, dashes, ends and joins (`ShapeBoxTests`):
  - [x] smooth edges at the resolution of the screen; plain rectangles and ellipses through the platform's primitives
  - [x] rounded corners, `Stretch` and `Origin`; shapes of one container that overlap show each other
  - [x] a repaint allocates nothing
- [x] `GraphView` / node-port-edge diagram (owner, #186) — `GraphNode` (id, title, icon, accent, body
      text, ports, value-type position and size), `GraphPort` (in/out, type tag, multiplicity),
      `GraphEdge` (port to port or node to node, label, solid/dashed/dotted, arrowheads, layout route),
      `GraphGroup` (nested, collapsible: a collapsed group is one box that takes its members' edges).
      Spline, orthogonal or straight edges; click, Ctrl/Shift and rubber-band selection; node drag;
      drag from a port to a port the `CanConnect` delegate accepts (drop target ringed), cancellable
      `EdgeCreating` then `EdgeCreated`; Delete with a cancellable `SelectionDeleting`; double-click and
      Enter activate; hover tips; a right-click selects for the context menu. Wheel zoom about the
      pointer, pan by empty-space drag or the middle button, `FitToContent` (Ctrl+0), a minimap whose
      click centres the view; arrow keys follow edges. `HighlightPath` emphasizes a path and dims the
      rest. Layout is pluggable (`IGraphLayout` over value-type arrays, `ApplyGraphLayout`). Painting is
      virtualized (only visible items are drawn; 5 000 nodes tested) and a pan frame allocates nothing
      (`GraphViewTests`, autopilot "Diagram"). The allocation check (#315) replays the same
      warmed 50-frame path with preallocated input events and a zero-byte budget.
- [x] `LayeredGraphLayout` / automatic layered graph layout (owner, #187) — an `IGraphLayout` converted
      from Dagre (MIT): greedy feedback-arc-set cycle removal, network-simplex ranking, weighted-median
      sweeps with MSAGL-style adjacent exchanges and sifting, Brandes-Köpf coordinates. Four directions, node/edge/rank
      separation, port-aware ordering, groups kept together as clusters with room for their title,
      spline (bend per rank) or orthogonal routes; `Incremental` keeps known nodes' layers and relative
      order. Crossings checked against MSAGL as the oracle (within 10 % on the reference graphs),
      1 000 nodes / 2 000 edges benchmarked against a 200 ms budget (`LayeredGraphLayoutTests`,
      `LayeredGraphLayoutOracleTests`, `scale.layeredLayout1000x2000`)
- [x] `Chart` (owner, separate package `Hawkynt.NativeForms.Charting`, #352) — the model of WinForms
      DataVisualization charts: `Series` of `ChartPoint`s (`XValue`/`YValues`, `Points.AddXY`/`AddY`,
      `DataBindXY`/`DataBindY` and typed selector overloads), `ChartAreas`, `Legends` and `Titles`
      found by name (an implicit area and legend when none are added), `IsValueShownAsLabel`,
      `LabelFormat` and the `#VALY`/`#PERCENT`/… label keywords. A `ChartRenderer` per type behind a
      static table (`ChartRenderers`, no reflection; `Register` adds types): `Line`, `Spline`, `Step`,
      `Area`, `StepArea`, `StackedArea`, `StackedArea100`, `Column`, `Bar`, `StackedColumn`,
      `StackedBar`, `StackedColumn100`, `StackedBar100`, `Pie`, `Donut`, `Scatter`, `Bubble`,
      `Candlestick`, `OHLC`. Axes with round automatic ranges, `Minimum`/`Maximum`/`Interval`,
      logarithmic/date scales, inversion, `ChartArea.Position`/`InnerPlotPosition`, major/minor grids, `StripLines`, a secondary value axis and labels thinned
      where they would overlap; a theme-derived palette (primaries in high contrast) or the WinForms
      palettes; `HitTest`, hover tips, selection, crosshair, legend items that toggle their series or
      slice; `Customize`/`PrePaint`/`PostPaint`, `DataPointClicked`/`DataPointHovered`. Laid out once per
      change of data, size or theme; a repaint of every type allocates nothing (`ChartTests`,
      `PaintAllocationTests`, autopilot "Charts"). The remaining FrameworkExtensions chart families are
      the next box, the diagram control #556, the import of the FrameworkExtensions charts #557. The WinForms
      importer converts DataVisualization charts, restoring their defaults, and swaps the package
      (`WinFormsConversionTests`, `WinFormsTierTests`); the designer lists and round-trips `Chart`
  - [x] `ChartArea.Area3DStyle` (#1096): every 3-D setting of DataVisualization with its default and range, created
        with the first access only, so imported values survive (`ChartArea3DStyleTests`, `WinFormsConversionTests`).
        The importer reports a fallback only where `Enable3D` may be on
  - [x] Crowded axis labels fit (#1098): smaller font, two rows, line breaks, turned text, in DataVisualization's order;
        `LabelStyle.Angle` and `IsStaggered`; legends in a column shrink their font before items are lost
        (`ChartLabelFitTests`, `WinFormsConversionTests`)
  - [x] Surfaces (#1096): `BackGradientStyle`, `BackSecondaryColor`, `ShadowColor`, `ShadowOffset` and `BorderDashStyle`
        of areas, legends and titles, the chart's own gradient, and `Chart.BorderSkin` with every skin of
        DataVisualization, its room and its title band. Held in objects a plain chart does not have; painting them
        allocates nothing (`ChartSurfaceTests`, `WinFormsConversionTests`)
  - [x] Steps of an axis (#1098): `Interval`, `IntervalOffset` and their units (years to milliseconds) on axes, labels,
        grids, tick marks and strip lines; `MajorTickMark`/`MinorTickMark` with side, size and line; `Axis.Enabled`,
        `ChartArea.X2Axis`, `IsEndLabelVisible`; `XValueType`/`YValueType`, dates added to a series get an axis of dates
        with steps of the calendar. A chart that asks for none of it holds none (`ChartIntervalTests`,
        `PaintAllocationTests`, `WinFormsConversionTests`)
  - [x] `ChartAxis.CustomLabels` (#1098): labels between two values, several rows with a box or marks around the range,
        grid lines and tick marks at labels only, own colours and tips, found by `HitTest`; painting them allocates
        nothing (`ChartCustomLabelTests`, `PaintAllocationTests`, `WinFormsConversionTests`)
  - [x] Legends and titles (#1098): `Alignment`, a place in percent, docked to an area (on its plot or beside it);
        `LegendStyle`/`TableStyle`, `CustomItems`, `Cells` with spans, `CellColumns` with headers and `#TOTAL`/`#AVG`/…,
        heading, separators, striped rows, tips; titles with offsets, turned or stacked text and line breaks. A plain
        legend holds none of it; painting allocates nothing (`ChartLegendTests`, `PaintAllocationTests`, `WinFormsConversionTests`)
  - [x] Views, scroll bars and cursors (#1098): `ChartAxis.ScaleView` and `ScrollBar`, `ChartArea.CursorX`/`CursorY`, zoom by
        dragging, seven events; numbered points on a crowded axis are labelled in even steps
  - [x] Looks of series and points (#1096, #1098): gradients, hatch patterns, shadows, marker and label frames, set on a
        series or one point; a plain point carries nothing for it
  - [x] Options by type, also as DataVisualization's custom properties (#1098): bar width, shading and groups, label
        placement, spline tension, marker lines, pie turn, shading, outside labels, exploded and collected slices,
        bubble scale, radar style, box plots of other series
  - [x] Hit testing tells grid lines, strip lines, tick marks, a legend's title and header and the parts of a scroll bar
    apart (#1098); `Series.Label` and `AxisLabel` stand for points without their own, places are settable as a whole,
    the text of a strip line has a column, a row and a direction.
  - [x] Axes (#1098): `Crossing` with marks beside the axis or at the edge, arrows, interlaced steps, the base of a
    logarithmic scale, five or as many steps as fit; scale breaks after DataVisualization's rules. Areas line up their
    edges, plots, views and cursors.
  - [x] Annotations (#1098): text, rectangle, ellipse, framed text, seven kinds of callouts, lines, arrows, polylines,
    polygons and groups, placed in percent, by axis values or beside a point; selected, moved, resized, re-anchored and
    drawn by the user where allowed, with their events; changing one lays out only the annotations; converted on import
  - [x] Saved and printed charts (#1098): `Chart.SaveImage` as PNG, JPEG, BMP, TIFF and GIF or through an encoder of the
    caller's, `CreateImage`, `Chart.Printing` with `PrintDocument`, `PrintPaint`, `PageSetup`, `PrintPreview` and `Print`;
    a page keeps turned text, paths and pattern fills (`ChartOutputTests`, `PrintDocumentTests`)
  - [x] Hooks of the application (#1098): `PrePaint`/`PostPaint` for each part of the chart with its place and
    `ChartGraphics`, `GetToolTipText`, `LegendItemOrder`, `FindByValue` and its kin, `ChartPoint.Clone`; an automatic
    place tells where it lies; GDI+ drawing on `ChartGraphics.Graphics` converts on import (`ChartHookTests`)
  - [x] Charts saved as metafiles (`ChartImageFormat.Emf`; `EmfPlus` and `EmfDual` import as it) (#1098): lines, areas and texts
    as records of [MS-EMF], translucent areas blended (`ChartMetafileTests`)
  - [x] Images (#1096, #1098): `Chart.Images` by name or files by path, over the chart, areas, legends, titles, strips, skins
    and points (stretched, repeated or in their own size), as markers, bubbles, legend cells and `ImageAnnotation`, with a
    colour left out; patterns on every surface, gradients on strips (`ChartImageTests`)
  - [x] Labels make room (#1098): `ChartSeries.SmartLabelStyle` and `ChartAnnotation.SmartLabelStyle` with the sides, steps, limits
    and callout lines of DataVisualization (`ChartSmartLabelTests`)
  - [x] Empty points (#1098): `ChartSeries.EmptyPointStyle` draws lines, areas and markers over a gap, between the values around it
    or at 0 (`ChartEmptyPointTests`)
  - [x] Seldom used chart members (#1098): palettes for the points of a series, tips of legend items, value labels and axes,
    points left out of the legend, dashed axis lines, one label size for all axes (`ChartLastMembersTests`)
  - [x] Chart data manipulator (#1098): `Chart.DataManipulator` and `ChartSeries.Sort` sort, fill, filter, group and copy the
    points of series as DataVisualization does, with mean, median, variance, covariance and correlation
    (`ChartDataManipulatorTests`)
  - [ ] Chart formulas (#1098): financial formulas, hypothesis tests and distributions, points as a `DataSet`
  - [x] Charts as files (#1098): `Chart.Serializer` saves, loads and resets a chart as the XML of DataVisualization, whole, only the
    data or the look, or by lists of names; `Chart.LoadTemplate` reads its templates. Every setting of every chart
    element is in the tables, which a test compares with the public properties, and every
    `SeriesChartType` loads (`ChartSerializerTests`)
  - [ ] Annotations: typing into a text (#1098)
  - [x] Range columns and range bars (#1098): bars from one value to another, with the widths, shades and places of columns;
    series behind each other keep a width of their own (`RangeBarChartTests`)
  - [x] Spline areas and spline ranges (#1098): fill and edges along the curve of `Spline`, by `LineTension`
    (`SplineAreaChartTests`)
  - [x] `Chart.BarsAtXValues` (#1171): columns, bars, stacks, range bars and box plots at their X values, numbers or dates, instead
    of one slot each; set by the importer (`ChartBarsAtXValuesTests`)
  - [x] `Chart.StepsFromMinimum` and `Chart.ShowEmptyAxes` (#1098): intervals counted from the minimum set, and no axes in an area
    without points; both as in DataVisualization, set by the importer (`ChartBarsAtXValuesTests`, `ChartEmptyAreaTests`)
  - [x] `Options.SolidFill` (#1098): areas, ranges, radars and bubbles in the full colour of the series; set by the importer,
    also where the code gives a series its type at run time (`SplineAreaChartTests`, `WinFormsConversionTests`)
  - [x] Three line break charts (#1098): the rule of DataVisualization with `LinesInBreak`, the price by `UsedYValue`,
    `PriceUpColor` as `RisingColor` (`LineBreakChartTests`)
  - [x] Error bars (#1098): own bounds, or those of another series with the amounts of DataVisualization, on its columns and
    axes; half bars, caps, markers (`ErrorBarChartTests`)
  - [x] Polar charts (#1098): angle and distance with the range, direction and spokes of DataVisualization, round or straight
    webs, names level, along the circle or the spokes, also for a radar (`PolarChartTests`)
  - [x] Custom properties of stock, funnel, pyramid, point and figure charts and the least size of a pie (#1098):
    stages by height or width, a pyramid from its base up, gaps, least heights, labels inside, outside or in a column with
    callouts; open and close marks and the labelled price; the values and symbols of a point and figure chart
    (`ChartTypeSettingTests`)
  - [x] Series on `X2Axis` with a scale of its own (#1098): `ChartSeries.XAxisType`; range, categories, dates, zoom, grid and
    strip lines per category axis, at no cost while no series is on it (`ChartSecondXAxisTests`)
  - [x] `ChartSeries.YValuesPerPoint` (#1098): points added with fewer values get zeros, so that code may set `YValues[1]`
    afterwards; `ChartNames` reads chart types, markers, lines and formats by the names of DataVisualization too, which the
    importer writes for `Enum.Parse` (`ChartNameTests`)
  - [x] A legend never takes the plot away (#1098): at most half of the chart as in DataVisualization, and every plot
        keeps a third of it; otherwise a smaller font, then the other side, then cut texts, then no legend. Labels
        beside the plot leave it half of the area (`ChartLegendRoomTests`)
  - [x] 3-D areas drawn with depth (#1096): bar, column, pie, doughnut, area and line, and every other type with axes, with
        rotation, inclination, perspective, right-angle axes, light, walls and clusters; hit testing, labels, axes and
        annotations follow; `ChartArea.TransformPoints`; a flat chart pays nothing for it (`ChartDepthTests`)
  - [x] Funnels and pyramids with depth (#1096): round or square base (`Options.StageBase`), tilted by `Options.StageTilt`;
        `Funnel3DDrawingStyle`, `Pyramid3DDrawingStyle`, `Funnel3DRotationAngle` and `Pyramid3DRotationAngle` set them
        (`ChartFunnelDepthTests`). Radar and polar charts are flat, as in DataVisualization
- [x] Chart families (owner, #555) — the other renderer families of FrameworkExtensions' `AdvancedChart`,
      in the same package and model. A `ShapeRenderer` lays its series out as `ChartShapes` (rectangles,
      ellipses, polygons, lines, texts, each naming its series and point); drawing, hover, selection and
      hit testing on the exact shape come from that list, and a repaint replays it without allocating.
      Checked for every type: its geometry, points found where they are drawn, empty and broken data, a
      zero-allocation repaint (`ChartTypeTests`, `PaintAllocationTests`, gallery page "Chart types")
  - [x] Comparison: `DivergingStackedBar`, `Lollipop`, `DotPlot`, `Dumbbell`, `Bullet`, `Radar`,
        `PolarArea`, `Nightingale`, `RangePlot`, `SmallMultiples` (`ComparisonChartTests`)
  - [x] Trend: `StreamGraph`, `Sparkline`, `RangeArea`, `BumpArea`, `Barcode` (`TrendChartTests`)
  - [x] Part-to-whole: `SemiCircleDonut`, `NestedDonut`, `Treemap` (squarified, slice, dice, slice and
        dice, binary), `CircularTreemap`, `ConvexTreemap`, `Sunburst`, `Waffle`, `Icicle`, `Mosaic`,
        `Marimekko`, `Parliament`, `Unit`; hierarchies as `ChartNode` points naming their parent
        (`PartToWholeChartTests`)
  - [x] Distribution: `Histogram`, `RadialHistogram`, `BoxPlot` (WinForms' value order), `Violin`,
        `Density`, `Beeswarm`, `StripPlot`, `JitterPlot`, `Ridgeline`, `Horizon`, `Cumulative`,
        `PopulationPyramid`, `OneDimensionalHeatmap`; `ChartStatistics` bins, summarizes and smooths raw
        values, `SampledPoint` carries them (`DistributionChartTests`)
  - [x] Correlation: `CategoricalScatter`, `ConnectedScatter`, `QuadrantChart`, `Heatmap`, `MatrixChart`,
        `Correlogram` (Pearson's coefficient), `ScatterMatrix`, `Hexbin`, `Contour`; grids are `ChartCell`s or a
        row per series, values on both sides of zero take two colours (`CorrelationChartTests`)
  - [x] Ranking: `OrderedBar`, `Slope`, `Bump` (ranks worked out from the values), `ParallelCoordinates`,
        `RadialBar`, `TableHeatmap` (a scale per column), `TableChart` (`RankingChartTests`)
  - [x] Geospatial: `Choropleth`, `GeographicHeatmap`, `TileMap`, `BubbleMap`, `ConnectionMap`, `DotMap`;
        `MapRegion` outlines color a choropleth and lie as land under the others, `ChartLink` joins places by
        name (`GeospatialChartTests`)
  - [x] Temporal: `Timeline` (`TimelineEvent`), `Gantt` (`GanttTask` with progress, milestones,
        dependencies), `CalendarHeatmap` (the culture's first day of the week), `Seasonal`, `Spiral`
        (`TemporalChartTests`)
  - [x] Financial: `Waterfall` (`ChartTotal`), `Kagi` (thick above the last high, thin below the last low),
        `Renko`, `PointFigure`; `Options.BoxSize` and `ReversalAmount` (`FinancialChartTests`)
  - [x] Specialized: `Funnel`, `Pyramid`, `Gauge`, `CircularGauge` (zones by `ChartAxis.StripLines`),
        `WordCloud`, `Pictogram`, `IconArray`, `Venn`, `EulerDiagram` (`SetOverlap`) (`SpecializedChartTests`)
  - [x] Animation: `EnableAnimation`, `AnimationStyle` (`Fade`, `Grow`, `Slide`, `Bounce`), `AnimationDuration`,
        `Animate()`; one reused surface over the paint's own moves the shapes of every type, no allocation per
        frame, nothing with reduced motion or in lite mode (`ChartAnimationTests`)
- [x] `DiagramControl` (owner, separate package `Hawkynt.NativeForms.Diagrams`, #556) — FrameworkExtensions'
      `DiagramControl` with all 45 of its diagram types, one `DiagramRenderer` per type behind a static table.
      A package of its own beside the charts, so an app takes only what it draws; it references Core alone.
  - [x] Core: the control, the model (nodes, edges, links, hierarchy nodes and the elements of each family,
        named as in the original), title, subtitle, legend of the node groups, palettes, hit testing of the
        drawn shapes, tips, none/single/multiple selection, wheel zoom about the pointer, pan, zoom
        indicator with slider and typed zoom, animation. A renderer lays out into a retained scene once per
        change; zoom, pan, hover and animation replay it, and a repaint allocates nothing
  - [x] General (8): `Sankey`, `Chord`, `Arc`, `Network`, `Tree`, `Dendrogram`, `CirclePacking`, `FlowChart` —
        Sankey from d3-sankey (circles run back), network from d3-force (repeatable, names apart), flow chart on
        `LayeredGraphLayout` with own ports and tracks for the edges
  - [x] Hierarchy (3): `OrgChart`, `MindMap`, `WBS`
  - [x] UML (12): `ClassDiagram`, `SequenceDiagram`, `StateDiagram`, `UseCaseDiagram`, `ActivityDiagram`,
        `ComponentDiagram`, `DeploymentDiagram`, `ObjectDiagram`, `PackageDiagram`, `CommunicationDiagram`,
        `TimingDiagram`, `InteractionOverview` — on one box graph with frames, lanes and labels that avoid each other.
        Beyond the original: activities stand in their lanes, nested packages and nodes stand inside their parents,
        multiplicities and all eight relation types are drawn, timing knows bus, analog and undefined levels
  - [x] Data (2): `EntityRelationship` (keys, not null, all five cardinalities), `DataFlow`
  - [x] Business (8): `VennDiagram`, `Fishbone`, `DecisionTree`, `Matrix`, `SWOT`, `JourneyMap`, `BPMN`, `Kanban`.
        Beyond the original: Venn circles and overlaps follow their values, causes behind causes, processes are laid
        out in the lanes of their pools with message flows between them, no card or list item is cut off
  - [x] Architecture (6): `C4Context`, `C4Container`, `C4Component`, `C4Deployment`, `Gitgraph`, `Requirement`
  - [x] Technical (6): `BlockDiagram`, `RackDiagram`, `NetworkTopology`, `PacketDiagram`, `ByteField`, `Waveform`.
        Beyond the original: bus, tree and hybrid networks have layouts of their own, devices are symbols, half-width
        devices share a unit, fields of many rows are cut short
  - [x] `CirclePacking` and `VennDiagram` compile the circle packing and lens geometry of `CircularTreemap` and
        `Venn` from the chart package's source, so neither is written twice and no package reference is needed
  - [x] Its own package: packed with symbols, checked by the release job, listed in the designer's toolbox, a demo page
- [x] Import of the FrameworkExtensions charts and diagrams (owner, #557) — code written for `SimpleChart`,
      `AdvancedChart` and `DiagramControl` of `FrameworkExtensions.System.Windows.Forms` converts 1:1.
  - [x] Binding: the importer compiles the project against the public API of the three controls (declarations without
        bodies), so `ChartSeries`, `ChartType` or `Chart` mean what the project means by them; DataVisualization and
        FrameworkExtensions may stand in one project, or in one file
  - [x] Charts: `AdvancedChart` and `SimpleChart` become `Chart`; types, enums and members by the mapping. What has no
        counterpart by name comes from `Hawkynt.NativeForms.Charting.WinForms`: extension members and data items over
        the toolkit's points, nothing that draws, no reflection
  - [x] The collections of the control (`GanttTasks`, `OHLCData`, `BoxPlotData`, `HierarchicalData`, …) put their items
        into a series of their own, shown where the original's renderer of the current `ChartType` reads them. Given a
        filled chart, when an item is added, removed, replaced or changed after a paint, then the next paint shows it
  - [x] Diagrams: `DiagramControl` keeps its names in `Hawkynt.NativeForms.Diagrams`; `NetworkData`, `TriggerAnimation`,
        `RegisterRenderer`, `Custom` as the person of a C4 context and the renderers' names by the mapping
  - [x] Renderers of the application: `ChartRenderer` and `DiagramRenderer` subclasses become `GraphicsChartRenderer`
        and `GraphicsDiagramRenderer` of the two compatibility packages, with the original's context, helpers and
        hit-test registration over the GDI+ `Graphics` of `Hawkynt.NativeForms.WinForms`. Given such a renderer, when the
        form is converted, then it compiles, draws into the plot and its points or nodes can be clicked
  - [x] Settings of the original's built-in renderers (#1126): colours, widths, necks, angles, gaps and node sizes are
        options of the toolkit's renderers (`ChartSeries.Options`, properties of the diagram renderers), and the
        compatibility packages' renderers have them by the original's names and defaults. Given such a setting, when it
        is set before or after the first paint, then the next paint shows it; a node never gets smaller than its text.
        What the original ignores (`ColorSteps`, `ActivationWidth`, a decision tree's `VerticalSpacing`) compiles without
        effect
  - [x] `MindMapRenderer.RingRadius`, `RingGap` (#1126): thoughts on rings around the one they belong to, each in its
        share of the angle; without a radius they stand to the right and left as before. The original's `MinRadius` and
        `RadiusIncrement` set them
  - [x] Collections an application creates itself (#1126; `new DiagramNodeCollection(diagram)`,
        `new ChartSeriesCollection(chart)`, …): the original's control never shows one, it is a list that repaints the
        control. `DiagramList<T>`, `ChartSeriesList` and `ChartPointList` of the compatibility packages are such lists.
        Given one, when an element goes in or out, then the control repaints, shows what it did before, and the element
        stays with the diagram or chart it is in. Given a class of the application that derives from a collection of the
        original, when it is converted, then it derives from these, or from the compatibility package's own collection
  - [x] Objects of the application in `RegisterHitTestRect` (#1126) that are none of the diagram's data: given one is
        clicked, when the converted handler reads `e.Element`, then it gets that object; `ElementTypeName` names its
        type. `new DiagramElementEventArgs(object, RectangleF)` takes any object
  - [x] `On…` methods (#1126): both controls raise every event of a click, a hover, the selection and the zoom through a
        `protected virtual` method, `Chart.SelectionChanged` with the selected points. Given a class that derives from one
        of the original's controls and overrides or calls such a method, when it is converted, then both stay as they
        are; an override that does not call its base keeps the event from being raised
  - [x] `ToImage` and `SaveAsImage` of all three come from `Hawkynt.NativeForms.WinForms` for every owner-drawn control
        (`OwnerDrawnControl.DrawTo` on an off-screen image, `Image.Save`), so neither control's package needs the other
  - [x] References: the charting packages only where a chart is used, the diagram packages only where a diagram is;
        the diagram adapters are a package of their own, so neither side brings the other
  - [x] A converted form with all three controls compiles and draws; the package is packed and checked like the others
- [x] Virtual list mode — `VirtualMode` on `ListView` (and later `DataGridView`/`TreeView`): rows served
      by a `RetrieveVirtualItem`-style delegate over a `VirtualListSize`, so a huge folder or search
      result never materialises every item. Currently every row is a live object
  - [x] Scrolling and repainting a virtual `ListView` allocates nothing after the first paint (#526): the arguments of
        `RetrieveVirtualItem` and `CacheVirtualItems` are one reused instance each, reset between requests
        (`PaintAllocationTests`, one million rows)
- [x] `TreeView` inline label editing — finish the existing `BeginEdit` TODO: `LabelEdit`, an overlaid
      hosted `TextBox`, `BeforeLabelEdit`/`AfterLabelEdit` (F2/click-to-rename), mirroring `ListView`
- [x] `RangeSlider` (owner) — a two-thumb `TrackBar`: a lower and upper value over a min/max, the span
      between them filled, keyboard + drag per thumb, `RangeChanged`. Media trim, level/curve endpoints,
      numeric filter ranges
- [x] `TokenBox` / tag-and-chip input (owner) — a text field that turns committed entries into removable
      chips (× to delete, Backspace deletes the last), a delegate `AutoCompleteSource`, `Tokens` +
      `TokensChanged`. Tags, recipients, search scopes
  - [x] Allocation-free repaint (#514): the chip flow is walked from a value type, so painting and
        hit-testing collect no rectangles (`PaintAllocationTests`)
- [x] `NavigationView` / side-bar shell (owner) — a collapsible left navigation pane of icon+caption
      items (and sub-items), a selected-item accent, an optional hamburger collapse to icons-only, and a
      content region; the modern settings/browser app frame. `Accordion` is close but is not a nav shell
  - [x] `PaneDisplayMode` (#183): `Inline`, `CompactOverlay` (icon rail; the open pane floats over the
        content as a light-dismiss popup, content bounds unchanged) and `Minimal` (only the hamburger
        button; the pane slides in over the content); `IsPaneOpen`, `OpenPaneLength`, Escape/selection
        close; a 150 ms slide on `FrameClock`, instant under reduced motion
- [x] `MenuButton` (owner) — the hamburger menu button (#183): vector three-bar glyph (or `Image`), opens a
      cascading `ContextMenuStrip` below or beside itself on the press and keeps it open on the release
      of the same click (#56 guard); Space/Enter/Down and a form-wide `ShortcutKeys` chord (Alt+F) open
      it, Escape closes it and returns the focus; hostable through `ToolStripControlHost`
- [x] `InfoBar` / banner + in-app `Toast` (owner) — an inline dismissible message strip (info/success/
      warning/error severity with an icon, title, message and optional action button) and a transient
      corner toast over the form. `NotifyIcon` is only the OS tray; there is no in-window messaging surface
  - [x] Multiple actions and tooltips (#429): `InfoBar.Actions`, an ordered collection of
        `InfoBarAction(text) { ToolTipText, Click }` laid out right to left before the close button in
        DPI-scaled logical units; `InfoBar.ToolTipText` for the message area through the shared hover
        tip; the legacy `ActionText`/`ActionClicked` as an implicit first action. The message ellipsizes
        while the actions keep their full width; Tab/Shift+Tab move between actions, Enter/Space activate
        the focused one; a null action throws; the repaint allocates nothing. Pinned by `InfoBarActionsTests`
- [x] `SegmentedControl` (owner) — a horizontal group of mutually-exclusive toggle segments (the
      button-styled radio group / iOS-style picker), `SelectedIndex` + `SelectedIndexChanged`. Composable
      from `RadioButton` today but wanted as one control for toolbars and settings

### 7.11 Ported controls (packages of their own)

A third-party WinForms control whose API an application is written against is ported when three things hold: its
licence is compatible with this project's, its own source converts with the importer, and mapping it onto a toolkit
control would lose most of its API. The port keeps the original's namespace and names, so imported application code
keeps every line; it lives in a package of its own, so nobody else pays for it, and Core learns none of its shapes.

- [x] `FastColoredTextBox` (owner, separate package `Hawkynt.NativeForms.FastColoredTextBox`, namespace
      `FastColoredTextBoxNS`, #755) — the code editor of the `FCTB` package. Weighed and rejected: giving
      `CodeTextBox` ranges, sixteen styles per text and GDI+-drawn styles (a second text and styling model in Core,
      beyond its footprint, and still only names in common), and a compatibility type derived from `CodeTextBox`
      (some twenty thousand lines rewritten over a different text model, never complete). The port is the original's
      source (LGPL-3.0, `THIRD-PARTY-NOTICE.FastColoredTextBox.txt`) converted by the importer and then reworked.
  - [x] Every public and protected member of FCTB 2.16.24, except `ImmGetContext`/`ImmAssociateContext`
        (Windows' input method calls; the toolkit's backends feed composed text to every control)
  - [x] Ranges and positions, searches by pattern, column selection (`EditorTextTests`)
  - [x] Styles, an application's own included, the built-in languages and XML descriptions, bracket marking
        (`EditorViewTests`)
  - [x] Editing, indentation, undo groups, macros, hotkeys as text, the clipboard, all events at once and delayed
        (`EditorTextTests`)
  - [x] Layout, scrolling, zoom, word wrap; folding, bookmarks, hints, navigation; the document map and the ruler
        (`EditorViewTests`)
  - [x] Shared and file-bound text sources, encodings, HTML and RTF (`EditorTextTests`)
  - [x] Autocomplete menu, snippets, method items (`EditorViewTests`)
  - [x] Printing on `PrintDocument` and the toolkit's dialogs instead of a hidden browser: styled rows wrapped at
        the margins, line numbers, header and footer with the original's codes (`EditorViewTests`)
  - [x] A caret of its own that blinks at the system's rate and repaints only its place (`EditorViewTests`)
  - [x] No reflection and no P/Invoke; trim- and AOT-clean with warnings as errors
  - [x] A repaint of the editor, the map, the ruler, a hint and the menu's list allocates nothing
        (`EditorViewTests`)

---

## 8. Cross-cutting features
- [~] DPI awareness & scaling.
  - [x] **Win32 declares itself per-monitor-v2 aware**, before the first window. This was the load-bearing
        gap: a process that says nothing is DPI *unaware*, so Windows renders at 96 and stretches the
        bitmap to the display — everything soft — while `GetDpiForSystem` answers 96 and the toolkit is
        told nothing is wrong. Falls back to the system-wide opt-in on Windows before 1703, and to nothing
        at all where neither export exists. Declared when the backend is constructed on Windows (and again,
        as a no-op, from the first `CreateWindow`), so a font, a text measurement or `GetDpiScale` read
        before the first window is already DPI-correct (#45). Guarded because a backend is constructed to
        be *registered*: on Linux this type is instantiated with no `user32` to call.
  - [x] **The scale follows the window, not the desktop** (`GetDpiForWindow`), which is what per-monitor
        awareness is for.
  - [x] **A change mid-run is handled**: `WM_DPICHANGED` honours the rectangle Windows suggests — so the
        window keeps its physical size across displays — then drops the theme snapshot and re-raises
        `ThemeChanged`. On GTK the same is done from `notify::gtk-xft-dpi` and the monitor's
        `notify::scale-factor`. Reported as a theme change rather than through an event of its own,
        because that is what it is from the toolkit's side: every pixel metric — default font, row height,
        scroll-bar thickness, the owner-drawn metrics of §5 — is read from `ITheme` and derived from the
        DPI, so the listeners that already re-measure are exactly the ones that must.
  - [x] **A form's size is its client area on Win32 too**, as it always was on GTK. The window peer sized
        the *outer* rectangle to the form's `Size`, so the layout pass laid children into an area a frame
        larger than the one they got: at 150% a bottom-docked status bar lost 56 px — a caption and a
        border — off the bottom edge, and less at 100% only because the frame is thinner. The peer now
        grows the window by `AdjustWindowRectExForDpi` at the window's own DPI (not `AdjustWindowRectEx`,
        which answers for the system DPI the process started with), reports a native resize back as the
        client size, converts `MinimumSize`/`MaximumSize` into tracking sizes the same way, and keeps
        the client area when `FormBorderStyle` changes the frame. Found by a port's ribbon window;
        pinned by `Win32FormClientAreaTests` at the display's DPI and at a DPI-unaware 96.
  - [x] **Authored layout scales, the Windows Forms way** (#45): `Form.AutoScaleMode` (`None`/`Font`/
        `Dpi`/`Inherit`) with `AutoScaleDimensions`, `CurrentAutoScaleDimensions`, `AutoScaleFactor` and
        `PerformAutoScale()`. Before a form is first realized it scales once:
        - the form's size and its size limits (not its location);
        - every descendant's bounds, margin and padding, including the children of tab pages that were
          never shown. An auto-sized label moves but keeps its measured size.

        The anchor engine's reference rectangle restarts from the display rectangle as it stands after
        scaling, and again when the control is realized. Insets such as a group box's border and
        measured caption do not scale with the factor, and must not read as an edge that moved and
        shift the anchored children a second time (#130). `Control.Scale(SizeF)` and `protected virtual ScaleControl(SizeF)` let
        a custom control scale pixel state of its own. The default stays `None`, so an app that already
        sized everything from measured fonts keeps its pixels. The gallery opts in with `Dpi` at 96×96
        and lays out correctly at 150 %. Pinned by `AutoScaleTests` and `Win32DpiAwarenessTests`.
  - [x] **`AutoScaleMode.Font` and the scaled lengths match Windows Forms to the pixel** (#604). The
        average character width is the alphabet's width ÷ 52 rounded to a whole pixel with
        `Math.Round` (half to even), as `ContainerControl.GetFontAutoScaleDimensions` rounds it: Segoe
        UI 9 pt is 7×15, not 6.67×15, so a form designed at 7×15 no longer comes out 5 % narrower and
        one designed at 6×13 scales by 7/6 (the corpus' 628 px client is 733 px, as in Windows Forms).
        Locations, sizes, margins and paddings scale like `Control.GetScaledBounds`/`ScaleControl`:
        each component `(int)Math.Round(value * factor)` in single precision, rather than the far edges
        rounded half away from zero. Win32's window adornments (`WS_EX_CLIENTEDGE` borders) are not
        held out of a child's width as Windows Forms does, which can leave a bordered child a pixel
        apart. Pinned by `AutoScaleTests` and, on Windows at 96 dpi, `Win32AutoScaleFontTests`.
  - [x] **Owner-drawn layout scales with `GetDpiScale`.** Lengths designed at 96 dpi go through
        `LogicalToDevice`, and text widths come from `MeasureText`, which already answers in device
        pixels. `InfoBar` (#123): the action area is the measured text plus scaled padding, and the
        stripe, icon and close zone scale. Pinned by `InfoBarDpiTests`. `Ribbon` (#124): image boxes
        are 32/16 px design sizes scaled (48/24 px at 150 %), along with the quick-access button, the
        narrowest large column and the caption wrap width. The caption band holds a measured line, and
        cached measurements are keyed by font *and* DPI scale, so a DPI change re-measures. Pinned by
        `RibbonDpiTests`.
  - [x] **GTK and Cocoa report a DPI scale of 1; the screen's pixels are `IGraphics.DeviceScale`.** Both
        platforms lay out, deliver events and paint in logical units (GTK pixels, AppKit points) and map
        them onto a 2× screen themselves, so reporting the monitor's factor from `GetDpiScale` scaled every
        `LogicalToDevice` length a second time: on a 2× GTK screen a ribbon's 32-unit icon box became 64
        units — 128 pixels — and the icon was stretched four times over, bilinearly. A paint now asks its
        surface: `DeviceScale` is the device pixels per unit (Cairo's transformation times the surface's
        device scale; Core Graphics' user-to-device size; 1 on Win32, where units are pixels). Pinned by
        `GtkIconCrispnessTests`.
  - [ ] Rescale an auto-scaled form when `WM_DPICHANGED` moves it to a display of another scale (the
        theme already re-measures; authored bounds do not yet).
  - [ ] macOS backing-scale (`CocoaBackend.GetDpiScale` reads `backingScaleFactor` through the real
        `objc_msgSend_fpret`/`objc_msgSend` ABI split; it asks `NSScreen.mainScreen` rather than the
        window's screen, and nothing observes
        `NSWindowDidChangeBackingPropertiesNotification`, so neither half of what is ticked above for
        Win32 and GTK — window-following scale, live re-scale — holds yet).
- [x] Dark mode / high contrast with live theme-change notifications — see §5
- [~] Accessibility. `Control.AccessibleName`/`AccessibleDescription`/`AccessibleRole` (Windows-Forms
      shaped, and packed into the existing rarely-set slot object so a control nobody has described costs
      nothing) flow to the peer, which publishes them however the platform expresses it. This is really a
      story about the owner-drawn path: a promoted control is already announced by the OS — that was §12's
      point — while an owner-drawn one is a blank drawing surface to an accessibility client however
      carefully it is painted, so the toolkit has to say what the pixels mean. Every control reports its
      own role by default, so the common case needs no code at all.
  - [x] **GTK/ATK**: name, description and role onto the widget's `AtkObject`, asserted by reading them
        back out of ATK on live widgets (`GtkAccessibilityTests`) rather than trusting the call.
  - [x] A caption is announced as it is shown: without the `&` of its mnemonic, `&&` as one ampersand, on every platform; an
        `AccessibleName` and a caption with `UseMnemonic = false` stay as written (`AccessibleObjectMembersTests`,
        `AccessibilityTreeTests`, #1206)
  - [x] **Win32/MSAA**: the name reaches the canvas window's text, which is what MSAA reads for a window
        it knows nothing else about. The **role** needed more, because MSAA takes it from the window class
        — but not a COM server. The owner-drawn control keeps a real instance of the stock control it
        imitates beside it, and answers `WM_GETOBJECT` with *that* window's standard accessible object via
        `CreateStdAccessibleObject` + `LresultFromObject`. The object is Windows' own implementation of
        role, name and state throughout: this toolkit implements no interface and calls no method on one
        but `Release`. The shadow is created on the **first** request, so an application no assistive
        technology is reading never allocates one; it is subclassed to paint nothing and to report itself
        transparent to hit-testing, so the pixels and the mouse still belong to the owner-drawn control,
        and it is not a tab stop.
        Asserted by asking `oleacc` for our canvas's role exactly as a screen reader would — compared
        against a real stock check box built alongside rather than against the literal
        `ROLE_SYSTEM_CHECKBUTTON`, since wine answers `ROLE_SYSTEM_CLIENT` for every window including a
        genuine check box. That control group is what distinguishes "our reply did not take" from "this
        machine cannot tell a check box from a pane"; without it the test would have looked like a defect
        in the toolkit.
  - [x] **Accessibility-tree tests per backend** (#270): `AccessibilityTreeTests` dumps the tree of real
        windows as assistive technology reads it (AT-SPI over D-Bus on Linux, the UI Automation client on
        Windows, an AXUIElement client of a gallery process (`--a11y-show`) on macOS) and
        compares it with committed per-platform snapshots: one window per control, the gallery's Basics
        page, and a pass over every gallery page that fails on an unknown role or an unnamed button,
        check box, radio button, link, tab or menu item. Reading the GTK tree back this way found 20 of the
        23 ATK role numbers wrong (a check box was announced as a check menu item, a label as text); they
        are corrected against `atk_role_get_name`.
  - [~] **Child elements of composite owner-drawn controls** (#269). Core grows a Windows-Forms-shaped
        `AccessibleObject` (name, role, state, bounds, default action, children, focus) behind
        `Control.AccessibilityObject`/`CreateAccessibilityInstance`, created only when asked for and kept
        while the content holds. `DataGridView` publishes column headers, rows and cells in display order,
        `TreeView` its visible nodes with expanded/collapsed state and an expand/collapse action,
        `ListView` its items; check boxes, radio buttons and toggle switches report their checked state.
        Selection, focus, state, name and structure changes reach the peer as notifications
        (`IControlPeer.NotifyAccessible`). Asserted headlessly in `AccessibleObjectTests` and through the
        platform in `AccessibilityTreeTests`.
    - [x] GTK/ATK: the canvas widget's accessible is a `GtkContainerAccessible` subclass whose children
          are `AtkObject`s implementing `AtkComponent` and `AtkAction`, all registered at run time through
          `g_type_register_static` with function pointers; focus moves raise `active-descendant-changed`.
          Read back over AT-SPI: the 3×3 grid is a table of three rows of three named cells, and moving
          the current row in code selects that row's element.
    - [x] GTK: a control added to a `Form`, `Panel`, `GroupBox` or `Expander` that is already shown is told to the
          clients (`children-changed::add`, which GTK does not raise for the container it is put in), and the child at a
          point is the topmost one in every container (`GtkChildOrderAccessibilityTests`, #1205)
    - [x] Win32/UI Automation: the canvas answers `WM_GETOBJECT` for `UiaRootObjectId` with a provider
          built from hand-made COM vtables (no COM interop, AOT-safe): the control is an
          `IRawElementProviderFragmentRoot`, each part an `IRawElementProviderFragment` with toggle,
          expand/collapse, selection-item or invoke pattern objects as its state calls for; focus,
          selection and state changes are raised as UIA events while a client listens. MSAA keeps the
          stock-control shadow. Read back through the UI Automation client on the Windows CI leg.
    - [ ] macOS: `NSAccessibilityElement` children for the parts.
    - [x] The Windows Forms accessibility API a port's own code uses (#269): `AccessibleObject`'s `HitTest`,
          `Navigate` (`AccessibleNavigation`), `Select` (`AccessibleSelection`), `GetSelected`, `KeyboardShortcut`,
          settable `Name` and `Value`, `RaiseLiveRegionChanged` (`IAutomationLiveRegion`, which `Label` and
          `ToolStripStatusLabel` implement) and `RaiseAutomationNotification` (`AutomationNotificationKind`,
          `AutomationNotificationProcessing`); every WinForms role, state and event (`AccessibleRole`,
          `AccessibleStates`, `AccessibleEvent` named and numbered as WinForms' `AccessibleEvents`);
          `ControlAccessibleObject.Handle`, `NotifyClients` and a parent that is the parent control's element;
          `Control.AccessibilityNotifyClients` and `GetAccessibilityObjectById`;
          `ToolStripItemAccessibleObject.AddState`, `DomainUpDown.DomainItemAccessibleObject`,
          `ToolStripControlHost.ToolStripHostedControlAccessibleObject`. `Bounds` and `HitTest` are in screen
          coordinates, as in WinForms, so a ported element's rectangles mean the same; the UI Automation provider
          asks `HitTest` and `Navigate`, so an application's overrides reach the platform, and the list and tree
          answer `HitTest` from their own hit test. The importer writes `ControlAccessibleObject` for every
          control's nested accessible object (`Control.ControlAccessibleObject`, `ButtonBase…`, `CheckBox…`, …), the
          item's for a tool strip item's, and the toolkit namespace for `System.Windows.Forms.Automation`; the ones
          built on a Win32 child handle or a type NativeForms has no control for are out of scope with their reason
          (`AccessibleObjectMembersTests`, `WinFormsAccessibilityImportTests`, `WinFormsMappingTests.ApiCoverage`).
    - [x] The richer WinForms vocabulary reaches the platform (#269): every role with a counterpart becomes its ATK
          role and UIA control type (alert, dialog, document, spin button, status bar, title bar, tool tip, …) and
          ATK hears busy, pressed, default, animated, resizable, visited and has-popup; UIA gains the Value pattern
          (read from `Value`, written through its setter, read-only when the element reports `ReadOnly`), the access key (`KeyboardShortcut`),
          add/remove-to-selection through `Select`, and selection-add/remove/within, help-text, value and
          access-key change events; an event UIA has no word for (`Show`, `SystemAlert`, …) goes out as the
          WinEvent of the same number, as WinForms raises it; `RaiseAutomationNotification` becomes a UIA
          notification from the canvas's provider or the stock control's host provider. ATK also hears
          selection-add/remove, selection-within, show/hide, description and parent changes
          (`PlatformAccessibilityMappingTests`).
    - [x] The grid's parts as WinForms' accessible types (#269): `DataGridView.DataGridViewAccessibleObject`, the row's,
          each cell class's (text, check box, combo box, button, link, image) and the column header's make the tree;
          `DataGridViewTopRowAccessibleObject` and the row header's can be constructed. `DataGridViewRow`/`DataGridViewCell`
          `.AccessibilityObject` hand out the tree's elements; check cells report checked/mixed and toggle through their
          default action, button and link cells raise `CellContentClick`, cells and rows select through `Select`, a
          cell's `Value` setter stores it, `HitTest` finds the cell, `AccessibilityNotifyCurrentCellChanged` focuses it.
          The top-left header's element is out of scope with its cell (`DataGridViewAccessibleObjectTests`).
  - [x] **macOS/NSAccessibility**: label, help and AppKit's role constant on the view (`CocoaAccessibility.Describe`), behind
        `respondsToSelector:`, for promoted and painted controls, read back by an `AXUIElement` client in another process, which is
        what VoiceOver is (`AccessibilityTreeTests`)
    - [x] a promoted control keeps its cell as the element: its value (check state, chosen item) and its press reach a client (#1180)
    - [x] a painted control reports its value (check state, slider position with its range, chosen item, a label's text), whether
          it is enabled, and press, increment and decrement as it has them; a label or a panel offers none. A changed check state
          or slider position is announced as `AXValueChanged` (`AccessiblePressTests`,
          `AccessibilityTreeTests.On_macOS_a_client_works_native_and_painted_controls`)
    - [x] `ControlAccessibleObject.DoDefaultAction` clicks a button, check box, radio button or switch, opens a link or a combo
          box's list; a disabled or hidden control does nothing
  - [ ] A screen reader announces a promoted and an owner-drawn control on both platforms — verified by
        hand, once, since no automation substitutes for hearing it. Note that wine cannot stand in for the
        Windows half: its `oleacc` reports every window as a generic client, so only the plumbing is
        observable there.
- [x] Right-to-left: ambient `Control.RightToLeft` (text direction: reading order, alignment, which
      side an owner-drawn glyph sits on) and container layout mirroring — a mirrored container flips
      where its children's peers sit across the client width while their logical `Bounds` stay
      left-to-right (verified in pixels)
  - [x] `RightToLeftLayout` + `RightToLeftLayoutChanged` (#456) on `Form`, `TabControl`, `TreeView`,
        `ListView`, `ProgressBar`, `TrackBar`, `DateTimePicker`, `MonthCalendar` and
        `ToolStripProgressBarItem`, with Windows Forms' split: layout mirrors only where `RightToLeft`
        resolves to `Yes` and the nearest control with the setting has it on (plain containers inherit
        it; `RightToLeft` alone no longer mirrors child placement). A mirrored form places children,
        docking and anchoring from the right; a supporting owner-drawn control paints through one
        shared mirroring `IGraphics` (no per-frame allocation; text readable, alignment swapped,
        sideways theme parts swapped), takes mouse input and invalidations in mirrored coordinates and
        places its hosted children (tab pages, label editor, the date picker's drop-down) mirrored; a
        promoted `ProgressBar`/`TrackBar` is mirrored natively (`WS_EX_LAYOUTRTL`,
        `gtk_widget_set_direction`, `userInterfaceLayoutDirection` via `IRightToLeftLayoutPeer`).
        `ToolStripItem.RightToLeftAutoMirrorImage` flips item icons in a right-to-left `ToolStrip`/
        `StatusStrip` (`IGraphics.DrawImageMirrored`: Cairo and Core Graphics flip the source, Win32
        draws a cached flipped DIB); `ErrorProvider.RightToLeft` (+Changed) swaps the icon side. The
        designer previews a right-to-left form mirrored only under `RightToLeftLayout` and switches it
        on with an Arabic or Hebrew preview. Headless-tested (`RightToLeftLayoutTests`,
        `DesignRightToLeftLayoutTests`); the native page of the demo shows both renderings mirrored
        (GTK verified in pixels). The window caption is not mirrored (the toolkit mirrors the client
        area itself)
- [x] Localization: `NativeForms.Strings` providers cover every built-in string (OS dialogs localize themselves)
- [~] Drag & drop: in-process `DoDragDrop`/`AllowDrop`/`Drag*` events (mouse-capture session,
      all backends incl. headless) done; OS file drops into a window arrive through
      `ExternalDropBridge` — with the whole hover (`DragEnter`/`DragOver`/`DragLeave`/`Drop`) on Win32,
      as a final drop on GTK and macOS, whose continuous hover is pending.
      Clipboard: text set/get seams done (DGV copy/paste)
  - [x] Data objects (#764): `DataObject` follows Windows Forms' `DataStore` (MIT) — `autoConvert` lookups under a
        format's other names, `GetData`/`GetDataPresent`/`GetFormats`/`SetData` with `autoConvert`, by `Type` and of an
        object, `TryGetData<T>` and `DataObjectExtensions`, `TextDataFormat` text, file lists, audio, `SetDataAsJson<T>`
        (kept as the object: JSON of an arbitrary type needs reflection); `IDataObject`'s overloads as default members;
        every `DataFormats` name, `DataFormats.Format` and `GetFormat` (Win32 numbers; `RegisterClipboardFormat` on
        Win32, the toolkit's own from `0xC000` elsewhere); `IDropTarget` on every control; `DragDropEffects.Scroll`
        (OLE's `DROPEFFECT_SCROLL` on Win32, left out by GTK and Cocoa); `ItemDragEventArgs(MouseButtons)`
        (`DataObjectTests`)
  - [x] Clipboard formats (#764): `Clipboard` places every part of a data object at once
        (`IPlatformBackend.SetClipboardContent`) — text, image, files, `TextDataFormat` text, audio and named formats
        whose data is a string, bytes or a stream; other objects stay in process and read back as themselves while a
        private owner format is still on the clipboard; `SetDataObject` retries while the clipboard is busy and throws
        `ExternalException`; foreign formats read back as strings or streams (`GetClipboardFormat`,
        `GetClipboardFiles`). Win32 `CF_HDROP`/registered formats, GTK MIME targets (verified under Xvfb), Cocoa
        pasteboard types (builds; not run on a Mac) (`ClipboardFormatsTests`, `ClipboardBackendEncodingTests`,
        `GtkRuntimeApiTests`)
  - [x] Files dragged out to the operating system: a `string[]` of existing, fully qualified paths
        passed to `DoDragDrop` stays in process while the pointer is over the window and is handed to
        the optional `IFileDragSourcePeer` of the source's peer when it leaves; any other payload, and
        a peer that is missing or declines, stays in process. `DoDragDrop(data, effects, completed)`
        reports the final effect once (headless-tested: handover, window edges, fallback, payload
        equivalence classes, effect filtering, completion)
  - [x] Win32: shell drag (`SHParseDisplayName` → `IShellItemArray` → `BHID_DataObject` →
        `SHDoDragDrop`, vtable-called), needs an STA UI thread (`[STAThread]`; an MTA thread traces why
        drops fall back to `WM_DROPFILES`) — verified by hand
        into an Explorer folder, onto an in-app target, and staying in process on an MTA thread
  - [x] GTK: `text/uri-list` drag with `g_filename_to_uri` URIs — verified under Xvfb with real XTest
        input onto an independent PyGObject drop target, and onto an in-app target
  - [ ] macOS: `NSDraggingSession` of `NSURL` items — implemented, operation mapping tested, not yet
        verified on a Mac
  - [x] Virtual files (`VirtualFile`: content produced on demand, validated relative path, folders via
        `VirtualFile.Directory`): a `VirtualFile[]` dragged out stays in process inside the window
        (targets get the same array) and goes to `IVirtualFileDragSourcePeer` when it leaves, or — on a
        peer that can only drag paths — is written into a temporary folder and dragged as a `string[]`;
        writing into a destination stages each top-level entry as `.<name>.<random>.partial` in the
        destination and renames it once complete, never replacing an existing name (`name (2).ext`).
        OS drops without paths arrive as a `VirtualFile[]` readable during the `DragDrop` handler
        (headless-tested: path equivalence classes, lengths beyond 4 GB, staging, collisions, failures,
        handover, fallback, hover sequence)
  - [x] Win32 drop-in: OLE `IDropTarget` (`RegisterDragDrop` on an STA UI thread, `WM_DROPFILES`
        fallback) with continuous hover; `CF_HDROP` → `string[]`, else `CFSTR_FILEDESCRIPTORW` +
        `CFSTR_FILECONTENTS` (`IStream`/`HGLOBAL`, `IStorage` refused) → `VirtualFile[]` — verified
        through the vtable in tests, and with real shell data objects (files on disk; ZIP entries from
        Explorer's compressed-folder view, which offers descriptors only) fed to the drop target
  - [x] Drop descriptions (#764): `DragEventArgs.DropImageType` (`DropImageType`, the shell's `DROPIMAGETYPE`
        values), `Message`, `MessageReplacementToken` and `KeyState`, and Windows Forms' six- and nine-argument
        constructors; a description stays for the rest of its target's hover (next `DragOver`, `DragDrop`) and
        leaving clears it, in process and for OS drags on every backend. Win32 writes it onto the OLE data object
        (`CFSTR_DROPDESCRIPTION`) and shows the shell's drag image through `IDropTargetHelper` (converted from
        Windows Forms' `DropTarget`/`DragDropHelper`, MIT); GTK and Cocoa have no drop description and keep it for
        the handlers (docs/backends.md) (`DropDescriptionTests`, `Win32DropDescriptionTests`)
  - [x] Drag images (#764): `Control.DoDragDrop(data, effects, IImage, Point, bool)` and
        `GiveFeedbackEventArgs.DragImage`/`CursorOffset`/`UseDefaultDragImage` with Windows Forms' five-argument
        constructor; every `GiveFeedback` carries the image and a handler's change stays (cursors off while the source
        gives an image, as in Windows Forms). A drag handed to the operating system shows it: Win32
        `IDragSourceHelper2::InitializeFromBitmap` (converted from Windows Forms' `DragDropHelper`, MIT), GTK
        `gtk_drag_set_icon_pixbuf` (following a change), Cocoa the first dragging item's contents (builds; not run
        on a Mac); an in-process drag shows cursors only (`DragImageTests`)
  - [x] Typed drags (#770): `Control.DoDragDropAsJson<T>(data, effects)` and its drag-image overload hand the
        payload over in a `DataObject` under the full name of `T` (`SetDataAsJson<T>`), where a target reads it with
        `TryGetData<T>`; the object travels as it is, not as JSON, which would need reflection (`DragDropAsJsonTests`,
        `WinFormsRuntimeApiTests`)
  - [x] Win32 drag-out: `SHDoDragDrop` over a hand-built `IDataObject` (file descriptors with size,
        time and folder attributes; `FileContents` as an `IStream` over the app's stream) — verified
        through the vtable in tests, and by Explorer's own folder `IDropTarget` consuming it: every
        file byte-identical, incl. 6 MB, unknown-length, zero-length, Unicode and nested/empty folders
  - [x] GTK drag-out: XDS (`XdndDirectSave0`) for a single file, written as a `.partial` in the target's
        folder and renamed; `text/uri-list` of lazily written temporary files otherwise — verified
        under Xvfb with XTest input onto a PyGObject/Xlib XDS target (temporary name observed while
        writing, collision numbering, `E` on a failing stream, `F` for a remote host, URI-list fallback)
  - [ ] macOS virtual files: `NSFilePromiseProvider` drag-out and `NSFilePromiseReceiver` drop-in —
        implemented, promise delegate tested through `objc_msgSend` on the macOS runner, not verified
        with Finder or Mail
- [x] `ImageDecoder`: pure-managed multi-format decode into a frame model (`DecodedImage`/`ImageFrame`,
      ARGB + per-frame delay + loop count) via a magic-byte `Decode` dispatcher — PNG (every colour type and
      bit depth, Adam7, all filters, `tRNS` palette alpha and colour keys; libpng-identical on PngSuite), BMP (OS/2 core to V5 headers; 1/4/8/16/24/32 bpp; BI_RGB,
      BI_BITFIELDS incl. alpha, RLE4/RLE8 (#139)), JPEG (baseline + progressive DCT, any
      sampling, restart intervals), PCX (8-bit palette / 24-bit planes),
      ICO/CUR (PNG, 32-bit, and 1/4/8/16/24-bit + AND-mask entries), animated GIF (LZW, disposal/transparency, NETSCAPE
      loop) and ANI (RIFF/ACON icon frames + rate/seq) — with `ImageList.AddPng`/`AddIco`
      (nearest-neighbor resample); the encoders live only in the test project
- [x] `AnimatedImage` + `AnimationClock`: an animated image picks its frame as a pure function of
      elapsed time (loop none/N/forever, modulo the loop), so it stays in sync whether or not it has
      been on screen; one shared `Timer` repaints only the visible subscribers, a hidden one shows the
      exact frame it would have when revealed. `PictureBox.AnimatedImage` hosts still or animated images;
      a disabled box freezes the animation (resuming exactly where it stopped when re-enabled) and paints
      the frame grayscale. `AnimatedImage` implements `IImage`, so it can be assigned to any control's
      plain `Image` property — the same interface a still image uses — and animates there: owner-drawn
      consumers (CheckBox, RadioButton, IconLabel, GroupBox, Expander, DropDownButton/SplitButton,
      ProgressTile) resolve the current frame each repaint through `OwnerDrawnControl`, and native-widget
      Button/Label re-push the current frame to their peer as the shared clock advances; all freeze and
      grey while disabled
- [x] **Uniform image API across all controls**: a direct `Image` property (Button, Label, CheckBox,
      RadioButton, GroupBox, PictureBox) or `ImageList` + `ImageIndex`/`ImageKey` — the latter now on
      every item class (TabPage, ToolStripItem, ListViewItem, TreeNode+`SelectedImageKey`, RibbonGroup,
      AccordionPane, DockContent), resolved through the shared `ImageList.ResolveIndex`/`IndexOfKey`
      (index wins, key falls back, case-insensitive). Arbitrary-object lists (ComboBox, ListBox) reach
      the same `ImageList` through their `ImageIndexSelector`/`ImageSelector` lambdas. Same rendering
      path everywhere. An `ImageList` entry may itself be an `AnimatedImage` (`ImageList.Add(AnimatedImage)`):
      `GetImage` resolves it to the current frame and the list raises `FrameChanged` as it advances, so
      every icon-based control (TreeView, TreeListView, ListView, TabControl, Accordion, Breadcrumb,
      DockPanel, Ribbon, ComboBox) animates the icon by repainting on that event
- [x] Public frame clock for animating control state: `Drawing.FrameClock.Frame` raises a per-frame
      `FrameEventArgs` (`Elapsed` since the last frame, `Total` since the start; monotonic time, reused
      args, 0 bytes per warm frame) from one shared 16 ms timer that exists only while a handler is
      subscribed — the last one to leave disposes it, so an idle app never wakes (#83)
- [x] Threading: loop-thread affinity, `Control.Invoke`/`BeginInvoke` (PostMessage dispatcher /
      `g_idle_add`), `NativeFormsSynchronizationContext` installed by `Run`; a loop on a new thread gets its
      own dispatcher window even when that thread reuses an ended loop thread's managed id (#566)
- [x] WinForms' `WindowsFormsSynchronizationContext` imports as `NativeFormsSynchronizationContext` (#769): a public
      constructor (the running loop, else the registered backend), per-thread `AutoInstall` that `Run` honours,
      `Uninstall()` putting the thread's earlier context back and turning `AutoInstall` off, `Dispose`.
      `SynchronizationContextMembersTests`, `WinFormsSynchronizationContextTests`

---

## 9. Quality gates

- [x] Fit the gallery's menu, tool and status strips around the tabs after font growth and
      resizing. Check strip edges in `StripHeightTests` and the GTK layout audit.
- [x] Unit tests (NUnit 4) for platform-agnostic behavior — model, realization, registry, binding,
      focus/keyboard, layout, appearance, threading, decoding, and every control's paint/input
      (~2384 `[Test]`/`[TestCase]` declarations; the 1989-test run recorded below is the authority on
      what actually executes); grows with each control.
- [x] **LF checkouts on every runner** (#656): the root `.gitattributes` pins text files to `eol=lf`, so
      raw-string samples in the tests are LF on Windows too (they were CRLF there and broke or vacuously
      passed tests, #583, #592). CRLF handling is tested with input built in code; byte-exact corpora keep
      their own `* -text`. Pinned by `CheckoutLineEndingTests`.
- [x] Headless backend for tests (`HeadlessBackend` + recording `ICanvasPeer`/`RecordingGraphics`) so
      control paint and input are testable without a display.
- [x] Trim + AOT publish of the demo in CI on each OS with trim warnings as errors (headline goal).
- [~] Footprint regression thresholds via `AllocationBudgetTests` + `PaintAllocationTests`
      (per-instance budgets and the empty-Form budget hold; the zero-allocation steady-state repaint
      sweep covers 44 owner-drawn controls, not every one — see §4) — every CI run, all OSes;
      benchmark + trim jobs nightly.
- [x] **WinForms conformance audit**: every control family reviewed against `System.Windows.Forms`
      semantics (names, defaults, event order, behavioral contracts). Deviations were either fixed
      (dock order, form lifecycle, input gates, member parity, event pipelines) or documented as
      deliberate in the control's "Differences from WinForms" section.
- [x] **Demo autopilot**: `dotnet run --project NativeForms.Demo -- --autopilot` drives the whole
      gallery with injected input, asserts real control state, runs a layout audit (out-of-frame,
      truncated captions, overlaps) per page and writes in-process PNG captures
      (`gtk_widget_draw` → cairo → `cairo_surface_write_to_png`, no external tool). 325 check call
      sites in `Autopilot*.cs`, 160 checks in a full run;
      the pass/fail gate for "the demo works and looks right".
  - [x] Exercise a different day in the picker regardless of today's date. Test both halves
        of the month and leap February with a real popup click (`DateTimePickerTests`).
- [~] **Real-GTK test tier**: fixtures that drive the actual backend (in-process `GdkEvent`
      injection via `gtk_main_do_event`/`gdk_display_put_event`, `gtk_test_widget_wait_for_draw`
      before capture) and self-skip without a `DISPLAY`, so CI stays headless-green while a
      developer with a display gets real coverage — `GtkNativeSizingTests` is the first.
      XTEST is unusable here (`:1` is Xwayland `-rootless`; the compositor swallows injected
      pointer events), which is why injection happens in-process.
- [x] A focused owner-drawn control whose page is then hidden no longer **strands the GTK toplevel's
      focus widget**: `Form.ReconcileActiveControlVisibility` surrenders focus to the next focusable
      tab stop after any visibility push (all backends, headless-tested), and the GTK peer clears the
      toplevel focus when it unmaps the widget that held it so the move lands reliably. The Pickers
      walkthrough workaround was removed and the text-entry sweep passes across repeated runs.
- [x] Per-platform smoke tests / screenshots for owner-drawn controls. All three platforms are automated
      and gating: `--shoot` walks the sixteen gallery pages in-process on each backend and publishes them
      as CI artifacts (`autopilot (linux/gtk)`, `screenshots (windows)`, `macos probe`), alongside the
      state round-trips, the layout audit and the real-OS input checks. The Linux and Windows jobs fail
      the build on a failed check rather than only publishing pixels.

      The wine route this entry used to describe was the manual predecessor and is no longer the way in:
      it is still useful for behaviour when a Windows runner is a push away rather than to hand, but the
      pixels to trust are the artifact's, since `PrintWindow` under wine returns success having drawn
      nothing.
- [x] **The Win32 rendering findings from the wine run had one cause**, and it was not the `ToolStrip`.
      `SM_CXVSCROLL` was declared as `0`, which is `SM_CXSCREEN`, so `ITheme.ScrollBarSize` answered the
      width of the display — 3840 here. Everything that reserves room for a scroll bar therefore had none
      left for content: a combo box's field was negative-width and drew nothing, and `Panel.AutoScroll`,
      `DataGridView`, `ListBox`, `ListView`, `TreeView` and `CalendarView` would each have lost their whole
      content area on Windows. The symptom that led there was narrow (two blank boxes in a toolbar) and the
      cause was one wrong constant; the control group that found it was a *loose* combo box outside any
      strip, which was blank too. `Win32NativePromotionTests` now asserts the theme metrics are control
      measurements rather than display ones, since a wrong index does not fail — it returns another number.
- [x] **Both remaining Win32 rendering observations are closed, and neither was what it was filed as.**
      The `→` was never a font-fallback problem in the owner-drawn text path: every arrow in the gallery
      sits on a native `Label`, and those were all drawing in the Windows 3.1 raster font until the caption
      font was fixed above. All three read as a true arrow in the current `windows-screenshots` artifact,
      checked at glyph level rather than at a glance — "Button → modal dialog" on Basics,
      "PathExists = false → warning frame" on Pickers, "Ribbon (tabs → groups → items…)" on Ribbon — and
      the ellipsis beside them is one glyph rather than the missing-glyph bar. There is no owner-drawn `→`
      anywhere in the gallery, which is why the attribution was wrong: the shot that produced it could not
      have exercised that path.
      The `RichTextBox` is now observed, and it was never wine that hid it. The shooter photographed
      `00-basics` twice and `01-input` never — the page carrying the text box, the combo, the up-downs and
      the rich text box — so the one page nobody could look at was the one this entry was asking about.
      With the shutter fixed, `01-input` arrives on the Windows runner and the Win32 `RICHEDIT50W` paint
      path renders bold, italic and coloured runs correctly.
      What that page did reveal is new and is tracked as its own line below rather than folded in here.
- [~] **A promoted `ScrollBar` photographs as a hairline on Windows.** The Input page shows both bars as
      a one-pixel trough with a short dash where the thumb belongs, while the `TrackBar` two rows above
      them — promoted the same way — draws in full, and the GTK shot of the same page draws a proper
      trough and thumb. **The widget is not the problem**, which is the half now settled:
      `Win32NativePromotionTests` reads `GetClientRect` off each bar's own window and asserts it is the
      rectangle the control was given, and it answers 200×16 and 16×180 under wine *and* on the
      `windows-latest` runner. So the bar is full size and something between it and the PNG is not.
      Two candidates remain and neither is proven. `docs/backends.md` already records one: Windows 11
      draws a themed scroll bar as a hairline rail until the pointer is over it, and nothing hovers
      during a capture. The other arrived with the capture route now printed into the artifact — it is
      `PrintWindow(client)`, which reaches child windows through `WM_PRINTCLIENT`, a message the older
      stock classes implement only partly; `msctls_trackbar32` is a common control and answers it, and
      USER32's `SCROLLBAR` predates the convention. Against the second: the multiline `EDIT` on the same
      page draws its own scroll bar in full through the same capture. Against the first: so does that
      one, unhovered.
      Telling them apart needs a shot taken with the pointer resting on a bar, or one taken by a route
      that is a real screen grab — neither of which the runner offers today. Until then the artifact
      cannot be used to judge how a stock scroll bar renders, which is what the route line in the log is
      there to warn the next reader about.
- [x] `TableLayoutPanel` now sizes and positions its tracks from `DisplayRectangle`, so cells honor
      `Padding` and never sit under a visible `AutoScroll` scrollbar — the same class of defect
      `Panel` was fixed for.
- [x] The Win32 halves of the native-tooltip support (child window subclassing, `TOOLTIPS_CLASS`) have
      now executed: `Win32NativePromotionTests` raises a tip on a native button and asserts a real
      `tooltips_class32` window appears where there was none before — the half a headless fake cannot see.
      Verified under wine as well as on the CI runner.
- [x] **The Win32 native-peer promotions have executed**, under wine on the Linux dev box: a probe
      publishes `win-x64` self-contained, registers `Win32Backend`, and asserts on the live desktop that
      each of the nine promotions really reached a widget, that each gated control stayed on the painter,
      that driving the widget round-trips (`Checked`, radio grouping *including clearing the group*,
      `LinkVisited`, `Value`, `SelectedIndex`, items added after realization, `TopIndex`,
      `IndexFromPoint`, a group box child's bounds), and that a mid-use property change swaps the peer
      with the state intact. `Win32NativePromotionTests` holds that sweep, self-skipping off Windows like
      the real-GTK tier does, so CI's `windows-latest` job runs it against a real desktop on every push.
      It also runs **under wine on the Linux dev box**, which is what turned "compile-verified" into
      "verified" for §12 — wine reports itself as Windows, so the fixture executes rather than skipping.
      The whole suite passes there: 1989 tests, 1954 passed, 0 failed, 35 skipped, and those 35 are the
      GTK fixtures correctly standing down. Recipe, since `dotnet test` cannot cross-run:

      ```sh
      # a scratch NUnitLite host for the test assembly — the test project publishes no launcher
      dotnet new console -o /tmp/nunitrun && cd /tmp/nunitrun
      dotnet add package NUnitLite && dotnet add reference <repo>/NativeForms.Tests/NativeForms.Tests.csproj
      # Program.cs: return new NUnitLite.AutoRun(typeof(Hawkynt.NativeForms.Tests.Win32NativePromotionTests).Assembly).Execute(args);
      dotnet publish -c Release -r win-x64 --self-contained -o /tmp/nunitout
      WINEPREFIX=/tmp/wp WINEDEBUG=-all DISPLAY=:1 wine /tmp/nunitout/nunitrun.exe \
        --where "class =~ Win32NativePromotionTests" --noresult
      ```
- [x] **The GTK backdrop assertions need the display to themselves.**
      `GtkPopupPlacementTests.Opening_a_…_does_not_push_its_window_into_the_backdrop_state` asserts the
      toplevel has *not* entered GTK's `:backdrop` state, which is precisely "another window took focus" —
      so anything else opening a window on the same `DISPLAY` during the run fails it. Measured: 2 failures
      in 40 full-suite runs while wine apps were being launched on `:1`, and 0 in 20 with the display quiet.
      Not a defect; do not chase it. Run the suite without competing windows, or accept the retry.
- [x] **`RichTextBox.Rtf` took the process down during realization, on real Windows as well as wine.**
      Fixed by setting the RTF through `EM_SETTEXTEX` instead of `EM_STREAMIN`: the control recognizes an
      RTF document by its opening and parses it, with no callback for it to invoke. `EM_STREAMIN` faulted
      while RichEdit was *invoking* the stream — established by elimination, not by re-reading the API
      docs, which had already been checked twice: it faults with the pointer subclass removed (and then in
      the key subclass instead), with both subclasses removed (directly inside `SendMessageW`), and with a
      callback whose entire body is `return 1`. Nothing of ours is on the stack when it goes.
      The entry here previously called it a wine bug and told the next reader not to re-diagnose it. That
      was wrong, and it was wrong because nothing had ever run the path on Windows: the unit tests use
      headless fakes and never create an `HWND`. The `screenshots (windows)` job now does, on every push,
      and is a gate rather than advisory. It photographs **every page**, and runs a state round-trip and a
      layout audit over every control on each — a shot proves a page renders, and nothing else on Windows
      could prove it responds, because the autopilot drives `gdk_test_simulate_*` and is GTK-only by
      construction. A narrower claim than the autopilot's (no pointer, no keyboard, no window manager),
      but it is the claim that reaches Windows, and it covers what matters most for a peer-backed toolkit:
      state written to a control surviving the trip into the native widget and back.
- [ ] **Autopilot capture must not touch the widget tree.** A capture is an *observation*; anything that
      mutates GTK state from inside it corrupts the very walkthrough it is documenting. Measured: adding
      a per-layer background fill that read `BackendRegistry.Resolve().Theme` made the TimePicker
      double-click check fail **4 runs in 5**, against a baseline of **2 in 8** once reverted — because
      `GtkTheme`'s constructor creates and destroys a `GtkLabel` to sample the style context, and pumping
      the main loop from a capture settles pending relayouts, which moved a later check's press onto the
      container (`presses landed on: GtkFixed`). Any future capture work must resolve colours and settle
      *before* the walkthrough starts, never during it. The residual `gtk_widget_draw: alloc_needed`
      warning on a freshly mapped dialog is accepted as cosmetic until then.
      Where this stands today: the offending fill was reverted rather than re-architected, so
      `Autopilot.Capture` reads no theme at all — the background is a literal `cairo_set_source_rgb`.
      But nothing *enforces* the rule (no guard, no assert), and the capture still calls
      `gtk_test_widget_wait_for_draw` per layer, which is precisely the "settles pending relayouts"
      half of the mechanism above. Unchecked until the rule is enforced rather than remembered.
- [x] **The TimePicker double-click check is deterministic.** It failed ~2 runs in 8 on X11 with
      `the clock never opened`. Established along the way: `GtkCanvasPeer` *is* a `gtk_fixed_new()`, so the
      `presses landed on: GtkFixed` line means the gesture **did** reach the control — it was a
      double-click *recognition* miss, not a targeting one. Recognition compares the wall-clock gap between
      the two presses against the desktop's `DoubleClickTime` (400 ms here), and injected input shares the
      machine with everything else. Refuted by measurement, so do not retry: making the two presses atomic
      in one pump; dismissing a stray popup first; making the geometry read atomic; dropping the settles
      between the presses (each still ~2 in 6). Fixed by retrying the gesture once from a lapsed click
      state — **0 failures in 8 runs** — which keeps the check proving that a real injected double click
      opens a real popup, while the recognition rule itself stays pinned deterministically by
      `TimePickerTests` against the headless backend.
      *Method note:* this check has high run-to-run variance; take **≥5 runs** before concluding a change
      helped. Two single-run A/Bs during the investigation pointed at the wrong culprit.
- [x] **The autopilot runs in CI on Linux** (`ubuntu-latest`, GTK plus Xvfb), uploading its captures, and
      **gates the build**. It was advisory for a focus flake measured at about one run in four on a
      window-manager-less Xvfb — nothing assigns the toplevel X focus, so the text-entry checks lost their
      keystrokes. Re-measured on exactly that configuration after the focus work landed: **8 consecutive
      runs, 160 of 160 checks each**, which against a 25% failure rate has a 10% chance of happening, so
      the flake is gone rather than hiding. Following the method note above, which asks for ≥5 runs before
      concluding anything about this suite. If it returns, fix the focus rather than making the job
      advisory again — the 3840-pixel scroll bar above would have failed the layout audit on its first
      frame, and was found by eye instead.
- [x] **Interactive GUI verification in CI**: the headless fakes cannot see event routing,
      clipping or coordinate mapping — those bugs shipped green. The *autopilot's* interactive input
      runs in CI and gates (the row above), because injection is `gtk_main_do_event` rather than
      XTEST — nothing in the tree P/Invokes `gdk_test_simulate_*`, and the four comments still calling
      it that are stale. The **NUnit** harness now does too: the `GTK display suite (Xvfb)` job in
      `ci.yml` runs the whole `NativeForms.Tests` project under `xvfb-run` at 1600 × 1000 with a
      session bus, so `GtkHostedEditorInputTests`, `GtkNativeSizingTests`, `GtkToolTipClickThroughTests`,
      `GtkPopupLifetimeTests`, `GtkPopupPlacementTests`, `GtkAccessibilityTests` and every other fixture
      that `Assert.Ignore`s without `DISPLAY` gate the pull request (#649). Getting it green found three
      faults the skipped suites hid: a closed form kept pointers to its destroyed GTK widgets (the next
      theme change crashed the test host), fixtures left their windows open for the next one (SendKeys
      typed into a stale form), and the tooltip fixture assumed a window manager activates its window
      (Xvfb has none, so it sends a synthetic focus-change first).
- [x] `SendKeys` types only into a form of the running loop's backend (#1076). It took the last open form with a
      focused control, whoever had opened it. In a test run that is a headless form, about 1900 of which stay open,
      whenever the GTK entry had not got the focus yet; GTK then read its made-up handle as a `GtkWidget` and the
      test host ended without naming a test. `RuntimeApiTests` (headless) and `GtkRuntimeApiTests` (real GTK, the
      foreign form focused and opened last). `dotnet test --blame-crash` keeps the dump of a host that ends early.
- [x] `GtkPopupPeer.IsOutside` maps the press through `XRoot`/`YRoot` and the popup's own origin,
      so a grab-redirected click no longer reads as "inside" (was latent until drop-downs began
      staying open, which made it reachable).
- [x] A drop-down now tells a grab-shadow focus-out from a genuine window-manager focus change by
      the grab itself: `GtkPopupPeer` listens for `grab-broken-event`, which fires only when an
      external grab (Alt-Tab to another application, another app grabbing) takes the seat grab away,
      and dismisses there — the way WinForms closes a drop-down when its owner deactivates. The
      spurious owner focus-out is still ignored. The no-spurious-dismiss path is verified on real GTK
      (the gallery's drop-down captures stay open); the Alt-Tab positive path needs a full window
      manager, which the rootless Xwayland test display cannot provide (same limit as interactive
      GUI in CI).
- [x] **Demo gallery**: `NativeForms.Demo` is a tabbed showcase of every shipped control with
      representative property settings; every new control lands with a gallery section
      (coverage tracked in §11).
- [x] **Reference documentation**: every shipped control/subsystem has a page under `docs/`
      (usage example + API tables + notes + WinForms deltas); both READMEs link into the docs and
      carry the control index (coverage tracked in §11).
- [x] **Distribution**: `dotnet pack NativeForms.sln` produces exactly four packages —
      `Hawkynt.NativeForms` (Core, carrying the `[GridEditable]` source generator at
      `analyzers/dotnet/cs` so a consumer gets `PopulateGrid` with no extra reference) and one per
      backend, so an app takes only the platform it targets. Each carries the README, an
      LGPL-3.0-or-later expression, and a `.snupkg` of portable symbols; each is versioned
      MAJOR.MINOR.PATCH from its own csproj with `version.pl --stamp` appending the commit count of
      that project's own folder, so an untouched package composes the version it already published
      and `--skip-duplicate` leaves it alone. The designer package carries the importer, the toolkit and the
      backends, so its version is declared in `Directory.Build.props` and counts the commits of the whole
      repository (#1185, `PackageVersionTests`). `release.yml` (manual dispatch only) publishes them to
      nuget.org with a Trusted Publishing OIDC key, falling back to a stored token, and fails the
      release if a pushed package never becomes available. Demo, tests, benchmarks, trim probe and
      the generator itself are `IsPackable=false` and produce nothing.

---

## 10. Milestones (the completion roadmap)

Every §7 box belongs to a milestone below, except items marked "later / optional" inline
(WebBrowser/WebView) — those are decided when their milestone neighborhood ships. MDI and printing were on
that list and have since shipped (§7.2, #351; §7.8, #353).
`PropertyGrid` was on that list and has since shipped (§7.10, M10).

- **M0 — Foundation.** Core control model, backend abstraction, native Win32 + GTK
  Button/Label/Form, macOS placeholder, MVVM primitives + binding, demo, tests, CI. `[~]`
- **M1 — Input & layout.** Focus/keyboard/mouse plumbing on every control, Font/colors/Padding,
  `Cursor`/`Cursors`, `Component`/`IContainer`, anchor/dock + `TableLayoutPanel`/
  `FlowLayoutPanel`, Label polish (AutoSize/TextAlign/mnemonics), TextBox (single-line →
  multiline → `PlaceholderText` hint). `[~]` (CheckBox/RadioButton/Panel/GroupBox base done)
- **M2 — Owner-draw & theming.** `IGraphics`/`ITheme`/`ICanvasPeer`/`OwnerDrawnControl`, GDI + Cairo
  canvas peers, native themes, decoder-free icons, headless canvas + allocation budgets. `[~]`
  (remaining: shared icon+text layout helper (§5), rounded rects, double buffering, dark-mode
  notifications, LinkLabel)
- **M3 — Lists & selection.** ListBox multi-selection, ComboBox (icons in drop-down, placeholder,
  popup, autocomplete, value binding), CheckedListBox. `[~]`
- **M4 — Grids & trees.** DataGridView (cell editing, sorting, resize, more column types), ListView
  (icon/tile views, groups, checkboxes, sorting), **TreeView**, **TreeListView**. `[~]`
- **M5 — Containers & tabs.** TabControl/TabPage (incl. icon tab headers), SplitContainer,
  `Panel.AutoScroll`, Expander. `[ ]`
- **M6 — Images everywhere.** `ImageList` + `ImageIndex`/`ImageKey` pattern, image + text on
  Button/Label/CheckBox/RadioButton/GroupBox caption/tab headers (§8 uniform image API),
  PictureBox, small PNG/ICO decoding. `[ ]`
- **M7 — Text & value editors.** RichTextBox, MaskedTextBox, NumericUpDown/DomainUpDown,
  TrackBar, ScrollBars, ProgressBar marquee, DateTimePicker, MonthCalendar. `[ ]`
- **M8 — Chrome & dialogs.** MenuStrip/ContextMenuStrip, ToolStrip (incl. SplitButton/
  DropDownButton), StatusStrip, ToolTip, NotifyIcon, MessageBox + file/folder/color/font dialogs,
  ToggleSwitch/SearchBox extras. `[ ]`
- **M9 — Platform polish.** Accessibility, per-monitor DPI, live dark-mode/high-contrast, RTL,
  drag & drop/clipboard, threading (`Control.Invoke`), macOS (Cocoa) backend. `[ ]`
- **M10 — App shell & advanced controls (§7.10).** SegmentedControl, RangeSlider, InfoBar + Toast,
  NavigationView, TreeView label editing, TokenBox, ZoomPanel, ListView virtual mode, PropertyGrid
  (+ the `[GridEditable]` source generator), CodeTextBox. `[x]` — all ten shipped, tested,
  demoed and documented.
- **M11 — Native-peer promotion (§12).** Opt into real platform widgets for the controls that have a
  faithful counterpart, keeping the owner-drawn path as the fallback. `[~]` — the mechanism (gate,
  opt-in switch, declining backends, state-transparent re-realization, identical-behaviour tests) ships,
  with `CheckBox`, `ProgressBar` and `TrackBar` promoted on GTK; the Win32 halves and the remaining
  candidates follow.
- **M12 — Editor depth (§13).** The refinements the shipped M10 controls still want: undo/redo and
  find/replace in `CodeTextBox`, multiline rows in `PropertyGrid`, virtual mode for
  `TreeView`. `[~]` (`DataGridView` virtual mode shipped)
- **M13 — Attribute-driven grids & lists (§14).** Extend the `[GridEditable]` source generator so one
  annotated model emits the `PropertyGrid` rows, the `DataGridView` columns and the `ListView` columns,
  with every member reference resolved (and diagnosed) at compile time. `[~]` — the `PropertyGrid`,
  `DataGridView` and `ListView` populators all generate today (kinds, widths, sort modes, per-row rules,
  and a `ToListViewItem()` row factory), with `NFG002`/`NFG003` catching bad names; the click, style and
  image attributes remain.

Each milestone: tests first (TDD, per house rule), green `dotnet build`/`dotnet test -c Release`
before commit, semantic single-concern commits with the `+ - * # !` prefix, no AI traces anywhere.

---

## 11. Coverage matrix — tested · demo-ed · documented

A §7 box may be `[x]` (implemented + unit-tested) while the feature is still invisible to users.
This matrix tracks the rest of "done": a section in the `NativeForms.Demo` tabbed gallery and a
reference page under `docs/`. Every change that ships a control/feature extends this table in the
same commit. `—` = not applicable.

| Feature                                                                          | Tests | Demo | Docs                                                                                                 |
| -------------------------------------------------------------------------------- | ----- | ---- | ---------------------------------------------------------------------------------------------------- |
| Architecture (core/peer/realization/containers/popups/modal)                     | ✔     | —    | [architecture.md](architecture.md)                                                                   |
| `Application` + `BackendRegistry`                                                | ✔     | ✔    | [controls/application.md](controls/application.md)                                                   |
| `Control` base (incl. `Margin`, `PointToScreen`/`Client`, `ContextMenuStrip`)    | ✔     | ✔    | [controls/control.md](controls/control.md)                                                           |
| `Form` (modal, window management, icon)                                          | ✔     | ✔    | [controls/form.md](controls/form.md)                                                                 |
| `Timer`                                                                          | ✔     | ✔    | [controls/timer.md](controls/timer.md)                                                               |
| `ImageList` (+ badges, per-DPI variants, template tint)                          | ✔     | ✔    | [controls/imagelist.md](controls/imagelist.md)                                                       |
| `Button` (image, `DialogResult`)                                                 | ✔     | ✔    | [controls/button.md](controls/button.md)                                                             |
| `Label` (AutoSize/TextAlign/mnemonics/image)                                     | ✔     | ✔    | [controls/label.md](controls/label.md)                                                               |
| `LinkLabel`                                                                      | ✔     | ✔    | [controls/linklabel.md](controls/linklabel.md)                                                       |
| `TextBox`                                                                        | ✔     | ✔    | [controls/textbox.md](controls/textbox.md)                                                           |
| `MaskedTextBox`                                                                  | ✔     | ✔    | [controls/maskedtextbox.md](controls/maskedtextbox.md)                                               |
| `RichTextBox` (+ RTF subset)                                                     | ✔     | ✔    | [controls/richtextbox.md](controls/richtextbox.md)                                                   |
| `SearchBox`                                                                      | ✔     | ✔    | [controls/searchbox.md](controls/searchbox.md)                                                       |
| `CulturePicker` (flags, search, RTL badge, multi-select) + `Flags` package        | ✔     | ✔    | [controls/culturepicker.md](controls/culturepicker.md)                                               |
| `FilePicker` / `FolderPicker`                                                    | ✔     | ✔    | [controls/filepicker.md](controls/filepicker.md) · [folderpicker.md](controls/folderpicker.md)       |
| `IconLabel` (image **and** text)                                                 | ✔     | ✔    | [controls/iconlabel.md](controls/iconlabel.md)                                                       |
| `CheckBox` / `RadioButton` (images)                                              | ✔     | ✔    | [controls/checkbox.md](controls/checkbox.md) · [radiobutton.md](controls/radiobutton.md)             |
| `ToggleSwitch`                                                                   | ✔     | ✔    | [controls/toggleswitch.md](controls/toggleswitch.md)                                                 |
| `SplitButton` / `DropDownButton`                                                 | ✔     | ✔    | [controls/splitbutton.md](controls/splitbutton.md)                                                   |
| `NumericUpDown` / `DomainUpDown`                                                 | ✔     | ✔    | [controls/numericupdown.md](controls/numericupdown.md) · [domainupdown.md](controls/domainupdown.md) |
| `TrackBar`                                                                       | ✔     | ✔    | [controls/trackbar.md](controls/trackbar.md)                                                         |
| `HScrollBar` / `VScrollBar`                                                      | ✔     | ✔    | [controls/scrollbar.md](controls/scrollbar.md)                                                       |
| `ProgressBar` (incl. marquee)                                                    | ✔     | ✔    | [controls/progressbar.md](controls/progressbar.md)                                                   |
| `ProgressTile` (Explorer-style drive tile)                                       | ✔     | ✔    | [controls/progresstile.md](controls/progresstile.md)                                                 |
| `Breadcrumb` (Explorer navigation bar)                                           | ✔     | ✔    | [controls/breadcrumb.md](controls/breadcrumb.md)                                                     |
| `DateTimePicker`                                                                 | ✔     | ✔    | [controls/datetimepicker.md](controls/datetimepicker.md)                                             |
| `MonthCalendar` (title drill-down)                                               | ✔     | ✔    | [controls/monthcalendar.md](controls/monthcalendar.md)                                               |
| `CalendarView` (Day/WorkWeek/Week/Month scheduler)                               | ✔     | ✔    | [controls/calendarview.md](controls/calendarview.md)                                                 |
| `TimePicker` (double-click analog clock)                                         | ✔     | ✔    | [controls/timepicker.md](controls/timepicker.md)                                                     |
| `ClockFace` (analog dial, stand-alone or popup)                                  | ✔     | ✔    | [controls/clockface.md](controls/clockface.md)                                                       |
| `ColorPicker` (SV/wheel mixer, RGB·HSL·HSV·CMYK tabs, alpha, eyedropper)         | ✔     | ✔    | [controls/colorpicker.md](controls/colorpicker.md)                                                   |
| `PictureBox`                                                                     | ✔     | ✔    | [controls/picturebox.md](controls/picturebox.md)                                                     |
| `Panel` (AutoScroll)                                                             | ✔     | ✔    | [controls/panel.md](controls/panel.md)                                                               |
| `GroupBox` (caption image, nesting)                                              | ✔     | ✔    | [controls/groupbox.md](controls/groupbox.md)                                                         |
| `TabControl` / `TabPage`                                                         | ✔     | ✔    | [controls/tabcontrol.md](controls/tabcontrol.md)                                                     |
| `SplitContainer`                                                                 | ✔     | ✔    | [controls/splitcontainer.md](controls/splitcontainer.md)                                             |
| `Splitter` (docked bar resizing its docked neighbour)                            | ✔     | ✔    | [controls/splitter.md](controls/splitter.md)                                                         |
| `TableLayoutSplitter` (bar between the tracks of a table)                        | ✔     | ✔    | [controls/tablelayoutsplitter.md](controls/tablelayoutsplitter.md)                                   |
| `Expander`                                                                       | ✔     | ✔    | [controls/expander.md](controls/expander.md)                                                         |
| `Accordion` / `AccordionPane`                                                    | ✔     | ✔    | [controls/accordion.md](controls/accordion.md)                                                       |
| `Ribbon` (tabs, groups, items + fields, group/tab flyouts, minimize-to-strip)    | ✔     | ✔    | [controls/ribbon.md](controls/ribbon.md)                                                             |
| `GridPicker` / `RibbonGridButton` (Office table-size chooser)                    | ✔     | ✔    | [controls/gridpicker.md](controls/gridpicker.md)                                                     |
| `Backstage` / `RibbonApplicationButton` / `ApplicationMenu` / `RecentItems`      | ✔     | ✔    | [controls/backstage.md](controls/backstage.md)                                                       |
| `DockPanel` / `DockContent` (dock, float, tab, split, auto-hide, persistence)    | ✔     | ✔    | [controls/dockpanel.md](controls/dockpanel.md)                                                       |
| `FlowLayoutPanel`                                                                | ✔     | ✔    | [controls/flowlayoutpanel.md](controls/flowlayoutpanel.md)                                           |
| `TableLayoutPanel`                                                               | ✔     | ✔    | [controls/tablelayoutpanel.md](controls/tablelayoutpanel.md)                                         |
| `ListBox` (selection modes, icons)                                               | ✔     | ✔    | [controls/listbox.md](controls/listbox.md)                                                           |
| `CheckedListBox`                                                                 | ✔     | ✔    | [controls/checkedlistbox.md](controls/checkedlistbox.md)                                             |
| `ComboBox`                                                                       | ✔     | ✔    | [controls/combobox.md](controls/combobox.md)                                                         |
| `ListView` (5 views, groups, checks, sort, label edit, virtual mode, scroll bar) | ✔     | ✔    | [controls/listview.md](controls/listview.md)                                                         |
| `TreeView`                                                                       | ✔     | ✔    | [controls/treeview.md](controls/treeview.md)                                                         |
| `TreeListView`                                                                   | ✔     | ✔    | [controls/treelistview.md](controls/treelistview.md)                                                 |
| `DataGridView` (kinds, editing, frozen, reorder, clipboard)                      | ✔     | ✔    | [controls/datagridview.md](controls/datagridview.md)                                                 |
| `MenuStrip` + item model                                                         | ✔     | ✔    | [controls/menustrip.md](controls/menustrip.md)                                                       |
| `ContextMenuStrip`                                                               | ✔     | ✔    | [controls/contextmenustrip.md](controls/contextmenustrip.md)                                         |
| `ToolStrip`                                                                      | ✔     | ✔    | [controls/toolstrip.md](controls/toolstrip.md)                                                       |
| `ToolStripPanel` / `ToolStripPanelRow`                                          | ✔     | —    | [controls/toolstrippanel.md](controls/toolstrippanel.md)                                             |
| `ToolStripContainer` / `ToolStripContentPanel`                                  | ✔     | —    | [controls/toolstripcontainer.md](controls/toolstripcontainer.md)                                     |
| `ToolStripComboBox`                                                              | ✔     | ✔    | [controls/toolstripcombobox.md](controls/toolstripcombobox.md)                                       |
| `ToolStripTextBox`                                                               | ✔     | ✔    | [controls/toolstriptextbox.md](controls/toolstriptextbox.md)                                         |
| `StatusStrip`                                                                    | ✔     | ✔    | [controls/statusstrip.md](controls/statusstrip.md)                                                   |
| `ToolTip`                                                                        | ✔     | ✔    | [controls/tooltip.md](controls/tooltip.md)                                                           |
| `HelpProvider` + `Help` (F1 help strings and help targets)                       | ✔     | ✔    | [controls/helpprovider.md](controls/helpprovider.md)                                                 |
| `ErrorProvider` (validation icon, tip, blink, accessible description)            | ✔     | —    | [controls/errorprovider.md](controls/errorprovider.md)                                               |
| `NotifyIcon`                                                                     | ✔     | —    | [controls/notifyicon.md](controls/notifyicon.md)                                                     |
| Modal forms + `MessageBox` + common dialogs                                      | ✔     | ✔    | [controls/dialogs.md](controls/dialogs.md)                                                           |
| `TaskDialog` (pages, command links, progress, navigation)                        | ✔     | ✔    | [controls/taskdialog.md](controls/taskdialog.md)                                                     |
| `SegmentedControl`                                                               | ✔     | ✔    | [controls/segmentedcontrol.md](controls/segmentedcontrol.md)                                         |
| `RangeSlider` (two-thumb)                                                        | ✔     | ✔    | [controls/rangeslider.md](controls/rangeslider.md)                                                   |
| `InfoBar` + `Toast` (stacked, fading)                                            | ✔     | ✔    | [controls/infobar.md](controls/infobar.md)                                                           |
| `NavigationView` (collapsible rail, overlay pane modes)                          | ✔     | ✔    | [controls/navigationview.md](controls/navigationview.md)                                             |
| `MenuButton` (hamburger menu)                                                    | ✔     | ✔    | [controls/menubutton.md](controls/menubutton.md)                                                     |
| `TokenBox` (chips, autocomplete, per-chip style)                                 | ✔     | ✔    | [controls/tokenbox.md](controls/tokenbox.md)                                                         |
| `ZoomPanel` (wheel-zoom, pan, rulers, grid, zoom slider)                         | ✔     | ✔    | [controls/zoompanel.md](controls/zoompanel.md)                                                       |
| `Viewbox` (uniform/fill scaling panel with inverse hit-testing)                  | ✔     | ✔    | [controls/viewbox.md](controls/viewbox.md)                                                           |
| `Ruler` (units, zoom, origin, highlight, guides)                                 | ✔     | ✔    | [controls/ruler.md](controls/ruler.md)                                                               |
| `ShapeBox` (rectangle, ellipse, path, gradients, pens)                           | ✔     | ✔    | [controls/shapebox.md](controls/shapebox.md)                                                         |
| `GraphView` (nodes, ports, edges, groups, minimap, highlighting, layout hook)     | ✔     | ✔    | [controls/graphview.md](controls/graphview.md)                                                       |
| `Chart` (line, area, bar, pie, scatter, bubble, financial; axes, legends, titles) | ✔     | ✔    | [controls/chart.md](controls/chart.md)                                                               |
| `PropertyGrid` (typed rows, pickers, attribute generator)                        | ✔     | ✔    | [controls/propertygrid.md](controls/propertygrid.md)                                                 |
| `CodeTextBox` (gutter, tokenizer, completion)                                    | ✔     | ✔    | [controls/codetextbox.md](controls/codetextbox.md)                                                   |
| `WebView` (WebView2 / WebKitGTK, placeholder)                                    | ✔     | ✔    | [controls/webview.md](controls/webview.md)                                                           |
| `TreeView` inline label editing (F2)                                             | ✔     | ✔    | [controls/treeview.md](controls/treeview.md)                                                         |
| `[GridEditable]` source generator (packed as an analyzer in Core)                | ✔     | —    | [controls/propertygrid.md](controls/propertygrid.md#attributes)                                      |
| `DataGridView` virtual mode (known + unknown size)                               | ✔     | —    | [controls/datagridview.md](controls/datagridview.md)                                                 |
| Attribute-driven `DataGridView` columns (generator)                              | ✔     | —    | [controls/propertygrid.md](controls/propertygrid.md#grid-column-attributes)                          |
| Attribute-driven `ListView` columns + row factory (generator)                    | ✔     | —    | [controls/propertygrid.md](controls/propertygrid.md#grid-column-attributes)                          |
| MVVM primitives + binding + `ICommand` wiring                                    | ✔     | ✔    | [mvvm.md](mvvm.md)                                                                                   |
| Owner-draw engine (`IGraphics`/`ITheme`/canvas/shared primitives)                | ✔     | ✔    | [custom-controls.md](custom-controls.md)                                                             |

`NotifyIcon` has no gallery section (a tray icon in a demo is intrusive; no tray on GTK yet).
Colour and font dialogs are demoed indirectly through the modal `MessageBox` round-trip. The file
dialog is no longer indirect: the `FilePicker`'s browse button opens the platform's real chooser and
the autopilot drives it — posting the click rather than awaiting it, then dismissing with Escape,
exactly as the `MessageBox` check does. That check runs **last**, with the modal one: a native
chooser is a toplevel that takes the keyboard focus with it and does not reliably hand it back, so
placed mid-script it strands every later typing check.

---

## 12. Native-peer promotion (opt into real widgets where the platform has one)

**Where we are.** The native-peer set is deliberately narrow: `IPlatformBackend` creates a window,
button, label, text box, rich text box, canvas, popup, timer and tray icon. Everything else — 48
classes, including `CheckBox`, `RadioButton`, `ComboBox`, `ListBox`, `ProgressBar`, `TrackBar`,
`ScrollBar`, `GroupBox`, `TabControl` — is owner-drawn on a canvas peer, even though every desktop
ships a perfectly good version of most of them.

**Why that was right, and why it is now limiting.** Drawing them ourselves is what makes one
implementation behave identically on every backend, and it is the only way to get a `DataGridView`
or `CalendarView` at all. But it costs the things only a real widget has: **screen-reader
accessibility**, IME and text-service integration, the OS's own hover/press animation, high-contrast
and per-widget theme overrides, and the last 5% of "feels like this desktop".

**The goal.** For each control with a faithful platform counterpart, realize a *native* peer when the
control's configured properties stay inside what that widget supports, and fall back to the existing
owner-drawn path otherwise. Owner-draw remains the universal path — it is still what runs on a
backend without the widget, and what runs the moment an app asks for something the widget cannot do.

### Design rules (decide these before the first control moves)

- [x] **Capability gate per control.** Each promotable control declares the property subset that keeps
      it native (`CheckBox`: no `Image`, since no platform box renders one beside the caption the way we
      do). Inside the gate → native peer; outside → canvas. Evaluated **at realization**, in the control's
      `CreatePeer` override, so the decision is made once, before a peer exists.
- [x] **Escaping the gate after realization.** The rule is **re-realize**, not ignore: setting a property
      that leaves the gate rebuilds the peer onto the canvas (and re-entering it takes the widget back),
      via `Control.RerealizePeer()` — `RemoveChild` → `DisposePeerTree` → `RealizeAddedChild`. The swap is
      **state-transparent**: managed state survives and keyboard focus is re-established on the new widget
      when the old one held it. The rebuild is
      driven by whether the *outcome* would differ (`IsNativeWidget != WouldBeNative`), not by the gate
      alone, so a control on a declining backend never churns its canvas for nothing — each control caches
      whether the backend has ever offered it a widget.
- [x] **No behavioral fork in the public API.** `Checked`/`CheckedChanged` behave identically either way;
      `NativePeerPromotionTests` asserts the *same* observable behaviour against both paths, including that
      a widget-originated toggle raises the public event exactly once.
- [x] **Opt-in switch.** `Application.PreferNativeWidgets` (default on) plus a per-control override
      (`Control.UseNativeWidget`, packed into the state flags so it costs no per-instance bytes), so an app
      that wants pixel-identical cross-platform rendering can keep everything owner-drawn.
      `ToolStripControlHost` sets it to `false` on what it hosts: a toolbar row is a fixed, deliberately
      short strip, and several desktops will not draw a combo box that small — the widget keeps its own
      minimum and is clipped.
- [x] **A subclass may withdraw.** Eligibility is `private protected virtual` where a control can be
      derived from, because a subclass that paints into a row the platform knows nothing about would lose
      it silently. `CheckedListBox` overrides it to `false` for exactly that reason.
- [x] **Backends may decline.** `IPlatformBackend.CreateCheckBox()` is a **default interface method
      returning `null`**, so a backend opts in by overriding rather than being broken by a new member.
      The headless test backend declines for free — which is what keeps the paint-level test suite on
      the owner-drawn path. macOS took the same free ride until it opted into all nine; what it still
      declines it declines *inside* a peer, per call, with the reason in `docs/backends.md`.

### Promotion candidates, in payoff order

Both backends ship every promotion below. Win32 is compile-verified and pattern-matched against the
peers already in the backend; the GTK half is additionally asserted on a live X11 and Wayland display by
the autopilot, which checks per control that each eligible one really reached a widget and each gated one
really stayed on the painter.

| Control                         | Win32                                | GTK 3             | Gate — stays native while…                                   |
| ------------------------------- | ------------------------------------ | ----------------- | ------------------------------------------------------------ |
| [x] `CheckBox`                  | `BUTTON` (`BS_AUTOCHECKBOX`)         | `GtkCheckButton`  | no `Image`                                                    |
| [x] `RadioButton`               | `BUTTON` (`BS_RADIOBUTTON`)          | `GtkRadioButton`  | no `Image`                                                    |
| [x] `ProgressBar`               | `msctls_progress32`                  | `GtkProgressBar`  | horizontal only                                               |
| [x] `TrackBar`                  | `msctls_trackbar32`                  | `GtkScale`        | always (ticks are decoration)                                 |
| [x] `HScrollBar` / `VScrollBar` | `SCROLLBAR`                          | `GtkScrollbar`    | always                                                        |
| [x] `GroupBox`                  | `BUTTON` (`BS_GROUPBOX`), hosted     | `GtkFrame`        | no caption image                                              |
| [x] `ComboBox`                  | `COMBOBOX` (`CBS_DROPDOWNLIST`)      | `GtkComboBoxText` | `DropDownList` style, no per-item image, no placeholder, `DrawMode` Normal, `FlatStyle` Standard/System, no `DropDownHeight`/`DropDownWidth` |
| [x] `ListBox`                   | `LISTBOX`                            | `GtkTreeView`     | single selection, no per-item image, default `ItemHeight`, `DrawMode` Normal, single column, no `HorizontalScrollbar`, `IntegralHeight`, `UseTabStops`, no `ScrollAlwaysVisible`, a border |
| [x] `LinkLabel`                 | `SysLink`                            | `GtkLinkButton`   | one enabled whole-text link, default colours and underline, no image, border, padding, ellipsis or mnemonic |
| [ ] `NumericUpDown`             | `EDIT` + `msctls_updown32`           | `GtkSpinButton`   | no custom formatting delegate                                 |
| [ ] `ToolTip`                   | `tooltips_class32`                   | `GtkTooltip`      | text-only tips                                                |

Two of these needed a decision the obvious reading would have got wrong:

- **Radio grouping stays in the core**, which is also what makes a *mixed* group work — the gate is per
  control, so one button with an `Image` keeps the painter while its siblings are widgets, and the
  selection has to cross that split in both directions.
  Both peers are asked for a *non-automatic* radio. An automatic
  one defines its own group — on Windows from the `WS_GROUP` runs of the tab order, which is a different
  notion of "group" from the core's (the controls sharing a parent) — and the two would fight over the
  selection. GTK additionally refuses to leave a group with nothing selected, so each peer carries a
  private, never-parented group anchor that is activated to mean "none": the core allows a `RadioButton`
  to be cleared outright, and the widget has to allow it too. `MixedRadioButtonGroupTests` pins the mixed
  case specifically, including the one defect it found: re-realizing a control re-establishes its keyboard
  focus, and a radio button selects itself on focus — so the swap handed it a selection it was supposed to
  leave alone. `Control.IsRestoringFocus` tells the two apart.
- **The group box hosts its frame rather than being hosted by it.** Both platforms build it as a plain
  container carrying the control's own coordinate system, with the real frame widget behind everything,
  filling it. Parenting the children *into* the frame would shift them by whatever inset the platform
  reserves — so the same bounds would land in a different place on each rendering path — and on Windows it
  would strand their `WM_COMMAND` notifications at a stock window procedure that discards them.

Asymmetric candidates (one platform only, so the other keeps owner-draw): `ToggleSwitch` →
`GtkSwitch`; `Expander` → `GtkExpander`; `SplitContainer` → `GtkPaned`.

**Deliberately staying owner-drawn:** `DataGridView`, `ListView`, `TreeView`, `TreeListView`,
`CalendarView`, `Ribbon`, `DockPanel`, `MenuStrip`/`ToolStrip`/`StatusStrip`, and everything in
§7.9/§7.10. Their native counterparts either do not exist, differ too much between platforms, or
would not survive the feature set we already ship (15 column kinds, merged rows, virtual mode…).

### Acceptance

- [x] A control with a native peer and its owner-drawn twin pass the **same** behavior test suite.
- [x] The allocation budgets of §4 hold on both paths.
- [x] Every promotion is asserted on a live display, not only headlessly: the peers are pure interop, and
      nothing but a real desktop proves they were built at all.
- [x] The demo's **Native** page builds every promotable control twice from one method with only the pin
      flipped, so the two renderings sit side by side in one screenshot and can be compared directly; a
      third column holds the states that leave the gate. The autopilot asserts, per control, that each pin
      held.
- [ ] A screen reader announces a promoted `CheckBox` on Windows and on Linux (the point of the
      exercise — verified manually, once, per control family).
- [~] `docs/README.md`'s strategy column says which path a control takes, and each promotable page
      carries a "Native widget promotion" section giving the gate. The *header* line of all nine
      promotable pages (`checkbox`, `radiobutton`, `progressbar`, `trackbar`, `scrollbar`, `groupbox`,
      `linklabel`, `combobox`, `listbox`) still reads `strategy: **owner-drawn** · peer: ICanvasPeer`,
      mentioning neither the native path nor the gate — only `button.md` and `label.md` name both.

---

## 13. Colour emoji in text on Win32

**Where we are.** GTK gets this for free: `pango_cairo_show_layout` is colour-glyph-capable and picks up
the system emoji font, so `🐣` in a `Text` renders in colour on both the native widgets and the
owner-drawn path — visible in every Linux screenshot in `docs/`. Win32 does not. GDI's `DrawTextW` and
`ExtTextOut` rasterize one monochrome alpha mask per glyph; the COLR/CPAL layer table that Segoe UI Emoji
carries is invisible to them, so the same string comes out as flat outlines. Nothing in GDI, GDI+,
`DrawThemeTextEx` or Uniscribe changes that — colour glyph rendering on Windows lives in DirectWrite.

**The goal.** The same string looks the same on both desktops, without giving up the GDI paint path that
every owner-drawn control already runs on, without a new redistributable, and without spending anything
on the overwhelming majority of strings that contain no emoji at all.

### The shape

- [x] **Detect, then divert.** `Win32Graphics.DrawText`/`MeasureText` first ask a cheap scanner whether
      the string contains anything that could be a colour glyph — a surrogate pair in the U+1F000 range,
      or U+FE0F, or U+2600–U+27BF. No hit (the normal case) → the existing GDI call, byte for byte
      unchanged, no allocation, no new object on the paint path. A hit → the colour path below.
- [x] **`ID2D1DCRenderTarget` bound to the HDC we already have.** `D2D1CreateFactory` →
      `CreateDCRenderTarget` → `BindDC(hdc, rect)` → `DrawText` with
      `D2D1_DRAW_TEXT_OPTIONS_ENABLE_COLOR_FONT`. This is the interop Direct2D exists for: it draws
      straight onto a GDI device context, so the canvas peer, the double buffer and the clip stack all
      stay exactly as they are. One flag is the whole feature.
- [x] **Measure with the renderer that paints.** The colour path measures through `IDWriteTextLayout`
      rather than `GetTextExtentPoint32W`, so hit-testing, caret positions and layout agree with what
      lands on screen. A string that takes the GDI path keeps measuring through GDI — the two never mix
      within one string.
- [x] **COM without COM interop.** No `[ComImport]`, no `Marshal.GetObjectForIUnknown`, no
      `[DllImport]` — none of which survive the rules of §2. Only two entry points are imported
      (`D2D1CreateFactory`, `DWriteCreateFactory`, both `[LibraryImport]`); every interface is reached by
      indexing its vtable and calling through a `delegate* unmanaged<...>`. That is AOT-safe, allocation-
      free per call, and the same technique the backend already uses for GTK signal trampolines.
- [x] **Degrade, never fail.** `d2d1.dll`/`dwrite.dll` missing, factory creation failing, `BindDC`
      refusing the DC: each falls back to the GDI call and latches a flag so the attempt is made once per
      process, not once per paint. Monochrome emoji is a worse rendering, not a broken one.
- [x] **Native widgets need nothing.** A promoted `CheckBox` or `Button` is a real HWND drawn by the OS,
      which has been colour-emoji-capable since Windows 8.1. This work is only about the owner-drawn
      surface — which is why it belongs in `Win32Graphics` and nowhere else.

### Why not the alternatives

| Approach | Why not |
| --- | --- |
| Bundle emoji bitmaps and draw them through `IImage` | Tens of thousands of glyphs; kills the kilobytes goal of §4, and freezes the emoji set at build time |
| `IDWriteFactory2.TranslateColorGlyphRun` + manual layer compositing into a DIB | Correct, but it is re-implementing what `ENABLE_COLOR_FONT` already does, with shaping and bidi to get right by hand |
| Move the whole Win32 paint path to Direct2D | Far larger change, a different resource lifetime model, and it buys nothing for the 99% of drawing that is lines, rectangles and images |
| Render text through a native `STATIC` child per label | Reintroduces a native object per control, which §2's buffered-then-flushed design exists to avoid |

### Acceptance

- [~] A string mixing text and emoji renders in colour on Windows in an owner-drawn control. The divert
      itself is asserted — `Win32NativePromotionTests` checks that a string with an emoji reaches the
      colour path exactly once and one without never does — and the path was driven end to end under wine:
      factories, DC render target, `BindDC`, brush, text format, `DrawText` and `EndDraw` all succeed, and
      the glyphs are shaped by DirectWrite rather than GDI (one glyph per emoji instead of two `.notdef`
      boxes for the two UTF-16 units, and a measurement that changes to match). What is *not* verified here
      is the colour itself: wine's DirectWrite does not render Noto's CBDT table, and the prefix has no
      Segoe UI Emoji. That last step needs a real Windows desktop.
      Running it is what found the one real bug in the interop, so it earned its keep: the pixel format
      asked for `D2D1_ALPHA_MODE` 2, which is `STRAIGHT` and not `IGNORE` — a DC render target rejects it
      with `WINCODEC_ERR_UNSUPPORTEDPIXELFORMAT`, so every string would have silently fallen back forever.
- [x] A string with no emoji produces the identical byte stream from the recording graphics as before,
      proving the fast path is untouched.
- [x] Measurement and painting agree: both go through the same renderer for the same string —
      `IDWriteTextLayout` when the string is diverted, GDI when it is not — so a mixed string is never
      measured by one and painted by the other.
- [x] The AOT publish stays clean, and the toolkit still starts on a Windows build with the DirectWrite
      DLLs unavailable.

---

## 14. Reported by ports — gaps found by putting a real application on this

Feedback from porting an existing application, kept separate from the roadmap above because it is
evidence rather than intent: each line is something a real program wanted and did not find.

- [x] **JPEG decoding.** `ImageDecoder.DecodeJpeg` — baseline and progressive DCT at 8-bit precision,
      grayscale or three components, any sampling factors, restart intervals and Adobe's untransformed-RGB
      flag; arithmetic, lossless, hierarchical, 12-bit and four-component CMYK files are refused by name.
      Ported from `PNGCrushCS/FileFormats/FileFormat.Jpeg` (LGPL-3.0, the same licence family) rather than
      written, with the encoder half left behind and three defects fixed on the way in:
      the bit reader latched end-of-data on a restart marker and never cleared it, so every interval after
      the first decoded as zeroes; progressive AC scans walked the padded MCU grid instead of the
      component's own (T.81 A.2.4), which is wrong for any image not filling its last MCU; and the
      end-of-data latch discarded a scan's final Huffman symbol, which in an interleaved DC scan is a
      whole block's differential. Coefficients live in one flat array per component and the inverse DCT
      keeps its workspace on the stack, so the transform allocates nothing per block.
      Tested against libjpeg-turbo itself: each fixture is embedded beside the pixels
      `djpeg -nosmooth -dct int` produced from it, and the decode has to match within one level per
      channel.
- [x] **Marquee (rubber-band) selection, with the modifiers.** One `MarqueeDrag` engine driven by both
      `ListView` and `DataGridView`, so they answer to one set of semantics rather than two that drift: a
      four-pixel threshold keeps a click a click, a plain band replaces the selection, Shift adds it and
      Ctrl flips what it covers, and dragging past an edge auto-scrolls a row per 60 ms while the pointer
      stays outside. The baseline is snapshotted *before* the initiating press applies, which is what makes
      Ctrl come out right — the press toggles the row under the pointer, the band covers that same row, and
      the two must not cancel out. A band starts on empty space in a list view (a press on an item belongs
      to the item) and on any row in a grid, where rows span the full width and only the vertical extent
      decides. Only visible rows are tested, so a band over a virtual list of a million rows costs a
      screenful.
- [x] **Drag to reorder, and drag to split.** Toolbar items, sidebar sections and pane splitting all had to
      move from drag gestures onto context menus. The gestures are the affordance users know; the menus are
      a workaround. All three are gestures again, and all three obey one set of rules: the four-pixel
      threshold the marquee uses keeps a click a click, the move happens one position per crossing so a
      slow drag walks rather than teleports, and a drag never also fires the click of whatever it left
      under the cursor — that would be a second gesture the user never made.
      **Toolbar items**: `ToolStrip.AllowUserToOrderItems` drags an item along the strip, swapping it with
      the neighbour under the pointer. The item moves in `Items`, because a tool strip's order *is* its
      model — there is no display-order indirection as there is for grid columns.
      **Sidebar sections**: `Accordion.AllowUserToOrderPanes` drags a header up or down the stack, and the
      section moves in `Panes` for the same reason. The pointer resolves to a *header*, so a drag across a
      tall open body moves nothing until it reaches the next header — which is what keeps a stack of
      unequal sections from oscillating under a held pointer. The selection follows the pane rather than
      the position it left, and `Panes.Move` is the same writer the gesture uses, so restoring a saved
      order and dragging one land in the same place. Both are opt-in and default off: a toolbar or a
      navigation pane whose contents move when you brush past them is worse than one that cannot be
      rearranged at all.
      **Pane splitting**: `DockPanel`'s directional guides already did it — dropping a pane on the inner
      third of a group replaces that group with a split node and a real draggable splitter, rather than
      adding a tab to it. That half was implemented and unproven; `DockPanelTests` now drives it through
      the mouse path and asserts what separates a split from a tab: two groups, two side-by-side regions,
      and a divider between them that resizes both. The centre guide still tabs, so nothing splits by
      accident.
- [x] **Type-to-filter menus.** `ContextMenuStrip.ShowSearchBox` opens a menu with a search field as its
      first row, narrowing the items below it as you type — matched case-insensitively anywhere in the
      caption, with Backspace widening again, Escape clearing the filter before it closes the menu, and the
      arrows and Enter walking only what survived. The popup re-fits in place through a new
      `IPopupPeer.Resize`, because re-showing it would hand the light-dismiss grab round mid-typing.
      What is shared with [`SearchBox`](controls/searchbox.md) is the field itself — the magnifier, the
      clear glyph and the chrome now come from one renderer both call — rather than the control, which
      hosts a native editor and cannot live inside an owner-drawn popup surface. The honest cost is
      recorded rather than hidden: a searchable menu spends its keystrokes on the filter and so gives up
      its mnemonics, which is why it is opt-in. `DataGridView.AllowUserToFilterColumns` is the first
      caller: a funnel in each header opens that column's distinct values as one of these menus, which is
      why the search box belongs to the menu engine rather than to the grid — a column of four values
      needs none and a column of four hundred is unusable without one, and the same menu serves both.
- [x] **A measured width covers the drawn ink (#427).** Apps padded every text-sized window and
      column because `MeasureText` came out a pixel short of what `DrawText` painted (139 measured,
      140 drawn at 150 % on Win32). Not a rounding loss: GDI answers whole pixels, and the extent
      (`GetTextExtentPoint32`, `DT_CALCRECT`) is the sum of the advances, and the ink of a last glyph
      such as `v`, `r` or any italic reaches past it, ClearType's fringe included. ABC widths cannot
      close the gap: ClearType paints a column past the black box of a `v` and leaves the last column
      of a `/` empty, so any formula over `C` is a pixel short or two too wide somewhere. Win32 now
      adds the columns each line's last glyph really paints past its advance, read once per (font,
      character) by painting the glyph alone into a DIB (`Win32InkOverhang`, exact because GDI places
      glyphs on whole pixels and does not kern; a bounded cache). GTK took Pango's logical rectangle,
      which the ink overhangs the same way, and now takes the further of the ink and logical right
      edges. The width is at least the ink and at most a pixel past the ink or the advance, whichever
      is wider. Fractional extents (DirectWrite, Pango units) round up through
      `TextExtents.CeilingToPixels`: 139.4 → 140, 140.0 → 140. Pinned by `MeasureTextInkTests`: GDI
      into a DIB at 100/125/150/175/200 % for five strings and italic, Cairo for regular, italic and
      bold italic, an empty string 0 wide and a space wider.
Deliberately **not** doing: an application-level accent/theme override. Colours come from the desktop, and
an app's own theme-variant, accent and skin settings stop meaning anything here. That is the point of the
toolkit, not a gap in it, and the port losing those knobs is the correct outcome.

## 15. What's next — candidate workstreams

Ranked by how much they unblock, not by effort. Nothing here is committed; this section exists so the
next change starts from a considered list instead of an inbox.

1. **Accessibility (the biggest real gap).** 48 owner-drawn controls are invisible to a screen
   reader — they are one canvas with no accessible tree. Options: expose an accessibility bridge from
   `OwnerDrawnControl` (UIA on Windows, AT-SPI on Linux), or lean on §12 promotion for the controls
   that can become real widgets. Realistically both. Without this the toolkit is unusable for anyone
   who needs assistive tech, which also blocks public-sector adoption.
2. **Attribute-driven grids & lists.** Extend the Roslyn generator so one `[GridEditable]` model emits
   `PopulateColumns(DataGridView)` (and later `ListView`) alongside the shipped
   `PopulateGrid(PropertyGrid)` — the `C--FrameworkExtensions` ergonomic, with every member reference
   resolved at compile time instead of by reflection. Specified in **§14**.
3. ~~**`DataGridView` virtual mode.**~~ **Shipped** — `VirtualMode` + `VirtualRowCount` (`-1` probes for
   an unknown size) + `RetrieveVirtualRow` (one reused argument instance, so a repaint allocates nothing; #715),
   mirroring `ListView`. Sorting is left to the source while
   virtual, since the grid cannot compare rows it never fetched. WinForms' cell-valued virtual mode (#450):
   without a `RetrieveVirtualRow` handler, `CellValueNeeded` per painted cell, `CellValuePushed` for every
   stored value and `NewRowNeeded` for the virtual new row (`DataGridViewVirtualCellsTests`).
4. **An undo/redo service.** `PropertyGrid`, `DataGridView` and `CalendarView` each want it and none
   has it; `CodeTextBox` keeps its own text-edit history (#51). One `IUndoContext` with a command
   stack, opted into per control, beats bespoke implementations.
5. **Live theming: dark mode and high contrast without a restart.** `ITheme` is queried once;
   `ThemeChanged` exists but nothing re-derives cached brushes/bitmaps from it. The colour-mixer
   bitmaps and every cached gradient need an invalidation path.
6. **Per-monitor DPI.** Geometry is integer device pixels throughout. Moving a window between a 100%
   and a 175% monitor currently does the wrong thing. This is a deep change (scale factor in the
   layout pass, bitmap re-rasterization) and should be planned before more pixel geometry accretes.
7. **A dogfooding sample app.** The §7.10 controls were built for "a file explorer / image editor /
   IDE". Actually shipping a small file explorer (Breadcrumb + NavigationView + virtual ListView +
   TreeView + PropertyGrid) would surface integration bugs the per-control demo cannot, and doubles
   as the honest answer to "can you really build an app with this?".
8. **Keyboard command routing.** Shortcuts are per-control today; there is no application-level
   accelerator table, no chord support, and no single place to ask "what is bound to Ctrl+S?".
9. **`CodeTextBox` depth.** Find & replace, bracket matching, code folding, word wrap, multi-caret —
   in that order. Each is self-contained and independently testable.
10. **Drag & drop between controls.** `AllowDrop` exists on `Control` and `TreeView` has intra-tree
   reordering; across applications only file lists travel (dropped in, and dragged out), with no
   richer data transfer.
11. **Localization beyond `Strings`.** Day/month names come from the OS, but the toolkit's own
    literals live in one static class with no per-culture resource path and no RTL mirroring of
    owner-drawn layout.

---



## 16. Attribute-driven grids & lists — extend the generator to `DataGridView`

**The reference.** `Hawkynt/C--FrameworkExtensions` (`System.Windows.Forms.Extensions`) drives a
`DataGridView` entirely from attributes on the bound row type: annotate the model, call
`grid.EnableExtendedAttributes()`, set `DataSource`, and the grid configures itself — **column type,
width, sort mode, images, tooltips, per-cell and per-row styling, conditional read-only/hidden/
selectable, row height and click handlers**. Its central idea is worth copying wholesale: **an
attribute never carries a delegate — it carries the *name* of another member on the model**
(`conditionalPropertyName`, `isReadOnlyWhen`, `onClickMethodName`, `imageListPropertyName`). That is
what lets a static annotation express dynamic, per-row behavior.

**Why we can do it better.** There those names are resolved by reflection at run time, so a typo is a
silent no-op or a run-time throw — and reflection is banned here (§1.3). A **source generator** resolves
the same names against the Roslyn symbol model at **compile time**: a misspelled property, a condition
that is not `bool`, or a click method with the wrong signature becomes a build error. Same ergonomics,
strictly better failure mode, AOT-clean.

**The goal.** One `[GridEditable]` model emits both `PopulateGrid(PropertyGrid)` (shipped) and
`PopulateColumns(DataGridView)` (this section), wiring our existing delegate-based column surface —
`ValueSelector`/`ValueSetter`, `CheckedSelector`/`CheckedSetter`, `ProgressSelector`, `ImageSelector`,
`ImagesSelector`, `TooltipSelector`, `CellStyleSelector`, `EnabledSelector`, `ReadOnlyCellSelector`,
`ItemsSelector`, `SortComparison` — from generated, strongly-typed lambdas.

### 16.1 Column types

The reference ships custom column types plus attributes that select them. Ours already has 15 kinds, so
this is mostly a mapping exercise — and we cover more kinds than the reference does.

| Reference column / attribute                                                   | Our `DataGridViewColumnKind`                                                             |
| ------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------- |
| `DataGridViewBoundComboBoxColumn` · `DataGridViewComboboxColumnAttribute`      | `ComboBox` + `ItemsSelector`                                                             |
| `DataGridViewDateTimePickerColumn`                                             | `DateTime`                                                                               |
| `DataGridViewDisableButtonColumn` · `DataGridViewButtonColumnAttribute`        | `Button` + `EnabledSelector`                                                             |
| `DataGridViewImageAndTextColumn` · `DataGridViewImageAndTextColumnAttribute`   | `Text` + `ImageSelector`                                                                 |
| `DataGridViewMultiImageColumn` · `DataGridViewMultiImageColumnAttribute`       | `MultiImage` + `ImagesSelector`                                                          |
| `DataGridViewNumericUpDownColumn` · `DataGridViewNumericUpDownColumnAttribute` | `NumericUpDown`                                                                          |
| `DataGridViewProgressBarColumn` · `DataGridViewProgressBarColumnAttribute`     | `Progress` + `ProgressSelector`                                                          |
| `DataGridViewCheckboxColumnAttribute`                                          | `Check` + `CheckedSelector`/`CheckedSetter`                                              |
| `DataGridViewImageColumnAttribute`                                             | `Text` + `ImageSelector` (image-only cell)                                               |
| — (no reference equivalent)                                                    | `Link`, `MaskedText`, `DomainUpDown`, `Color`, `ListBox`, `CheckedListBox`, `TimePicker` |

- [x] Attributes must be able to select **every one of our 15 kinds**, not only the nine the reference
      covers. `[GridColumnKind]` takes the enum, so every kind is nameable, and the nine a property type
      implies are inferred; `GeneratedColumnKindTests` sweeps the enum and fails if a kind is ever added
      without an annotation route.
- [x] Kind is **inferred from the property type** and overridable by `[GridColumnKind]`: `bool` → `Check`,
      numeric → `NumericUpDown`, `DateTime`/`DateOnly` → `DateTime`, `TimeOnly` → `TimePicker`,
      `Color` → `Color`, `IImage` → `Image`, `enum` → `ComboBox`, `[Flags]` enum → `CheckedListBox`, else `Text`.

### 16.2 Images

The reference has a richer image model than a single selector, and this is the part of the parity map
that needs new grid capability rather than new plumbing:

| Capability                                      | Reference                                                                                                   | Ours today                                                                                                                                            |
| ----------------------------------------------- | ----------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------- |
| Image from an `ImageList` + key/index property  | `imageListPropertyName` + `imageKeyPropertyName`                                                            | expressible — the generated `ImageSelector` closes over our [`ImageList`](controls/imagelist.md)                                                      |
| Image straight from a property                  | `imagePropertyName`                                                                                         | expressible — `ImageSelector`                                                                                                                         |
| Several images per cell                         | `DataGridViewMultiImageColumnAttribute` (+ max size, padding, margin, per-image click and tooltip provider) | `ImagesSelector` + `MaxImageSize`/`ImageGap`/`ImagePadding`/`ImageTooltipSelector`; per-icon click reports its index via `CellContentClick` (shipped) |
| Image *and* text in one cell, with relation     | `textImageRelation` (`ImageBeforeText`, …)                                                                  | `ImageSelector` + `TextImageRelation` (shipped)                                                                                                       |
| Fixed image box + aspect ratio                  | `fixedImageWidth`, `fixedImageHeight`, `keepAspectRatio`                                                    | `ImageSize` + `KeepImageAspectRatio` (shipped)                                                                                                        |
| Conditional image overlay, stackable            | `SupportsConditionalImageAttribute` (`AllowMultiple`)                                                       | `OverlayImagesSelector` (shipped)                                                                                                                     |
| Repeated image N times (rating/severity strips) | `ListViewRepeatedImageAttribute` (list side)                                                                | expressible — `[GridColumnImages]` over a list of the right length                                                                                    |

- [x] Add `TextImageRelation` to `DataGridViewColumn` (we already have the enum, used by
      [`IconLabel`](controls/iconlabel.md) and [`Button`](controls/button.md)) — placed through the shared
      `ContentLayout` helper, so a grid cell arranges its icon exactly like every other icon+text control.
- [x] Add a fixed image box with aspect-ratio control to image-bearing cells (`ImageSize`,
      `KeepImageAspectRatio`; an unset size keeps the historical row-height square).
- [x] Add per-image metadata to `MultiImage` (`MaxImageSize`, `ImageGap`, `ImagePadding`) plus
      `ImageTooltipSelector`; painting and per-icon hit-testing share one metrics helper so they cannot
      drift apart.
- [x] Add a conditional image overlay list, so several conditional badges can stack on one cell
      (`OverlayImagesSelector` + `OverlaySize`; the selector returns only the badges that currently
      apply, so several conditions compose).
- [x] Reach all of it from the model: `[GridColumnImage]`, `[GridColumnImages]`,
      `[GridColumnOverlayImages]`, `[GridColumnImageSize]` and `[GridColumnTextImageRelation]` name a
      member the same way the conditional attributes do, and the generator resolves it at compile time —
      an image property that does not exist, or is not an `IImage`, is `NFG002`/`NFG003` rather than a
      column that silently shows nothing.

### 16.3 The rest of the parity map

| Reference attribute                         | Capability                                                                                                                         | Our target                                       |
| ------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------ |
| `DataGridViewCellDisplayTextAttribute`      | Cell text sourced from another property                                                                                            | `ValueSelector` pointed at the named property    |
| `DataGridViewCellStyleAttribute`            | Per-cell fore/back/format/alignment/wrap — each literal *or* from a named property — gated by `conditionalPropertyName`; stackable | `CellStyleSelector`                              |
| `DataGridViewCellTooltipAttribute`          | Tooltip literal or property-sourced, with format + condition; stackable                                                            | `TooltipSelector`                                |
| `DataGridViewClickableAttribute`            | `onClickMethodName` / `onDoubleClickMethodName` per cell                                                                           | `CellContentClick` routed to the resolved method |
| `DataGridViewColumnSortModeAttribute`       | Per-column sort mode                                                                                                               | `SortMode` (+ `SortComparison`)                  |
| `DataGridViewColumnWidthAttribute`          | Width in pixels, in characters, or sized to a sample string; auto-size mode                                                        | `Width` / `AutoSizeMode`                         |
| `DataGridViewConditionalReadOnlyAttribute`  | Read-only while a named `bool` property is true                                                                                    | `ReadOnlyCellSelector`                           |
| `DataGridViewConditionalRowHiddenAttribute` | Hide the row while a named property is true                                                                                        | `RowHiddenSelector` (shipped)                    |
| `DataGridViewFullMergedRowAttribute`        | Row drawn as one merged heading cell, heading text from a property                                                                 | bind to our existing merged rows                 |
| `DataGridViewRowHeightAttribute`            | Fixed height, or height from a named property, condition-gated                                                                     | `RowHeightSelector` (shipped)                    |
| `DataGridViewRowSelectableAttribute`        | Row selectable only while a named property is true                                                                                 | `RowSelectableSelector` (shipped)                |
| `DataGridViewRowStyleAttribute`             | Per-row fore/back/format + bold/italic/underline/strikeout, literal or property-sourced, condition-gated; stackable                | `CellStyleSelector` applied row-wide             |

Beyond the grid the same library annotates `ListView` — `ListViewColumnAttribute`,
`ListViewColumnColorAttribute`, `ListItemImageAttribute` (image list + key/index),
`ListItemStyleAttribute`, `ListViewRepeatedImageAttribute`. Our [`ListView`](controls/listview.md) has
the matching surface, so it is a cheap follow-on from the same symbol walk: same generator, different
populator.

### 16.4 Design rules

- [x] **One marker, several populators.** `[GridEditable]` emits `PopulateGrid(PropertyGrid)`,
      `PopulateColumns(DataGridView)`, `PopulateColumns(ListView)` and `ToListViewItem()`.
- [x] **Member references are `nameof`-friendly strings, resolved at compile time.** An unresolved name
      is `NFG002` and a wrong-typed one is `NFG003` — both **build errors**. Handler-signature checking
      arrives with the click attributes.
- [x] **Conditions compose — through the model, not through stacked attributes.** The reference makes
      its conditional-image attribute `AllowMultiple` and evaluates the list in order. We reached the same
      capability from the other side: `[GridColumnOverlayImages]` names one member that returns *the badges
      that currently apply*, so several conditions compose in ordinary C# where they can be read, debugged
      and unit-tested, and the order is the order of the returned list. That is one attribute instead of a
      stack of them, and it removes the question of what an attribute's evaluation order even means when
      two of them disagree. The porting table on [`datagridview.md`](controls/datagridview.md) maps the
      reference's spelling onto it.
- [x] **Reuse the inspector vocabulary where the meaning is identical**: `[GridIgnore]` drops a member
      from both populators, `[GridDisplayName]` names both the row and the column header, and
      `[GridRange]` now clamps the grid's numeric editor as well as the inspector's — one model does not
      describe two ranges. `[GridDescription]` stays inspector-only, since a grid has nowhere to put it
      that is not a tooltip, and tooltips are per cell rather than per column here. Grid-only concerns
      keep grid-only attributes.
- [x] **Columns only.** The populator never materializes rows, so it composes with §13's virtual mode.
- [x] **Degrades like the inspector path.** Without the analyzer the attributes still compile and
      hand-built columns still work; only the generated method is absent.

### 16.5 Acceptance

- [x] An annotated model generates a grid whose column kinds, headers, widths, order, images and
      per-row styling match the annotations, asserted headlessly.
- [x] Editing a generated cell writes through to the model instance (`ValueSetter`; a get-only property
      yields a read-only column).
- [~] A misspelled `…PropertyName` (`NFG002`) and a wrong-typed condition (`NFG003`) fail the **build**;
      handler-signature checking lands with the click attributes.
- [x] Every one of the 15 column kinds is reachable from attributes.
- [x] The same model still generates a working `PropertyGrid`.
- [~] `dotnet publish -p:PublishAot=true` on a consumer stays clean. The mechanism is deliberate —
      `NativeForms.Core.csproj` packs the generator as an analyzer asset rather than a
      `ProjectReference`, so it never enters a consumer's AOT graph — but nothing exercises the
      criterion: the only AOT-published projects are `NativeForms.Demo` and `NativeForms.TrimProbe`,
      and neither declares a `[GridEditable]` type. The one analyzer consumer, `NativeForms.Tests`,
      is never published.
- [x] [`datagridview.md`](controls/datagridview.md) and [`propertygrid.md`](controls/propertygrid.md)
      document the shared vocabulary, with a porting table from the reference library's names.

---

## 17. Visual designer (epic #115)

A standalone, cross-platform designer built with NativeForms. `MyForm.Designer.cs` is the single
source of truth. The designer never constructs the user's type: it parses `InitializeComponent` and
replays it onto the toolkit base, so generic forms and forms with private or parametrized
constructors work. The details are in [`designer.md`](designer.md).

### 17.1 Code model (`NativeForms.Design`, #110)

- [x] Own project, tool side only (Roslyn). Core and apps never reference it, so it is outside the
      AOT graph.
- [x] Parses `InitializeComponent` into a design document: creations, the property subset (literals,
      enums with `|` and casts, colours, `Point/Size/Rectangle/Padding/Font`, `null`, component
      references), event wiring (method group or `new EventHandler(this.H)`),
      `Controls`/`Items` `Add`/`AddRange`, `components.Add`, layout calls.
- [x] Statements outside the subset are kept verbatim and in place: `Opaque` when they touch a
      component (read-only in the designer), `Foreign` otherwise. An object created in a local variable that ends up in
      a component (`series1` of `this.chart1.Series.Add(series1)`, `point1` of `series1.Points.Add(point1)`) is that
      component's initialization, with the calls on it: it stays, and no report asks to move it (#1098).
- [x] Type header copied verbatim (type parameters, constraints, modifiers, attributes, nesting); root
      type mapped to `Form`/`UserControl`; the user's type is never instantiated.
- [x] Malformed input gives diagnostics with line and column instead of throwing, and blocks saving.
- [x] Incremental writer: byte-identical for an unedited file (LF, CRLF, BOM, hand formatting); a
      property change touches only its value; an added control inserts only its creation, block,
      `Controls.Add` and field; removals delete only their own lines (an `AddRange` element is cut).
- [x] Canonical writer for new files and for a missing `InitializeComponent`.
- [x] Boundaries: empty and missing `InitializeComponent`, containers 5 deep, 500 controls, Unicode
      names, verbatim identifiers (`@class`).
- [x] Extender properties (#590): `provider.SetX(control, value)` for a provider whose catalogued type
      declares `X` is an `Extender` statement (the form extended through `this`), listed per control as
      `ToolTip on toolTip1`; `SetExtenderProperty` changes only the value or writes the call at the end of
      the control's block, after the creations; removing the provider or the control removes its calls;
      unedited files stay byte-identical (`DesignExtenderTests`).
- [x] Relocation on save: foreign members, a customized `Dispose`, and `Foreign` statements (into
      `partial void OnComponentsInitialized()`) move to `MyForm.cs`, with a partial of the identical
      header created when missing, and a save report. Byte-preserving, one undo step, idempotent;
      what cannot move safely stays and is reported.

### 17.2 Design-time catalog (`NativeForms.Generators`, #111)

- [x] `[GenerateDesignerCatalog]` on a `partial` class opts in and gives it a generated `DesignerCatalog`
      (own assembly, or the assemblies of the `typeof` arguments). Nothing is generated without it, and
      the model types are trimmed when unused, so apps that do not use the designer pay nothing.
- [x] Lists every public, non-abstract, non-generic `Control`/`Component` with a public parameterless
      constructor: name, toolbox category, icon key, factory. Internal, abstract, generic and
      argument-only types are absent; `[DesignerBrowsable(false)]` types (`Form`) are catalogued but not
      in the toolbox.
- [x] Browsable properties (name, type, getter/setter delegates, category, XML-doc description,
      default) and events (name, delegate type, event-arguments type). Read-only, `init`, static,
      indexer, delegate-typed and `[DesignerBrowsable(false)]` members are absent; the most derived
      declaration decides; overrides inherit attributes.
- [x] `ShouldSerialize` semantics: a property is written when it differs from its default, the
      `[DesignerDefault]` value or a fresh instance's. A fresh instance of every toolbox type writes
      nothing (except the clock-derived `DateTimePicker.Value` and `TimePicker.Value`).
- [x] `[DesignerBrowsable]`, `[DesignerCategory]`, `[DesignerDefault]` in
      `Hawkynt.NativeForms.ComponentModel`; `NFG010` (unusable target) and `NFG011` (default of the
      wrong type) diagnostics.
- [x] `[DesignerDefaultEvent]` on a class names the event a double-click on the component creates a handler
      for, inherited by derived classes; the generator and `ProjectCatalog` carry it as
      `DesignerTypeInfo.DefaultEvent` and `DesignInspector.DefaultEvent` prefers it (#472,
      `DesignerCatalogGeneratorTests`, `ProjectCatalogTests`, `DesignInspectorTests`).
- [x] Third-party catalogs merge with `DesignerCatalog.Combine`; descriptions of referenced assemblies
      come from their XML documentation file passed as `AdditionalFiles`.
- [x] The code model's enum test (`DockStyle.Fill` versus `Strings.Ok`) asks the generated
      `ToolkitCatalog` instead of a hand-kept list.
- [x] No reflection: the generated code is checked for `System.Reflection`, `Activator`, `GetType` and
      `TypeDescriptor` use.
- [x] Extender properties (#590): `[DesignerProvideProperty("ToolTip", typeof(Control))]` on `ToolTip`,
      `ErrorProvider` (`Error`, `IconAlignment`, `IconPadding`) and `HelpProvider` (`HelpString`,
      `HelpKeyword`, `HelpNavigator`, `ShowHelp`); the generator lists each `Get`/`Set` pair as a
      `DesignerExtenderInfo` with delegates, extended type and default, and warns with `NFG012` about a
      declaration without one.
- [x] Parts (#1169): `[GenerateDesignerCatalog(…, Parts = [typeof(ChartElement)])]` lists the objects controls are built from
      (`DesignerCatalog.Parts`): factory, settable properties and the paths to other parts and to collections of parts, as
      delegates. They are no toolbox items; the toolkit's catalog lists the chart's (`DesignerCatalogGeneratorTests`).
- [ ] `ShouldSerializeX()` method convention for defaults that are not constants (Should).
- [x] `[DesignerIcon("Key")]` toolbox icon key (`DesignerTypeInfo.IconKey`; the simple type name
      without one), read by the generator and by the project catalog (#200).

### 17.3 Design surface (`NativeForms.Design`, #112)

- [x] `DesignScene` replays the document onto real toolkit controls through the catalog (literals,
      enums with flags and casts, colors, geometry, component references); a `Panel` stands in for the
      form's client area, Dock/Anchor are laid out live, no event is wired, hidden controls still show.
      Unknown types are labelled placeholder boxes; parentless components go to the tray.
- [x] Hit-testing (topmost, deepest component; deepest drop container) in surface coordinates.
- [x] Replay tab pages, split panels, table cells, spans and styles, lists, strip menus and grid columns
      from designer code (#238). Keep child relationships and remove collection entries on deletion.
- [x] Replay what a chart is built from (#1169): areas, axes, legends, titles, series, points and the other catalogued parts,
      held in local variables or fields, with constant values. Nothing of the project runs: a method, a data source, a loop
      or a project type is left out, the rest is drawn, and the chart says that some of it is only known at run time. The
      file does not change (`ChartReplayTests`).
- [x] Named constants of the project as values (#1192): `const` and `static readonly` fields, read from the source, on the surface
      and in the property grid with their name; read again when the file changes, kept when the same value is typed. What is no
      constant expression keeps the default without an error (`DesignConstantsTests`).
- [x] Selection with primary and secondary, Ctrl toggles, Shift adds, the form only alone; rubber band.
- [x] Choose primary, selection bounds or padded parent for alignment. Distribute centres or
      gaps on either axis and flip or rotate layout rectangles in one undo step. Distinguish the
      primary frame during multi-selection (#403, GTK verified).
- [x] Align to the full form from a nested container, swap two positions, pack a row or column
      with margins and reverse a flow panel's direction without changing its tab order (#403).
- [x] Spacing tab: a box-model diagram and on-canvas handles drag margin (outward) or padding
      (inward) as one undoable edit, Escape cancels, double-click or the side field enters an exact
      value, linked sides and 0/4/8/16/32 presets; read-only assignments are never replaced (#403).
- [x] Anchor & Dock tab: edge toggles (checkboxes or the diagram) with a parent-resize preview that
      reproduces the Anchor/Dock engine, a 3×3 dock picker (the six dock styles plus centre, fill
      width and fill height) that previews on hover and applies dock, anchor and bounds as one undo
      step; read-only assignments are never replaced (#403, GTK verified).
- [x] Dock targets while one control moves: a Top/Left/Fill/Right/Bottom compass at the container's
      centre, a frame previewing the docked bounds, release docks as one undo step, Ctrl hides them
      (#403, GTK verified).
- [x] Box model of the one selected control on the canvas: margin, border and padding bands in
      DevTools colours, anchor lines with their distances to the padded client area, docked edges;
      hidden for multi-selection and tab order, View > Box model toggles and saves it (#403).
- [ ] Sibling constraints and turning a measurement into a persistent constraint (#403).
- [x] Move by drag (one undo step, live preview), by arrows (1 px; Ctrl: next grid line; a run is one
      undo step); docked controls do not move; a selected container's children move with it; the
      container glyph drags a container.
- [x] Resize by the 8 grips and Alt+arrows; grips that would fight the dock are disabled; the form
      resizes at its right and bottom (`ClientSize`, or `Size` when the file uses that).
- [x] Shift+arrows move a full grid cell. Shift locks a move to one axis or preserves the resize
      ratio. Ctrl bypasses move snapping or resizes about the centre. Tab and Shift+Tab cycle
      the surface selection (#403).
- [x] Alt+hover shows distances from the primary selection to the hovered component (gaps, or
      edge offsets when overlapping or nested) and to its container's padded client area;
      double-clicking one moves the selection to an exact distance in one undo step, docked
      controls refused (#403).
- [x] Snap lines to sibling and container edges within 4 px, with the lines reported; optional
      snap-to-grid mode.
- [x] Toolbox drop: unique `button1`, `button2`… names, into the form, a panel (tab page, flow/table
      panel) or a group box, written as `this.panel1.Controls.Add(this.button1);`; non-visual types go to
      the tray.
- [x] Every change is a `DesignDocument` command on `DesignHistory`: byte-exact undo/redo, coalesced
      drags and nudges; refused edits (a property written by opaque code) leave the document untouched.
- [x] `DesignSurfaceView`: the thin host (live form, opaque adorner controls, tray, input routing).
- [x] Snap lines to text baselines and margin/padding spacing with distance labels; ruler guides that
      edges snap to (#203).
- [x] Independent snap targets for parent and control edges, centres, sibling dimensions, repeated
      gaps and ruler guides. Adjustable tolerance and a larger release radius to prevent flicker
      between guides (#403, GTK verified).
- [x] Equal gaps as presentation tools draw them: a moved control repeats any gap between neighbours
      of its row or column, and every neighbouring pair keeping that gap gets its distance arrow (#403).
- [x] Rulers around the surface (pointer hairline, selection span, design units at any zoom), zoom
      25–400% (Ctrl+wheel, ribbon, status bar) through the off-screen rendering path with hit-testing
      and nudging in design pixels, and scrolling (#203).
- [ ] Drops into SplitContainer panels and TableLayoutPanel cells; reparenting by drag on the surface
      (Should; the outline reparents, 17.4).
- [ ] Z-order commands (Should; needs a reorder edit in the code model).
- [ ] Cut, copy, paste and duplicate through the document serializer (Should).
- [x] Grid dots drawn on the surface, pitch configurable, hidden under 4 px on screen (#203).

### 17.4 Property grid, events and handler stubs, outline (`NativeForms.Design`, #113)

- [x] `DesignInspector` builds `PropertyGrid` rows for the selection from the catalog: the common
      properties (same name and type) of a multi-selection, mixed values shown empty, a read-only row
      for a property opaque code assigns.
- [x] Typed editors through the grid's own: bool, enum drop-down, flags flyout, `Color`, numbers, text,
      and `Point`/`Size`/`Rectangle`/`Padding` as `x, y` text; a bad value is refused with a reason.
- [x] Every edit is one `DesignHistory` command (one step for a multi-selection); a default value removes
      the assignment; reset to default removes it explicitly.
- [x] `(Name)` rename: the field, its uses in `InitializeComponent`, its `// name` banner and `Name`
      literal, and its uses inside the designed type in `MyForm.cs` (syntactic Roslyn rename that leaves
      shadowing locals, parameters and `other.name` alone); handler names stay; taken names are refused.
- [x] `DesignHistory` keeps the code-behind text with the designer file: stubs and renames undo and redo
      both files byte for byte.
- [x] Events tab: the wired handler per event, a drop-down of compatible methods
      (`void M(object, TArgs)` or `EventArgs`) plus the default name, empty to unwire.
- [x] Double-click on an event row or a component (its default event): the stub
      `private void button1_Click(object? sender, EventArgs e)` goes into the designed type's partial in
      `MyForm.cs` (before its closing brace, in the file's indentation, line ending and brace style) and
      is wired in `InitializeComponent`, in one undo step; an existing handler is wired, not duplicated;
      a taken name gets `_1`; generic types (`MyForm<T>`) and nested types are found by their header.
- [x] No partial in `MyForm.cs`: one is appended (inside the matching namespace) or the file is created,
      with the type's namespace, containing types, modifiers, type parameters and constraints.
- [x] `DesignOutline`: the component tree with the tray, and drag-reparenting into a container (not into
      itself or a descendant) through `DesignDocument.SetParent`, one undo step.
- [x] Thin hosts: `DesignInspectorView` (Properties and Events tabs of `PropertyGrid`s, double-click on
      an event row), `DesignOutlineView` (a `TreeView` synced with the selection, node drag to
      reparent), `DesignSurfaceView.ComponentDoubleClick`.
- [x] Extender rows (#590): every provider on the form adds `ToolTip on toolTip1`-style rows to the
      controls it extends, in name order, typed like other rows and shared by a multi-selection; an edit is
      one undo step through `extender.set`, the default or `Reset` removes the call (`extender.reset`);
      session save, rename, and deleting the provider or the control keep the file consistent
      (`DesignExtenderInspectorTests`).
- [ ] Modal editors for `Font`, `Image` and the collections `Items`, `Columns`, `TabPages` (Should).
- [ ] The default event from an attribute rather than a built-in preference list (Should).
- [ ] Reordering siblings in the outline (Should; needs the z-order edit of 17.3).

### 17.5 Designer app, dotnet tool, IDE launch, item template (`NativeForms.Designer`, #114)

- [x] The README shows every demo tab in order and a runnable PrintQuote form open in the
      designer, with the selected button and its event handler visible. Verified on GTK.
      Regression tests check the gallery files and the form's initial values, edit and undo.
- [x] A NativeForms application (dogfooding): menu (File Open/Save/Exit, Edit Undo/Redo/Delete),
      toolbox by category (drag onto the surface, double-click or Enter adds to the selected
      container), design surface with its component tray, property and events grid, outline, status
      line.
- [x] Toolbox and Insert tab grouped by usage, not by name: Common controls, Text input, Selectors,
      Date and time, Data and visualization, Containers and layout, Menus and navigation, Components
      (`[DesignerCategory]` on every toolkit type), the project's own controls first, another library's
      groups after; every group fits the ribbon without an alphabetical split.
- [x] Shipped as the dotnet tool `nativeforms-designer [<MyForm.cs|MyForm.Designer.cs>] [--project <path>]`;
      either half finds its partner (case-insensitively), the nearest project is found upwards; bad
      arguments are refused with a reason and the usage.
- [x] Opens, edits and saves a generic form with only a private constructor without compiling or
      instantiating it; a `UserControl` whose base is in `MyForm.cs` stays a user control (also across
      undo and redo).
- [x] Save writes only the files that changed, keeps each file's byte-order mark and line endings,
      creates `MyForm.cs` for a first handler stub, and is atomic (temporary file and one rename).
- [x] Dirty indicator in the title, cleared by a save or by undoing to the saved state; closing or
      opening another form with unsaved changes asks Save / Discard / Cancel, and a failed save keeps
      the window open.
- [x] An external edit reloads a clean document; a dirty one asks to reload or keep (once per change);
      an external edit that breaks the file is reported and the document stays.
- [x] IDE launch: Visual Studio "Open With" and External Tools (`$(ItemPath)`), a VS Code task, a Rider
      External Tool, and the `<DependentUpon>` snippet that nests `.Designer.cs` under `.cs`
      ([`designer.md`](designer.md#launching-it-from-your-ide)).
- [x] `dotnet new nativeforms-form -n MyForm` item template (`templates/nativeforms-form`) with
      `--generic T`, `--no-default-ctor` and `--namespace`; every shape compiles against the toolkit and
      opens in the designer (tested through the real `dotnet new`).
- [x] A three-way merge for an external edit while the document is dirty: a clean merge is reparsed and
      applied as one undo step; a conflict keeps the reload-or-keep question and names the conflicting
      lines.
- [x] The project's own controls in the toolbox, read with Roslyn from its sources and project references
      (no loading, no reflection), each replayed onto its nearest toolkit base, under its own category.
- [x] File > New (name, namespace, base; the item template's shape) and Save As (both files under a new
      name, the type renamed).
- [x] The item template as the NuGet template package `Hawkynt.NativeForms.Templates` (tested through the
      real `dotnet new` in a private hive).
- [x] A CI smoke run of the app on a real display: `--smoke` under Xvfb.
- [x] Icon set (#200): semantic names over pre-rendered PNGs at 16/20/24/32/48 px, embedded in the
      tool. Fluent UI System Icons (MIT, Regular) as theme-tinted template images, Fluent Emoji (MIT,
      Flat) for colour accents; DPI variants in the image lists; toolbox icons by `[DesignerIcon]` key,
      type name or nearest toolkit base, `Component` as fallback; a pinned rasterizer script; the
      licence notices in the tool package. No system emoji font for the designer's chrome.
- [x] Themes and switcher (#201): View > Theme (System, Light, Dark) switches `Application.Theme` at run
      time; the designer's own light and dark `ITheme`s take the desktop's fonts and metrics, round their
      buttons and carry the desktop's accent or a chosen one (View > Accent); a high-contrast desktop
      turns them off and the desktop's theme paints; View > Form preview (System, Light, Dark) themes only
      the design surface through `Control.ThemeOverride`, System being the desktop's theme the app will
      run in; the choices persist in the designer's `settings.json`.
- [x] Theme editor and per-theme form preview (#275): a switcher above the surface with System, Light,
      Dark, High contrast and the project's `*.nftheme` themes; theme documents with a `PropertyGrid` of
      the entries by area (colour pickers; a value equal to the base's is no override), a WCAG contrast
      check of the text/background pairs (below 4.5:1 marks both rows and a warning bar), a sample board
      of every toolbox control in the theme, Import from system and Save; edits repaint the board and a
      form previewed in the theme live; File > Open opens a theme; closing a changed one asks.
- [x] `Panel` with `AutoScroll` places its child peers again when it is resized, so children realized
      while the panel was still 0×0 show up (#275).
- [x] Tab order (#267): Layout > Tab order: Automatic numbers `TabIndex` in reading order (rows by
      vertical overlap, right to left on a right-to-left container, containers as units with their own
      order), After selection keeps the order up to the selected control, and Set by clicking shows
      nested-number badges (`2.1`) and puts each clicked control next, the whole session one undo step,
      Esc ending it.
- [x] Rule `NFD1002`: two controls with one access key, with a fix that moves the later one to a free
      letter; rules can ask to be re-checked on any change in the form (`WatchesForm`) (#267).
- [x] Vision simulation (#273): View > Vision simulation renders the form off-screen in its preview theme
      and shows it beside itself as seen with protanopia, deuteranopia (Viénot 1999), protanomaly,
      deuteranomaly (Machado 2009, by severity), tritanopia, tritanomaly (Brettel 1997), achromatopsia,
      low acuity (blur) or reduced contrast, in linear sRGB; a severity slider, side by side, PNG export;
      `form.render` takes `vision` and `severity`.
- [x] User controls (#261): `UserControl` in the toolkit (a `Panel` with `ClientSize`); File > New and the
      item template (`--base UserControl`) create one; the project's user controls with a `.Designer.cs`
      in the toolbox group Project (`ProjectCatalog.Read` returns their files); on other forms their
      `InitializeComponent` is replayed inside them (recursively, 8 levels, a placeholder for one that
      contains itself), they are one component, drop at their designed size, keep their own properties
      and events in the grid, and show their new design when their file changes on disk.
- [x] `UserControl.Load`/`OnLoad` (#472): raised once, when the user control first gets its handle
      (`UserControlTests`); no new `Control` field (the event lives in the sparse store).
- [x] Visual inheritance (#472): a form or user control deriving from another designed class of the project
      opens with the base's controls laid out first (`DesignInheritance.FindBase`, 8 levels,
      `DesignDocument.BaseDesign`, `DesignScene` layers); the base's `protected`/`internal`/`public` controls
      can be moved and edited and the edit is written to the derived `.Designer.cs` only; `private` ones are
      locked (no property, event, move or drop); none can be deleted, renamed or reparented; undo and redo
      keep the base (`DesignInheritanceTests`, `DesignerInheritanceTests`).
- [x] Shell from the toolkit's own controls (#202): a `Ribbon` (Home: Edit, Align, Size; Insert: the
      toolbox categories as button groups of at most 15; Layout: snap mode, Tab order, Dock; Code: default handler;
      View: panes, Reset layout, theme, accent, form preview, vision simulation; Tools: serve over MCP, copy the MCP token;
      a contextual tab named after the selected
      control's type), the Quick Access Toolbar (Save, Undo, Redo) and a `Backstage` (New, Open, Save,
      Save As, Recent with pins, Settings, About, Exit). Every command is one `ShellCommand` that the
      ribbon, the hamburger menu and the backstage show, with its state, icon and shortcut in each.
- [x] `DockPanel` panes: Toolbox left, Outline over Properties right, Errors (the rule findings) bottom,
      the design surface in the document well; closing a pane hides it and its View command brings it
      back; the layout is saved with the settings and restored on start; Reset layout.
- [x] Narrow windows: below 640 px the ribbon minimizes and a hamburger button on the Quick Access
      Toolbar opens a menu of every command; a wide window gets the ribbon back as it was.
- [x] Status bar: status, the selection's name and bounds, the findings count. Shortcuts: Ctrl+N, Ctrl+O,
      Ctrl+S, Ctrl+Shift+S, F4 (properties), Ctrl+Alt+X (toolbox), Alt+F (backstage); every tooltip
      shows its command's shortcut.
- [x] Code view (#204): F7 shows `MyForm.cs`, Shift+F7 the design, and a Design|Code switch heads every
      document; `MyForm.Designer.cs` opens read-only under a warning bar whose action allows editing. The
      code documents are `CodeTextBox` tabs (line numbers, C# colouring) whose edits go into the form's
      `DesignHistory` (a typing run is one step), so undo in either view walks both files in order; a
      `.Designer.cs` edit that does not parse keeps the last good design, shows an error bar and an
      Errors row, and blocks saving until fixed. Tabs show a `*` while unsaved, close (middle-click too)
      and reopen with Ctrl+Shift+T; the status bar shows the active file's encoding and line break,
      which a save keeps; `ShowCode(file, start, length)` opens and selects; a new or double-clicked
      handler opens with the caret in its body; `CodeDocumentOpened` lets language services attach.
- [x] Handled Ctrl/Alt chords do not type their character into an owner-drawn editor on GTK (#204).
- [ ] Caret position in the status bar; resource files as documents; Order (z-order commands need a
      reorder edit in the code model); clipboard commands; import a WinForms project and resources on the
      Tools tab; Bindings, Find results and Graphs panes; anchor editing on the Layout tab; the language
      services (#205–#218) attached to the code view.

### 17.6 Code view language services (`NativeForms.Design/CodeIntel`, epic #282)

Roslyn on the tool side only. Its MEF host composes its services by reflection inside the designer; the
no-reflection rule (§2) covers Core, backends and apps, which never reference `NativeForms.Design`.

- [x] `DesignWorkspace` (#205): the designed project loaded with MSBuild (`MSBuildLocator`, Roslyn's
      out-of-process build host), so package references, analyzers and source generators (the toolkit's
      own) are the compiler's; only the project and the projects it references are loaded.
- [x] Ad-hoc fallback without an SDK or when MSBuild fails: the folder's sources, platform and restored
      package reference assemblies and package analyzers, the toolkit; `Status` explains the reduced
      accuracy.
- [x] Open documents pushed as unsaved text on every edit (versioned; new files are added, `Revert`
      drops the edit), never written to disk; a debounced, cancellable background compilation raises
      `Changed`; consumers take `DesignSnapshot`s (document, text, semantic model).
- [x] A 200-file project loads and compiles under 5 s on the CI runners (fixture projects in
      `NativeForms.Design.Tests`).
- [x] C# highlighting (#206): a lexical pass from Roslyn's lexer per line (`CSharpLexicalTokenizer`, state =
      open comment, verbatim or raw string) for immediate colours, and the semantic pass from Roslyn's
      `Classifier` for the visible region through `CodeTextBox.SemanticRangesSource`; `DesignCodeServices`
      wires an editor to the workspace.
- [x] `CSharpColorScheme`: a colour per Roslyn classification, light and dark palettes picked by the
      background, family fallbacks, user overrides.
- [x] IntelliSense completion (#207) from Roslyn's `CompletionService`: Ctrl+Space, word starts and
      trigger characters (`.`, space after `new`/`override`, …); kind glyph, signature, XML docs;
      prefix/camel-hump ranking with Roslyn's best match first; commit characters; `override`/`partial`
      members and unimported types; the item's `CompletionChange` (usings, signatures, caret) applied as
      one undo step.
- [x] `CodeTextBox` completion: `CodeCompletionItem.CommitCharacters` and `GetChange` (edits outside the
      word, one undo step, fallback to `InsertText`), lists of up to 400 items scrolling 8 rows at a time.
- [x] Organize usings (#218): unnecessary usings removed (CS8019, the IDE0005 fix's diagnostic, with
      documentation comments parsed), the rest sorted by `Formatter.OrganizeImportsAsync`, System first.
- [x] Format document and selection with Roslyn's `Formatter`, honouring the project's `.editorconfig`
      (MSBuild's, or the folder chain in the ad-hoc workspace); format on `;`/`}` and on paste as options.
- [x] The designer's handler stubs and new code-behind files follow the `.editorconfig` brace style,
      indentation and line ending (`CodeStyle`, `DesignerCommands.CodeStyle`).
- [x] Parameter info (#208) on Roslyn's public semantic model: calls, constructors (also target-typed),
      constructor initializers, indexers, attributes, generic type arguments; overloads filtered by the
      argument position, the best fit chosen by argument types, the current parameter by position or name;
      XML summaries per overload and parameter.
- [x] Quick info on hover (#209) from Roslyn's `QuickInfoService`: the classified signature in the
      highlighting's colours, then documentation, returns, exceptions, type parameters and nullability.
- [x] Live diagnostics (#210) check both unsaved partials in the background. The Errors grid filters
      compiler, analyzer and designer findings by severity and document. Enter and double-click
      select the code span or component. Gutter icons and squiggles show messages on hover.
- [x] Rename symbol (#212): F2 / Ctrl+R, R starts an inline rename over the file's occurrences (linked edit);
      clashes outlined while typing; Roslyn's `Renamer` across the project, refused on a clash or new compiler
      errors; options for comments, strings and overloads; file renames offered for a type.
- [x] Apply an inline rename across affected project files in one reversible step (#360). Keep
      open tabs, partial forms, resource paths and explicit project items in sync. Refuse occupied
      targets and external edits before writing or undoing (`DesignerCodeViewTests`).
- [x] Designer sync: a component's field renamed in code renames the component in the design document
      (`DesignComponentRenamer.Apply`, one undo step for both files); the `(Name)` row renames semantically
      through `DesignerCommands.Renamer`, the syntactic rename staying the fallback.
- [ ] Static symbols drawn bold (Could; `CodeToken` carries a colour only, a font style needs the editor's
      paint path to take one).

### 17.7 Command layer (`NativeForms.Design`, #243)

- [x] `DesignerCommands` registry: each command has a dotted name, a title, a description, hand-written
      JSON schemas for its arguments and result (`DesignerSchema`, no reflection), and a planner;
      `Describe()` lists them for tool hosts; `Register` adds more.
- [x] Schema validation before anything runs; a failure names the field (`moves[1].x`) in
      `DesignerCommandException` and changes nothing.
- [x] `Preview` dry-runs on a copy of the document and returns a unified diff per file it would touch;
      `Execute` is one `DesignHistory` step (merge keys fold nudges), with a result object and `Executed`.
- [x] Built-ins for the existing operations: `component.add/remove/move/resize/reparent/rename`,
      `property.set/reset`, `event.wire`, `handler.create`, `code.relocate`, `history.undo/redo`.
- [x] The surface, the inspector, the outline, save / save as and undo/redo run through the commands;
      every existing designer test passes unchanged.
- [x] `form.render`: the scene to PNG through an off-screen bitmap (`OwnerDrawnControl.DrawTo` per
      control), headless through the managed `SoftwareBitmapSurface`. Background documents render
      the same controls as the foreground, including in the vision simulation (#369).
- [x] `DesignSession`: the windowless host (history, surface, inspector, outline, commands).
- [ ] The commands of later features (bindings, resources, refactorings, import, graphs, sketch)
      register as they land.

### 17.8 Rule engine (`NativeForms.Design`, #268)

- [x] `DesignRule` (id, title, category, default severity, `Check(component, context)` → findings with
      component, property, message and fixes as commands of 17.7); `DesignRuleEngine` with `Findings`,
      `FindingsChanged` and `ApplyFix` (one undo step).
- [x] Incremental: after each history change only the changed components re-check, and only with the
      rules interested in the changed properties (`Properties`); `WatchesRelatives` adds the parent and
      children; tested with a check counter.
- [x] Severities per project from `.editorconfig` (`nativeforms_designer.rule.<id>.severity =
      none|suggestion|warning|error|default`), read upwards to `root = true`, with EditorConfig globs.
- [x] Built-in rules NFD1001 (image-only control without an accessible name), NFD2001 (control outside
      its container), NFD2002 (zero width or height), NFD3001 (timer faster than the screen); ids in
      `docs/designer-rules.md`.
- [x] Findings as badges on the surface (`DesignSurface.Badges`), a count in the status bar and a Rules
      menu with Select and the fixes; `DesignSession.Rules` for windowless hosts.
- [x] Findings in the Errors pane with the shell redesign (#202): severity, rule, component, message;
      activating a row selects the component.

### 17.9 Resources and localization (`NativeForms.Design`, epic #179)

- [x] `ResxDocument`: data and metadata rows (name, value, comment, `type`, `mimetype`, `xml:space`),
      `ResXFileRef` links, assembly aliases, headers and the schema; unedited files write back byte for
      byte, an edit rewrites only its own row (order, whitespace, line endings and BOM kept) (#226).
- [x] Value kinds without loading a type: string, primitive, typed converter text (`System.Drawing`),
      byte array (images, icons, files), file link, and serialized objects kept verbatim and read-only
      (never deserialized, no `BinaryFormatter`) (#226).
- [x] `ResxCultureSet`: `Strings.resx`, `Strings.de.resx`, `Strings.fr-CA.resx` grouped by base name;
      the SDK builds `de/<App>.resources.dll` from a culture file (build test) (#226).
- [x] Round trip of 22 real-world `.resx` files from dotnet/winforms (MIT), LF and CRLF (#226).
- [x] Typed accessors generated from `.resx` `AdditionalFiles` (`ResxAccessorGenerator`): a property per
      string, `ReadOnlySpan<byte>` per byte array, `Images` decoded through `ImageDecoder`, `Keys`
      constants, `GetString(key)` and a `ResourceManager` over the same tables (#608); culture values
      compiled in, no reflection and no manifest resource lookup;
      a renamed key makes stale uses compile errors (#227).
- [x] `Application.UICulture` (a culture name, works under `InvariantGlobalization`),
      `UICultureChanged` and `UICultureFallbacks`; accessors switch language at run time (#227).
- [x] NativeAOT publish of the demo with a generated accessor (its window title) has no IL2xxx/IL3xxx
      warnings (#227).
- [x] `ResourceTable`: every culture of a base name as one table: missing, untranslated and translated
      cells, filters (missing in any or one culture, changed since save, type), search over keys, values
      and comments (regex optional), grouping by prefix, % translated per culture, add, remove, duplicate
      and rename keys and cultures; undo and redo as byte snapshots (an undone edit saves byte-identical);
      the save writes only changed files, and a new culture file holds only its edited entries (#228).
- [x] The resource editor (`nativeforms-designer resx <file>`, or a `.resx` opened in the designer):
      `DataGridView` with a frozen key column, severity colours and icons, a multi-line edit window,
      `CulturePicker` with flags to add languages, filter and search toolbar, statistics strip (#228).
- [x] `DataGridViewColumn.WrapText`: word-wrapped text cells in tall rows (#228).
- [x] Translation exchange (`ResourceExchange`): CSV (RFC 4180, UTF-8 BOM, a column per culture) and
      XLIFF 1.2 and 2.0 (a file per target culture, states, notes from comments) export and import; the
      import's diff preview lists added, changed and unknown keys, unknown keys are added only when chosen,
      and the import is one undo step (#233).
- [x] `ITranslationSuggestionProvider` (batch, async, source and target culture, glossary), chosen by name
      from an explicit `TranslationSuggestionProviders` list in the designer settings, off by default and
      never called unless asked; suggestions are one undo step marked for review until accepted; the
      `pseudo` provider pseudo-localizes (`Save` → `[Šåvé !!!]`) (#234).
- [x] Typed resources (`ResourceValues`): a Type column, thumbnails and a gallery for images and icons, a
      details pane with typed editors (numbers, Booleans, colours, checked as the reader reads them),
      file size, image size and every icon size; files added by drop or menu, linked as `ResXFileRef` or
      embedded, as one undo step; a per-language replace, export, and relink of a missing file (#229).
- [x] Localizable forms (#231): neutral values stay literals in `InitializeComponent`, each culture's go to
      `MyForm.<culture>.resx` under WinForms' names (`button1.Text`, `$this.Text`); `DesignLocalization`
      reads and writes both sides, folds neutral `.resx` values into code, and keeps culture files when
      Localizable goes off; the form's Localizable row in the inspector; the save brings the `.resx` in line.
- [x] `FormResourceGenerator`: a reflection-free `ApplyCultureResources` with typed assignments per culture
      (strings, numbers, enums and flags, `Point`/`Size`/`Rectangle`, `Padding`, `Font`, `Color`), checked
      against the form's members at compile time (NFG023, NFG024); neutral values recorded on the first
      call, so a switch at run time (`UICultureChanged`) restores them; the demo's About box is one, so the
      AOT publish covers it (#231).
- [x] Edit existing form translations (#232) from the ribbon and status bar. Keep neutral code separate,
      show inherited values and warn about clipped captions. Match RTL selection, dragging, zoom and
      native preview positions on GTK. Save As carries the form's resource files with it.
- [ ] Check the translated preview, selection and clipping badges on Windows and macOS (#232).
- [ ] Localized images on forms (`Image`, `BackgroundImage`, `Icon` rows); they are reported as NFG024.
- [x] Key rename as a refactoring (`ResourceKeyRefactoring`): every culture file, every accessor use and
      every lookup by name across the project (Roslyn), refused for an existing key, an accessor clash or
      new compile errors, one undo step over the `.resx` and code files; also started from the code view
      on an accessor member (#230).
- [x] Find usages of a key (Shift+F12) and a Uses column with each key's count; the ad-hoc workspace
      reads the project's `AdditionalFiles` (#230).
- [ ] The resource editor docked in the designer's document well, with the shell redesign (#202).

### 17.10 Assistant (`NativeForms.Design/Assist`, epic #180)

- [x] Provider-neutral chat (#244): `IChatProvider` lists models and streams a reply to a conversation
      (system prompt, stable context, messages with text, image, tool-call, tool-result and reasoning parts,
      tool definitions with JSON schemas, volatile context last) as text, reasoning and tool-call deltas,
      then one `ChatCompleted` with the stop reason (end turn, tool use, max tokens, refusal, error) and
      usage.
- [x] `AssistantToolLoop`: tool calls run only through the command layer (`DesignerCommandTools`, one tool per
      command); inputs are parsed as JSON and validated against the command's schema before anything runs, a
      failure goes back to the model as an error result; `IAssistantApproval` decides per call; all steps of a
      turn share a merge key, so one undo reverts the turn; `max_tokens`, refusals and errors run no pending
      call and tell the user why.
- [x] `FakeChatProvider` and `RecordedChatProvider` (JSON transcripts) so CI runs every assistant test without
      keys or network; a DNS and socket telemetry guard fails the assistant test during which a host was
      looked up or a non-loopback connection opened.
- [x] Providers are plugins: `IChatProviderFactory` per kind in an explicit `ChatProviderCatalog`, no assembly
      scanning and no reflection; nothing is sent until the user starts a request.
- [x] Anthropic provider (#247): official Anthropic C# SDK, default `claude-opus-5-5`, streaming, adaptive
      thinking with signed blocks echoed back, eager tool-input streaming, cache breakpoint after the stable
      prefix, custom base URL, headers and model list, no ambient credentials, errors in plain words;
      tested against hand-written SSE fixtures.
- [x] OpenAI-compatible provider (#248): official OpenAI .NET SDK, Chat Completions and Responses API
      (stateless, encrypted reasoning echoed back), streaming, function tools with JSON schemas, image inputs,
      models from `GET /models`, custom base URL, organization and headers, no key means no `Authorization`
      header; tested against hand-written SSE fixtures for both APIs.
- [x] API keys only in the OS secret store (#245): `ISecretStore` with `WindowsCredentialStore`
      (Credential Manager, `CredWriteW`/`CredReadW`, DPAPI by the OS), `MacKeychainStore` (Keychain,
      `SecItemAdd`/`SecItemCopyMatching`) and `LibSecretStore` (Secret Service, `secret_password_storev_sync`);
      `[LibraryImport]` only; no plain-text fallback.
- [x] Settings refer to a key by an opaque id (`SecretIds`, `ApiKeyVault`); the key never reaches the
      settings file.
- [x] No Secret Service on Linux: saving fails with a message naming what to start, and nothing is written
      to disk (tested on a private D-Bus session bus; the round trip with GNOME Keyring on the same bus).
- [x] Redaction: `SecretRedactor` masks every saved or read key and key-shaped tokens (`sk-…`,
      `Authorization: Bearer …`, `x-api-key: …`); the designer's console output goes through
      `RedactingTextWriter`.
- [x] Approval gate (#249): `AssistantApprovalGate` previews each automated change and asks through
      `AssistantApprovalView` (per-file unified diff, Apply / Skip / Apply all); modes ask for every change,
      ask for code changes only, apply automatically; read-only commands never ask; Skip tells the model the
      user declined; applied changes stay one undo step per turn.
- [x] Activity log with origin (`DesignerCommandOrigin`: user, assistant, `MCP: <client>`) for every
      executed or declined command.
- [x] MCP server (#250): `DesignerMcpServer` on the official MCP C# SDK; one tool per designer command with the
      command's schema (tools follow the command registry), schema errors as tool errors, every change an undo
      step; resources for the project, the document (JSON and `.Designer.cs`), the code-behind, diagnostics, the
      commands and the form's resource tables.
- [x] `nativeforms-designer mcp [--stdio | --http <port>] <form> [--project <path>]`: headless, saves each change;
      HTTP on `127.0.0.1` only, with a per-session bearer token and `Host`/`Origin` checks.
- [x] Tools > Serve over MCP: the open form over HTTP, commands on the UI thread, changes through the approval
      gate and its window, origin `MCP: <client>` in the activity log.

### 17.11 Data bindings in the code model (`NativeForms.Design`, #220)

- [x] `DesignBinding`: one `Bind` statement in `InitializeComponent` against a code-behind member (owner
      decision on #177), with mode, `nameof` type, change event, converter, convert-back, `defaultValue`
      and `nullReplacement`; read and written in the toolkit's lambda form.
- [x] `AddBinding`/`SetBinding`/`RemoveBinding` and the commands `binding.add/edit/remove` as undo steps
      with byte-exact undo; an add writes exactly one statement (and the using it needs), a removal only
      its lines; unknown `Bind` shapes are kept verbatim and read-only (`UnmodeledBindings`).
- [x] `DesignBindingSources`: the code-behind's notifying members and their properties from Roslyn.

### 17.12 Responsive breakpoints in the code model (`NativeForms.Design`, #265)

- [x] `DesignBreakpoint` and `DesignBreakpointOverride`: `Breakpoints.Add(new Breakpoint(...))` and the
      reflection-free `AddBreakpointOverride` table read and written in `InitializeComponent`; unedited files
      stay byte-identical, other shapes are kept verbatim and read-only.
- [x] Commands `breakpoint.add/edit/remove/activate`; while a breakpoint is active `property.set` writes an
      override and the base value stays, `property.reset` removes the override; every edit is an undo step.
- [ ] The surface previewing the active breakpoint's overrides, with the shell redesign (#202).

### 17.13 WinForms import (`NativeForms.Design/Import`, epic #178)

- [x] Mapping table (#235): `WinFormsMapping` types (or none, with the fallback), properties, events and
      methods (same, rename, value or handler conversion, drop with reason, unsupported with fallback), enums
      member by member; versioned; base-type entries pass members on.
- [x] Both sides checked by tests: NativeForms targets against the toolkit catalog and assembly, WinForms
      sources against `Microsoft.WindowsDesktop.App.Ref` (metadata only); every public WinForms component
      class has an entry.
- [x] Getter-only members (#449): a member WinForms only reads (`DataGridView.SelectedRows`) maps onto a toolkit
      getter without a catalog entry, and so does one only code sets (`CurrentCell`, hidden from the designer); a
      member WinForms sets needs a toolkit setter (`WinFormsMappingTests.Given_AGetterOnlyMember…`,
      `…Given_AMemberOnlyCodeSets…`, `…Given_ASettableMemberOntoAGetterOnlyOne…`).
- [x] Grid column types (#449): `DataGridViewColumn` and the text box, check box, combo box, button, image and link
      columns have entries onto the toolkit `DataGridViewColumn`, describing the rewriter's unbound column of the
      matching `Kind`; header, size, sort, style, frozen and `ValueType` members carry over, and so do the combo
      box's `DataSource`/`DisplayMember`/`ValueMember`/`Items` (`WinFormsMappingTests.Given_AGridColumnType…`,
      `…Given_AComboBoxColumn…`).
- [x] Grid column `DataPropertyName` (#449): over a known item type (a typed `BindingSource` or list, a `DataTable` row
      by column name) it becomes the column's compiled `ValueSelector`, with `TextSetter` or `ValueSetter` and
      `ValueType` for edits; otherwise it stays, resolved through the items' `[Bindable]` lookup, and is reported
      with the reason (`BoundColumnImportTests`).
- [x] Grid combo box column choices (#449): `DisplayMember`/`ValueMember` over a known choice type (the column's typed
      `BindingSource` or list, a `DataTable` by column name) become the compiled `ItemDisplaySelector` and
      `ItemValueSelector`, one standing in for the other as in WinForms; otherwise they stay, resolved through the
      choices' `[Bindable]` lookup, and are reported; `DataSource`, `Items`, `Sorted`, `MaxDropDownItems`, `DropDownWidth` and
      `DisplayStyle`/`DisplayStyleForCurrentCellOnly` carry over, and so do `AutoComplete` and the text column's
      `MaxInputLength` (#715) (`BoundColumnImportTests`, `WinFormsMappingTests.Given_AComboBoxColumn…`).
- [x] Grid image column (#715): a designer `DataGridViewImageColumn` becomes an `Image` column; `Image` (and `Icon`, as an
      image) converts through the resource images, `ImageLayout` and `Description` carry over, `ValuesAreIcons` drops
      (`WinFormsConversionTests.Given_ADesignerImageColumn…`, `WinFormsMappingTests.Given_AnImageColumn…`).
- [x] Grid cell and row settings (#715): `DataGridViewCell.Style` (a member assignment becomes a `with` copy), `Tag`,
      `ContextMenuStrip`, `ErrorText`, `ToolTipText`, `ReadOnly`, a row's `ContextMenuStrip` and their change events
      carry over; `CellStyleContentChanged` drops, as styles are values and never change in place
      (`WinFormsCellStyleImportTests`, `WinFormsMappingTests.Given_ACellsAndARowsOwnSettings…`).
- [x] Grid style changes land (#715): a member set through a cell's, row's, column's or the grid's style
      (`DefaultCellStyle`, `AlternatingRowsDefaultCellStyle`, `RowsDefaultCellStyle`, the header styles), through a
      cell or row local, a loop over `Rows` (the new row keeps its settings until it becomes a row) or a formatting
      handler's `e.CellStyle` compiles and takes effect; a style local read from one of them writes its copy back, and
      one that cannot be written back is reported (`WinFormsCellStyleMutationTests`).
- [x] Grid style references keep WinForms' sharing (#715): one style local given to several columns or cells and
      changed afterwards writes the change back to each; `ApplyStyle` becomes `a = b.InheritFrom(a)`, written back the
      same way; `Clone()` and `new DataGridViewCellStyle(other)` become value copies; a style parameter the method
      changes, a style field given to or read from a property, and a local given to a target out of reach are reported,
      never left changing a copy (`WinFormsCellStyleMutationTests`).
- [x] Grid cell style `DataSourceNullValue` (#715) carries over, in the designer's style initializers and on the canvas
      (`WinFormsCellStyleImportTests`).
- [x] Grid editing controls (#715): `DataGridViewTextBoxEditingControl`, `DataGridViewComboBoxEditingControl` and their
      editing members carry over, and so does an `EditingControlShowing` handler that looks for either
      (`WinFormsCellStyleImportTests`, `WinFormsMappingTests.Given_TheGridsTextBoxEditingControl…`,
      `…Given_TheGridsComboBoxEditingControl…`).
- [x] Grid header cells (#715): `DataGridViewColumn.HeaderCell`, `DataGridViewRow.HeaderCell`, their header cell types and
      `ColumnHeaderCellChanged`/`RowHeaderCellChanged` carry over (a `HeaderCell.Style` member assignment becomes a `with`
      copy); `CellTemplate` drops, as the column's `Kind` stands for it (`WinFormsCellStyleImportTests`,
      `WinFormsMappingTests.Given_AColumnsAndARowsHeaderCell…`).
- [x] Grid row heights and dirty state (#715): a row's `MinimumHeight`, `RowMinimumHeightChanged`, the virtual and bound
      grids' `RowHeightInfoNeeded`/`RowHeightInfoPushed` and `RowDirtyStateNeeded` carry over
      (`WinFormsMappingTests.Given_AGridsColumnAndRowChangedEvents…`, `…Given_ACellsAndARowsOwnSettings…`).
- [x] Grid `AutoGenerateColumns` (#449): a grid bound to a project class marks it `[Bindable]` and makes its columns
      with `GenerateColumnsFor<T>`; a bound designer column keeps its `DataPropertyName`, so no field gets a second column;
      an item type the importer cannot follow is reported (`BoundColumnImportTests`).
- [x] `docs/winforms-import.md` generated from the table (mapped, partial, unsupported per type, with
      properties and events, and the missing types); a test fails when it is stale.
- [x] Follow-up issues for the NativeForms controls the table lists as missing (#347 to #354).
- [x] Members the toolkit already has are mapped (`Control.HelpRequested`, the `ToolStripControlHost` focus and
      key events, `DataGridView.AutoSizeRowsMode`, `MaskedTextBox.SelectedText`/`TextAlign`), and a test names
      every *not mapped yet* member whose toolkit counterpart exists with the same name and type (#467).
- [x] Coverage ratchet (#467): `WinFormsCoverage.baseline` holds the summary counts and every type and member
      that is not fully mapped; a test fails on a regressed row and names it, and asks for the baseline to be
      rewritten (`NATIVEFORMS_REGENERATE_DOCS=1`, which never writes a regression) when coverage improves.
- [x] Runtime API coverage (#435): `docs/winforms-api-coverage.md`, generated from the reference pack, lists every
      public and protected member of `System.Windows.Forms` and of the `System.Drawing` types WinForms code uses as
      mapped, rewritten, out of scope (with the reason) or missing, weighted by its call sites in the import corpus
      (the `api` rows of the corpus baselines) and ranked so the most used missing ones come first; every missing
      member belongs to a group with the issue that closes it (#761 to #771, #715, #716, #544, #269; `ToolStripContainer` and its panels with #349, which builds them, and so do the renderer's and
      `ToolStripManager`'s panel members, routed per member).
      `WinFormsApiCoverage.baseline` ratchets the statuses like `WinFormsCoverage.baseline`
      (`WinFormsMappingTests.ApiCoverage`).
    - [x] A strip, drop-down or item member WinForms re-declares only to hide it from code
          (`[EditorBrowsable(Never)]` over an inherited one: `ToolStripDropDown.GripStyle`, `TabIndex`, `Location`,
          `ToolStrip.AutoScrollPosition`, …) is out of scope with that reason, not a member to build (#761)
    - [x] Strip members of parts NativeForms does not have are out of scope with their reason (#761): the
          drop-down's popup-window members (`Opacity`, `Region`, `TopMost`, `TopLevel`, `AllowTransparency`, its
          `KeyDown`/`KeyPress`/`KeyUp`, `Enter`/`Leave` and other `Control` events; the menu engine owns the popup),
          `ToolStrip.SetItemParent` (an item's parent is the strip whose `Items` hold it) and
          `ToolStripProgressBar.ProgressBar` (the item paints its own gauge); `ToolStrip.LayoutSettings`,
          `CreateLayoutSettings` and `ToolStripItemTextRenderEventArgs.TextFormat` came with `LayoutSettings` and
          `TextFormatFlags` (#770), `ToolStripTextBox`'s character-position queries and its
          `AutoCompleteCustomSource` setter with text editing (#766)
- [x] Compatibility package `Hawkynt.NativeForms.WinForms` (`NativeForms.WinForms`, #512): WinForms members the
      toolkit does not carry, as C# 14 extension members on toolkit types (first: `Control.UseWaitCursor`, with
      its state in `AttachedProperty<T>`); packed with the other packages, `IsAotCompatible` with warnings as
      errors, and a NativeAOT publish of a probe using it is warning-free; behaviour checked headless
      (`WinFormsCompatTests`).
- [x] GDI+ painting in the compatibility package (#470, `Hawkynt.NativeForms.WinForms.Drawing`): a `Graphics`
      over `IGraphics` (shapes, lines, polygons, arcs, pies, Bezier and cardinal curves, paths, text with
      `StringFormat` alignment (right to left too, #755), wrapping and ellipsis, images including a source part and the pictures of the resources, #755, `Clear`), GDI+'s world
      transform (translate, scale, rotate, letters squeezed by a scale of one axis, `Matrix`, both `MatrixOrder`s; rotated shapes become polygons),
      a rectangular clip balanced on the surface's clip stack, `Save`/`Restore`, and the quality settings kept;
      `Pen`, `SolidBrush`, `LinearGradientBrush` (through `FillGradient`), shared `Brushes`/`Pens`, theme-backed
      `SystemColors`/`SystemBrushes`/`SystemPens`, `GraphicsPath` (figures with holes through
      `IGraphics.FillPath`), `Region`, `TextRenderer` (`TextFormatFlags` to alignment, word break, ellipsis,
      hotkey prefix) and `ControlPaint` (WinForms' HLS shades, borders, 3-D borders, focus rectangle, button,
      check box and radio button faces through the platform's theme parts). A warm repaint allocates nothing
      (`WinFormsDrawingCompatTests`).
  - [x] **Visual styles** (#763, `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles`): WinForms' whole
        `VisualStyleElement` catalogue (its uxtheme class names and part and state numbers, every nested class,
        converted from dotnet/winforms) and `CreateElement`; `VisualStyleRenderer` draws an element of the common
        control classes (button, edit, combo box, scroll bar, spin, header, tree, progress, track bar, tab) as its
        `ThemePart` through `ThemeParts.Draw`, and window captions and frames, task-dialog panels, bars and menus
        from the theme's colours; text (a task dialog's main instruction larger, in the accent), text extents and
        metrics, fonts, colours, part sizes, content margins, edges and hit tests come from the theme;
        `VisualStyleInformation` and every `VisualStyles` enum. The importer maps the namespace and the nested
        element classes onto the package (`GdiPlusTypeMap.Nested`); `Handle`, the uxtheme handle, keeps its method
        under `#if WINFORMS_ORIGINAL`. Drawing an element again allocates nothing
        (`WinFormsVisualStyleRendererTests`, `WinFormsDrawingConversionTests`).
  - [x] `ControlPaint`'s remaining painters (#770): `DrawImageDisabled` through WinForms' grey-and-lighten
        `ColorMatrix`; `DrawComboButton`, `DrawScrollButton` and `DrawMixedCheckBox` from the platform's theme parts,
        else a button face with an arrow or a greyed tick; `DrawCaptionButton` and `DrawMenuGlyph` (new
        `CaptionButton`, `MenuGlyph`, `ScrollButton`) drawn in lines; the designer adornments `DrawGrabHandle`,
        `DrawContainerGrabHandle`, `DrawLockedFrame`, `DrawGrid`, `DrawSelectionFrame` converted from WinForms' MIT
        source; `DrawVisualStyleBorder`, `ContrastControlDark`. Out of scope: `CreateHBitmap*` (Win32 handles) and the
        reversible screen drawing, which Wayland and macOS do not allow (`ControlPaintWinFormsTests`).
  - [x] **Control renderers** (#763, `Hawkynt.NativeForms.WinForms.Drawing`): `ButtonRenderer`,
        `CheckBoxRenderer`, `RadioButtonRenderer`, `GroupBoxRenderer` (the frame broken by the caption),
        `TextBoxRenderer`, `ComboBoxRenderer`, `ProgressBarRenderer`, `ScrollBarRenderer`, `TabRenderer` and
        `TrackBarRenderer` (evenly spread tick edges) draw each WinForms part as its `ThemePart`, with caption,
        image and focus cue in the theme's colours, glyph and thumb sizes from the theme, and their state enums
        (`PushButtonState` … `TrackBarThumbState`). The importer maps every member; painting a part allocates
        nothing (`WinFormsControlRendererTests`, `WinFormsDrawingConversionTests`).
- [x] Text and images drawn through a transform (#572): `IGraphics.DrawText(…, TextTrimming, Matrix3x2)` and
      `IGraphics.DrawImage(IImage, Rectangle, ImageScaling, Matrix3x2)` lay the text or image out in its box and map
      it to the surface through the matrix, so rotated or sheared text and pictures turn with it. GDI draws text in
      `GM_ADVANCED` under `SetWorldTransform` and images through GDI+ with a world transform, Cairo and Core
      Graphics concatenate the matrix; the default members offset a translation, place an axis-aligned image in its
      mapped box, fill a turned one as a clamped `PixelPattern` and draw turned text upright in the mapped box. The
      mirroring, lite and zoom wrappers compose their own transform, and the compatibility package's `DrawString`
      and `DrawImage` hand it the world transform when it rotates or shears (`TransformedDrawTests`,
      `NativeTransformedDrawTests`).
- [x] Path clips (#572): `IGraphics.PushClip(ReadOnlySpan<Point>, ReadOnlySpan<int>, FillMode)` clips to closed
      figures under the even-odd or winding rule on the same stack as `PushClip(Rectangle)`: a GDI polygon region
      (`CreatePolyPolygonRgn`, `ExtSelectClipRgn`) on Win32, `cairo_clip` on GTK, `CGContextEOClip`/`CGContextClip`
      on Cocoa; the default clips to the path's box, the wrappers forward it mapped, and the headless recorder logs
      it as `clippath` (`WinFormsClipAndMeasureTests`, `NativePathClipTests`).
- [x] `ExcludeClip`, `Graphics.FromImage` and `MeasureCharacterRanges` in the compatibility package (#572): the clip
      is a rectangle less disjoint cut-out rectangles (`ExcludeClip`, `CombineMode.Exclude`; intersect, union,
      translate, `Save`/`Restore` and `IsVisible` follow them), pushed as one even-odd path clip, allocation-free on
      a warm repaint; `Graphics.FromImage` draws on an `IBitmapSurface`, and the importer turns `new Bitmap(width,
      height)` in drawing code into the package's opaque `Bitmaps.Create`; `StringFormat.SetMeasurableCharacterRanges`
      and `MeasureCharacterRanges` measure each range on the lines `DrawString` lays out (alignment, wrapping, hard
      breaks, hidden hotkey ampersands). Mapped in `GdiPlusMapping` (`WinFormsClipAndMeasureTests`,
      `WinFormsDrawingConversionTests`).
- [x] Hatch, texture and path-gradient brushes in the compatibility package (#572): `HatchBrush` with all 53
      `HatchStyle`s as GDI+'s 8 × 8 patterns (Wine's table; the three diagonals anti-aliased as GDI+ does), repeated
      from `Graphics.RenderingOrigin` in device pixels; `TextureBrush` over an image's pixels (`IImage.TryCopyPixels`)
      or a part of them, with `WrapMode` and its own transform after the world transform; `PathGradientBrush` (points
      or a `GraphicsPath`) with `CenterColor`, `CenterPoint`, `SurroundColors` blended between neighbouring points,
      `Blend`, `InterpolationColors` (`ColorBlend`), `FocusScales`, `WrapMode`, `SetBlendTriangularShape` and
      `SetSigmaBellShape`, computed into pooled pixels per fill. Every fill (rectangles, ellipses, polygons, pies,
      curves, paths, regions) goes through `IGraphics.FillPath` with a `PixelPattern`; a warm repaint allocates
      nothing. The importer maps the types (`GdiPlusMapping`) and a converted handler fills with the patterns
      (`WinFormsBrushCompatTests`, `WinFormsDrawingConversionTests`).
- [x] Image attributes in the compatibility package (#768, `ImageAttributes`, `ColorMap`, `ColorMatrix`): `DrawImage`
      with attributes recolours the image's pixels (`IImage.TryCopyPixels`) before it is drawn, in GDI+'s order as
      Wine's GDI+ applies it (converted, LGPL): colour key made transparent, remap table (first exact ARGB match),
      colour matrix in 1/256 steps with `SkipGrays` and `AltGrays`, gamma, then the documented threshold; each setting
      per `ColorAdjustType`, an image taking its `Bitmap` settings over the default ones setting by setting, `SetNoOp`
      and `ClearNoOp` per kind, `Clone` independent. The recoloured copy is kept until the image or a setting
      changes, so a warm repaint allocates nothing; the wrap mode is kept and images draw clamped. The importer maps
      the `System.Drawing.Imaging` types and drops their using; `GetAdjustedPalette` recolours a palette
      the same way; CMYK output channels and ICC profiles are out of scope (`WinFormsImageAttributesTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+ font members in the compatibility package (#768, `FontCompat`): extension members on the toolkit's `Font`
      read it in GDI+'s shape: `Name`, `OriginalFontName`, `SystemFontName`, `Size` (points), `Unit` (always `Point`),
      `Bold`/`Italic`/`Underline`/`Strikeout`, `IsSystemFont`, `GdiCharSet`, `GdiVerticalFont`, `Height` (the line the
      running backend measures, in 96-DPI pixels, rounded up as GDI+ does; 1.2 em without a backend) and the three
      `GetHeight` overloads, `Clone` (the immutable value itself) and `Dispose` (nothing to release). The importer
      imports the package's namespace where converted code uses one; the Win32 handle members (`FromHdc`,
      `FromHfont`, `FromLogFont`, `ToHfont`, `ToLogFont`) are out of scope and keep a drawing method under
      `#if WINFORMS_ORIGINAL` (`WinFormsFontCompatTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+ image members in the compatibility package (#768, `ImageCompat`, `Bitmaps`): `IImage.FromFile` and
      `FromStream` (static extension members) decode PNG, BMP, JPEG, GIF, ICO, CUR, ANI and PCX in-house into the
      backend's bitmap, an animated GIF or ANI into an `AnimatedImage`, and fail as GDI+ does (a missing file, an
      unreadable one as `OutOfMemoryException`, an unreadable stream as `ArgumentException`); `Clone` copies the pixels,
      an off-screen bitmap onto a new one; `GetPixel` reads a loaded image once and a bitmap on every call;
      `SetPixel` sets a pixel of an off-screen bitmap and refuses a loaded image, which never changes. The importer
      turns `new Bitmap(file or stream)` into `Bitmaps.FromFile`/`FromStream` and `new Bitmap(image[, size])` into an
      off-screen `Bitmaps.Create(image[, size])`, `new Bitmap(width, height)` into `Bitmaps.Create(width, height)`,
      `new Bitmap(width, height, format or graphics)` into `Bitmaps.Create(width, height, format or graphics)` (at
      96 DPI as every surface) and `new Icon(file, stream or icon[, size])` into `Icons`, a target-typed `new(…)` as
      well, in drawing code or not, from C# and Visual Basic: a toolkit image is an interface, so a member with any
      other `Bitmap`, `Icon` or `Image` constructor is kept under `#if WINFORMS_ORIGINAL` with the constructor named
      (`WinFormsImageCompatTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+ font families in the compatibility package (#768, `FontFamily`, `GenericFontFamilies`): a family name that
      converts to the name the toolkit's `Font` takes (`new Font(family, 9f)`), `Font.FontFamily`, the generic
      sans-serif, serif and monospace faces of the platform (GDI+'s on Windows, Helvetica/Times/Courier on macOS,
      fontconfig's aliases elsewhere), `GetName`, `IsStyleAvailable` (always, the backend synthesises styles),
      `GetEmHeight`, `GetLineSpacing`, `GetCellAscent` and `GetCellDescent` from the font's tables as GDI+ reads them
      (an em of 2048 and the backend's measured line where a platform hands out none), equality by name; the
      `FontFamily` constructors of `Font` with a unit keep family, size and style; `Families` and `GetFamilies` are out of scope with the font
      collections (`WinFormsFontCompatTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+ regions combined exactly in the compatibility package (#768, `Region`): a set of disjoint rectangles
      (a path's region is its box, an infinite one GDI+'s huge square) that `Intersect`, `Union`, `Exclude`, `Xor`
      and `Complement` combine exactly, by rectangle, path or region; `Translate`, `Transform` (each rectangle's box
      under a rotation), `GetRegionScans`, `GetBounds` and `IsVisible` read the set. `SetClip` with a region clips to
      its bounds less the gaps between its rectangles (cut out as holes), cuts each rectangle out for `Exclude`;
      `Graphics.Clip` reads back with the holes; `FillRegion` fills each rectangle (`WinFormsRegionTests`,
      `WinFormsDrawingConversionTests`).
- [x] GDI+ coordinate spaces in the compatibility package (#768, `CoordinateSpace`): `Graphics.TransformPoints`
      converts points in place between the world (before the world transform) and the page or device (after it;
      drawing is in pixels, so page and device are the same), whole points rounded; `TransformElements` reads and sets
      the world transform as a `Matrix3x2`; `PageScale` is kept like `PageUnit` (`WinFormsCoordinateSpaceTests`,
      `WinFormsDrawingConversionTests`).
- [x] Custom dash patterns in the compatibility package (#768): `Pen.DashPattern` (setting it makes the style
      `DashStyle.Custom`, the toolkit's value for a pattern the caller cuts itself; reading it gives a copy, a
      predefined style's lengths, or nothing for a solid pen), `DashOffset` and `DashCap` (kept; dashes end flat).
      Every stroke of a custom pen (lines, polylines, rectangles, ellipses, arcs, pies, curves, Beziers, paths) is cut
      into solid lines in multiples of the width, from the offset, the phase running on across corners; a surface
      handed `Custom` draws solid (`WinFormsDashPatternTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+ icon and image properties in the compatibility package (#768, `Icons`, `ImageCompat`): `Icons.FromFile`
      and `FromStream` load an icon file's largest entry, or with a size the entry whose width is closest, and fail as
      GDI+ does (a missing file, unreadable data as `ArgumentException`); `Icons.Create(icon, size)` scales an icon,
      each pixel the premultiplied average of those it covers; `ToBitmap` copies the pixels with their transparency;
      every image reads `Size`, `PhysicalDimension` (pixels), `HorizontalResolution`/`VerticalResolution` (96) and a
      `Tag` kept as long as the image lives. The importer turns `new Icon(file, stream or icon[, size])` into the
      package's `Icons` (`WinFormsIconCompatTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+ direct pixel access in the compatibility package (#768, `LockBitsCompat`, `BitmapData`, `PixelFormat`,
      `ImageLockMode`): `LockBits` copies a rectangle into an unmanaged buffer in GDI+'s layout (rows a multiple of
      four bytes, blue-green-red-alpha) in every format GDI+ keeps a bitmap in, or into the caller's
      buffer (`UserInputBuffer`); `UnlockBits` draws what was written onto an off-screen bitmap and frees the buffer;
      a loaded image locks for reading only, a rectangle outside the image throws. An image
      reports `Format32bppArgb` unless it was made in or converted to another format; `GetPixelFormatSize` and the `Is…PixelFormat` helpers read GDI+'s bits, and the
      shim enums carry GDI+'s values, checked against the reference pack. The importer turns
      `new Bitmap(width, height, format)` into `Bitmaps.Create(width, height, format)` (`WinFormsLockBitsTests`,
      `WinFormsDrawingConversionTests`).
- [x] GDI+'s `Image.Save` and `ImageFormat` in the compatibility package (#768, `ImageEncoder`): Core's encoder, the
      counterpart of `ImageDecoder`, writes PNG (RGB or RGBA), a 32-bit BMP whose `BITMAPV4HEADER` bit fields keep the
      alpha, and an icon of one PNG entry, each read back by the decoder; the Designer's `PngWriter` uses it.
      `Save(file)` writes the format the image was loaded from, PNG for a bitmap made in memory, as GDI+ does;
      `Save(file or stream, format)` PNG, JPEG, BMP, GIF, TIFF or an icon (`MemoryBmp` as PNG); a format without an
      encoder is refused for a stream and becomes a PNG in a file, as in GDI+; `Icon.Save(stream)` an icon file.
      `ImageFormat` carries GDI+'s GUIDs and names (`WinFormsImageSaveTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+'s encoders, frames and property items in the compatibility package (#768, `ImageCodecInfo`, `Encoder`,
      `EncoderParameters`, `FrameDimension`, `PropertyItem`, `ImageFile`): `Save(file or stream, encoder, settings)`
      honours the settings GDI+'s encoders honour (JPEG `Quality`, the lossless `Transformation` of a loaded JPEG and its
      tables; TIFF `Compression` none, LZW, PackBits, CCITT 3 and 4, `ColorDepth` 1, 4, 8, 24, 32 and `SaveAsCmyk`;
      `SaveFlag` with `SaveAdd` for the pages of a TIFF and the frames of a GIF) and ignores what they ignore;
      `GetEncoderParameterList` lists them. A loaded image tells its `RawFormat`, `Flags`, pixel format, palette, frames
      (`FrameDimensionsList`, `GetFrameCount`, `SelectActiveFrame`, whose frame is the one read and drawn) and the
      property items of its Exif, TIFF, GIF and PNG data, which `Save` writes back where the format keeps them; TIFF files
      are read. Checked against files GDI+ 10.0.26100 wrote on Windows Server 2025 (`Fixtures/GdiPlus/codecs.txt`):
      JPEG, GIF, TIFF and BMP byte for byte, a PNG in everything but its compressed data. Other than GDI+: a 32-bit
      BMP keeps its alpha, 48 and 64-bit pixels are saved with 8 bits a channel, CMYK is the plain complement
      without a colour profile, every resolution is 96 DPI, and a loaded JPEG's chroma is spread out by the toolkit's
      decoder (`WinFormsCodecTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+'s `BufferedGraphics` in the compatibility package (#768): `BufferedGraphicsManager.Current.Allocate(graphics,
      rectangle)` gives an off-screen bitmap of the rectangle's size whose `Graphics` draws in the target's
      coordinates; `Render()` and `Render(graphics)` draw it at the rectangle, and disposing releases it.
      `MaximumBuffer` is kept and `Invalidate` does nothing, as no buffer is shared; the handle overloads are out of
      scope (`WinFormsBufferedGraphicsTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+'s `SystemFonts` in the compatibility package (#768): every role (`CaptionFont`, `MenuFont`, `MessageBoxFont`,
      `IconTitleFont`, `DefaultFont`, …) is the theme's user interface font, the application's theme first, and
      `GetFontByName` finds exactly those names; the importer maps it in and outside drawing code
      (`WinFormsDrawingCompatTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+'s image edits in the compatibility package (#768, `ImageEditCompat`, `RotateFlipType`): a NativeForms image
      never changes, so the importer turns `image.RotateFlip(type)` and `bitmap.MakeTransparent([colour])`, as a
      statement or a void member's body on a plain chain of names it can assign, into `image = image.RotateFlipped(type)`
      and `bitmap = bitmap.MadeTransparent([colour])`, the package's edited copies (quarter turns then a horizontal
      flip, GDI+'s values; the bottom-left pixel's colour, as GDI+ keys it); any other receiver keeps the method.
      `Clone(rectangle, format)` crops, `GetThumbnailImage` scales by area averaging, `GetBounds` gives the pixels and
      `SetResolution` does nothing, the resolution staying 96 (`WinFormsImageEditTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+'s image effects in the compatibility package (#768, `Effect` and its 21 types, `CurveChannel`,
      `ImageEffectsCompat`): the importer turns `bitmap.ApplyEffect(effect[, area])`, as a statement on a plain chain
      of names it can assign, into `bitmap = bitmap.WithEffect(effect[, area])`; anywhere else `ApplyEffect` edits an
      off-screen bitmap in place and refuses a loaded image, which never changes. The pixels are GDI+'s: its float
      arithmetic rounds toward minus infinity, the curves, levels, balance and brightness are its 256-entry tables,
      and a blur below a radius of 20 blurs the rows only, as GDI+ 10.0.19041 and 10.0.26100 both do. Checked against
      pixels captured from GDI+ 10.0.26100 on Windows Server 2025 (`Fixtures/GdiPlus/effects.txt`): every value equal,
      but one of the levels' (highlight 25, midtone 50, shadow 25), which is one step off (`WinFormsImageEffectTests`,
      `WinFormsDrawingConversionTests`).
- [x] GDI+'s palettes and format conversions in the compatibility package (#768, `ColorPalette`, `PaletteType`,
      `PaletteFlags`, `DitherType`, `ImageStore`, `PaletteCompat`): the toolkit draws 32-bit pixels, and the package keeps
      an image's GDI+ format, palette and indices beside it, so `new Bitmap(w, h, Format8bppIndexed)` can be locked,
      written and recoloured by its `Palette`, and `Clone`, `RotateFlip` and `ApplyEffect` keep it indexed;
      `Graphics.FromImage` and `SetPixel` refuse it, as GDI+ does. The importer turns `bitmap.ConvertFormat(…)` and
      `image.Palette = palette`, as statements on a plain chain of names it can assign, into
      `bitmap = bitmap.WithFormat(…)` and `image = image.WithPalette(palette)`; anywhere else they change an off-screen
      bitmap in place and refuse a loaded image. The fixed palettes, the median cut of `CreateOptimalPalette`, the
      threshold patterns, the error diffusion and the 1, 4, 8, 16, 24, 32, 48 and 64-bit layouts are GDI+'s: every
      palette, index and colour equals what GDI+ 10.0.26100 made on Windows Server 2025
      (`Fixtures/GdiPlus/palettes.txt`). A converted translucent image read back as premultiplied or 64-bit pixels may
      be a rounding step off, and as 32-bit RGB has 255 in the unused byte, as the toolkit keeps 32-bit ARGB
      (`WinFormsPaletteTests`, `WinFormsLockBitsTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+'s `Matrix` from a parallelogram or a `Matrix3x2` (#768): `new Matrix(rectangle, points)` maps the rectangle's
      top-left, top-right and bottom-left corners onto the three points and refuses other counts or an empty
      rectangle; `new Matrix(Matrix3x2)`, `MatrixElements` and `VectorTransformPoints` (rounded, no translation)
      (`WinFormsMatrixTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+ members that take or make a Win32 GDI handle are out of scope with their reason (#768, `GdiPlusMapping`):
      `Graphics.FromHdc`, `GetHdc`, `ReleaseHdc` and their `Internal` forms, `IDeviceContext`, `Brush.SetNativeBrush`,
      `Region.FromHrgn`/`GetHrgn`/`ReleaseHrgn`, `Image.FromHbitmap`, `Bitmap.GetHbitmap`/`GetHicon`/`FromHicon`/
      `FromResource`, `Icon.Handle`/`FromHandle`, `BufferedGraphics.Render(nint)`, `BufferedGraphicsContext.Allocate(nint,
      Rectangle)` and the font handles: each backend owns its native objects. A drawing
      method using one stays under `#if WINFORMS_ORIGINAL` with the member named (`WinFormsMappingTests`).
- [x] GDI+'s image animator in the compatibility package (#768, `ImageAnimator`): `CanAnimate` is true for an
      `AnimatedImage` of more than one frame; `Animate` raises the handler, with the image as the sender, each time
      the frame its elapsed time selects (`AnimatedImage.FrameIndex`, the one a paint draws) changes, checked by one
      UI-thread timer at GDI+'s 50 ms that runs only while an image is animated; `StopAnimate` removes the handler;
      `UpdateFrames` has nothing to do, as an image draws the frame its time selects; a still image never ticks
      (`WinFormsImageAnimatorTests`, `WinFormsDrawingConversionTests`).
- [x] Shaped and multi-colour linear gradients in the compatibility package (#768, `LinearGradientBrush`): `Blend`
      (unset, GDI+'s one factor of 1 at the end; positions must run from 0 to 1), `InterpolationColors`,
      `SetBlendTriangularShape` and `SetSigmaBellShape` (shared with `PathGradientBrush`, a shape dropping the colours);
      such a brush is computed into device pixels at its own angle, from the rectangle's corner furthest back along
      it to the one furthest on, and fills every shape through a `PixelPattern` from a pooled buffer, so a warm
      repaint allocates nothing; `Clone` copies the blend. `WrapMode` (GDI+'s default `Tile`; `TileFlipX` and
      `TileFlipXY` mirror every other repeat; `Clamp` refused as GDI+ refuses it) and the brush transform (`Transform`,
      `Multiply`/`Reset`/`Rotate`/`Scale`/`TranslateTransform`) take the same path (`WinFormsLinearGradientBlendTests`,
      `WinFormsDrawingConversionTests`).
- [x] GDI+ members with no counterpart for good are out of scope with their reason (#768, `GdiPlusMapping.OutOfScopeNotes`):
      metafiles (`Metafile` and its headers, record types, `EnumerateMetafile`, `AddMetafileComment`), drawing on or
      capturing the screen (`CopyFromScreen`, `CopyPixelOperation`, the reversible frames of `ControlPaint`),
      device-context state and cached device bitmaps (`GetContextInfo`, `CachedBitmap`), toolbox pictures
      (`ToolboxBitmapAttribute`; `ControlPaint`'s grab handles and frames are drawn), icons inside executables
      (`Icon.ExtractIcon`), digit substitution (`StringDigitSubstitute`), and `ControlPaint`'s HBITMAP masks with the
      Win32 handles. Whole types too: `EnumerateMetafileProc` and `MetafileType`, and `StringUnit`, which no member
      takes; `Image.Dispose(bool)`, which no app can reach. Every other member of System.Drawing has its counterpart;
      one added later is missing until it has one (`WinFormsMappingTests`).
- [x] GDI+ painting converted by the importer (#470, `GdiPlusMapping`): a table of every GDI+ type and member
      (and `TextRenderer`, `ControlPaint`) by area, checked against the reference pack and the package; code-behind
      that draws is rewritten onto the package's shim types, `e.Graphics` wrapped once per handler (`using var`),
      `SystemColors`/`SystemBrushes`/`SystemPens` from the theme in drawing code; a member using an unsupported or
      unlisted type or member stays under `#if WINFORMS_ORIGINAL` with a report entry naming it, by file and line;
      a converted method failing on a toolkit member is kept whole; the package is referenced only when converted
      drawing compiles. A converted form builds, opens in the designer, and its handler draws the original's fill,
      2-pixel pen, text alignment and outlines on a recording surface (`WinFormsDrawingConversionTests`);
      `winforms-import.md` lists the table by area.
- [x] Translate and compat tiers in the mapping (#512): `WinFormsMemberMap.Tier` (native, translate, compat, drop,
      unsupported); `WinFormsTranslation` rules for assignments, reads, event subscriptions through an adapter
      lambda and calls, applied in `InitializeComponent` and code-behind (`NotifyIcon.MouseClick`/`MouseDoubleClick`
      through `Click`/`DoubleClick`, `MonthCalendar.SetDate` as `SetSelectionRange` (`SelectionRange` itself is native since #457),
      `Form.ControlBox` as two assignments until #455 made it native, `ToolStripTextBox.Lines` through `Text` both ways, #461;
      `ToolStripButton.CheckState`, translated at first, is native since #461); compat members keep their
      shape, and the converted project references `Hawkynt.NativeForms.WinForms` only when a file uses one
      (`Control.UseWaitCursor`). Every rule and compat member is compiled by the mapping test; the converted form
      reopens, and the original handler runs with WinForms' arguments (`WinFormsTierTests`); `winforms-import.md`
      shows the tier per member and the members per tier.
- [x] Translate rule shapes keep their tests when rows turn native (#532): `WinFormsConverter.Convert` takes a
      `WinFormsMapping` (default `WinFormsMapping.Default`), and `WinFormsTranslateShapeTests` converts a form
      against a test-only table with one rule per shape: several statements for an assignment (flat in
      `InitializeComponent`), `{value.0}`/`{value.1}` from a constructor call, a read as an expression, a call as
      statements or, in an expression body, as one expression, an event through an adapter for method and lambda
      handlers and one without, a receiver, value or argument used twice evaluated once into a local; an
      unsubscribe, a compound assignment, a read without a get rule and a value that is no constructor call are
      reported. Each converted form compiles and runs.
- [x] Code-behind runtime API converts unguarded (#471): `Application` (`DoEvents`, `StartupPath`,
      `ExecutablePath`, `ProductName`, `ProductVersion`, `OpenForms`, `ThreadException`, `ApplicationExit`, `Idle`,
      `UseWaitCursor` as compat), `MessageBox.Show` with `MessageBoxDefaultButton` and `MessageBoxOptions`,
      `Invoke`/`BeginInvoke` (returning `IAsyncResult`)/`EndInvoke`, `GetChildAtPoint`, `BringToFront`,
      `SendToBack`, `Update`, `Select`, `Controls.Find`, `Form.Activate`/`Hide`/`Dispose`,
      `FormClosedEventArgs.CloseReason`, `Clipboard` images and `SetDataObject`/`GetDataObject`, `Cursor.Current`,
      `Screen`, `SystemInformation` metrics, `SendKeys`, every WinForms `Keys` member, `ModifierKeys`, `MouseButtons`,
      `MousePosition`; native on Win32 and GTK, written for Cocoa. A Roslyn walker (`GuardedCode`) names each
      symbol the conversion of `tests/import-corpus/runtime` guards or breaks, ratcheted in
      `WinFormsRuntimeApi.baseline` (now 0/0); per-group conversions assert no `#if WINFORMS_ORIGINAL` remains
      (`WinFormsRuntimeApiTests`); behaviour headless (`RuntimeApiTests`) and on real GTK (`GtkRuntimeApiTests`).
- [x] `ListView.UseCompatibleStateImageBehavior` dropped with its reason (#765): NativeForms has one state image
      behaviour, WinForms' with the setting off, which its designer writes; a code-behind assignment goes, the
      designer's moves to `OnUnsupportedWinFormsMembers` for reference (`WinFormsRuntimeApiTests`).
- [x] WinForms event delegate types in code-behind (#625): a `System.Windows.Forms` `XEventHandler` and
      `System.ComponentModel.CancelEventHandler` become `EventHandler<XEventArgs>` in fields, parameters, locals
      and event declarations; `+= new D(m)` and `-= new D(m)` become the method group; `Invoke`/`BeginInvoke(new D(m))`
      with a parameterless project delegate passes `m` to the `Action` overload. Each converted form compiles
      (`WinFormsCodeTests`).
- [x] `InputLanguage.InstalledInputLanguages` is an `InputLanguageCollection` (#769), read-only, with WinForms'
      indexer, `Contains`, `IndexOf` and `CopyTo`. `InputLanguageCollectionTests`, `WinFormsInputLanguageCollectionTests`
- [x] Runtime API follow-ups (#578): `Control.ClientRectangle` (a form's from `ClientSize`); `InputLanguage`
      `CurrentInputLanguage` (settable), `DefaultInputLanguage`, `InstalledInputLanguages` and `FromCulture` through
      an optional backend seam (Win32 keyboard layouts, the current culture elsewhere); in code-behind the
      `WebBrowser` navigation arguments' `Url` as a `Uri`, `GetStyle` of the styles the canvas always has as `true`
      (any other reported), and the `LinkLabelLinkClickedEventArgs.Link`, `SplitterEventArgs`,
      `ToolStripDropDownClosedEventArgs.CloseReason`, `ItemDragEventArgs.Button`, `SetStyle`/`UpdateStyles`,
      `ISupportInitialize`, `Activated`/`Deactivate` and `InputLanguageChanged` uses in the ratchet sample
      (`tests/import-corpus/runtime/RuntimeApi/EventsForm.cs`), all converting unguarded (`WinFormsRuntimeApiTests`,
      `RuntimeApiTests`).
- [x] Runtime API the wide corpus calls (#578): `Control.Right`/`Bottom`, `InvokeAsync` (the four .NET 9 overloads),
      `Invoke`/`BeginInvoke` with one to three arguments (the importer's target for `Invoke(Delegate, params object[])`),
      `DefaultFont`, `FromHandle`/`FromChildHandle`, `Application.MessageLoop`/`RenderWithVisualStyles`,
      `SystemInformation.MenuFont`; headless (`RuntimeApiTests`) and converted (`WinFormsRuntimeApiTests`).
- [x] `Control.Dispose` (#578): every control is `IDisposable`. `Dispose()` runs the overridable
      `protected virtual Dispose(bool)` once; the base disposes the children, leaves the parent (releasing its
      peer, or the window of a top-level form), then sets `IsDisposed` and raises `Disposed`; `Disposing` is true
      while it runs. The flags are bits of the packed state and the event lives in the sparse event list, so an
      undisposed control pays nothing (`AllocationBudgetTests`). `Form` (not while it runs modally) and `WebView`
      override it. A converted control's `Dispose(bool)` override and its `IsDisposed`/`Disposing` reads are kept
      as written (`WinFormsRuntimeApiTests`); behaviour headless (`ControlDisposeTests`).
- [x] `SendKeys` as real keystrokes on GTK and Cocoa (#578): GTK puts one `GdkEventKey` per press and release on
      the GDK queue for the window of the form the user works in — the virtual key's symbol (the shifted one through
      the keymap while Shift is held) or the character's, the hardware keycode the keymap gives it, the modifiers of
      the strokes before it, the seat's keyboard — so the keys pass the message filters, `WndProc`, input methods,
      key bindings, accelerators and mnemonics as typed ones do, on X11 and Wayland. Cocoa builds each with
      `CGEventCreateKeyboardEvent` (the `kVK_*` code of the ANSI layout, Shift/Command/Option flags, the Unicode
      string of a character) and posts it as an `NSEvent` to the application's own queue, which needs no
      accessibility permission. With no form, or a key without a code, nothing is sent and the core delivers to the
      focused control as before. `GtkSendKeysTests`, `CocoaSendKeysTests` (the mappings), `GtkRuntimeApiTests`
      (real GTK: the filters see the keys, Shift types the capital, Control+A is the entry's own select-all).
- [x] `Control.CreateGraphics` (#470, #578): a `ControlGraphics` (`IGraphics`, `IDisposable`) for any control, realized
      or not, outside its paint. It measures text everywhere, with the backend's own text engine, as the paint
      surface does. Win32 draws at once on the window's device context (`GetDC`), and the next `WM_PAINT` erases it,
      as in Windows Forms. GTK 3 and Cocoa cannot draw outside a paint. There the calls on an owner-drawn control are
      recorded and replayed over its own painting on every repaint, until the control is next invalidated. A native
      control there (a `Form`, a `Button`) offers no surface to draw over, so its drawing is dropped and only its
      measuring works. The recording lives in a static weak table, so a control that never calls it pays nothing
      (`AllocationBudgetTests`). Disposing releases the device context. The importer turns `CreateGraphics()` in
      drawing code into the compatibility package's `Graphics` around it, which disposes it with itself
      (`WinFormsDrawingConversionTests`); behaviour headless (`CreateGraphicsTests`).
- [x] GDI+'s `Graphics.FromHwnd` in the compatibility package (#768): the handle of a realized control gives that
      control's `CreateGraphics` surface; any other handle (the desktop's `IntPtr.Zero` code passes to measure text)
      an off-screen 1x1 surface of the running backend that measures as a control does and shows nothing. Disposing
      the `Graphics` releases either. The importer maps it (`WinFormsGraphicsFromHwndTests`,
      `WinFormsDrawingConversionTests`).
- [x] The Cocoa runtime services checked on macOS (#578): the gallery's `--runtime-check FILE` uses the event loop
      (`Idle`, `Activated`, `DoEvents`, `Invoke` from a thread, the end of `Run`), the screens, the input state, the
      clipboard's formats, `SendKeys`, message filters and `WndProc`, `ThreadException` from a callback,
      `CreateGraphics`, `Cursor.Current` and `Dispose` from a running window. `CocoaRuntimeServicesTests` starts it in
      the macOS test leg, one test per check; it runs on GTK 3 as well.
- [x] Command+A, C, V, X, Z and Shift+Command+Z work in macOS text boxes (#578): AppKit runs them as key equivalents
      of the main menu's Edit items, which a toolkit application does not have, so the event loop sends the item's
      action to the text view after the control and its form had the key. A password is neither copied nor cut.
      `CocoaEditingKeysTests`, `CocoaRuntimeServicesTests`
- [ ] Runtime API left for later (#471, #578): the parts of the Cocoa runtime services that need a person at a Mac,
      which the hosted macOS runner cannot check: typing and pointing with real hardware, horizontal scrolling's
      sign, several screens.
- [x] An imported label that draws its image itself (#768): `DrawImage(g, image, r, align)`, which Windows Forms has
      protected and not virtual, is called with the GDI+ `Graphics`; the importer hands the toolkit's method that
      surface (`g.Surface`), as it does for any toolkit method that takes an `IGraphics` where the Windows Forms one
      took a `Graphics` (`WinFormsDrawingConversionTests`).
- [x] JPEG saving (#768, `ImageEncoder.EncodeJpeg`): baseline sequential JPEG (ITU-T T.81) in a JFIF 1.01 file at
      96 DPI, YCbCr with the chroma halved both ways (4:2:0) as GDI+ writes it, the Annex K quantization tables scaled
      by quality as the IJG library scales them (GDI+'s default 90), the Annex K Huffman tables, the alpha dropped,
      computed as that library computes it, so a file is GDI+'s own byte for byte;
      read back close to the original by the decoder and by libjpeg, closer at a higher quality. `Image.Save(…,
      ImageFormat.Jpeg)` uses it (`ImageEncoderJpegTests`, `WinFormsImageSaveTests`).
- [x] GDI+'s path points and types in the compatibility package (#768, `PathPointType`, `PathData`, GDI+'s values): a
      path keeps the points its figures are made of, Beziers and markers included, with the figures GDI+ would have:
      `PathTypes` (and `GetPathTypes(span)`, `PathData`) mark each figure's first point `Start`, the others `Line` or
      `Bezier` and a closed figure's last point `CloseSubpath`; `GetPathPoints(span)` copies as many points as fit.
      `new GraphicsPath(points, types[, fillMode])` builds the figures back and refuses arrays of different lengths.
      `Reverse()` reverses the points, the figures in reverse order, each keeping whether it is closed.
      `IsOutlineVisible(point, pen[, graphics])` tells whether the point lies within half the pen's stroke width of a
      segment, a closed figure's closing one included (`WinFormsPathTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+'s outlines, line caps and region data in the compatibility package (#768): `GraphicsPathIterator`,
      `SetMarkers`, `Flatten` (GDI+'s own chords), `Widen` with every cap, join, dash, inset and compound pen, `Warp`
      in perspective and bilinear, `GetBounds` with a matrix and a pen; `CustomLineCap`, `AdjustableArrowCap` and the
      predefined anchors, `Pen.CompoundArray`, drawn as filled outlines; `Region.GetRegionData`, `new Region(data)` and
      `Region.Equals(region, graphics)`. Points agree with GDI+ 10.0.26100 on Windows Server 2025 to 0.001 units (bounds
      0.02), types and region bytes exactly (`Fixtures/GdiPlus/paths.txt`, `WinFormsPathOutlineTests`,
      `WinFormsDrawingConversionTests`). Drawing keeps plain caps, joins and dash ends as the backend makes them.
- [x] GDI+'s text in paths in the compatibility package (#768): `GraphicsPath.AddString`, every overload, and
      `StringFormat.SetTabStops`/`GetTabStops`, which `DrawString` and `MeasureString` keep to as well.
      `IPlatformBackend.GetFontTable` hands out a table of a font's file (GDI's `GetFontData`, HarfBuzz under Pango,
      Core Text); an in-house OpenType reader takes metrics (the typographic ones where the font asks for them),
      characters, pairs (the `GPOS` table's `kern` feature; GDI+ passes a `kern` table over) and TrueType or CFF
      outlines from it. The layout is GDI+'s, in an em of 2048 units whatever the font's own is: a sixth of an em free
      on both sides and 3 % between letters except for the typographic format, word and character breaks, all six trimmings, `LineLimit`, `NoClip`, alignment, right to
      left and vertical text, hotkeys, underline and strikeout, made bold and italic faces. Boxes and points agree with
      GDI+ 10.0.26100 on Windows Server 2025 (`Fixtures/GdiPlus/text.txt`) to 0.02 units or a point in 1600
      (`WinFormsTextPathCaptureTests`, on Windows; `WinFormsTextPathTests` with two fonts of our own everywhere). A
      character the font lacks is its box, as no other font steps in (GDI+ has one for U+FFFD at least); a font's
      instructions are not run (1.5 of 2048 units in the four faces that move points by them) and made-bold letters
      are within 1.9 % of the em; Arabic letters are not joined; letters that run to the left stand up to 3 % of their width aside in a line of both directions.
- [x] The remaining `Graphics`, `Matrix`, `GraphicsPath` and brush overloads in the compatibility package (#768): spans
      wherever GDI+ takes them, `DrawCurve`/`FillClosedCurve` with their segments and tension, `BeginContainer` with and
      without rectangles (settings back to GDI+'s defaults, transform and clip of the outside kept), `MeasureString`
      with `charactersFitted` and `linesFilled`, every `DrawImage` (three points, part in any unit, `DrawImageAbort`,
      `Effect`), `DrawImageUnscaled`, and `TextureBrush` with `ImageAttributes`. Pixels, matrices and exceptions follow
      GDI+ 10.0.26100 on Windows Server 2025; a translucent blurred pixel may differ by one step. Lines are counted
      as the platform breaks the text, and scaled effect parts leave out GDI+'s half-pixel shift
      (`WinFormsDrawingOverloadTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+'s font collections in the compatibility package (#768): `InstalledFontCollection`, `FontFamily.Families` and
      `GetFamilies` list the platform's outline families (`IPlatformBackend.GetFontFamilies`: GDI, fontconfig, Core
      Text), sorted; `PrivateFontCollection` takes TrueType and OpenType files and memory, reads the family names from
      them and lends them to the process (`IPlatformBackend.AddFont`: `AddFontMemResourceEx`, fontconfig's application
      fonts, Core Text's process scope) until it ends, so a font finds them by name too; `FontFamily(name, collection)`
      and `GetName(language)` from the font's own names. Names and exceptions follow GDI+ 10.0.26100. A variable font is
      there under its own name, without its named instances; `new FontFamily(name)` still takes a name that is not
      installed (`WinFormsFontCollectionTests`, `NativeFontTableTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+'s converters in the compatibility package (#768): `FontConverter` with its name and unit converters,
      `ImageConverter` (a picture's file bytes, also behind the OLE header Access writes), `IconConverter` and
      `ImageFormatConverter`, their properties listed by name instead of reflected; the importer turns
      `TypeDescriptor.GetConverter(…)` of a font, image, icon or format into `new …Converter()`. Texts, bytes and
      messages are those of System.Drawing.Common 10; a size in another unit is read as points
      (`WinFormsConverterTests`, `WinFormsDrawingConversionTests`).
- [x] The last GDI+ constructors in the compatibility package (#768): `new Bitmap(width, height, stride, format, scan0)`
      as an off-screen bitmap that takes up the caller's pixels when it is next drawn or read and writes back what is
      drawn on it (`Bitmaps.Refresh` for a control that shows it; transparency is lost, as a surface is opaque);
      `new Bitmap(type, resource)` and `new Icon(type, resource)`; `SystemColors.UseAlternativeColorSet`
      (`WinFormsBitmapMemoryTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+'s pen settings in the compatibility package (#768, `PenType`, `PenAlignment`, GDI+'s values): `PenType` tells
      the kind of brush the pen was made from (solid colour, hatch, texture, path or linear gradient); a pen
      `Transform` (with `MultiplyTransform`, `ResetTransform`, `Rotate`/`Scale`/`TranslateTransform`) scales the stroke
      width by its area, as the world transform does, its shear and direction left out; `Alignment` and `MiterLimit`
      (10 by default) are kept for imported code and strokes stay centred and joined as the backend joins
      them. `Clone` copies them (`WinFormsPenTests`, `WinFormsDrawingConversionTests`).
- [x] GDI+'s `SystemIcons.GetStockIcon` in the compatibility package (#768, `StockIconId`, `StockIconOptions`, GDI+'s
      values): the stock icons with a `SystemIcons` counterpart (`Shield`, `Warning`, `Info`, `Error`, `Help`,
      `Application`, the computer for `DesktopPC` and `MobilePC`) give the platform's own icon, every other one the
      application icon. `SmallIcon` gives 16 pixels, `GetStockIcon(id, size)` any size; `LinkOverlay` and `Selected`
      are dropped. Each call gives a new image the caller disposes, as GDI+'s `Icon` (`WinFormsStockIconTests`,
      `WinFormsDrawingConversionTests`).
- [ ] Control, form and layout members (#770): the `Control`, `ScrollableControl` and container members converted
      code lost, each with a counterpart or a reason (`docs/winforms-api-coverage.md`).
  - [x] `SetBounds(int, int, int, int[, BoundsSpecified])`, the `SetBoundsCore` hook and `BoundsSpecified`: every
        bounds write (the properties, the edges, a layout engine) reaches the hook with the parts given, so an override
        constrains them; Core only, so every backend sees the result (`ControlSetBoundsTests`, `WinFormsSetBoundsTests`).
  - [x] `TabControl` and `TabPages` members: `SelectTab`/`DeselectTab` (index, page, name), `RemoveAll`,
        `GetControl`, the overridable `GetToolTipText`, `GetItems()` and `UpdateTabSelection`; on `TabPages`
        `Insert` (keeping the selected page), the key and caption `Add` overloads, `RemoveAt`, `RemoveByKey`,
        `Contains`, `IndexOfKey`, `ContainsKey`, `this[key]`, `IsReadOnly` and an index setter;
        `TabPage.GetTabPageOfComponent`. The collection's constructor and `GetItems(Type)` are out of scope with
        a reason (`TabControlMembersTests`, `WinFormsTabControlMembersTests`).
  - [x] `Control.ClientSize` on every control: `ClientRectangle`'s size, settable (the size that gives the client
        area that size, the location stays); `Form` (an MDI child's frame left out) and `UserControl` override it.
        Computed in Core, so every backend honours it; the designer keeps showing it only on forms and user
        controls (`ControlMembersTests`, converted unguarded in `WinFormsControlMembersTests`).
  - [x] `Padding` members: `Empty`, `Size`, `+`/`-` with `Add`/`Subtract`, and an `All` initializer that sets
        every side; the struct stays a 16-byte readonly value (`PaddingTests`, `WinFormsPaddingTests`).
  - [x] `Control.Region` as a compat member: the compatibility package keeps the region in the control's sparse
        slots, reads it back and repaints when it changes; the importer maps it there (`this.` for an implicit
        receiver). No backend shapes the control by it yet (documented in `docs/controls/control.md`), and
        `RegionChanged` stays dropped (`ControlRegionCompatTests`, `WinFormsControlRegionTests`).
  - [x] The `Control` members with no NativeForms counterpart are out of scope with a reason each, in
        `docs/winforms-api-coverage.md`: the Win32 message preprocessing and window-procedure chain, the IME modes, handle creation and re-creation, raising
        by `EventHandlerList` key (`RaiseKeyEvent`, `RaiseMouseEvent`, `RaisePaintEvent`, `RaiseDragEvent`), `IsAccessible`, the obsolete `RenderRightToLeft` and
        `ScaleCore`, `ScaleBitmapLogicalToDevice`, `OnPrint`, `UpdateZOrder`, `OnRegionChanged`/`OnStyleChanged` (their events are
        dropped), the designer site, and the bare constructors (`WinFormsMappingTests.ApiCoverage`).
  - [x] `TableLayoutPanel` cell members: `SetColumn`/`SetRow` (one axis pinned: the first free cell of that column
        or row), `GetColumn`/`GetRow`, `SetCellPosition(control, position)`, `GetPositionFromControl`,
        `GetControlFromPosition` (spans included), `GetColumnWidths`/`GetRowHeights`; `LayoutSettings` came with
        the layout engine and settings box (`TableLayoutPanelMembersTests`, `WinFormsTableLayoutMembersTests`).
  - [x] `ProcessCmdKey(ref Message, Keys)` and `ProcessDialogKey(Keys)` (named in #435): the form's key chain runs
        `PreviewKeyDown`, then `ProcessCmdKey` up the parent chain (a `WM_KEYDOWN`/`WM_SYSKEYDOWN` of the key code),
        `IsInputKey`, `ProcessDialogKey` up the chain, then menu shortcuts and its own navigation, as WinForms orders
        them; for owner-drawn controls and native widgets on every backend (`ProcessCmdKeyTests`, `WinFormsKeyPreprocessingTests`).
  - [x] `Form` ownership and activation: `OwnedForms` (sparse slots, kept by the `Owner` setter), `AddOwnedForm`,
        `RemoveOwnedForm`, `Modal`, and the overridable `ShowWithoutActivation` through
        `IWindowPeer.ShowWithoutActivation` (Win32 `SW_SHOWNOACTIVATE`, GTK `gtk_window_set_focus_on_map`, Cocoa
        `orderFront:`; `Show` by default) (`FormOwnedFormsTests`, `WinFormsFormOwnershipTests`).
  - [x] `OnPaintBackground(PaintEventArgs)` on `OwnerDrawnControl`: the base fills `BackColor` and the background
        image; `Panel` (background and border before `OnPaint`, scroll bars after it), `Label`, `LinkLabel`,
        `CheckBox`, `RadioButton`, `GroupBox` and `ListView` paint theirs through it. The importer keeps a converted override and, as WinForms paints the background first, has the
        class's `OnPaint` call it at the start where the toolkit base does not (or the override skips the base), or
        adds an `OnPaint` that does; a form's override stays guarded with the reason (`OnPaintBackgroundTests`,
        `WinFormsPaintBackgroundTests`).
  - [x] `Form.OnClosing`/`OnClosed`: overridable, called before `OnFormClosing` (shared `Cancel`) and `OnFormClosed`
        on every close path (window, MDI child, MDI container); `FormClosingEventArgs(reason, cancel)`. `AllowTransparency`, `MenuStart` and `MenuComplete`
        are dropped with a reason, a subscription with or without a receiver alike; `IsRestrictedWindow`, the .NET 1.x scaling methods, `OnGetDpiScaledSize`, the
        asynchronous shows and the `MainMenu` merge members are out of scope with a reason
        (`FormClosingOverridesTests`, `WinFormsFormClosingOverridesTests`).
  - [x] `Control.OnCreateControl()` and `Created`: run once in a control's life, after the first `OnHandleCreated`
        with the children's peers in place, flagged by a bit of the packed state (no field); `UserControl` raises
        `Load` from it after its base, as WinForms, and loses its own flag field. Core realization path, so every
        backend runs it (`OnCreateControlTests`, `WinFormsCreateControlTests`).
  - [x] `FlowLayoutPanel.SetFlowBreak`/`GetFlowBreak`: a child that ends its row or column (with `WrapContents`
        off too), kept in sparse slots; the measure counts the extra line (`FlowLayoutFlowBreakTests`,
        `WinFormsFlowBreakTests`).
  - [x] The overridable `Control` hooks: `OnParentBackColorChanged`, `…ForeColor…`, `…Font…`, `…Cursor…`,
        `…Enabled…`, `…Visible…`, `…RightToLeft…`, `…BackgroundImage…`, `…BindingContext…` and `…DataContext…`
        (the parent's change reaches each child through them; an override that skips the base stops it there),
        `SetClientSizeCore`/`SizeFromClientSize` behind `ClientSize`, `Select(bool directed, bool forward)` (the
        form's focus walk selects directed), `IsInputChar(char)`, `ProcessDialogChar(char)` (#1092), `ProcessMnemonic(char)` (offered before a button or label takes the
        mnemonic), `ScaleControl(SizeF, BoundsSpecified)` and `GetScaledBounds`, `RescaleConstantsForDpi` (old and
        new DPI, before `DpiChangedBeforeParent`), `UpdateBounds` (adopts bounds without writing the widget) and
        `CreateControl()`. Core only, so every backend runs them (`ControlHooksTests`, `WinFormsControlHooksImportTests`).
  - [x] `ParentForm`, `Contains(Control)` and `ContainsFocus` on every control (`ContainerControl.ParentForm` maps
        through every derived type): the parent's form, a descendant test, the focus from the form's active control;
        Core only, so every backend answers alike (`ControlParentChainTests`, `WinFormsParentChainTests`).
  - [x] `IContainerControl` (`ActiveControl`, `ActivateControl`) on `Form`, `UserControl` and `SplitContainer`, and
        `Control.GetContainerControl()`: the nearest of them up the parent chain, a container answering with the one
        around it; Core only, so every backend answers alike (`ControlGetContainerControlTests`,
        `WinFormsGetContainerControlTests`).
  - [x] `Control.DeviceDpi` (96 × the backend's DPI scale, 96 before realization) in Core, and
        `LogicalToDeviceUnits(int | Size)` as a compat member over `LogicalToDevice` (`DpiScaleTests`,
        `WinFormsDeviceDpiTests`).
  - [x] `Control.DrawToBitmap(bitmap, targetBounds)` as a compat member: the owner-drawn controls of the tree paint
        through `DrawTo` into an off-screen bitmap, children over their parent in z-order and clipped to the target;
        a native widget is left out on every backend (documented), a loaded image or an empty target throws
        (`ControlDrawToBitmapCompatTests`, `WinFormsDrawToBitmapTests`).
  - [x] `Form` placement: `CenterToScreen` and `CenterToParent` (the owner, else the working area),
        `DesktopLocation`/`DesktopBounds` with `SetDesktopLocation`/`SetDesktopBounds`, relative to the working area
        of the form's screen (`Screen`), computed in Core for every backend (`FormPlacementTests`,
        `WinFormsFormPlacementTests`).
  - [x] `GetNextControl(Control, bool)` and `ResetText()` on every control: the tab-order walk of the subtree
        (hidden and disabled controls included, no wrap), the text emptied; Core only, so every backend answers
        alike (`ControlGetNextControlTests`, `WinFormsGetNextControlTests`).
  - [x] `ContainerControl` members below the form: `ActiveControl` on `UserControl` and `SplitContainer` (the
        control inside that has or last had the focus, in a side table; assigning moves the focus while it is inside,
        otherwise it is remembered and `Focus()` on the user control goes there), `ProcessTabKey(bool)` on `Form`,
        `UserControl` and `SplitContainer` (Tab asks the containers innermost first, then the form), `UpdateDefaultButton()`
        (the form shows a focused button as its default, the `AcceptButton` otherwise), `AutoScaleFactor` and
        `CurrentAutoScaleDimensions` (the form's), `SelectNextControl` on every control (kept inside the container,
        `nested: false` honoured). A class deriving from `ContainerControl` derives from `UserControl`; an up-down control
        and a property grid report the members with a reason. Core only, so every backend honours it
        (`ContainerControlMembersTests`, `WinFormsContainerControlTests`).
  - [x] The smaller `Control` members: `DefaultBackColor`/`DefaultForeColor` (the theme's), `IsMnemonic`,
        `CompanyName`/`ProductName`/`ProductVersion` (the application's), `CanSelect` (no peer needed), a public
        `IsMirrored`, `ResetBindings`, `ResetRightToLeft`, `Invalidate(Rectangle, bool)`, `Scale(float, float)`; the
        protected `FontHeight` (measured, or assigned until the font changes, in the sparse slots),
        `ResetMouseEventArgs` (hover fires again), `NotifyInvalidate`, the `Invoke*` helpers, the `RtlTranslate*`
        mirrors, `ScaleChildren`, and `DefaultCursor`/`DefaultMargin`/`DefaultPadding`/`DefaultMinimumSize`/
        `DefaultMaximumSize` read once from the constructor (the kind's cursor before the parent's). The importer
        renames `ContextMenuChanged`/`OnContextMenuChanged` (an override too) to the strip's and drops
        `CheckForIllegalCrossThreadCalls` and `ResetImeMode` with a reason. Core only, so every backend answers alike
        (`ControlCompatibilityTests`, `WinFormsControlCompatibilityImportTests`).
  - [x] `Control.Capture`: an owner-drawn control holds the mouse from a press until the release; `false` ends the
        press (`MouseCaptureChanged`, no click on the release) through `ICanvasPeer.ReleaseCapture` (Win32
        `ReleaseCapture`; GTK and Cocoa keep the implicit grab, documented); `true` without a press takes nothing
        (`ControlCaptureTests`, `WinFormsControlCaptureTests`).
  - [x] `Control.IsKeyLocked(Keys)` through `IPlatformBackend.IsKeyLocked`: Win32 the `GetKeyState` toggle bit of
        Caps Lock, Num Lock, Scroll Lock and Insert; GTK `gdk_keymap_get_caps_lock_state`/`…num_lock…`/`…scroll_lock…`
        (Insert off); Cocoa the Caps Lock flag of `+[NSEvent modifierFlags]` (the others off, a Mac has none); another
        key throws `NotSupportedException`, as WinForms (`ControlIsKeyLockedTests`, `WinFormsIsKeyLockedImportTests`).
  - [x] `ScrollableControl` members: `AutoScrollPosition`, `DockPadding`, `HorizontalScroll`, `VerticalScroll`,
        `ScrollControlIntoView` and `SetAutoScrollMargin` mapped on the base (dropped or reported with a reason on a
        control that does not scroll itself: an up-down control, a split container, a property grid, a tool strip);
        `GetScrollState`/`SetScrollState` with the WinForms `ScrollState…` bits and `AdjustFormScrollbars`, the hook
        every layout calls, on `Panel` and `Form`; public `HScrollProperties`/`VScrollProperties` constructors over a
        container's live bar. Core only, so every backend honours it (`ScrollableControlMembersTests`,
        `WinFormsScrollableControlTests`).
  - [x] `ScrollEventArgs.NewValue` settable: a `ScrollBar.Scroll` handler redirects the gesture (clamped), on the
        owner-drawn and the native bar, `ValueChanged` once with the final value; the scrolling containers ignore
        it, as WinForms (`ScrollEventNewValueTests`, `WinFormsScrollNewValueTests`).
  - [x] Assigning `Control.Parent`: moves the control through `Controls.Remove`/`Add` (events, realization), `null`
        removes it; `Controls.Add` of a control with another parent moves it and a second add of a child moves it
        last, as WinForms. The backing field replaces the auto-property's, so no new field (`ControlParentSetterTests`,
        `WinFormsParentSetterTests`).
  - [x] `LayoutEventArgs.AffectedComponent` (the affected control) and `PaintEventArgs.Dispose()` (a no-op: the
        arguments borrow their graphics); the protected `Dispose(bool)` is out of scope, the class being sealed
        (`EventArgsMembersTests`, `WinFormsEventArgsMembersTests`).
  - [x] `Control.SetVisibleCore(bool)` behind `Visible`, `Show` and `Hide` (an override vetoes or delays a change; a
        form's window is shown by `Show`/`ShowDialog`/`Application.Run`, which do not run it, so the import keeps a
        form's override with a note), and `AccessibleDefaultActionDescription` as the accessibility object's
        `DefaultAction` (sparse slots; read by GTK's ATK action, not by UI Automation or Cocoa)
        (`ControlSetVisibleCoreTests`, `WinFormsSetVisibleCoreImportTests`).
  - [x] `Controls` index and key members: `IndexOf`, `GetChildIndex` (throwing or -1), `SetChildIndex` (the docking
        order; the native children restack from the lower position on), `RemoveAt`, `this[key]`, `IndexOfKey`, `ContainsKey`,
        `RemoveByKey` and `Owner`, in Core for every backend. A control's own collection class (the collection
        constructors, `Form.ControlCollection` and the other nested ones, `CreateControlsInstance`) is out of scope
        with a reason (`ControlCollectionMembersTests`, `WinFormsControlCollectionMembersTests`).
  - [x] `Control.Invalidated` / `OnInvalidated` and `InvalidateEventArgs`: raised after every `Invalidate`, with the
        part in client coordinates, on owner-drawn, native and MDI-child controls; the arguments are reused, so an
        invalidation allocates nothing (`ControlInvalidatedTests`, `WinFormsInvalidatedTests`).
- [x] Remaining controls and types (#771): the members no other group takes (button appearance, up-down, date and
      calendar, property grid, ResX and other small types), each with a counterpart or a reason
      (`docs/winforms-api-coverage.md`).
  - [x] Buttons: `IButtonControl` in Core, which `Button` implements and `Form.AcceptButton`/`CancelButton` take, so a
        project's own control can be a dialog button; the form tells the default button through the overridable
        `Button.NotifyDefault`, which sets `ButtonBase.IsDefault` (a flag bit, no new field);
        `OnRequestCommandExecute` runs the command after `Click`; `ResetFlagsandPaint`. `FlatButtonAppearance` maps
        to the compatibility package's view onto the `Flat…` properties (`ButtonDefaultTests`,
        `WinFormsMappingTests.ApiCoverage`, the `DefaultButtons` runtime sample).
  - [x] `Border3DSide` in the compatibility package with Win32's `BF_` values, and `ControlPaint.DrawBorder3D`
        drawing only the named sides (`Middle` fills the inside, as `DrawEdge` does) (`Border3DSideTests`,
        `WinFormsMappingTests.ApiCoverage`).
  - [x] Up-downs, track and progress bars, the wheel: `UpDownBase`'s overridable editor hooks (`OnTextBoxKeyDown`,
        `OnTextBoxKeyPress`, `OnTextBoxLostFocus` through a new `ITextEditorHost` seam, `OnTextBoxTextChanged`,
        `OnTextBoxResize`, `OnChanged`), `ChangingText` and a settable `UserEdit` (bits of the existing options byte),
        `Select(start, length)`; `NumericUpDown.ParseEditText`, `BeginInit`/`EndInit` on `NumericUpDown` and
        `TrackBar`, `TrackBar.SetRange`, `ProgressBar.Increment`. `HandledMouseEventArgs` derives from
        `MouseEventArgs` (now unsealed), and an owner-drawn control's `MouseWheel` arrives as one, whose `Handled` keeps
        the turn from the containers around the control (#549). `UpDownEventArgs` is out
        of scope: no public WinForms member raises it (`UpDownHooksTests`, `WinFormsMappingTests.ApiCoverage`, the
        `SpinnerHooks` runtime sample).
  - [x] Property grid items: a `PropertyGridRow` reads as WinForms' `GridItem` (`Label`, `Value`, `Tag`,
        `GridItemType`, `GridItems`, `Expandable`/`Expanded`, `Parent`, `Select()`), with `GridItemCollection` and
        `GridItemType`; `PropertyGrid.ResetSelectedProperty` through a row's `Reset`, `CanShowCommands`,
        `ContextMenuDefaultLocation`, `DrawFlatToolbar`, the overridable sort button pictures, `SelectedGridItem` (the
        same as `SelectedRow`); an `OnSelectedGridItemChanged` override becomes `OnSelectedRowChanged`;
        `PropertyValueChangedEventArgs.ChangedItem` and WinForms' constructor. The tabs, `BrowsableAttributes`, the
        COM and designer hooks, the property-pages picture, the toolbar's `ToolStripRenderer` and
        `GridItem.PropertyDescriptor` are out of scope with reasons (`PropertyGridItemTests`,
        `WinFormsMappingTests.ApiCoverage`, the `GridItems` runtime sample).
  - [x] Bases an application derives its own types from: `BindableComponent` (its `DataBindings` follow the
        `BindingContext` set on it) and `BaseCollection` (a read-only collection over the overridden `List`), in the
        compatibility package (`WinFormsBindingCompatTests`, `DataBindingsImportTests`).
  - [x] `ITypedDataObject`: the four `TryGetData<T>` overloads as an interface, which `DataObject` implements, so a
        clipboard or drag object tested for it reads typed values (`DataObjectTests`, `WinFormsMappingTests.ApiCoverage`).
  - [x] Types without a counterpart, each out of scope with its reason: the designer's type converters (image
        index and key, link, link area, opacity, selection range), `AmbientProperties` (ActiveX), the design-time
        `IComponentEditorPageSite`, `IFileReaderService`, `RelatedImageListAttribute`, `DockingAttribute` and
        `DockingBehavior`, the Win32 `IWindowTarget` and `PreProcessControlState`, the unused `StructFormat`,
        `LinkState` and `ICommandExecutor`, the app.config `WindowsFormsSection`, `FrameStyle` and
        `OwnerDrawPropertyBag` (their only users are out of scope), `IDataGridViewEditingCell` and the shell's
        `IAsyncDropTarget`; the run-time ResX reader, writer, set, data node and file reference, which create types
        by name (the importer converts a project's .resx files instead) (`WinFormsMappingTests.ApiCoverage`).
  - [x] Labels, tips and owned forms: `Label.PreferredWidth`, the protected `RenderTransparent` (the back colour is
        not opaque; the setter changes nothing, as in WinForms), `CalcImageRenderBounds` and the overridable
        `DrawImage` the label paints its image through; `LinkLabel.PointInLink`, `OverrideCursor` (the hand over a
        link) and the public `LinkCollection` constructor; `PopupEventArgs` and `DrawToolTipEventArgs` with WinForms'
        constructors, `AssociatedWindow`, `IsBalloon`, `Font` and `DrawText(TextFormatFlags)`. `CloseReason` gains
        `FormOwnerClosing` (an owner asks its owned forms first, any one can veto, they close with it), next to
        `WindowsShutDown` and `TaskManagerClosing` from the session's end (`LabelAndTipMembersTests`,
        `WinFormsMappingTests.ApiCoverage`, the `LabelsAndTips` runtime sample).
  - [x] Calendar and date picker: `MonthCalendar.HitTest` (point or coordinates) with the nested `HitArea` (WinForms'
        values) and `HitTestInfo`, the core telling the weekday captions and the week-number column apart;
        `GetDisplayRange`, `SetCalendarDimensions`, `SingleMonthSize`, `TodayDateSet`; `DateTimePicker`'s
        `MinimumDateTime`/`MaximumDateTime` and their fields, the default colours and `PreferredHeight`. The importer
        writes `Day.Default` as the culture's first day of the week; `DateBoldEventArgs` is out of scope, no public
        member raises it (`MonthCalendarHitTestTests`, `WinFormsMappingTests.ApiCoverage`, the `CalendarPicks`
        runtime sample).
- [x] Defaults that differ (#546): a member row can carry WinForms' default (`DefaultDiffers`, optionally only
      when one of some members is set); `WinFormsDefaults` writes it into `InitializeComponent` for every control
      of the type that leaves the member unset, before the fallbacks and the rewrite, with a report entry
      (`ToolStrip`/`MenuStrip`/`StatusStrip.Dock`, `ListView.View`/`FullRowSelect`/`HideSelection`, `TreeView.FullRowSelect`,
      `DataGridView.MultiSelect`, `ComboBox.DropDownStyle`, `ComboBox.AutoCompleteSource` with a mode,
      `TextBox.MaxLength`, `TabControl.Padding`, `ButtonBase.TextImageRelation` with an image,
      `PropertyGrid.ToolbarVisible`/`PropertySort` and `TrackBar.AutoSize` (#575); the form's own
      `StartPosition` when it derives from `Form` directly, #770). The mapping test
      checks each row is mapped, compiles as WinForms code and matches `[DefaultValue]`; the converted form
      compiles, runs with WinForms' values and reopens in the designer with them set (`WinFormsDefaultsTests`);
      `winforms-import.md` lists the rows.
  - [x] A hidden strip with the written-out `Dock = Top` (dockpanelsuite `DummyDoc`'s merge menu, #655) takes no room
        at run time, as in Windows Forms; the designer shows hidden controls, so there it docks above the fill
        (`WinFormsHiddenDockedStripTests`). The visual row compares that designer render while the conversion
        does not build: 0.935, 0/1
- [x] Date controls map completely (#457): every `DateTimePicker` and `MonthCalendar` member and event of the
      issue is native (`CalendarFont` through the font conversion, `DropDownAlign` through the new
      `LeftRightAlignment` enum, the bolded-date methods by name); `MonthCalendar.SelectionRange` moved from a
      translate rule to the toolkit's own `SelectionRange` type, so code that reads it into a local converts too;
      `SetDate` stays a translate rule. The converted form compiles and runs with every value
      (`WinFormsTierTests`), and the designer lists, edits and round-trips the members
      (`DesignDateControlMembersTests`).
- [x] Scrolling containers map completely (#439): `ScrollableControl.AutoScroll`, `AutoScrollMargin`,
      `AutoScrollMinSize` and `Scroll` are native on `Panel`, `UserControl`, `FlowLayoutPanel`, `TableLayoutPanel`,
      `TabPage`, `SplitterPanel` and `Form`, and dropped with the reason on the controls WinForms does not let
      scroll (`SplitContainer`, `UpDownBase`, `PropertyGrid`, `ToolStrip`); a converted settings form with scroll
      members, a `Scroll` handler and a `ScrollToControl` override compiles and reopens (`WinFormsConversionTests`).
- [x] Spinners map (#447): `UpDownBase.BorderStyle`, `InterceptArrowKeys`, `ReadOnly`, `TextAlign` (through the
      `HorizontalAlignment` enum map) and `UpDownAlign` (through `LeftRightAlignment`), `NumericUpDown.Hexadecimal` and
      `Accelerations.Add`/`AddRange` are native, so `NumericUpDown` is fully mapped; `AutoSize`/`AutoSizeChanged` come
      with the sizing work (#438). The converted form compiles and runs with every value and the code-behind
      acceleration table (`WinFormsUpDownImportTests`); the designer lists, edits and round-trips the members
      (`DesignUpDownMembersTests`).
- [x] `ErrorProvider` maps to the toolkit component (#347): created into `components`, `SetError`,
      `SetIconAlignment`, `SetIconPadding`, `BlinkRate`, `BlinkStyle`, `Icon`, `RightToLeft` and `Tag` carried over
      (#463), `ContainerControl`, `Site` and `ISupportInitialize` dropped, `DataSource`/`DataMember` kept under `#if WINFORMS_ORIGINAL`; code-behind
      validation stays live (`WinFormsConversionTests`); a resource icon is assigned to `ErrorProvider.Icon` and
      `NotifyIcon.Icon` as an image, only a `Form` (or a class derived from one) gets `SetIcon` (#533,
      `ResourceImportTests`)
- [x] `Control.DataBindings` and `Binding` convert (#469): `DataBindings.Add`/`Clear`/`Remove`, `new Binding`,
      `BindingComplete`, `BindingCompleteEventArgs`/`BindingCompleteContext`/`DataSourceUpdateMode` and
      `DataGridView.DataMember` map as they are; a constant path Roslyn resolves (a binding source's or list's
      item type, a `DataTable`/`DataView` column, a nested path) gets compiled `MemberPath` members, a control
      property the toolkit does not bind by name a compiled `PropertyMember`; the project's classes still named at
      run time (a member name in a variable, a user control's own property) are marked `[Bindable]` partial;
      what stays unknown is reported with its file and line. The converted form compiles and binds, formats and
      writes back (`DataBindingsImportTests`)
- [x] A code-behind assignment of a setting the table drops (`DataGridView.ImeMode` in the binding-source
      sample's user control) goes and is reported as adjusted, as `InitializeComponent`'s do; a receiver or
      value with a call or a creation stays for the compiler check. A converted `Program.cs` keeps
      `[STAThread]` unguarded under the SDK's implicit usings (#626, `WinFormsRuntimeApiTests`)
- [x] A code-behind read of a property the table drops is the importer's own (#716): where NativeForms always
      behaves as one value says (`ImeMode.NoControl`, `UseCompatibleTextRendering` false; `WinFormsMemberMap.ReadsAs`)
      the read becomes that value; any other read, `?.` and property patterns included, is reported under the
      member's name with the reason it is dropped, and its statement kept under `#if WINFORMS_ORIGINAL`
      (`DroppedReadsTests`)
- [x] `DataBindings.Add` used as a value (an expression body, a local, a return) gets compiled members too (#626):
      the call that returns the binding stays and passes them as the `memberPath:`/`propertyMember:` arguments the
      toolkit's name-based `Add` takes (`DataBindingsImportTests`, `DataBindingsTests`)
- [x] Controls .NET removed convert onto their successors (#468, `WinFormsLegacy`), recognised by name and
      namespace in designer and code-behind: `MainMenu`/`ContextMenu`/`MenuItem` to `MenuStrip`/
      `ContextMenuStrip`/`ToolStripMenuItem` (`Form.Menu` docked with the layout moved down, `Shortcut` to
      `Keys`, separators, `RadioCheck` groups, `Popup`, the constructors); `ToolBar`/`ToolBarButton` to a
      `ToolStrip` with an item per style, `Pushed`/`PartialPush`, the image list, tool tips, and `ButtonClick`
      split into a `Click` handler per button or adapted; `StatusBar`/`StatusBarPanel` to a `StatusStrip` with
      labels (spring, borders, `Text` without panels, `PanelClick`); `DataGrid` with its table and column
      styles to a `DataGridView` with columns bound by `MappingName`, the data member's table, sorting,
      `CurrentCell` and a caption label. Every other member is unsupported or dropped with a reason in the
      table. `MdiList` waits on #550, `MergeType`/`MergeOrder` and `DefaultItem` on #552, and grid colours on
      #448. The converted forms compile with nothing under `#if WINFORMS_ORIGINAL` in the designer, reopen and
      behave (`WinFormsLegacyTests`).
- [x] The removed menus' remaining members convert (#762): `MdiList` to the strip's `MdiWindowListItem`,
      `MergeType`/`MergeOrder` (and `MenuMerge`) to `MergeAction`/`MergeIndex`, `GetForm` to `FindForm`, `Parent`
      to the owner item or strip, `MenuItems[i]` read as the menu item, `foreach` over `MenuItems` without the
      separators, `MenuItems.Add(text, items)`, `Menu` typed as `object`, and overrides of `OnPopup`,
      `OnInitMenuPopup` and `OnCollapse` moved to the successors' hooks; `IsParent`, `Mnemonic`, `DefaultItem`,
      `MdiListItem`, `GetMainMenu`, `GetContextMenu`, `CloneMenu`, `MergeMenu`, `FindMergePosition` and a context
      menu's `Name` come from the compatibility package (`MenuCompat`), which the converted project then
      references. The code compiles with nothing under `#if WINFORMS_ORIGINAL` and behaves
      (`WinFormsLegacyTests.Menus`).
- [x] The removed status bar's remaining members convert (#762): a panel that neither springs nor fits its
      contents is a fixed-width label (its `Width`, 100 unless set, raised to `MinWidth`), `Alignment` becomes
      `TextAlign` (which `StatusStrip` honours once set), `Panels` the strip's `Items`, `Parent` the strip,
      `AutoSize` and `BorderStyle` in code the label's spring, size and border (read back as the compatibility
      package's `StatusBarPanelAutoSize`/`StatusBarPanelBorderStyle`), `new StatusBarPanel()` a 100-pixel sunken
      label, `BeginInit`/`EndInit` dropped, `StatusBarPanelClickEventArgs` the item-clicked arguments and an
      `OnPanelClick` override one of `OnItemClicked`, which a strip now calls for every click; `MinWidth` in
      code comes from the compatibility package (`StatusBarCompat`). The code compiles with nothing under
      `#if WINFORMS_ORIGINAL` and behaves (`WinFormsLegacyTests.StatusBar`, `StatusStripTests`).
- [x] Removed controls in every shape of code (#1020): members that translate to other statements do so in
      expression-bodied methods, constructors, setters, local functions and lambdas and in statements without braces,
      as a block where one statement becomes several; the eight-argument `MenuItem` constructor, also called as
      `base(…)`, sets the item up through `MenuCompat.SetUp`; `ShowPanels` in code, on a bar held in a local too,
      comes from the compatibility package, and a `StatusBar` created in code shows its `Text` until it is set
      (`WinFormsLegacyTests.CodeShapes`, `WinFormsStatusBarCompatTests`).
- [x] Removed controls in object initializers and as base classes (#1054): `new MenuItem { MergeOrder = 3,
      Shortcut = Shortcut.CtrlO }`, `new StatusBarPanel { AutoSize = StatusBarPanelAutoSize.Spring }` and
      `new StatusBar { Panels = { … } }` set the successors' members, and the items of a `MenuItems`, `Buttons` or
      `Panels` initializer become the items `Add` makes of them; a member with nothing to set is left out and
      reported. A class deriving from `MenuItem` calls the `ToolStripMenuItem` constructor for `base(text, onClick[,
      shortcut])` and `base(text, items)`; members of a removed menu, tool bar or status bar a class inherits convert
      with `this.` and without it, also through a base class of the project; a class deriving from `StatusBar`
      shows its `Text` until `ShowPanels` is set. Verified by converted classes that compile and run
      (`WinFormsLegacyTests.Initializers`).
- [x] Removed controls in event code, `DataGrid` subclasses and target-typed `new()` (#1124). Verified by converted classes that
      compile and run (`WinFormsLegacyTests.StatusBar`, `.DataGridClasses`, `.Initializers`)
  - [x] `bar.PanelClick += h` and `-= h` in plain code subscribe `ItemClicked`, also a lambda or an anonymous method;
        `e.StatusBarPanel` is `e.ClickedItem`, `e.Button` and `e.Clicks` the left button and one click, a handler that reads more of them gets the original arguments (#1135),
  - [x] a class deriving from `DataGrid`, itself or through a class of the project, has the members it inherits converted with and
        without `this.`, and `OnRowHeaderClick` and `OnScroll` override their successors; a grid of such a class on a form is set
        up as a `DataGrid` is. A new table style a method adds to the grid is folded into it, and the columns read their
        `MappingName` through the compatibility package. Code that uses the caption, sorting per grid, the scroll bars or
        the cell editing hooks keeps the grid (#1135),
  - [x] `new()` takes the type of the variable, field, property, parameter, collection or result it is for; where no declaration of the
        project tells it, the report asks for the type.
- [x] The rest of the removed `DataGrid`, panel clicks of every button, `new()` in lambdas (#1135). By how many public C# files on GitHub use a
      member: `DataMember` 1460, `TableStyles.Add` 583, `CaptionVisible` 343, `AllowSorting` 256, `CaptionText` 244,
      `PreferredColumnWidth` 179; of overrides, a column's `Commit` 182, `Paint` 132, `GetColumnValueAtRow` 125, `Edit` 86 and the
      grid's `ColumnStartedEditing` 29; `ListManager` 9, the scroll bars 2. Verified by converted classes that compile and run
      (`WinFormsLegacyTests`) and by the package's own tests (`WinFormsDataGridCompatTests`, `WinFormsStatusBarCompatTests`)
  - [x] a project whose code uses a member only the original grid has (one of these outside what `InitializeComponent` restructures, or a class deriving
        from a column style) keeps its `DataGrid`, table styles and column styles as the compatibility package's classes of these names, with
        `InitializeComponent` unchanged but for the namespaces; any other project gets the plain `DataGridView` as before,
  - [x] a `DataMember` set in code names the table on either grid; one that names a relation (`Customers.Orders`) keeps the grid, which
        shows the rows of the parent list's current one,
  - [x] a file names the removed controls without a `using` of its own: a `global using`, a `Using` item or `ImplicitUsings` of the project,
        the other half of a partial class or fully qualified names; a type or alias of the project by such a name stays its own,
  - [x] the designer knows the package's `DataGrid` in a project that references the package, restored or not, and leaves it out of the toolbox
        (`ProjectCatalogTests`),
  - [x] the package's `DataGrid` is a `DataGridView` that shows the caption inside its bounds, sorts by `AllowSorting`, gives columns without a
        width `PreferredColumnWidth`, applies the table style whose `MappingName` is the table shown, and has `ListManager`, `VertScrollBar`
        and `HorizScrollBar`,
  - [x] a class deriving from `DataGridTextBoxColumn`, `DataGridBoolColumn` or `DataGridColumnStyle` paints, reads, edits and commits its cells through its
        overrides of `Paint`, `GetColumnValueAtRow`, `SetColumnValueAtRow`, `Edit`, `Commit`, `Abort` and `ConcedeFocus`; a class deriving from
        `DataGrid` has its `ColumnStartedEditing`, `CreateGridColumn`, `GridHScrolled` and `GridVScrolled` called and can call `ProcessGridKey`,
  - [x] navigation to related rows is that of the package's grid (#1136),
  - [x] `PanelClick` of a project that reads the button, the clicks or the position runs for every button, with those values
        (`StatusBarPanelClickEventArgs` of the compatibility package); other projects keep `ItemClicked`,
  - [x] `new()` in a lambda takes the type of the delegate's result or of what the lambda assigns, for the project's delegates, `Func<>`, `Action<>`,
        `Predicate<>`, `Lazy<>` and event handlers,
  - [x] Visual Basic: a `Boolean` beside a `Byte`, a `Short` or another `Boolean` computes in `Short`, beside an `SByte` in `SByte`
        (Visual Basic Language Specification, 11.13.2), and overflows there; a shift of a late-bound sum drops the bits of the type the
        sum has widened to (`VbArithmeticTests`).
- [x] Owner-drawn status panels (#762): `ToolStripStatusLabel.OwnerDraw` and `StatusStrip.DrawItem`
      (`StatusStripDrawItemEventArgs`: the panel and the bounds inside its border, clipped, allocation-free). The
      removed `StatusBarPanel.Style`, `StatusBar.DrawItem`, `OnDrawItem` and `StatusBarDrawItemEventArgs` convert
      onto them (`StatusStripTests`, `WinFormsLegacyTests.StatusBarDrawing`).
- [x] The removed menus' owner draw, `Select`/`PerformSelect`, `BarBreak`/`Break` and a context menu's `RightToLeft`
      convert (#762) onto the menu capabilities of §7.6: `Select` is `Highlighted`, `PerformSelect` `PerformHighlight`,
      an `OnSelect` override `OnHighlighted`, the rest keeps its name (`WinFormsLegacyTests.MenuDrawing`, which opens the
      converted menu on the headless backend).
- [x] The removed tool bar's remaining members convert (#762): without `TextAlign = Right` a button with an image
      and text stacks them (`ImageAboveText`), `ButtonSize` sizes every button but the separators, `Buttons`
      becomes `Items`, `ImageSize` the `ImageScalingSize`, a button's `Rectangle` its `Bounds` and `Parent` the
      strip, `Style` in code reads the item's kind and toggles `CheckOnClick`, `ToolBarButtonClickEventArgs` the
      item-clicked arguments and an `OnButtonClick` override one of `OnItemClicked`; `AutoSizeChanged` maps, and
      `Appearance`, `TextAlign`, `ButtonSize` and the `ToolBarAppearance`/`ToolBarTextAlign`/`ToolBarButtonStyle`
      enums come from the compatibility package (`ToolBarCompat`). The code compiles with nothing under
      `#if WINFORMS_ORIGINAL` and behaves (`WinFormsLegacyTests.ToolBar`).
- [x] Tool strip border and drop-down hook (#762): `ToolStrip.BorderStyle` (`FixedSingle` a line, `Fixed3D` a sunken
      two-pixel edge; items, grip and overflow button keep inside, an auto-sized bar grows by it; kept with the
      strip settings) and `ToolStrip.ItemDropDownOpening`/`OnItemDropDownOpening` before a button's drop-down opens.
      The removed `ToolBar.BorderStyle` and an `OnButtonDropDown` override convert onto them
      (`ToolStripBorderTests`, `WinFormsLegacyTests.ToolBarBorder`).
- [x] The removed `DataGrid`'s remaining members convert (#762): `BackgroundColor`, `BorderStyle`,
      `GridLineColor` and the header, selection, back and fore colours (of the grid and its table style) to
      `BackgroundColor`, `GridColor` and the default, column header and row header cell styles, with their
      `Reset…` methods and change events; `grid[row, column]` and `grid[cell]` to the cell's `Value`;
      `CurrentCell` to and from a `DataGridCell`; `VisibleRowCount`, `VisibleColumnCount`,
      `FirstVisibleColumn`, `Scroll`, `CaptionVisibleChanged` (the caption label's `VisibleChanged`),
      `HitTestInfo.Row`/`Column` and `HitTestType`; the folded table style, also as `TableStyles[i]`, to the grid
      and its `GridColumnStyles` to `Columns`; a subclass's `CancelEditing`, `ResetSelection` and
      `RowHeaderClick`. `DataGridCell`, `DataGridLineStyle`, `DataGridParentRowsLabelStyle`, `GridLineStyle`,
      `HitTest(Point)`, `GetCellBounds(cell)`, `GetCurrentCellBounds`, `BeginEdit`/`EndEdit` with a column
      style, `IsSelected`, `UnSelect` and `IsExpanded` come from the compatibility package (`DataGridCompat`).
      A column's `WidthChanged`, `ReadOnlyChanged`, `AlignmentChanged` and `HeaderTextChanged` run from the grid's
      `ColumnWidthChanged`, `ColumnStateChanged`, `ColumnAlignmentChanged` and `ColumnHeaderTextChanged` for that
      column, and the column styles' `CollectionChanged` is that of `Columns`. The settings of parent rows and links are dropped, as
      `DataGridView` shows one table; code that navigates keeps the grid (#1136). The code compiles and behaves (`WinFormsLegacyTests.DataGrid`). Custom
      column styles' painting and editing contract and `PropertyDescriptor` members are those of the kept grid (#1135).
- [x] The compatibility package's `DataGrid` navigates to related rows (#1136), as dotnet/winforms v3.0.0 did. By GitHub search beside
      `DataGrid`: `Relations.Add` 173, `AllowNavigation = false` 135, `NavigateTo` 69, `NavigateEventHandler` 42, `NavigateBack` 37, `Expand(-1)` 10
      (`WinFormsDataGridRelationTests`, `WinFormsLegacyTests.GridNavigation`)
  - [x] a row of a table with child relations (or of a list whose items have lists) has an expander in its header; expanded it shows one
        link per relation below its cells, in `LinkColor`, `LinkHoverColor` under the pointer; `Expand(row)` and `Collapse(row)` do the
        same, -1 for all rows, and `IsExpanded(row)` tells; a row that is not there throws,
  - [x] a data set without a `DataMember` shows one row whose links are its tables,
  - [x] a click on a link, or `NavigateTo(row, relation)`, shows the rows of the relation in the style of their table, with the row left above
        them as a parent row; `DataMember` is the path to them, the edit of the row is stored first and a refused one keeps the grid where it is,
  - [x] the back button of the caption, Alt+Left or `NavigateBack()` returns to the row, with its place, its columns and the expanded rows; a
        new `DataSource` or `DataMember` forgets the parent rows; `Navigate` tells the direction, `BackButtonClick` the button,
  - [x] each parent row shows its table and its fields as `ParentRowsLabelStyle` says, in `ParentRowsBackColor` and `ParentRowsForeColor`,
        with arrows where they do not fit; `ParentRowsVisible`, the second caption button (`ShowParentDetailsButtonClick`) and
        Ctrl+PageUp/Ctrl+PageDown hide and show them, and `HitTest` finds them,
  - [x] keys: Tab from the last column goes through the links of the row, Enter follows one, F5 expands or collapses the row, Ctrl+Plus and
        Alt+Down all rows, Ctrl+Minus and Alt+Up collapse them,
  - [x] `AllowNavigation = false` shows neither expanders nor links, collapses the rows and takes the back button away,
  - [x] rows, editors, custom columns, scrolling, hit testing and row resizing of a grid keep to the cells of an expanded row, and a grid
        without expanded rows pays nothing for it,
  - [x] a project whose code navigates, handles the navigation or relates its tables while a grid of it allows navigation keeps its grid, and
        the report no longer asks for attention; `AllowNavigation = false` alone converts to the plain `DataGridView`.
- [x] What #1136 left open for the `DataGrid` (#1153; `WinFormsLegacyTests.GridNavigation`, `WinFormsDataGridRelationTests`,
      `WinFormsDataGridAccessibilityTests`)
  - [x] a project that binds a grid to a `DataSet` (or its `DefaultViewManager`) without a `DataMember` keeps the grid, which shows one row whose
        links are the tables; with a table named, or `AllowNavigation = false`, it converts to the plain `DataGridView`,
  - [x] a project that reads a schema into a `DataSet` at run time (`ReadXmlSchema`, `ReadXml`, `InferXmlSchema`) while a grid allows navigation
        keeps the grid; tables and relations that come to a bound data set, or go, change the links (`CurrencyManager.MetaDataChanged`),
  - [x] accessible elements: a row expands and collapses by its default action and has a link per relation after its cells, invisible until it is
        expanded; the parent rows are a list whose items tell the table and the fields, and whose action goes back; the caption's two buttons are
        push buttons; all with name, role, state, bounds, focus and hit testing, and the grid tells of what expands and where the focus is,
  - [x] navigation members have no meaning on a plain `DataGridView`, which shows one table: a call on a grid reached in any way (`grid?.Expand(-1)`,
        a pattern's, a loop's or a `dynamic` variable) keeps the grid, the members never convert to calls without effect, and those of
        `DataGridCompat`, kept for projects converted before, are obsolete and the compiler says why.
- [x] The obsolete `Form.Closing` and `Form.Closed` events convert (#620): they become `FormClosing` and
      `FormClosed` in designer and code-behind (also subscribed without `this.`), and the existing handler binds
      unchanged because `FormClosingEventArgs` is a `CancelEventArgs` (`WinFormsConversionTests`; corpus
      `gridpainter-vb`).
- [x] Fallback policy (#236, `WinFormsFallbacks`): placeholder `Panel` with name, bounds, docking and children
      and `[MigratedFrom]` for a control without a counterpart; components without one kept under
      `#if WINFORMS_ORIGINAL`; unsupported and dropped `InitializeComponent` statements moved to
      `partial void OnUnsupportedWinFormsMembers()` in the code-behind under `#if WINFORMS_ORIGINAL` (in the
      designer's own class: a class of that name in another namespace is left alone, #620); code-behind
      uses of missing members guarded in place; the form still compiles (tested with Roslyn). A statement that
      names a missing component, and an `if`, loop, `switch`, `using` or `lock` whose condition or expression
      uses one, is guarded whole (#600, `WinFormsFallbacksTests`).
- [x] Guarding the unbraced body of an `if`, `else`, loop, `using`, `lock`, `fixed` or label wraps it in a
      block first (`if (…) {` `#if WINFORMS_ORIGINAL` … `#endif` `}`), so the file parses with the symbol
      defined and undefined; a syntax error in a converted file whose original parsed is reported as a
      converter fault (#587, `WinFormsFallbacksTests`, `WinFormsConversionTests`).
- [x] `MigrationReport` (#236): mapped, adjusted, fallback and needs-attention entries with file, line, original
      code and where it moved; Markdown and JSON with a JSON Schema checked by a test; `nativeforms-designer
      report <file>` shows it as a filterable grid that opens the entry's file.
- [x] Project import (#237): read C# projects and .sln/.slnx solutions, convert legacy and SDK
      projects to net10.0, preserve explicit file lists, nesting, icons, manifests, assembly attributes,
      project references and custom build steps, and replace packages.config with PackageReference.
      Stage a separate copy by default. In-place import makes a sibling backup before replacing files.
- [x] Converted projects reference the toolkit packages released with the importer (#1185): the build compiles in the versions
      `version.pl` stamped into the ten package projects, and WinForms and markup imports reference exactly those. A build
      from a checkout references the last released set and reports a package that nuget.org does not have;
      `ProjectImportOptions.PackageVersion` wins over both (`ToolkitPackagesTests`). A test run by hand after a release
      compares that set with the newest versions on nuget.org (`TestCategory=NuGet`).
- [ ] A CI job checks the released set against nuget.org: every package exists, and the converted fixtures compile against it (#1185).
- [x] Converted executables get an application manifest (#602): a project that names none and has no
      `app.manifest` gets one with the Common-Controls 6.0 dependency, per-monitor v2 DPI awareness and the
      supported-OS list, in place of the dropped `EnableVisualStyles`/`SetHighDpiMode` (`ProjectImportTests`).
- [x] Read sources in any encoding (#586): C#, resx, project and settings files with a byte-order mark,
      UTF-16 without one, an XML-declared code page, UTF-8, else the project's `CodePage` or
      `ProjectImportOptions.LegacyCodePage` (Windows-1252); staged as UTF-8 (with a byte-order mark when the
      original had one) and reported with the encoding read; an undecodable file is reported and skipped
      instead of ending the import (`SourceEncodingTests`). The command line chooses the code page by number or
      name, `--code-page 1253` or `--code-page shift_jis` (#600, `ImportCommandTests`).
- [x] Visual Studio .NET 2002/2003 projects (#590): `<VisualStudioProject>` C# projects, from the project or a
      format 8.00 solution, become SDK projects: settings, per-configuration properties, explicit items with
      `SubType`/`DependentUpon`/`Link`, references, project references by GUID within the tree; COM references,
      unknown GUIDs and build events are reported; a wildcard `AssemblyVersion` turns `Deterministic` off. Their
      `ToolTip.SetToolTip` calls are designer-editable extender properties (`VisualStudio2003ImportTests`).
- [x] Visual Basic projects of Visual Studio .NET 2002/2003 (#590): `<VisualStudioProject><VisualBasic>` `.vbproj`
      files go through the same reader and then the Visual Basic conversion, with their `Option` settings, project
      `Imports`, constants and startup object (`OptionInfer` off, as before Visual Basic 9); references by GUID work
      between C# and Visual Basic projects in both directions, and projects convert in reference order. A form's own
      `Shared Sub Main` stays the entry point. A file linked from outside the selected folder comes along
      (`VisualStudio2003ImportTests`).
- [x] Visual Basic projects (#474): accept a `.vbproj` and solutions that contain one, and convert it to
      C# before the WinForms import with the importer's own lexer, parser and converter (no Visual Basic
      compiler, no third-party converter). Comments, regions and `#If` (evaluated with the project's
      constants) are kept; `Handles`/`WithEvents`, events, modules, default form instances, `My.*`, the
      application framework (`Program.cs`), parameterized properties, `Static` locals, upper-bound arrays,
      `Select Case` ranges, `With`, `On Error` in its two safe shapes, and VB's operator and conversion
      semantics (`/`, `\`, `&`, `Like`, rounding to even) convert; a Roslyn repair pass settles what needs
      types. The rest stays as VB under `#if VISUALBASIC_ORIGINAL`, reported with file and line, as are
      late-bound calls. Supported subset in `docs/visual-basic-import.md` (`VbLexerTests`, `VbParserTests`,
      `VbConversionTests`, `VisualBasicImportTests`; corpus `names-vb`, `sudoku-vb`, fctb `TesterVB`).
- [x] Visual Basic extension methods convert (#620): an `<Extension>` method becomes a C# `this` parameter
      (`this ref` for `ByRef`), without the attribute C# rejects, and runs as before (`VbConversionTests`).
- [x] Visual Basic `Imports` of a module or class converts (#620): it becomes `using static`, so its shared
      members and nested types resolve as in Visual Basic (`VbConversionTests`; corpus `rct2launcher-vb`).
- [x] The project-wide `Imports` of a Visual Basic project reach a file that holds only assembly attributes (#758):
      `<Assembly: CLSCompliant(True)>` compiles under the project's `Imports System` (`VbConversionTests`).
- [x] Visual Basic `Exit Try`, the `Mid` statement and the `Error` statement convert (#620): a `goto` past the
      `try` (through `finally`), `StringType.MidStmtStr` and `ProjectData.CreateProjectError`, run to the same
      results (`VbConversionTests`; corpus `rct2launcher-vb`).
- [x] Visual Basic 14 multi-line string literals convert (#620): a string spans line breaks and keeps them; one
      never closed still ends at its line, so the lines after it read (`VbLexerTests`, `VbConversionTests`;
      corpus `passbycode-vb`).
- [x] Visual Basic application framework events (#620): `Startup` (command line, cancel), `Shutdown`,
      `UnhandledException` (`ExitApplication`), `StartupNextInstance` (the second start's command line over a
      named pipe, `BringToForeground`) and `NetworkAvailabilityChanged` are raised by the generated `Program.cs`
      and its part of `My.MyApplication`, with the event arguments declared in `My`; reported per event
      (`VisualBasicImportTests`; corpus `cncviewer-vb`, `basicbrowser-vb`).
- [x] Visual Basic `ShutdownMode` `AfterAllFormsClose` (#620): the generated `Program.cs` runs an
      `ApplicationContext` that hands the main form on to another open form when it closes, so the application ends
      with its last form; reported Adjusted (`VisualBasicImportTests`).
- [x] Visual Basic array lower bounds (#620): `Dim a(0 To n)` converts; another lower bound is the Visual Basic
      .NET error BC32059 (Visual Basic 6 code that never compiled), kept and reported as such (`VbConversionTests`).
- [x] Visual Basic `MsgBox` with the style as a number converts (#620): `MsgBox("x", 4 + 32)` or `&H40` becomes
      `MessageBox.Show` with the buttons and icon those flags name; a flag `MessageBox` lacks keeps the reported
      `Interaction.MsgBox` with the number cast, so it compiles (`VbConversionTests`; corpus `passbycode-vb`).
- [x] Visual Basic `ReDim Preserve` of a multi-dimensional array converts (#620): `Utils.CopyArray` into the new
      array, as the Visual Basic compiler emits it, keeping the elements and refusing a change to any but the
      last dimension at run time as Visual Basic does (`VbConversionTests`).
- [x] Visual Basic `On Error` in the shapes real code uses converts with Visual Basic's meaning (#620): statements
      may come before it; `On Error Resume Next` reaches into `If` blocks (a failing condition enters its block),
      declarations with values (a failed one keeps the default) and `Return` (a failed one returns the current
      value); an `On Error GoTo` handler may `Resume` at an exit label; `Err` is the runtime's, set and cleared as
      the Visual Basic compiler does. Results agree with the same code compiled by `vbc` (`VbConversionTests`;
      corpus `terraingen-vb`).
- [x] Visual Basic `CallByName` with a literal member name becomes the typed member access (#620): `Get` reads,
      `Let`/`Set` assign, `Method` calls, with the results vbc gives; `CallByName` with a computed name and
      `CreateObject`/`GetObject` are reported as not trim/NativeAOT-safe, with replacements for common ProgIDs
      (`VbConversionTests`).
- [x] Visual Basic `My.X` where the project declares `X` in its own `My` namespace (`My.MyApplication`, a module)
      converts as that type, not as a runtime `My` member (#620) (`VbConversionTests`).
- [x] Visual Basic XML literals convert (#620): elements, documents, comments, CDATA sections and processing
      instructions with `<%= %>` holes become the LINQ to XML tree Visual Basic builds (whitespace-only text
      dropped, a `Nothing` attribute left out, `<a></a>` non-empty, `xmlns` and `Imports <xmlns:p>` prefixes
      resolved); an attribute such as `(<Out> x` stays an attribute (`VbLexerTests`, `VbParserTests`,
      `VbConversionTests`; corpus `giftomp4-vb`).
- [x] Visual Basic XML axis properties and `GetXmlNamespace` convert (#620): `.<a>`, `...<a>`, `.@a` (read and
      assigned) become `Elements`, `Descendants`, `Attribute`/`SetAttributeValue` with the imported namespaces, a
      sequence's `.Value`, `.@a` and `(i)` act on its first element or `ElementAtOrDefault`, and `GetXmlNamespace(p)`
      becomes `XNamespace.Get`, with the results vbc gives (`VbLexerTests`, `VbParserTests`, `VbConversionTests`).
- [x] Visual Basic tuples convert (#1029): tuple types with and without element names, arrays, generics and nullables of
      them, and tuple literals with named and inferred elements, whose values convert to the types the tuple declares.
      Results agree with the same code compiled by `vbc` (`VbTupleTests`).
- [x] Visual Basic query expressions convert (#758), those over XML axis properties included: every clause of the
      language (`From`, `Aggregate`, `Where`, `Let`, `Select`, `Order By`, `Distinct`, `Skip`, `Take`, `Skip While`,
      `Take While`, `Join`, `Group Join`, `Group By … Into`) becomes a C# query expression, or a call of the operator
      where C# has no clause; the range variables' declared types convert the elements, `q(i)` is
      `ElementAtOrDefault(i)`, and a query over several lines ends where Visual Basic ends it. Results agree with the
      same code compiled by `vbc` (`VbQueryTests`, `VbParserTests`, `VbLexerTests`).
- [x] Visual Basic code around queries that C# types more strictly converts (#1029): an enum compared or computed with a
      number, a string or another enum uses its number; a lambda that a query, a `Let` or another lambda returns gets its
      delegate type; a range variable or a value without a place passed `ByRef` is passed as a copy. Results agree with
      the same code compiled by `vbc` (`VbComparisonTests`, `VbQueryTests`).
- [x] Visual Basic comparisons of an `Object` compare at run time by the values' types (#1029): the converted code calls
      `LateBound.Equal`, `Less`, … of the compatibility package, whose results agree with the Visual Basic runtime for
      every pair of the types it compares, without reflection; `Select Case` on an `Object` and `Option Compare Text`
      included. `Is` stays a comparison of references, a comparison of known types stays an operator, and a class
      library that needs only this gets only that package (`LateBoundTests`, `VbComparisonTests`, `VisualBasicImportTests`).
- [x] Visual Basic operators convert their operands (#1056): `+`, `-`, `*`, `/`, `\`, `Mod`, `^`, `And`, `Or`, `Xor`,
      `Not`, shifts and `&` on an `Object` compute at run time through `LateBound`, whose results and result types agree
      with the Visual Basic runtime for every pair of the types it computes with; a string beside a number is the number
      it holds, an enum its number, `True` -1; a compound assignment converts its result (`LateBoundTests`, `VbOperatorTests`).
- [x] Visual Basic `ByRef` arguments that C# cannot pass by reference (#1056): a property or a variable of another type is
      copied into a local and written back after the call, in Visual Basic's order; a `For Each` variable the loop changes
      gets a variable of its own (`VbOperatorTests`).
- [x] Visual Basic `Select Case` labels that are no constants, repeat or have another type than the selector (#1056):
      comparisons that convert the label to the selector's type, as `vbc` does, also in parentheses (`VbOperatorTests`,
      `VbNameTests`).
- [x] Visual Basic names, calls and default properties resolve as `vbc` resolves them (#1056): types nested in a module are
      found without its name and come before promoted members, private members of a module do not hide others, a method
      without parentheses is called, also beside `Is Nothing`, omitted optional `ByRef` arguments get a local, handlers with convertible parameters
      are adapted, and an initializer that reads the instance runs in the constructor in declaration order. The file's own
      imports come before the project's, `_X` is the field behind an auto-implemented property, `Finalize` a finalizer,
      and a member named like its type is renamed. Code an `#If` switches off is completed with the types it has when it
      is on (`VbNameTests`).
- [x] Visual Basic `Char` values join to a `String` with `+` and `&`, `UCase` and `LCase` of a `Char` and `Char?` included
      (#1056): results agree with the same code compiled by `vbc` (`VbNameTests`).
- [x] The converted program starts the form the original starts (#1056): the one `Application.Designer.vb` assigns, else the
      one `Application.myapp` names below the root namespace, else the `StartupObject` by its full name, also where
      several namespaces have a form of that name (`VisualBasicImportTests`).
- [x] A Visual Basic project that references another one converts against its converted code (#1056): the referenced
      project comes first, so spelling, calls and renamed members agree across projects (`VisualBasicImportTests`).
- [x] Visual Basic `o(i)` on an `Object` reads and stores by the type of the value at run time through `LateBound.Index`
      and `SetIndex`, with the results of the Visual Basic runtime for arrays, strings, lists, dictionaries, name-value
      collections and data rows (#1056) (`LateBoundTests`, `VbNameTests`).
- [x] Members Visual Basic calls on an `Object` bind without reflection (#1069), decided from the values the project
      stores: assignments, arguments of every caller, results, the elements of untyped collections, the argument of
      `RaiseEvent`, and the control whose event a handler is attached to. In this order
  - [x] a local or private field all of whose values have one type is declared with it (`VbLateMemberTests`),
  - [x] an `Object` whose values have one type, or take the member from one base type, is cast to it; a structure is changed
        in its box, as Visual Basic does,
  - [x] for several types, or a value from outside the project (then the types the project turns into an `Object`
        somewhere and those of the projects it references, else those it declares or uses), the file gets a method `LateMembers.X(o)` that tests each type and
        throws what the Visual Basic runtime throws for any other (`LateBound.Missing`),
  - [x] what stays undecided keeps its line and is reported with the reason: a COM object with its ProgID and
        what replaces it, a member that is not public, an overload that depends on the run-time type of an argument, an anonymous
        type, a type that is missing from the project, a member no known type has, a call with a lambda no method takes,
  - [x] integers of such a member compute as on an `Object` (#1123): `+`, `-`, `*` and unary `-` widen to `Long` (beyond it through
        `LateBound`) until something converts them, which overflows with and without integer checks,
  - [x] `For Each` runs over an `Object`, and converts its elements to the declared type (#1123),
  - [x] a library that finds a member only on its own types is reported when a project that references it uses a type of its
        own with that member as an `Object` (#1123).
        Converted programs print what the `vbc`-compiled original prints (`VbLateMemberTests`, `VbNameTests`, `VisualBasicImportTests`).
- [x] Integer arithmetic and conversions of a Visual Basic project overflow as before (#1123): Visual Basic checks them
      unless the project sets `RemoveIntegerChecks`, C# only under `CheckForOverflowUnderflow`
  - [x] the project gets `CheckForOverflowUnderflow`, per configuration where `RemoveIntegerChecks` is, also from
        `Directory.Build.props`; a project that removes the checks stays without them, so a hash that wraps still does. The
        report says that the switch counts for C# code added to the project later,
  - [x] what never throws in Visual Basic does not throw in the converted code: `Not` and `<<` on `Byte`, `SByte`,
        `Short` and `UShort` drop bits (`unchecked`), `ChrW` takes a negative code, `True` is the largest unsigned value,
  - [x] a result on small integers has Visual Basic's type: `Byte + Byte` is a `Byte` that overflows at 256, where C# adds
        two `int`; `Byte << 9` shifts by one,
  - [x] without checks, conversions keep the low bits (`CInt` of a `Long`, a constant that does not fit), and an `IntPtr`
        still throws.
        Results agree with the same code compiled by `vbc` with either setting (`VbArithmeticTests`, `VisualBasicImportTests`).
- [x] Visual Basic full-width punctuation, a line break after the dot in a type name and `? _` before `.Member` are read
      (#1056) (`VbLexerTests`, `VbParserTests`).
- [x] Visual Basic P/Invoke as source-generated P/Invoke (#620): a `Declare` or a `<DllImport>` method becomes
      a `[LibraryImport]` `static partial` method in a partial type, with the marshalling the runtime gave it
      (a `Declare`'s `SetLastError`, the exact entry point for `Ansi`/`Unicode`, the `A`/`W` export the runtime
      looked up in a Windows library, ANSI or UTF-16 strings, Win32 `BOOL` booleans); the project gets
      `AllowUnsafeBlocks`. Parameters the generator cannot marshal (`StringBuilder`, `Object`, delegates, a
      `Declare`'s `ByRef String`, structures with references) and settings it has no counterpart for
      (`CallingConvention`, …) keep a `static extern` `[DllImport]`, reported (`VbDeclareTests`,
      `VisualBasicImportTests`; corpus `passbycode-vb`).
- [x] Visual Basic `If` statements on one line read as `vbc` reads them (#1029): a colon after `Then` starts a block that
      ends with `End If`, `For`, `While`, `Do`, `Using`, `With`, `SyncLock` and `Select Case` blocks stand inside a
      single-line `If`, `Else x = 1` starts the last branch of a block `If`, and `Else :` leaves the branch of a
      single-line one empty (`VbIfLineTests`).
- [x] Visual Basic report locations (#620): an entry of a converted `.vb` file names its `.vb` line and the
      line of the converted `.cs` file (`convertedTo`). The report window opens that line, because the `.vb`
      file is gone. An entry of a converted `.cs` file names the `.vb` line it came from (`convertedFrom`).
      The tags the converter writes per line follow the repair pass and the C# import through a Myers line
      diff (`LineMatchTests`, `VisualBasicImportTests`, `MigrationReportWindowTests`,
      `WinFormsFallbacksTests`).
- [x] Visual Basic `End` shuts down in order (#620): it becomes `Application.Exit()` then `Environment.Exit(0)`,
      so the open forms hear `FormClosing`/`FormClosed` before the process ends; reported as adjusted, with the
      `Finally` blocks still skipped as in Visual Basic (`VbConversionTests`, `ApplicationExitTests`).
- [x] WinForms C# conversion (#238, #239). Read designer files and code-behind as a project, keep
      layout and scaling, wire events and components, map grid columns, bind typed source properties
      and register the backends at startup. Check the result with Roslyn and report unsupported APIs.
- [x] Keep compiler diagnostics relative to the converted tree when the system temporary directory or
      output path has linked ancestors, including nested aliases (`ImportCommandTests`).
- [x] Preserve clickable WinForms labels with the pinned packages. Surface CA1416 platform
      warnings in the migration report even when the converted project builds successfully.
- [x] Keep the project's analysis settings in the converted project and report each as carried over; the
      check build runs with `AnalysisMode=Default` and without warnings as errors (a rule set dropped), so a
      heavy analyzer configuration neither fails nor stalls it while CA1416 still runs; a build time limit
      records `Build timeout` and the import completes (#736, `ImportCommandTests`; corpus `jellyfin-tray`).
- [x] Generate typed settings from Settings.settings and app.config, including defaults, application
      and user scope, JSON save and reload, and a report for custom providers (#240).
- [x] A hand-written `ApplicationSettingsBase` subclass (#578): its `[UserScopedSetting]`/`[ApplicationScopedSetting]`
      properties with `[DefaultSettingValue]` keep their `this["Name"]` accessors over a generated, reflection-free
      store (`Save`, `Reload`, `Reset`, `Upgrade`, JSON like #240, colours included); the base-class members the store
      does not serve are reported (`SettingsImportTests`; the wide `settings` sample builds).
- [x] Convert WinForms resource managers, localized forms, application accessors, bitmap and icon
      bytes and ImageList streams into typed resources (#238, #240). Verify a real WinForms stream,
      alpha masks, named PNGs, generated C#, neutral and translated captions, and damaged resources.
- [x] A form's resources read outside `InitializeComponent` (#755): given a constructor or method that makes its own
      `ComponentResourceManager(typeof(Form1))`, when the form is imported, then each `GetObject`/`GetString` with a
      literal name becomes the value (typed image bytes, text, a serialized object as code) and the idle manager goes;
      any other read is reported, because no manifest resource is embedded (`ResourceImportTests`).
- [x] A `ResourceManager` the code builds itself over a converted `.resx`
      (`new ResourceManager("App.Resources", assembly)`, `new ResourceManager(typeof(Resources))`) reads
      the generated accessor's `ResourceManager` (strings and byte resources, culture-aware, no manifest
      resource), with the line in the report; an unknown name is reported as needing attention (#608;
      `ResourceImportTests`, `ResxAccessorGeneratorTests`).
- [x] The import's compiler check runs the toolkit's generators (resource accessors, form resources,
      bindable members, property grids) over the converted `AdditionalFiles` with the project's
      `RootNamespace`, so a form's `…Assets` class and a `Strings.resx` accessor are neither reported for review
      nor guarded under `#if WINFORMS_ORIGINAL` (#577, `ResourceImportTests`, `WinFormsImageListImportTests`).
- [x] Keep the designer's image lists as written (#567): `new ImageList(this.components)`, `ImageSize`,
      `ColorDepth`, `TransparentColor` and `ToolStrip.ImageList` carry over, an `ImageStream` of another
      size sets `ImageSize` first, and the controls that use the list get it; code-behind
      `new ImageList()` compiles (`WinFormsImageListImportTests`, `ResourceImportTests`); the
      `(ImageListStreamer)` cast goes with the `ImageStream` assignment, so the type counts as rewritten
      and its `Dispose` out of scope in the API coverage (#765).
- [x] Binary-serialized `.resx` values (#475), read as [MS-NRBF] records with `System.Formats.Nrbf` and never
      deserialized: `ImageListStreamer` at every strip depth with its mask, pixel-identical, keyed by
      `Images.SetKeyName` (both now mapped: `ImageStream` as a translate rule onto `ImageList.AddRange`,
      `SetKeyName` native), also in localizable forms and without a corrupt stream's keys; `TreeNode`,
      `ListViewItem`, string arrays and the value types of older designers as code where
      `InitializeComponent` reads them, nested in `AddRange` arrays and locals too; cursors, icons and
      PNG metafiles as typed bytes; linked text, byte and stream files embedded (a node's `Name` too, #765);
      what cannot convert (a culture file's object, an unknown type, a vector metafile) reported with file,
      type and size. A localizable form built from real-shaped records compiles with the generators,
      runs with nothing under `#if WINFORMS_ORIGINAL` and reopens without parse diagnostics
      (`SerializedValueTests`, `LegacyImageTests`, `ResourceImportTests`, `ImageListTests`).
- [x] Import command and wizard (#241). Share conversion, progress, cancellation, optional Release
      build, diagnostic report, open-first-form and jump-to-code logic. Preserve existing reports
      and leave an already converted project untouched. Cover the CLI and wizard with headless tests.
- [x] Third-party suites through mapping files (#473): a versioned JSON format (`WinFormsMappingFile`, JSON Schema
      in `docs/schemas`) with everything the built-in table holds (types and bases, every member tier, enum maps,
      event-args types, packages to drop and add), which the built-in table round-trips through; files from the
      designer, the profile, the project's `.nativeforms/mappings` and `--mapping`/`ProjectImportOptions.Mappings`,
      merged in that order; every problem reported with file, line and column, and the import stops. Translate rules
      use the compiled rows' template engine. Rules compiled code does are named, not written: a `conversion` names
      a built-in converter from a static table (`shortcut` for `MenuItem.Shortcut`), and a `structure` rule restates
      what the conversion of a control .NET removed (#468) does, allowed only on those types. Starter files for ScintillaNET (CodeTextBox),
      DockPanel Suite (DockPanel/DockContent), Krypton in both namespaces (standard controls, palettes dropped),
      ObjectListView (ListView, model binding unsupported with reasons) and MetroFramework, each checked against
      the toolkit and converted, compiled, parsed and rendered from a sample form (`WinFormsShippedMappingTests`,
      `WinFormsSuiteSampleTests`); unmapped third-party types grouped per vendor with the members used
      (`WinFormsThirdPartyTests`); `docs/winforms-import-third-party.md` generated from the shipped files.
      Written-out defaults (#570) are part of format 1: a member's `default` and `defaultWhen`.
      Written-out defaults (#570) are not part of format 1 yet.
- [x] A suite the toolkit ports (#755, §7.11): a mapping file names the port instead of types (`port`). Given an
      application that uses the `FCTB` package or a build of it, in C# or Visual Basic, when it is imported, then its
      code is bound against the original's public API (declarations shipped with the designer), keeps its
      `FastColoredTextBoxNS` names, is checked against `Hawkynt.NativeForms.FastColoredTextBox` and references that
      package instead; a member the port lacks is reported and its statement kept under `#if WINFORMS_ORIGINAL`; the
      marker colours a designer file reads from its `.resx` (`ServiceColors`) become code. A project whose sources
      declare the control, or that references one, converts those sources as before (#1018)
      (`PortedSuiteImportTests`, `SerializedValueTests`).
- [x] FarsiLibrary's tab strip as a mapping file (#1030, `WinFormsSuiteSampleTests`): `FATabStrip` becomes a `TabControl`
      with close buttons; a mapping file can say how a type is created (`new`), and a member's stated type is
      followed (`e.Item.Title`).
- [x] Older and other designers' code (#476, `LegacyDesignerCode`): a .NET 1.x single-file form is split into
      `Form1.cs` and a partial `Form1.Designer.cs` (fields, `components`, `Dispose`, `InitializeComponent` with its
      `#region`; an explicit item list gets the nested `Compile` item; a class deriving from `Form` or `UserControl`
      is a form without component fields, and fields separated by a blank line all leave the code-behind, #600); bare `SuspendLayout`/`ResumeLayout`/
      `PerformLayout` are layout calls; CodeDom decimals become literals; `AutoScaleBaseSize` and `AutoScale`
      become `AutoScaleDimensions`/`AutoScaleMode` (literal in `InitializeComponent`, a translate rule in code-behind);
      `ResourceManager(typeof(Form1))` is read like `ComponentResourceManager`; the nested `components != null`
      `Dispose` is the designer's own; hand-written statements move to `OnComponentsInitialized()` before the
      conversion, and what cannot move stays and is reported with file and line; `ImplicitUsings` projects are
      checked with the SDK's usings. Seven shapes (.NET 1.1 single file, 2.0, 4.x, .NET 8 without `this.`,
      SharpDevelop, MonoDevelop-style, hand-edited) compile and reopen without parse diagnostics or `Foreign`
      statements, and `DesignerShapes.baseline` ratchets what is left (`DesignerShapeTests`).
- [x] The shapes checked again with `FormattingEnabled` (#445), `AutoSize` (#438) and the ToolStrip family (#552)
      in (#590): no shape has an opaque statement or an entry that needs attention, and what stays guarded is only
      `BeginInit`/`EndInit`, `UseVisualStyleBackColor` and `UseCompatibleTextRendering`, dropped with their reason
      (`DesignerShapeTests`).
- [x] Designer code without line breaks (#1017): `InitializeComponent`, its class or the whole file on one line
      converts to code that parses, compiles and reopens. The import puts the class, its members and the
      statements of `InitializeComponent` on lines of their own first, only where they share one; the shapes of
      #476 convert the same without their line breaks, and Visual Basic's `:` lines do too (`OneLineDesignerTests`).
- [ ] Check the import wizard, report navigation and first form interactively on each backend
      (GTK 3 checked, Windows and macOS pending).
- [x] Pin licensed source files, compare migration outcomes and mapping counts, build and open every
      converted view without parse diagnostics or scene placeholders (#238, #242). Exercise 17 views
      across eight inputs on Linux and capture each GTK rendering before editing the form.
- [ ] Confirm the Windows native captures and macOS build and open checks in CI (#242).
- [x] Widen the corpus to every control family (#478): a wide set of 34 pinned WinForms projects
      (MIT, BSD-3-Clause and LGPL-3.0, the licence recorded per source in `sources.json`) for menus and
      tool strips, grids and binding, lists and trees, layout panels, dialogs, printing, MDI docking,
      charts, owner draw, custom and user controls, localized resources, Invoke and async handlers,
      .NET Framework and VB.NET projects. Baselines record the build result, compiler errors, refused
      imports, forms that fail to open or render, placeholders and the original WinForms types, so a
      sample that fails today ratchets (`ImportCorpusTests`). CI runs the core set; `import-corpus-wide.yml`
      runs the wide set weekly on Linux. `pin.py` pins new sources.
- [x] Keep the wide baselines in step with main (#623): CI runs the wide set headless on Linux beside the
      test matrix, on every pull request and in the merge train.
- [x] Let the merge train batch importer changes: the wide set checks regressions only
      (`run.py --regressions-only`, `ImportCorpusTests`). It fails when a build that succeeded fails, a
      sample no longer converts, fewer forms convert, or a form the baseline knows no longer opens or
      throws; every other difference (attention and diagnostic rows, mapping rows) is drift, listed in the
      job summary and `drift.txt` but never failing. After each landing `generate.yml` runs the wide set on
      main and commits its outcomes as the new wide baselines (`--write-baselines`, only after a passing
      run). The core set stays exact everywhere.
- [x] Generated files follow main and do not gate the merge train: on `merge-train` CI skips the
      package-README check (README type counts, `REFERENCE.md`) and the currency tests regenerate
      `docs/winforms-import.md`, `docs/import-corpus-coverage.md` and `WinFormsCoverage.baseline` instead of
      comparing them (a regressed mapping row still fails). `generate.yml` regenerates all of them, with the
      screenshots and the wide baselines, in one commit (#584).
- [x] Generated files are main-only, so a landing no longer leaves every open pull request to rebase over
      them. `.github/generated-files.txt` is the one list (globs, `!` excludes): the screenshots, every package
      README's API block and `REFERENCE.md`, `docs/winforms-import.md`, `docs/winforms-import-third-party.md`,
      `docs/import-corpus-coverage.md`, `docs/winforms-api-coverage.md`, `WinFormsCoverage.baseline`,
      `WinFormsApiCoverage.baseline` and the wide corpus baselines; the core
      baselines stay exact and owned by each pull request (`GeneratedFileListTests`, `ImportCorpusTests`).
  - [x] A pull request does not commit them. `generate.yml` commits only for main, through the
        `generated/refresh` pull request (after each landing, or `workflow_dispatch` on main); on a pull
        request it regenerates them as a preview, uploads the changed files as the `generated` artifact and
        lists them in the job summary, and commits nothing. `commit-generated.sh` refuses any branch but main.
  - [x] Pull-request checks regenerate instead of asserting (smoke and CI): `NATIVEFORMS_REGENERATE_DOCS=1`, and
        the package-README step rewrites the API sections (`--write`), so only its lint fails. What still
        fails is behaviour: a regressed `WinFormsCoverage.baseline` row, a toolkit member left unmapped, a
        wide sample that regressed, a core baseline that changed, a gallery page out of order in the README,
        a package README that breaks the house template. Main (release) keeps asserting all of them.
  - [x] Regenerating is the currency tests' default (`GeneratedDocument`, `GeneratedDocumentTests`): the
        generated text goes to the test output folder, so a local run is green and the tree stays clean while
        main's refresh is pending; `NATIVEFORMS_ASSERT_GENERATED=1`, set by ci.yml on main only, compares the
        committed copies, and `NATIVEFORMS_REGENERATE_DOCS=1` still rewrites them
  - [x] `.github/workflows/scripts/strip-generated.sh <base>` resets a branch's generated files to the base's
        version (a README only inside its API block, a file the base lacks is kept) and commits that.
  - [x] A new demo page gets its first picture from the refresh: `scripts/update-screenshots.sh` adds a picture
        the tree lacks when `README.md` or `docs/backends.md` links to it, and names and skips every other new
        one (`UpdateScreenshotsTests`).
- [x] Corpus coverage table (#478): `docs/import-corpus-coverage.md`, generated from the baselines, lists
      for every mapped type how many corpus forms create it and which of its mapped members a converted
      form sets, and names the untested types and members (`WinFormsMappingTests`).
- [x] Build the converted corpus against the tree's own packages, never the published pin (#573):
      `run.py` packs Core, the backends, the compat and charting packages once per run as
      `0.0.0-corpus` into a local feed under `artifacts/`; the converter writes that version through
      `ProjectImportOptions.PackageVersion` (default: the released set), and a generated `NuGet.config`
      maps `Hawkynt.NativeForms*` to that feed with a restore cache of its own (`ImportCorpusTests`,
      `WinFormsTierTests`, `MarkupImportTests`).
- [x] A type the project or the framework declares with a toolkit type's name keeps its binding (#588):
      DockPanelSuite's `DockContent`, `DockPanel` and `DockState`, `System.ComponentModel.BindableAttribute`.
      Each project is bound against the original sources of the projects it references (read before any
      is converted); a simple name that bound outside WinForms and that an imported toolkit namespace would
      capture is written fully qualified (`global::…`), unless an enclosing namespace declares it. Each clash
      is reported once per project (`WinFormsCodeTests`, `ProjectImportTests`).
- [x] Compare each converted corpus form with its original WinForms build on Windows (#477):
      `run.py --visual` builds the original project as authored (retargeting only missing .NET Framework
      reference assemblies to 4.8); two test hosts open each form's original type from that build and its
      converted type from the converted build on the Win32 backend, and capture both client areas and
      control bounds the same way, dismissing message boxes. Per form: an SSIM score, the controls that
      moved, resized or vanished, a diff picture and an HTML report, worst first.
      Scores and controls in place ratchet in `tests/import-corpus/visual.txt` (`ImportVisualTests`); the
      `visual` job of `import-corpus-wide.yml` runs the core set weekly, the wide set on demand.
- [x] .NET Framework forms keep their look (#605): a project that ran on .NET Framework (no SDK, or a
      first target framework `net20`–`net481`) gets Microsoft Sans Serif 8.25 pt, its default font, on
      every form that does not set `Font` (a third-party base such as `MetroForm` included), so
      `AutoScaleMode.Font` against the designed `6×13` scales by 1; forms derived from a form of the
      project and user controls inherit it, .NET projects are left alone, and each form reports the
      change (`NetFrameworkFontImportTests`).
- [x] A form whose layout is not suspended scales where Windows Forms scales (#650): Windows Forms scales
      at once when `AutoScaleDimensions` or `AutoScaleMode` is set outside `SuspendLayout()`, before the
      designer sets `ClientSize` and adds the controls, so they keep their designed pixels. The import
      writes `this.PerformAutoScale();` after each such assignment of the form's own; a suspended layout
      still scales when the form opens (`AutoScaleImportTests`, `AutoScaleTests`).
- [x] Projects and files outside the selected folder (#585): a referenced project or solution entry
      that exists is copied with its folder and converted, the copy rooted at the common folder; a single
      included or imported file is copied alone; a missing referenced project or import is removed with
      its line, a project of WinForms itself because NativeForms replaces it; in place, nothing outside
      the folder changes and the reference is reported (`ProjectImportTests`).
- [x] Files a project does not build (#666): the importer reads the item lists (SDK default patterns,
      `Include`/`Exclude`/`Remove` in order, `DefaultItemExcludes`, imported files) and converts, counts and checks
      only the sources and `.resx` files the project takes; projects sharing a folder no longer register each
      other's resources, removed folders stay as they were, and the resources of a form that is not compiled
      leave the build with it. What only a build can decide keeps a file in (`ProjectItems`, `ProjectImportTests`).
- [x] Files several projects build (#1030, `SharedFileImportTests`): a source file, `.resx` or raw resource is converted
      once, for the first project that builds it; each project gets the resource class of its own namespace, and the clone
      of an image resource is the image decoded for it. A resource class generated from a single-file form's own
      `.resx` makes room for the form's designer file (`FormAccessorImportTests`).
- [x] Pre- and post-build events (#1030, `BuildEventImportTests`): a build target runs their commands, on Windows only and
      reported, as an SDK project reads the event before `$(TargetDir)` has a value.
- [x] A suite imported as source (#1018): a project that declares types a mapping file lists keeps them, and so do
      the projects that reference it, directly or not; one report entry per suite and project says so. The
      mapping applies only to what comes from the package, in the same solution too (`SuiteSourceImportTests`).
- [x] `BeginInit` and `EndInit` on the project's own components (#1173, `OwnControlInitializationTests`): one derived from a
  `PictureBox`, `NumericUpDown`, `TrackBar`, `SplitContainer`, `DataGridView`, `BindingSource`, `BindingNavigator`
  or `Chart` loses the calls as the base does, in C# and Visual Basic, in the designer file and in code; one
  that implements `ISupportInitialize` itself keeps them
- [x] A solution's own copy of the chart source (#1097, `ChartSourceImportTests`): a project, or a folder of one, that
      declares `System.Windows.Forms.DataVisualization.Charting.Chart` is recognized as a copy of
      dotnet/winforms-datavisualization. Its public API is compared with the original's (`Ports/DataVisualization.api.txt`).
      - [x] By default the copy is left out and the code that uses it converts to `Hawkynt.NativeForms.Charting`: the
            project, its references and its solution entry go, or the folder and its item list entries.
      - [x] The report states the decision and lists the public members the copy added, which are lost with it.
      - [x] The copy is converted like the solution's own code when other code uses a member or an overload it added, when one of its
            files declares types of another namespace too, or when it is the selected project itself.
            `ProjectImportOptions.ChartSource` and `--chart-source package|convert` override the default; the last two cases are always converted.
      - [x] An SDK project is WinForms without `UseWindowsForms` too: by a `FrameworkReference` to
            `Microsoft.WindowsDesktop.App.WindowsForms`, or by sources in or using `System.Windows.Forms` unless it is
            WPF. dotnet/winforms-datavisualization sets only the desktop SDK.
      - [x] A type merely named `Chart`, in any other namespace, is not touched.
- [x] Code under `#if` (`ConditionalCodeImportTests`): converted, bound and checked with the project's `DefineConstants` and the
      SDK's constants for .NET 10, without `DEBUG`; a referenced project's sources with its own. Before, such code was neither
      converted nor checked, and a type in a namespace a constant picks was not found.
  - [x] Branches these constants switch off (#1145): `#if DEBUG` and the other sides of `#if A … #elif B … #else` are
        converted by further passes (`ConditionalCode`, at most six) and merged, so every such build of the converted project
        compiles; lines a branch needs outside itself go under its condition. The merge is only taken when each build
        reads from it what its own pass gave, otherwise the branch is reported. Constants of the target framework are not varied
- [x] Custom controls and strips as suites hand them around (#1030, `SuiteMembersImportTests`): declarations of
      `ToolStrip` that take a menu, a drop-down or a status bar become `IToolStrip` or `ToolStripBase` by the flow of the
      whole project; component containers of hand-written code, fonts that are `null` or in a `using`, drop-downs as
      `Parent`, drag data and enum-typed grid columns are translated; a designed component keeps its `Dispose`;
      `UITypeEditor` classes are reported with the reason. DockPanelSuite's solution
      builds after the import.
  - [x] Controls hosted in a drop-down (a `ToolStripControlHost` in a `ToolStripDropDown`, #1037): the usual popup
        classes import as they are, `Padding`, `Size` and an overridden `ProcessDialogKey` included, and
        `DropDownParent` answers the drop-down that hosts a control (`DropDownHostedControlTests`, `SuiteCompatTests`,
        runtime corpus `HostedPopups.cs`); a `UserControl` that draws itself takes the focus, `ProcessKeyMessage`,
        `Cursor = null` and `ToolStripDropDown.Focused` work as `fctb`'s autocomplete list needs them: it opens and
        takes a choice by Enter and by a double click
- [x] A resource class the build generates (`Strings` from `Strings.resx`) keeps its binding where a using
      imports it next to the toolkit's type of that name: it is written fully qualified, as a declared type is
      (#666, `ProjectImportTests`).
- [x] File names in another case than on disk (#585): `Compile`, `EmbeddedResource`, `None`, `Content` and
      XAML items, `DependentUpon`, and the designer, resource and settings partner lookups match the file
      case-insensitively when exactly one entry matches; the converted project names the on-disk casing,
      each fix reported with its line, so it builds on a case-sensitive file system (`ProjectImportTests`,
      `WinFormsCodeTests`).
- [x] Mixed WinForms and WPF projects (#585): `UseWPF` needs a Windows target framework, so the converted
      WinForms project drops it; its XAML files and C# files using WPF namespaces stay as they are and are
      listed with file and line for the WPF milestone (#491) (`ProjectImportTests`).
- [x] Packages a net10.0 project cannot restore (#585): a WinForms-only package (ComponentOne, DevExpress,
      Telerik, Infragistics, Syncfusion, Krypton, DataVisualization and other suites built on
      System.Windows.Forms, a table until mapping files land in #473) is removed, and every file using its
      namespaces is listed with its first line; a reference without a version takes its version from the
      original's `Directory.Packages.props` or is removed with a report (`ProjectImportTests`).
- [x] A project the conversion cannot finish does not end the import (#585): it is put back as it was, its
      entries are dropped and one entry names the exception with the file and line it points at (unreadable
      XML, a missing file) or the project; a referenced project that is not XML and an F# or other entry point
      that is neither C# nor Visual Basic are reported the same way, and the import command skips the build and returns 1 when
      nothing was converted (`ProjectImportTests`, `ImportCommandTests`).
- [x] Custom controls (#472): a project's own control keeps its class and derives from the toolkit counterpart of
      its WinForms base (`Control` as `OwnerDrawnControl`, `ScrollableControl`/`ContainerControl` as `Panel`,
      `UserControl` as `UserControl`); overrides the toolkit has stay, overrides of a member the toolkit raises
      as an event become `virtual` methods the constructors relay the event to, native-only ones (`CreateParams`,
      `WndProc`, `ProcessCmdKey`, …) are kept under `#if WINFORMS_ORIGINAL` and reported with file and line;
      `SetStyle`/`UpdateStyles`/`DoubleBuffered`/`ResizeRedraw` dropped; `new Font(font, style)` as `WithStyle`.
      The converted control compiles, clicks and paints headless (`WinFormsCustomControlTests`).
- [x] Classes derived from a type nothing can derive from in NativeForms (sealed, a struct, no usable constructor)
      stay under `#if WINFORMS_ORIGINAL`, all parts, with one report entry that names the class, the type and the way
      out instead of a bare compiler error; a type sealed without a decision fails the tests (#1175, `SealedTypesTests`).
- [x] Collection types named in code (parameters, fields, return types, casts; C# and Visual Basic) become the type of the
      toolkit's property: items, columns and groups of a list view, the lists' `ObjectCollection`, `DomainUpDown` items and
      the layout panel's styles; calls on them are translated as on the control, a use of what
      `Add` returned is reported by name (#1182, `CollectionNamesTests`).
- [x] What an application creates itself can be derived from as in Windows Forms: `Timer`, `ToolTip`, `ErrorProvider`,
      `HelpProvider`, `ColorDialog`, `FontDialog`, `ToolStripSeparator`, list items, nodes, styles, printing values, event data
      and the chart's elements. `Timer.OnTick`, `FontDialog.OnApply`, `ErrorProvider.OnRightToLeftChanged`, `ListViewItem.Clone`,
      `TreeNode.Clone` and the virtual properties are there and called; a copy has no owner, selection or subscribers of the
      original in an imported app; an override of any other member is reported by name
      (#1175, `DerivedTypesTests`, `SealedTypesTests`).
- [x] Designer attributes (#472): `[Category]`, `[Browsable]`, `[DefaultValue]`, `[DefaultEvent]`,
      `[ToolboxItem(false)]`, `[DesignerSerializationVisibility(Hidden)]` become the toolkit's `Designer*`
      attributes, `[Description]` the member's `<summary>`; `[DefaultProperty]`, `[ToolboxBitmap]` and the
      rest are dropped, `[Designer]`/`[Editor]` dropped and reported, `[TypeConverter]`/`[Localizable(true)]`
      kept and reported; the converted project's toolbox lists the controls with their categories,
      descriptions and defaults (`WinFormsCustomControlTests`, `DesignerInheritanceTests`).
- [x] Inherited forms (#472): a derived `.Designer.cs` that touches the base's reachable controls converts
      against the base's fields (to any depth) without recreating them; the converted pair compiles and runs
      with the derived values (`WinFormsCustomControlTests`).
- [x] Corpus samples of the repository's own (#472) under `tests/import-corpus/local`: a control library, a
      user control composite and a base/derived form pair; built, opened and rendered with ratcheted
      baselines (`ImportCorpusTests`).
- [x] Corpus samples that use FastColoredTextBox as a package (#755), in C# and Visual Basic: `custom-fctb` and
      `custom-fctb-vb` of the repository's own in the core set, `fctb-package` and `fctb-package-vb` (the original's
      testers, the project reference replaced through the `replace` list of `sources.json`) in the wide set.
- [ ] `ControlCollection.SetChildIndex` in a derived `.Designer.cs`, and GDI+ `OnPaint` bodies of custom
      controls (#568), still stay under `#if WINFORMS_ORIGINAL`.

### 17.14 XAML and WebForms import

- [x] Replay explicit grid cells in the designer even when markup order differs from display
      order. Remove old placements on reparent and delete (`MarkupImportTests`).

- [x] Import WPF, WinUI and MAUI XAML and WebForms ASPX and ASCX through File > Open,
      the import wizard and the CLI. Accept a standalone view, a project or a solution.
- [x] Generate editable form and user control pairs, grid tracks and spans, flow layouts,
      common input controls, list items, names and simple handlers. Keep the original markup,
      sources and project. Report expressions, unsupported elements and incompatible members.
- [x] Build converted Microsoft examples and exercise designer open, render, edit and save
      under GTK. Verify calculator input, alignment, paragraph wrapping and page navigation.
- [x] One XAML front end for WPF, WinUI/UWP and MAUI/Xamarin.Forms (#479), specified in `docs/designer.md`
      ("The XAML model"):
  - [x] a model with namespaces, own and attached members, directives, implicit content and collections, and the
        file's line on every node; `{Binding …}` and every other extension as nodes, nothing loaded or evaluated
  - [x] XAML whitespace rules and `xml:space`; `mc:Ignorable`, `mc:ProcessContent`, `mc:MustUnderstand` and
        `mc:AlternateContent`; design-time members (`d:`) kept apart; no DTDs and no external entities
  - [x] value grammars: thickness, corner radius, grid length, length, color and brush, font weight and family, point,
        rectangle, geometry, enumerations and flags, duration, key time and time span
  - [x] one profile per dialect with the types of the framework's own assemblies
  - [x] whatever cannot be read has a report entry with file and line: malformed XML, unknown elements and members,
        malformed extensions and values
  - [x] agrees with WPF's own reader and converters (`tests/xaml-model`)
  - [x] `MarkupView` works on the model: property elements count as attributes do, formatted text keeps its words, spacing and
        lengths follow the dialect, and each member that is not converted is reported with its own line
- [x] In a project whose namespace or type is named like one of the toolkit or `System.Drawing` (`Store.Point`, a class
      `Size`), the designer code has these names in full, compiles, and keeps them when a value is edited (#1200, `MarkupImportTests`)
- [x] The coverage of the WPF import (#480), generated as `docs/wpf-import.md` from `WpfMapping`:
  - [x] every element, markup extension, value converter and member of the reference assemblies as mapped, partial, out of
        scope with a reason, or not mapped with the issue that has it
  - [x] the import takes its controls from the table, and a probe checks that it reads what the table says and no more
        (`WpfMappingTests`); `WpfCoverage.baseline` fails on a regression with its row
  - [x] what is not mapped, ranked by its use in Microsoft's WPF, WinUI, UWP, MAUI and Xamarin.Forms samples
  - [x] the import's report names the issue for a placeholder and the reason for what stays out (`MarkupImportTests`)
- [ ] The layout of WPF (#481), specified in `docs/designer.md` ("WPF layout"), tested by `WpfLayoutImportTests`:
  - [x] a child stretches, aligns or centres in its cell as in WPF, by `Anchor`; least and greatest sizes
  - [x] `StackPanel`, `DockPanel` and `UniformGrid` become tables that follow a resize; `Collapsed` takes no space in them, `Hidden` keeps it
  - [x] a window, `Border`, `GroupBox` and `ScrollViewer` keep the margin and the alignment of their child
  - [x] `WrapPanel` runs from the left; `Canvas.Right` and `Canvas.Bottom` keep their distance, `Panel.ZIndex` orders a `Canvas`
  - [x] `Grid.ShowGridLines`, the line of a `Border` and the bars of a `ScrollViewer`
  - [x] least and greatest sizes of tracks and `SharedSizeGroup` on `TableLayoutPanel` (`MinimumSize`, `MaximumSize`, `SharedSizeGroup`, `Control.IsSharedSizeScope`, #1187)
  - [x] `GridSplitter`, a splitter between the tracks of a table (`TableLayoutSplitter`, #1188)
  - [x] `Viewbox`, a panel that scales its content (#1189)
- [x] The controls of WPF (#482), specified in `docs/designer.md` ("WPF controls"), tested by `WpfControlImportTests`:
  - [x] `Menu`, `ContextMenu`, `ToolBar` and `StatusBar` with their items, access keys, shortcuts and handlers
  - [x] `TabControl`, `TreeView`, `Expander` and `ItemsControl` with what is in them
  - [x] `ListView` with a `GridView`, and `DataGrid` with bound columns
  - [x] `Slider`, `ScrollBar`, `ProgressBar`, `DatePicker`, `Calendar`, `ToggleButton`, `RepeatButton`, `RichTextBox`, `WebBrowser`, `Separator`
  - [x] hints, accessible names, tab order, default and cancel buttons
  - [x] a `RepeatButton` that repeats (`Delay` -> `RepeatDelay`, `Interval` -> `RepeatInterval`, #1195)
  - [x] `Popup` with `Child`, `IsOpen`, `Placement`, `PlacementTarget`, `StaysOpen`, `HorizontalOffset`, `VerticalOffset`, `Opened` and `Closed` (#1196)
- [x] Styles and resources of WPF (#483), specified in `docs/designer.md` ("WPF styles and resources"), tested by `XamlStyleTests` and
      `WpfStyleImportTests`:
  - [x] keyed and implicit styles by WPF's lookup, `BasedOn`, and values of the element before those of its style
  - [x] resources of elements, views, App.xaml and merged dictionaries, by relative, component, pack and `ms-appx` address
  - [x] one solid colour as `BackColor` or `ForeColor`, without handing it on where WPF does not
  - [x] colours of the system and of the Fluent themes follow `ITheme`, also when it changes
  - [x] the report has each setter, trigger and resource that is not converted once, and what became of the styles
  - [x] a named resource stays one place to edit (#1192): a constant in `AppResources`, which elements and styles refer to, one
        constant to another where a brush takes its colour from a resource; the report has each that is written out as well
- [x] Views of WPF with a panel or a control as their root become user controls; a WPF project without views is left as it was and
      reported with the files that use WPF (#1253), specified in `docs/designer.md` ("Opening WPF, WinUI, MAUI and WebForms views"),
      tested by `WpfRootImportTests`.
- [x] The texts of WPF (#489), specified in `docs/designer.md` ("WPF texts"), tested by `WpfTextImportTests`:
  - [x] inlines: one format is the font and colour of a `Label`, several are a read-only `RichTextBox`
  - [x] `Hyperlink` as a link of a `LinkLabel` with its address; its handler gets the address of the link, a web address without one opens
  - [x] `FlowDocument` in a `RichTextBox` and the three viewers, as RTF: paragraphs, sections, lists, tables as lines with tab stops
  - [x] `TextWrapping`, `TextTrimming` and `TextDecorations`
  - [x] access keys: `AccessText`, and `Label.Target` as `Label.MnemonicTarget`
  - [x] the report names what a text cannot hold: controls, named parts, links of a document, handlers that differ from link to link
- [ ] The shapes, brushes, transforms and effects of WPF (#488), specified in `docs/designer.md` ("WPF shapes"), tested by
      `WpfShapeImportTests`, which compiles the converted window and opens it in the designer:
  - [x] `Rectangle`, `Ellipse`, `Line`, `Polyline`, `Polygon` and `Path` as `ShapeBox`; geometries written as text or as elements
  - [x] linear and radial gradients of a fill, `Opacity` of shapes and brushes, brushes in resources
  - [x] the designer shows gradients and dash patterns
  - [ ] gradients behind panels and controls, and of an outline; a `BorderBrush` with its thickness and corner radius
  - [ ] `ImageBrush`, `DrawingBrush`, `VisualBrush`
  - [ ] `RenderTransform`, `LayoutTransform`, `Effect`, `OpacityMask`, `Clip`
- [ ] The data bindings of WPF (#484), specified in `docs/designer.md` ("WPF data bindings"), tested by `WpfBindingImportTests`, which
      compiles and runs the converted window:
  - [x] the type of a data context from the markup, the code or `d:DataContext`; paths of any length, each name checked
  - [x] `Mode`, `UpdateSourceTrigger`, `StringFormat`, `FallbackValue`, `TargetNullValue`, `Converter` with parameter and culture
  - [x] `ElementName`, `RelativeSource` (`Self`, `FindAncestor`), `Source` with a resource or `{x:Static}`
  - [x] `ItemsSource`, `DisplayMemberPath`, `SelectedValuePath` and the selection of a `ListBox` and a `ComboBox`
  - [x] converters of the project run as they are; a binding that cannot be converted is reported with line, path and type
  - [ ] `MultiBinding`, `PriorityBinding`
  - [ ] `ValidationRules`, `IDataErrorInfo`, `INotifyDataErrorInfo` by `ErrorProvider`
  - [ ] rows of a `DataGrid` and a `GridView`; `CollectionViewSource` and the current item of a collection
  - [ ] bindings of menu and bar items other than commands, and in styles
  - [ ] bindings of the parts of a text: the `Text` of a `Run`, the `NavigateUri` of a `Hyperlink`
  - [ ] view models of `CommunityToolkit.Mvvm` with generated properties
- [x] The commands of WPF (#485), specified in `docs/designer.md` ("WPF commands"), tested by `WpfCommandImportTests`, which compiles and
      runs the converted window:
  - [x] `Command`, `CommandParameter` and `CommandTarget` of buttons, menu and bar items: bound, by name, static or from a resource
  - [x] `KeyBinding` and `MouseBinding` on any element; `InputGestureText` is only shown where the keys are bound elsewhere
  - [x] `CommandBinding` with `Executed` and `CanExecute`; the code-behind keeps WPF's names for commands, keys and `CommandManager`
  - [x] what is not converted is reported with line and reason
- [ ] The images, fonts and localization of WPF (#492), specified in `docs/designer.md` ("WPF images"), tested by `WpfImageImportTests`, which
      compiles the converted window with its files and shows it:
  - [x] `Image.Source` by relative, component, pack and web address, as a `BitmapImage`, from a resource or a style; linked files
  - [x] the size of an `Image` by WPF's rule, with the resolution of the file; `Stretch`
  - [x] pictures on buttons, labels, menu and bar items, with a text beside them; the icon of a window
  - [x] what cannot come along is reported with line and reason
  - [ ] pictures in the header of a `TabItem` and a `TreeViewItem`, and in a text
  - [ ] `FontFamily`, embedded fonts
  - [ ] `{x:Static}` to a `.resx`, `x:Uid`
- [ ] The code of WPF views and projects (#491), specified in `docs/designer.md` ("WPF code"), tested by `WpfCodeImportTests`, which
      compiles and runs the converted window:
  - [x] the usings of the file; message boxes, file dialogs, the result of a dialog, `Application.Current`, the clipboard
  - [x] `Dispatcher` and `DispatcherTimer`; the state of keyboard and mouse; `SystemParameters`; the arguments of routed events
  - [x] what does not compile is reported with file and line
  - [x] members of elements with another name here: `Content`, `Header`, `IsChecked`, `Visibility`, `IsEnabled`, `ItemsSource`, colours,
        `Children`; elements made in code; the events of lists and of the window (`WpfElementCodeTests`)
  - [ ] the cells of a `Grid` or `DockPanel` from code, panels and item containers made in code, `FontSize` and `FontWeight`
  - [ ] dependency properties as properties with change events
  - [ ] the class of the application: `Startup`, `Exit`, unhandled exceptions
- [x] The code of a view by its `x:Class`, in files of any name and number; other types beside it are compiled or reported
      (#1251), specified in `docs/designer.md` ("Opening WPF, WinUI, MAUI and WebForms views") (`CodeBehindImportTests`).
- [x] The code of a view with preprocessor directives (#1252), specified and tested in the same places: `#region` and others before a
      member, whole `#if` blocks in it, checked as Debug and Release; members with an `#if` around them are reported, and their
      events say why they are not wired.
- [ ] Reproduce styles, templates, data contexts, server lifecycle and navigation semantics
      beyond the current control mappings. Check the converted examples on Windows and macOS.
