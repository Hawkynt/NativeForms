using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// <c>--a11y-tree FILE</c>: on macOS, reads the NSAccessibility tree of every case in
/// <see cref="AccessibilityCases"/> and of every gallery page, and writes them to
/// that file as <c>## case NAME</c> and <c>## page N</c> sections in
/// <see cref="AccessibleNode.Format"/>'s text.
/// </summary>
/// <remarks>
/// <para>
/// <c>AccessibilityTreeTests</c> starts this on macOS. AppKit answers accessibility queries, and creates
/// windows, only on the process's main thread, which a test runner's worker thread is not, so the tree is
/// read here, where <c>Application.Run</c> owns the main thread. Linux and Windows read theirs inside the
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

  /// <summary>Runs the dump with <paramref name="gallery"/> as the main window; returns the exit code.</summary>
  public static int Dump(MainForm gallery, string file) {
    if (!OperatingSystem.IsMacOS()) {
      Console.Error.WriteLine("--a11y-tree reads NSAccessibility and runs on macOS only.");
      return 2;
    }

    File.WriteAllText(file, string.Empty);
    var failures = 0;
    var step = 0;
    var cases = AccessibilityCases.All;
    Form? open = null;

    gallery.Load += (_, _) => {
      var timer = new Timer { Interval = 200 };
      timer.Tick += (_, _) => {
        try {
          // Two ticks per case: show its window, then read it once AppKit has laid it out.
          if (step < cases.Count * 2) {
            var index = step / 2;
            if (step % 2 == 0) {
              open = AccessibilityCases.FormFor(cases[index].Name, cases[index].Create());
              open.Show();
            } else {
              Write(file, "case " + cases[index].Name, open!);
              open!.Close();
              open = null;
            }
          } else {
            var page = (step - cases.Count * 2) / 2;
            if (page >= gallery.Tabs.TabPages.Count) {
              timer.Stop();
              gallery.Close();
              return;
            }

            if (step % 2 == 0)
              gallery.OpenPage(page);
            else
              Write(file, "page " + page, gallery);
          }
        } catch (Exception exception) {
          ++failures;
          File.AppendAllText(file, $"## error at step {step}\n{exception}\n\n");
        }

        ++step;
      };
      timer.Start();
    };

    Application.Run(gallery);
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
