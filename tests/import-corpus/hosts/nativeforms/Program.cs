using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// <c>NativeFormsHost &lt;type&gt; &lt;stem&gt; &lt;assembly&gt;...</c>: creates the converted form (or user control, on
/// a form of its size) named <c>type</c> from the first assembly that has it, runs it on the Win32 backend at
/// the screen's corner and writes <c>stem.converted.png</c> (its client area) and
/// <c>stem.converted.bounds.txt</c> (<c>client | width | height</c>, then <c>name | x | y | width | height</c>
/// for every visible named control, in client coordinates). Exit code 0 when captured, 3 when no assembly
/// has the type, 1 on a failure, whose exception goes to <c>stem.converted.error.txt</c>. Message boxes are
/// dismissed; notes go to <c>stem.converted.note.txt</c>.
/// </summary>
internal static class Program {
  private const int SettleMilliseconds = 1000;

  [STAThread]
  private static int Main(string[] args) {
    if (args.Length < 3) {
      Console.Error.WriteLine("usage: NativeFormsHost <type> <stem> <assembly>...");
      return 2;
    }

    var stem = args[1];
    var assemblies = args.Skip(2).Select(Path.GetFullPath).ToList();
    // The converted project's own packages (the compatibility package, say) come from its deps.json.
    var resolvers = assemblies.Where(a => File.Exists(Path.ChangeExtension(a, ".deps.json"))).Select(a => new AssemblyDependencyResolver(a)).ToList();
    AssemblyLoadContext.Default.Resolving += (context, name) => {
      foreach (var resolver in resolvers)
        if (resolver.ResolveAssemblyToPath(name) is { } path)
          return context.LoadFromAssemblyPath(path);
      return null;
    };
    AssemblyLoadContext.Default.ResolvingUnmanagedDll += (_, name) => {
      foreach (var resolver in resolvers)
        if (resolver.ResolveUnmanagedDllToPath(name) is { } path)
          return NativeLibrary.Load(path);
      return IntPtr.Zero;
    };

    BackendRegistry.Register(new Win32Backend());
    var thread = Capture.CurrentThread;
    var exit = 1;
    using (Capture.DismissDialogs(thread))
      try {
        var type = Find(args[0], assemblies);
        if (type == null)
          return 3;

        Environment.CurrentDirectory = Path.GetDirectoryName(type.Assembly.Location)!;
        var instance = Activator.CreateInstance(type, nonPublic: true);
        Form form;
        Control root;
        if (instance is Form f) {
          form = f;
          root = f;
        } else {
          root = (Control)instance!;
          if (root.Width <= 0 || root.Height <= 0)
            throw new InvalidOperationException($"the converted {type.Name} has no size ({root.Width}x{root.Height}) where the original has one");
          form = new Form { ClientSize = root.Size };
          root.Location = Point.Empty;
          form.Controls.Add(root);
        }

        form.StartPosition = FormStartPosition.Manual;
        form.Location = Point.Empty;
        var timer = new Timer { Interval = SettleMilliseconds };
        timer.Tick += (_, _) => {
          timer.Stop();
          try {
            var window = Capture.MainWindow(thread);
            var pixels = Capture.Client(window, out var width, out var height);
            Capture.WritePng(stem + ".converted.png", width, height, pixels);
            File.WriteAllLines(stem + ".converted.bounds.txt", Bounds(form, root, width, height));
            exit = 0;
          } catch (Exception e) {
            File.WriteAllText(stem + ".converted.error.txt", Capture.Describe(e) + Environment.NewLine + e);
          }

          form.Close();
        };
        timer.Start();
        try {
          Application.Run(form);
        } catch (Exception e) when (exit == 0) {
          Capture.Note("closing threw " + Capture.Describe(e));
        }

        if (exit != 0 && !File.Exists(stem + ".converted.error.txt"))
          File.WriteAllText(stem + ".converted.error.txt", "the form closed itself before the capture" + Environment.NewLine + string.Join(Environment.NewLine, Capture.Notes));
        if (Capture.Notes.Count > 0)
          File.WriteAllLines(stem + ".converted.note.txt", Capture.Notes);
        return exit;
      } catch (Exception e) {
        File.WriteAllText(stem + ".converted.error.txt", Capture.Describe(e) + Environment.NewLine + string.Join(Environment.NewLine, Capture.Notes) + Environment.NewLine + e);
        return 1;
      }
  }

  // The type is looked up in the build's own assemblies; the framework and package ones next to them
  // only resolve dependencies.
  private static bool Searched(string path) {
    var file = Path.GetFileName(path);
    return !file.StartsWith("System.", StringComparison.OrdinalIgnoreCase) && !file.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase)
      && !file.StartsWith("Hawkynt.", StringComparison.OrdinalIgnoreCase);
  }

  private static Type Find(string name, List<string> assemblies) {
    foreach (var path in assemblies.Where(Searched))
      try {
        var type = Assembly.LoadFrom(path).GetType(name, throwOnError: false);
        if (type != null)
          return type;
      } catch (BadImageFormatException) {
      } catch (FileLoadException) {
      } catch (TypeLoadException) {
      }

    return null;
  }

  // Child locations are relative to their parent, as the designer's scene adds them up.
  private static IEnumerable<string> Bounds(Form form, Control root, int width, int height) {
    yield return string.Format(CultureInfo.InvariantCulture, "client | {0} | {1}", width, height);
    var pending = new Stack<(Control Control, Point Origin)>();
    var start = root == form ? Point.Empty : root.Location;
    foreach (var child in root.Controls.Reverse())
      pending.Push((child, start));
    while (pending.Count > 0) {
      var (control, origin) = pending.Pop();
      if (!control.Visible)
        continue;

      var at = new Point(origin.X + control.Left, origin.Y + control.Top);
      if (!string.IsNullOrEmpty(control.Name))
        yield return string.Format(CultureInfo.InvariantCulture, "{0} | {1} | {2} | {3} | {4}", control.Name, at.X, at.Y, control.Width, control.Height);
      foreach (var child in control.Controls.Reverse())
        pending.Push((child, at));
    }
  }
}
