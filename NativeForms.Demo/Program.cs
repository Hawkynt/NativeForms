using System.Diagnostics;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Demo;
using Hawkynt.NativeForms.Drawing;

// Started before any work so --measure-startup reports the whole cold path: backend registration,
// the gallery's construction, its realization and the first window being shown.
var startup = Stopwatch.StartNew();
var minimalStartup = Array.IndexOf(args, "--measure-startup-minimal") >= 0;
var measureStartup = minimalStartup || Array.IndexOf(args, "--measure-startup") >= 0;

// --autopilot drives the whole gallery with synthesized input and reports what misbehaves; it must
// be switched on before the window is built, because that is when the gallery publishes the control
// references the walkthrough drives. Without the switch the demo behaves exactly as it always has.
if (Array.IndexOf(args, "--autopilot") >= 0)
  Autopilot.Enable();

// --lite paints in Lite rendering mode (no animations, gradients, shadows or decorative anti-aliasing),
// so the comparison strips show what a thin client or a remote session gets; --auto-lite lets the
// toolkit decide from the session (remote desktop, reduced motion).
if (Array.IndexOf(args, "--lite") >= 0)
  Application.RenderingMode = RenderingMode.Lite;
else if (Array.IndexOf(args, "--auto-lite") >= 0)
  Application.AutoRenderingMode = true;

// --classic turns visual styles off for this process's controls before the first window, so the
// stock widgets draw their classic faces and the painted twins can be compared with them there too.
if (Array.IndexOf(args, "--classic") >= 0 && OperatingSystem.IsWindows())
  ShootWindows.UseClassicControls();

// --culture NAME shows the gallery in that language where it has resources (GalleryStrings.de.resx).
var cultureIndex = Array.IndexOf(args, "--culture");
if (cultureIndex >= 0 && cultureIndex + 1 < args.Length)
  Application.UICulture = args[cultureIndex + 1];

// Register the backends this build ships. Referencing the concrete types keeps the linker from
// trimming them; only the backend whose IsSupported matches the current OS is ever realized.
// Ship just one to shrink a single-platform build.
BackendRegistry.Register(new Win32Backend());
BackendRegistry.Register(new GtkBackend());
BackendRegistry.Register(new CocoaBackend());

// --theme FILE paints the gallery with a *.nftheme theme resource; --follow-theme LIGHT DARK follows
// the desktop's light/dark setting with two of them (docs/controls/application.md#theme-resources).
var themeIndex = Array.IndexOf(args, "--theme");
if (themeIndex >= 0 && themeIndex + 1 < args.Length) {
  using var themeStream = File.OpenRead(args[themeIndex + 1]);
  Application.Theme = ThemeResource.Load(themeStream);
}

var followIndex = Array.IndexOf(args, "--follow-theme");
if (followIndex >= 0 && followIndex + 2 < args.Length) {
  using var lightStream = File.OpenRead(args[followIndex + 1]);
  using var darkStream = File.OpenRead(args[followIndex + 2]);
  Application.FollowSystemTheme(ThemeResource.Read(lightStream), ThemeResource.Read(darkStream));
}

var shooting = Array.IndexOf(args, "--shoot") >= 0;

// Animated images hold their first frame while the gallery is photographed: a spinner otherwise shows
// whichever frame the capture happened to catch, and the docs would get a new picture every run.
if (shooting || Autopilot.Enabled)
  AnimationClock.Instance.Suspended = true;
var shootFailures = 0;
var shootShots = 0;

// Opened before the gallery is built, not after. A WinExe has no console to complain to and nobody
// watches one on a runner, so everything the shoot has to say goes into the artifact — and the run
// that most needs explaining is the one that dies during construction, which is exactly what a
// platform whose backend is still a placeholder does. Setting the log up afterwards means that run
// produces nothing at all, which is what the first macOS probe did.
var shootDirectory = string.Empty;
var shootLog = string.Empty;
void Note(string line) {
  Console.WriteLine(line);
  if (shootLog.Length > 0)
    File.AppendAllText(shootLog, line + Environment.NewLine);
}

if (shooting) {
  var index = Array.IndexOf(args, "--shoot");
  shootDirectory = index + 1 < args.Length && !args[index + 1].StartsWith('-')
      ? args[index + 1]
      : Path.Combine(Path.GetTempPath(), "nativeforms-shots");

  Directory.CreateDirectory(shootDirectory);
  shootLog = Path.Combine(shootDirectory, "shoot.log");
  File.WriteAllText(shootLog, $"shoot on {Environment.OSVersion} / {System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier}{Environment.NewLine}");
  AppDomain.CurrentDomain.UnhandledException += (_, e) =>
      File.AppendAllText(shootLog, $"unhandled: {e.ExceptionObject}{Environment.NewLine}");

  // Names the backend that will actually serve, and what it says about the display. On a platform
  // under construction this is the difference between "it failed" and "it failed here, with this
  // much working" — and a DPI scale that comes back sane is the messaging layer reporting for duty.
  var resolved = BackendRegistry.Resolve();
  Note($"backend: {resolved.Name}, dpi scale {resolved.GetDpiScale():0.##}, screen {resolved.GetScreenSize().Width}x{resolved.GetScreenSize().Height}");
  Note("backends registered, building the gallery");
}
if (measureStartup)
  Console.WriteLine($"  phase backends-registered: {startup.Elapsed.TotalMilliseconds:F1} ms");

// --a11y-tree FILE --a11y-case NAME writes the NSAccessibility tree of one accessibility test case
// shown as the only window, then exits (macOS only; see the gallery variant below).
var caseIndex = Array.IndexOf(args, "--a11y-case");
var treeIndex = Array.IndexOf(args, "--a11y-tree");
if (caseIndex >= 0 && caseIndex + 1 < args.Length && treeIndex >= 0 && treeIndex + 1 < args.Length)
  return AccessibilityTree.DumpCase(args[caseIndex + 1], args[treeIndex + 1]);

// --a11y-show NAME shows overlapping siblings for an accessibility client in another process; AccessibilityTreeTests is
// that client on macOS.
var showIndex = Array.IndexOf(args, "--a11y-show");
if (showIndex >= 0 && showIndex + 1 < args.Length)
  return AccessibilityTree.Show(args[showIndex + 1]);

// --runtime-check FILE uses the backend's runtime services from a running window and writes what works,
// then exits. CocoaRuntimeServicesTests starts it on macOS.
var runtimeIndex = Array.IndexOf(args, "--runtime-check");
if (runtimeIndex >= 0 && runtimeIndex + 1 < args.Length)
  return RuntimeCheck.Run(args[runtimeIndex + 1]);

// --sibling-order FILE CONTAINER ORDER writes which of a container's overlapping children are on top, then
// exits. SiblingOrderTests starts it.
var orderIndex = Array.IndexOf(args, "--sibling-order");
if (orderIndex >= 0 && orderIndex + 3 < args.Length)
  return SiblingOrder.Run(args[orderIndex + 1], args[orderIndex + 2], Enum.Parse<ContainerChildOrder>(args[orderIndex + 3]));

// --measure-startup-minimal isolates the toolkit's cold floor from the gallery's construction cost:
// a bare one-label window instead of the whole tabbed showcase.
Form form = minimalStartup
    ? new Form { Text = "NativeForms", Bounds = new(0, 0, 320, 160), Controls = { new Label { Bounds = new(20, 20, 260, 24), Text = "Hello, NativeForms." } } }
    : new MainForm();
if (!minimalStartup)
  Autopilot.Attach((MainForm)form);

// --a11y-tree FILE writes the NSAccessibility tree of every gallery page, then exits. macOS only:
// AccessibilityTreeTests starts it there, because AppKit answers only on the main thread and a test
// runner's thread is not that.
if (!minimalStartup && treeIndex >= 0 && treeIndex + 1 < args.Length)
  return AccessibilityTree.Dump((MainForm)form, args[treeIndex + 1]);

// --page N opens the gallery on its Nth tab — a still frame for a real screen grab, which (unlike the
// in-process shot) shows stock controls exactly as the desktop composes them.
var pageIndex = Array.IndexOf(args, "--page");
if (!minimalStartup && pageIndex >= 0 && pageIndex + 1 < args.Length && int.TryParse(args[pageIndex + 1], out var startPage))
  ((MainForm)form).OpenPage(startPage);
if (measureStartup)
  Console.WriteLine($"  phase constructed: {startup.Elapsed.TotalMilliseconds:F1} ms");

// --measure-startup reports the cold time to the form's load (its whole peer tree realized) and then the
// startup report of PRD §4 (#277): process start to first paint, working set and managed heap, on one
// line NativeForms.Benchmarks reads. It closes once that is written, without driving the gallery.
if (measureStartup && !shooting) {
  form.Load += (_, _) => Console.WriteLine($"startup-to-loaded: {startup.Elapsed.TotalMilliseconds:F1} ms");
  Hawkynt.NativeForms.StartupProbe.StartupReport.Attach(form, startup, minimalStartup ? "demo-minimal" : "demo");
}

// --shoot photographs the gallery and exits. It exists so "what does this actually look like on
// Windows" has an answer that does not depend on someone having a Windows desktop in front of them:
// the same switch runs on a CI runner with no session, under wine, and on a real machine, and each
// writes the same PNGs. The capture is in-process on both backends for the reason Autopilot.Capture
// gives — there is no screenshot tool to point at a headless runner.
// Pairing it with --measure-startup-minimal is how the Win32 capture gets exercised without a
// Windows desktop: the bare one-label window has none of the controls that make the gallery
// interesting, but it has a real HWND, which is all the capture route selection needs.
if (shooting) {
  var directory = shootDirectory;

  // Every page, not just the one that happens to be in front. Switching pages through the tab
  // control's own property rather than by synthesizing clicks is what makes this work on every
  // backend: the autopilot's input injection is GDK-only, so a walkthrough built on it can never
  // photograph Windows.
  var pages = (form as MainForm)?.Tabs;
  var page = 0;

  // The Windows input checks drain the message queue so an injected click has been handled before
  // anything asks whether it arrived — and a pending shutter tick is one of the messages that drain
  // dispatches. Re-entering here would photograph the page a second time under the *same* index and
  // then advance twice, which is how `01-input` went missing from every Windows artifact while the
  // log still counted a shot per page. The guard makes the nested tick a no-op; the outer one owns
  // the walk.
  var firing = false;
  var shot = new HashSet<string>();

  form.Load += (_, _) => {
    // One tick of the real loop first, so the shot is of a window the platform has finished
    // mapping and painting rather than one caught mid-realization.
    Note("load fired, arming the shutter");
    var shutter = new Hawkynt.NativeForms.Timer { Interval = 400 };
    shutter.Tick += (_, _) => {
      if (firing)
        return;

      firing = true;
      try {
        Shot();
      } finally {
        firing = false;
      }
    };
    shutter.Start();

    void Shot() {
      var name = pages is null
          ? "gallery"
          : $"{page:00}-{new string([.. pages.TabPages[page].Text.Where(char.IsLetterOrDigit)]).ToLowerInvariant()}";

      var path = Path.Combine(directory, name + ".png");

      // A shot that lands on a name already written is a page the walk never reached: the file it
      // overwrites belonged to another page, and the count of shots still says one per page. The
      // artifact hid that for as long as nobody diffed the file list against the tab strip, so the
      // run says it instead.
      if (!shot.Add(name)) {
        Note($"  {name}: photographed twice, so a page was skipped");
        ++shootFailures;
      }

      // Once, off the first page: whether the pointer can reach a control at all is a property
      // of the window and its views, not of any one page, and it is invisible in a screenshot.
      if (page == 0 && Shoot.HoverWiring is { } wiring)
        Note("  " + wiring);

      // Also once, and before the first check that leans on it: the events this platform's
      // injector builds are read back to prove the selector was declared right, since a wrong
      // declaration answers plausible nonsense rather than failing.
      if (page == 0 && Shoot.InputRoute is { } route)
        Note("  " + route);

      try {
        var size = Shoot.Window(form, path);
        if (size is not null)
          ++shootShots;

        Note(size is { } written
            ? $"shot: {name} ({written.Width}x{written.Height})"
            : $"shot failed: {name} - {Shoot.Diagnosis ?? "no capture route produced pixels"}");

        // Once, and only after a capture has run, because the route is not chosen until then.
        // It belongs in the artifact rather than on the console: which route won decides what a
        // stock control looks like in the pixels beside it.
        if (page == 0 && Shoot.CaptureRoute is { } capture)
          Note($"  capture route: {capture}");
      } catch (Exception e) {
        Note($"shot threw: {e}");
      }

      // A shot proves the page renders; these prove it responds. On Windows nothing else can:
      // the autopilot's input is gdk_test_simulate_*, so its whole walkthrough is GTK-only.
      if (pages is not null)
        try {
          var failures = Shoot.Check(pages.TabPages[page], form.ClientSize, Note)
              + Shoot.CheckInput(pages.TabPages[page], form.Text, Note);
          shootFailures += failures;
          if (failures > 0)
            Note($"  {name}: {failures} check(s) failed");
        } catch (Exception e) {
          Note($"  {name}: checks threw: {e.Message}");
          ++shootFailures;
        }

      if (pages is not null && ++page < pages.TabPages.Count) {
        pages.SelectedIndex = page;
        return; // the next tick photographs the page this one just selected
      }

      shutter.Stop();

      // Every page has now been shown, so every page's children exist. PRD §12's promotions are
      // invisible in a screenshot by design — the owner-drawn twin is drawn from the same theme —
      // so the class names are the only place the difference shows.
      if (Shoot.NativeWidgets is { } widgets)
        Note("  " + widgets);

      if (Shoot.WindowChrome is { } chrome)
        Note("  " + chrome);

      // After the walk, for the same reason the class census is: a list on a tab page has no rows
      // to be scrolled among until the page it lives on has been shown at least once.
      if (Shoot.ListGeometry(form) is { } lists)
        Note("  " + lists);

      // After the walk as well: a button on a tab page has no native widget behind it until the
      // page it lives on has been shown at least once, so an earlier count reads one page.
      if (Shoot.NativeInput is { } native)
        Note("  " + native);

      if (Shoot.ButtonBezels is { } bezels)
        Note("  " + bezels);

      // Written after the walk although it is measured during it, because it is one fact about
      // the run rather than one per page: the first focused editor the walkthrough reaches is
      // asked what the toolkit calls two named keys, and every page after that would repeat it.
      if (Shoot.KeyTable is { } table)
        Note("  " + table);

      if (Shoot.LinkWiring is { } links)
        Note("  " + links);

      // After the walk for the same reason the census is: the page carrying the custom-cursor
      // group box has to have been shown before its children exist to be asked about.
      if (Shoot.CursorWiring is { } cursors)
        Note("  " + cursors);

      if (Shoot.StatusItem is { } tray)
        Note("  " + tray);

      if (Shoot.Choosers is { } choosers)
        Note("  " + choosers);

      // After every shot, because this one changes the application's appearance to see whether the
      // change is followed — posing it earlier would photograph part of the gallery in dark mode.
      if (Shoot.Appearance is { } appearance)
        Note("  " + appearance);

      if (pages is not null && (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())) {
        Shoot.WheelScroll(form, Note, ref shootFailures);
        Shoot.HostedDropDown(form, Note, ref shootFailures);
        Shoot.DialogKeys(form, Note, ref shootFailures);
      }

      // Last of the lot, and after the shutter has stopped. It is the only check here that
      // nests a message loop inside this one — a second shutter tick arriving mid-dialog would
      // photograph the wrong window — and the only one whose failure mode is a wait rather than
      // a wrong answer, so everything else has already been written to the log by the time it
      // runs.
      if (OperatingSystem.IsMacOS()) {
        // Said before the call, so a run that never came back is legible in the artifact as a
        // dialog that would not close rather than as a log that simply stops.
        Note("  modal dialog: showing one, which blocks until it closes itself");
        if (Shoot.Modal() is { } modal)
          Note("  " + modal);

        Note("  " + Shoot.RefusedSessionEnd(form, ref shootFailures));
        Shoot.OwnedDialogs(form, Note, ref shootFailures);
      }

      // Say what was actually exercised, not just that nothing complained: a run that injected
      // nothing and reported a pass would be the same lie as a blank screenshot reporting success.
      var injected = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
          ? $", {Shoot.Clicks} real click(s) and {Shoot.Keystrokes} real keystroke(s)"
              + (OperatingSystem.IsMacOS() ? $" and {Shoot.Hovers} real move(s)" : string.Empty)
              + " delivered through the OS input queue"
              + $", {Shoot.Focuses} of them moving the keyboard onto an editor the toolkit heard about"
          : string.Empty;

      Note(shootFailures == 0
          ? $"shoot: {page} page(s), every check passed{injected}"
          : $"shoot: {shootFailures} check(s) failed across {page} page(s){injected}");

      // AppKit ends the process itself once every form agreed, with exit code 0: only for a run that passed.
      if (OperatingSystem.IsMacOS() && shootFailures == 0) {
        Shoot.EndSession(form, Note);
        ++shootFailures;
        Note("session end: FAILED, the application is still running after it agreed");
      }

      form.Close();
    }
  };

  if (pages is not null && (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()))
    Shoot.ApplicationExits(Note, ref shootFailures);

  Note("gallery constructed, waiting for the window");
}

Application.Run(form);

// Says whether the loop ran at all. A backend under construction can return from Run before the
// shutter ever ticks, and the difference between "the shot failed" and "nothing ever asked for one"
// is invisible without this line.
if (shooting)
  Note($"loop returned, {shootShots} shot(s) taken");

if (measureStartup && !shooting)
  return Hawkynt.NativeForms.StartupProbe.StartupReport.ExitCode;

return shootFailures > 0 ? 1 : Autopilot.ExitCode;
