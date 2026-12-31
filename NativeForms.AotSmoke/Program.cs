using System.Drawing;
using System.Runtime.CompilerServices;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Flags;

// Every shipped package, as a Native AOT consumer meets it: all three backends registered, the one
// for this OS resolved, a real window shown and painted, the platform's off-screen renderer drawn
// on and read back, and the flag images decoded. Exits 0 only if every check holds.
BackendRegistry.Register(new Win32Backend());
BackendRegistry.Register(new GtkBackend());
BackendRegistry.Register(new CocoaBackend());

var failures = new List<string>();
void Check(bool condition, string what) {
  Console.WriteLine((condition ? "ok   " : "FAIL ") + what);
  if (!condition)
    failures.Add(what);
}

Console.WriteLine($"runtime: {(RuntimeFeature.IsDynamicCodeSupported ? "jit" : "native aot")}");
var backend = BackendRegistry.Resolve();
Console.WriteLine($"backend: {backend.Name}");

var form = new Form { Text = "NativeForms AOT smoke test", ClientSize = new(320, 160) };
form.Controls.Add(new Label { Bounds = new(20, 40, 260, 24), Text = "Hello from Native AOT." });
var sentinel = new FirstPaint { Dock = DockStyle.Top, Height = 2 };
form.Controls.Add(sentinel);

var painted = false;
sentinel.Painted += () => {
  if (painted)
    return;

  painted = true;
  Check(true, "the form painted");

  using (var surface = backend.CreateBitmapSurface(7, 5, Color.White)) {
    surface.Graphics.FillRectangle(Color.FromArgb(255, 200, 0, 0), new Rectangle(2, 1, 3, 2));
    var pixels = new int[surface.Width * surface.Height];
    surface.CopyPixels(pixels);
    Check(pixels[(1 * 7) + 2] == unchecked((int)0xFFC80000) && pixels[0] == Color.White.ToArgb(), "off-screen fill reads back exactly");
  }

  var png = FlagImages.GetPng("de", 16);
  Check(png is { Length: > 8 } && png[0] == 0x89 && png[1] == (byte)'P', "flag PNG is an embedded resource");
  using (var flags = FlagImages.CreateImageList(["de", "fr", "jp"]))
    Check(flags.Count == 3 && flags.ContainsKey("jp"), "flag images decode into an ImageList");

  var settle = new Hawkynt.NativeForms.Timer { Interval = 1 };
  settle.Tick += (_, _) => {
    settle.Stop();
    form.Close();
  };
  settle.Start();
};

form.Load += (_, _) => {
  var watchdog = new Hawkynt.NativeForms.Timer { Interval = 30_000 };
  watchdog.Tick += (_, _) => {
    watchdog.Stop();
    if (painted)
      return;

    Check(false, "the form painted within 30 s");
    form.Close();
  };
  watchdog.Start();
};

Application.Run(form);
Check(painted, "the message loop ran to the first paint and returned");

Console.WriteLine(failures.Count == 0 ? "AOT smoke test passed" : $"{failures.Count} check(s) failed");
return failures.Count == 0 ? 0 : 1;

/// <summary>A strip whose first paint is the form's.</summary>
internal sealed class FirstPaint : OwnerDrawnControl {
  public event Action? Painted;

  protected override void OnPaint(PaintEventArgs e) => this.Painted?.Invoke();
}
