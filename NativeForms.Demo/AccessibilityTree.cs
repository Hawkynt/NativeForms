using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// <c>--a11y-tree FILE [--a11y-case NAME]</c>: on macOS, reads the NSAccessibility tree of every gallery
/// page, or of one case of <see cref="AccessibilityCases"/>, and writes it to that file as
/// <c>## page N</c> or <c>## case NAME</c> sections in <see cref="AccessibleNode.Format"/>'s text.
/// </summary>
/// <remarks>
/// <para>
/// <c>AccessibilityTreeTests</c> starts this on macOS. AppKit answers accessibility queries, and creates
/// windows, only on the process's main thread, which a test runner's worker thread is not, so the tree is
/// read here, where <c>Application.Run</c> owns the main thread, one process per window. Linux and Windows read theirs inside the
/// test process, over AT-SPI and UI Automation.
/// </para>
/// <para>
/// The attributes asked (<c>AXChildren</c>, <c>AXRole</c>, <c>AXTitle</c>, <c>AXDescription</c>, …) are
/// what AppKit's accessibility server answers VoiceOver with, so the tree is the one VoiceOver walks:
/// ignored elements are skipped and their children lifted. An <c>AXUIElement</c> client in another
/// process would need the runner to grant the accessibility permission, which a hosted CI machine does
/// not.
/// </para>
/// </remarks>
internal static partial class AccessibilityTree {
  private const string _ObjC = "/usr/lib/libobjc.A.dylib";
  private const int _MaxNodes = 20000;

  /// <summary>
  /// Writes the tree of one <see cref="AccessibilityCases"/> entry, shown as the application's only
  /// window, as section <c>case NAME</c>; returns the exit code.
  /// </summary>
  public static int DumpCase(string name, string file) {
    if (Unsupported())
      return 2;

    var found = AccessibilityCases.All.FirstOrDefault(c => c.Name == name);
    if (found.Create is null) {
      Console.Error.WriteLine($"No accessibility case \"{name}\".");
      return 2;
    }

    var form = AccessibilityCases.FormFor(name, found.Create());
    return Drive(form, file, 1, (_, _) => "case " + name);
  }

  /// <summary>
  /// <c>--a11y-show NAME</c>: shows one case of <see cref="SiblingOrder.ReadingForm"/> for a client in another process. Each time
  /// the window stands it writes <c>ready SECTION</c> to the standard output and goes on after a line on the standard input:
  /// <c>case NAME</c>, then, with the last sibling brought to the front, <c>raised NAME</c>.
  /// </summary>
  public static int Show(string name) {
    if (SiblingOrder.ReadingForm(name) is not { } siblings) {
      Console.Error.WriteLine($"No sibling case \"{name}\".");
      return 2;
    }

    return Show(siblings.Form, 2, (_, read) => {
      if (read == 0)
        return "case " + name;

      siblings.Last.BringToFront();
      return "raised " + name;
    });
  }

  private static int Show(Form form, int reads, Func<Form, int, string> prepare) {
    var (ticks, read, answered) = (0, 0, 0);
    string? section = null;
    form.Load += (_, _) => {
      var timer = new Timer { Interval = 200 };
      timer.Tick += (_, _) => {
        if (++ticks < 5 || read > Volatile.Read(ref answered))
          return; // AppKit still lays the window out, or the client still reads

        if (section is not null) {
          ++read;
          Console.Out.WriteLine("ready " + section);
          section = null;
        } else if (read < reads)
          section = prepare(form, read);
        else {
          timer.Stop();
          form.Close();
        }
      };
      timer.Start();
    };

    new Thread(() => {
      while (Console.In.ReadLine() is not null)
        Interlocked.Increment(ref answered);

      Volatile.Write(ref answered, int.MaxValue); // the client is gone
    }) { IsBackground = true }.Start();

    Application.Run(form);
    return 0;
  }

  /// <summary>Writes the tree of the gallery with each page in front in turn, as sections <c>page N</c>.</summary>
  public static int Dump(MainForm gallery, string file) {
    if (Unsupported())
      return 2;

    return Drive(gallery, file, gallery.Tabs.TabPages.Count, static (form, page) => {
      ((MainForm)form).OpenPage(page);
      return "page " + page;
    });
  }

  private static bool Unsupported() {
    if (OperatingSystem.IsMacOS())
      return false;

    Console.Error.WriteLine("--a11y-tree reads NSAccessibility and runs on macOS only.");
    return true;
  }

  /// <summary>
  /// Runs <paramref name="form"/>; once it has been up for a second, reads its tree
  /// <paramref name="reads"/> times, a few ticks apart, calling <paramref name="prepare"/> (which
  /// returns the section name) before each, then closes it.
  /// </summary>
  private static int Drive(Form form, string file, int reads, Func<Form, int, string> prepare) {
    File.WriteAllText(file, string.Empty);
    var failures = 0;
    var tick = 0;
    var read = 0;
    string? section = null;
    form.Load += (_, _) => {
      var timer = new Timer { Interval = 200 };
      timer.Tick += (_, _) => {
        ++tick;
        if (tick < 5)
          return; // let AppKit finish laying the window out

        try {
          if (read >= reads) {
            timer.Stop();
            form.Close();
            return;
          }

          // Odd ticks prepare (select the page), even ticks read what the platform then reports.
          if (section is null)
            section = prepare(form, read);
          else {
            Write(file, section, form);
            section = null;
            ++read;
          }
        } catch (Exception exception) {
          ++failures;
          File.AppendAllText(file, $"## error\n{exception}\n\n");
          timer.Stop();
          form.Close();
        }
      };
      timer.Start();
    };

    Application.Run(form);
    return failures == 0 ? 0 : 1;
  }

  private static void Write(string file, string section, Form form) {
    var budget = _MaxNodes;
    var tree = Read(form.Handle, ref budget);
    File.AppendAllText(file, $"## {section}\n{tree.Format()}\n");
  }

  private static AccessibleNode Read(nint element, ref int budget) {
    var role = StringAttribute(element, "AXRole") ?? "?";
    var name = StringAttribute(element, "AXTitle");
    if (string.IsNullOrEmpty(name))
      name = StringAttribute(element, "AXDescription");

    // A label's text is its value, not its title.
    if (string.IsNullOrEmpty(name) && role == "AXStaticText")
      name = StringAttribute(element, "AXValue");

    var states = new List<string>();
    if (NumberAttribute(element, "AXEnabled") is 0)
      states.Add("disabled");

    if (role is "AXCheckBox" or "AXRadioButton" or "AXMenuItem")
      switch (NumberAttribute(element, "AXValue")) {
        case 1:
          states.Add("checked");
          break;
        case 2:
          states.Add("mixed");
          break;
      }

    if (NumberAttribute(element, "AXExpanded") is { } expanded)
      states.Add(expanded != 0 ? "expanded" : "collapsed");

    if (NumberAttribute(element, "AXSelected") is 1)
      states.Add("selected");

    var children = new List<AccessibleNode>();
    AddChildren(element, children, ref budget);
    return new(role, string.IsNullOrEmpty(name) ? null : name, states, children);
  }

  private static void AddChildren(nint element, List<AccessibleNode> into, ref int budget) {
    var array = Attribute(element, "AXChildren");
    if (array == 0 || !IsKindOf(array, "NSArray"))
      return;

    var count = (int)Send(array, Selector("count"));
    for (var i = 0; i < count && --budget > 0; ++i) {
      var child = Send(array, Selector("objectAtIndex:"), i);
      if (child == 0)
        continue;

      // The window's own close, minimize and zoom buttons are the system's, not the form's.
      if (StringAttribute(child, "AXSubrole") is "AXCloseButton" or "AXMinimizeButton" or "AXZoomButton" or "AXFullScreenButton")
        continue;

      if (Responds(child, "accessibilityIsIgnored") && SendBool(child, Selector("accessibilityIsIgnored")))
        AddChildren(child, into, ref budget);
      else
        into.Add(Read(child, ref budget));
    }
  }

  private static nint Attribute(nint element, string attribute)
      => Responds(element, "accessibilityAttributeValue:")
          ? Send(element, Selector("accessibilityAttributeValue:"), Name(attribute))
          : 0;

  private static string? StringAttribute(nint element, string attribute) {
    var value = Attribute(element, attribute);
    return value == 0 || !IsKindOf(value, "NSString")
        ? null
        : Marshal.PtrToStringUTF8(Send(value, Selector("UTF8String")));
  }

  private static int? NumberAttribute(nint element, string attribute) {
    var value = Attribute(element, attribute);
    return value == 0 || !IsKindOf(value, "NSNumber") ? null : (int)Send(value, Selector("integerValue"));
  }

  private static bool IsKindOf(nint instance, string className)
      => SendBool(instance, Selector("isKindOfClass:"), objc_getClass(className));

  /// <summary>Whether an object answers a selector; an unrecognized one ends the process on this platform.</summary>
  private static bool Responds(nint instance, string selector)
      => instance != 0 && SendBool(instance, Selector("respondsToSelector:"), Selector(selector));

  private static nint Selector(string name) {
    if (!_selectors.TryGetValue(name, out var selector))
      _selectors[name] = selector = sel_registerName(name);

    return selector;
  }

  /// <summary>An attribute name as an <c>NSString</c>, made once and kept for the process.</summary>
  private static nint Name(string attribute) {
    if (!_names.TryGetValue(attribute, out var name))
      _names[attribute] = name = SendUtf8(objc_getClass("NSString"), Selector("stringWithUTF8String:"), attribute) is var made && made != 0
          ? Send(made, Selector("retain"))
          : 0;

    return name;
  }

  private static readonly Dictionary<string, nint> _selectors = [];
  private static readonly Dictionary<string, nint> _names = [];

  [LibraryImport(_ObjC, StringMarshalling = StringMarshalling.Utf8)]
  private static partial nint objc_getClass(string name);

  [LibraryImport(_ObjC, StringMarshalling = StringMarshalling.Utf8)]
  private static partial nint sel_registerName(string name);

  [LibraryImport(_ObjC, EntryPoint = "objc_msgSend")]
  private static partial nint Send(nint receiver, nint selector);

  [LibraryImport(_ObjC, EntryPoint = "objc_msgSend")]
  private static partial nint Send(nint receiver, nint selector, nint argument);

  [LibraryImport(_ObjC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8)]
  private static partial nint SendUtf8(nint receiver, nint selector, string text);

  [LibraryImport(_ObjC, EntryPoint = "objc_msgSend")]
  [return: MarshalAs(UnmanagedType.U1)]
  private static partial bool SendBool(nint receiver, nint selector);

  [LibraryImport(_ObjC, EntryPoint = "objc_msgSend")]
  [return: MarshalAs(UnmanagedType.U1)]
  private static partial bool SendBool(nint receiver, nint selector, nint argument);
}
