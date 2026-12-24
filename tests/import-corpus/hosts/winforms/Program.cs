using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
#if NET
using System.Runtime.InteropServices;
using System.Runtime.Loader;
#endif
using System.Threading;
using System.Windows.Forms;

/// <summary>
/// <c>WinFormsHost &lt;type&gt; &lt;stem&gt; &lt;assembly&gt;...</c>: creates the WinForms form (or user control, on a
/// form of its size) named <c>type</c> from the first assembly that has it, shows it at the screen's corner
/// and writes <c>stem.original.png</c> (its client area) and <c>stem.original.bounds.txt</c>
/// (<c>client | width | height</c>, then <c>name | x | y | width | height</c> for every visible named
/// control, in client coordinates). Exit code 0 when captured, 3 when no assembly has the type, 4 when the
/// type is nothing to compare (a component, an abstract class, a constructor with arguments, a control
/// without a size; the reason goes to <c>stem.original.skip.txt</c>), 1 on a failure, whose exception goes
/// to <c>stem.original.error.txt</c>. Message boxes the form raises are
/// dismissed and an exception while it opens does not stop the capture; both go to
/// <c>stem.original.note.txt</c>. A form that looks different a second later gets <c>stem.original.live.txt</c>.
/// </summary>
internal static class Program {
  private static readonly List<string> _assemblies = new List<string>();

  [STAThread]
  private static int Main(string[] args) {
    if (args.Length < 3) {
      Console.Error.WriteLine("usage: WinFormsHost <type> <stem> <assembly>...");
      return 2;
    }

    var stem = args[1];
    _assemblies.AddRange(args.Skip(2).Select(Path.GetFullPath));
    AppDomain.CurrentDomain.AssemblyResolve += Resolve;
#if NET
    // A .NET build resolves its package assemblies through its deps.json: the platform's own
    // System.Data.SqlClient under runtimes/win, not the stub next to the executable.
    var resolvers = _assemblies.Where(a => File.Exists(Path.ChangeExtension(a, ".deps.json"))).Select(a => new AssemblyDependencyResolver(a)).ToList();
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
#endif
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
    Application.ThreadException += (_, e) => Capture.Note("unhandled " + Capture.Describe(e.Exception));
    using (Capture.DismissDialogs(Capture.CurrentThread))
      try {
        var type = Find(args[0]);
        if (type == null)
          return 3;

        // A type the comparison cannot open is left out, not counted as a difference.
        var skip = type.IsAbstract ? "an abstract class"
          : !typeof(Control).IsAssignableFrom(type) ? "a component, not a control"
          : type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null) == null ? "it needs constructor arguments"
          : null;
        if (skip != null) {
          File.WriteAllText(stem + ".original.skip.txt", skip + Environment.NewLine);
          return 4;
        }

        Environment.CurrentDirectory = Path.GetDirectoryName(type.Assembly.Location);
        var instance = Activator.CreateInstance(type, nonPublic: true);
        Form form;
        Control root;
        if (instance is Form f) {
          form = f;
          root = f;
        } else {
          root = (Control)instance;
          if (root.Width <= 0 || root.Height <= 0) {
            File.WriteAllText(stem + ".original.skip.txt", "a control without a size of its own" + Environment.NewLine);
            return 4;
          }

          form = new Form { AutoScaleMode = AutoScaleMode.None, ClientSize = root.Size };
          root.Location = Point.Empty;
          form.Controls.Add(root);
        }

        form.StartPosition = FormStartPosition.Manual;
        form.Location = Point.Empty;
        form.WindowState = FormWindowState.Normal;
        form.ShowInTaskbar = false;
        try {
          form.Show();
        } catch (Exception e) when (form.IsHandleCreated) {
          Capture.Note("opening threw " + Capture.Describe(e));
        }

        Settle();
        if (form.IsDisposed || !form.Visible)
          throw new InvalidOperationException("the form closed itself while opening");
        form.Refresh();
        Settle();
        var pixels = Capture.Client(form.Handle, out var width, out var height);
        Capture.WritePng(stem + ".original.png", width, height, pixels);
        // A second look a second later: a form a timer or an animation repaints scores differently every run.
        Settle();
        Settle();
        if (!form.IsDisposed && Changed(pixels, Capture.Client(form.Handle, out _, out _)) > 0.005)
          File.WriteAllText(stem + ".original.live.txt", "the original changes while it runs" + Environment.NewLine);
        File.WriteAllLines(stem + ".original.bounds.txt", Bounds(form, root));
        if (Capture.Notes.Count > 0)
          File.WriteAllLines(stem + ".original.note.txt", Capture.Notes);
        return 0;
      } catch (Exception e) {
        File.WriteAllText(stem + ".original.error.txt", Capture.Describe(e) + Environment.NewLine + string.Join(Environment.NewLine, Capture.Notes) + Environment.NewLine + e);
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

  private static Type Find(string name) {
    foreach (var path in _assemblies.Where(Searched))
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

  // A dependency next to another candidate (a library in its own bin folder).
  private static Assembly Resolve(object sender, ResolveEventArgs e) {
    var name = new AssemblyName(e.Name).Name;
    foreach (var path in _assemblies)
      if (string.Equals(Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase))
        return Assembly.LoadFrom(path);

    return null;
  }

  /// <summary>The share of the pixels two captures differ in; a blinking caret stays below half a percent.</summary>
  private static double Changed(int[] first, int[] second) {
    if (first.Length != second.Length)
      return 1;

    var count = 0;
    for (var i = 0; i < first.Length; ++i)
      if (first[i] != second[i])
        ++count;

    return first.Length == 0 ? 0 : (double)count / first.Length;
  }

  private static void Settle() {
    for (var i = 0; i < 20; ++i) {
      Application.DoEvents();
      Thread.Sleep(25);
    }
  }

  private static IEnumerable<string> Bounds(Form form, Control root) {
    yield return string.Format(CultureInfo.InvariantCulture, "client | {0} | {1}", form.ClientSize.Width, form.ClientSize.Height);
    var pending = new Stack<Control>(root.Controls.Cast<Control>().Reverse());
    while (pending.Count > 0) {
      var control = pending.Pop();
      if (!control.Visible)
        continue;

      if (!string.IsNullOrEmpty(control.Name)) {
        var location = form.PointToClient(control.Parent.PointToScreen(control.Location));
        yield return string.Format(CultureInfo.InvariantCulture, "{0} | {1} | {2} | {3} | {4}", control.Name, location.X, location.Y, control.Width, control.Height);
      }

      foreach (var child in control.Controls.Cast<Control>().Reverse())
        pending.Push(child);
    }
  }
}
