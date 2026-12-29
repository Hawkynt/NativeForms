using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Demo;

namespace Hawkynt.NativeForms.Tests.Accessibility;

/// <summary>
/// Reads the accessibility tree of another process's windows on macOS as VoiceOver does, as an <c>AXUIElement</c>
/// client, into <see cref="AccessibleNode"/>s.
/// </summary>
/// <remarks>
/// The system lets a process ask others only with the accessibility permission (<see cref="IsTrusted"/>). A hosted CI
/// runner has it; on a desk the terminal needs it in System Settings, Privacy &amp; Security, Accessibility.
/// </remarks>
internal static partial class AxTreeReader {
  private const string _Services = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";
  private const string _Foundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
  private const int _MaxNodes = 20000;
  private const uint _Utf8 = 0x08000100;
  private const nint _Int64 = 4;

  /// <summary>Whether this process may ask others.</summary>
  public static bool IsTrusted() => AXIsProcessTrusted() != 0;

  /// <summary>The tree of the first window of <paramref name="process"/>, or <see langword="null"/> while it has none.</summary>
  public static AccessibleNode? ReadWindow(int process) {
    var application = AXUIElementCreateApplication(process);
    try {
      var windows = Copy(application, "AXWindows");
      if (windows == 0)
        return null;

      try {
        var budget = _MaxNodes;
        return CFArrayGetCount(windows) > 0 ? Read(CFArrayGetValueAtIndex(windows, 0), ref budget) : null;
      } finally {
        CFRelease(windows);
      }
    } finally {
      CFRelease(application);
    }
  }

  private static AccessibleNode Read(nint element, ref int budget) {
    var role = Text(element, "AXRole") ?? "?";
    var name = Text(element, "AXTitle");
    if (string.IsNullOrEmpty(name))
      name = Text(element, "AXDescription");

    // A label's text is its value, not its title.
    if (string.IsNullOrEmpty(name) && role == "AXStaticText")
      name = Text(element, "AXValue");

    var states = new List<string>();
    if (Number(element, "AXEnabled") is 0)
      states.Add("disabled");

    if (role is "AXCheckBox" or "AXRadioButton" or "AXMenuItem")
      switch (Number(element, "AXValue")) {
        case 1:
          states.Add("checked");
          break;
        case 2:
          states.Add("mixed");
          break;
      }

    if (Number(element, "AXExpanded") is { } expanded)
      states.Add(expanded != 0 ? "expanded" : "collapsed");

    if (Number(element, "AXSelected") is 1)
      states.Add("selected");

    var children = new List<AccessibleNode>();
    var list = Copy(element, "AXChildren");
    if (list != 0)
      try {
        for (nint i = 0, count = CFArrayGetCount(list); i < count && --budget > 0; ++i) {
          var child = CFArrayGetValueAtIndex(list, i);

          // The window's own close, minimize and zoom buttons are the system's, not the form's.
          if (Text(child, "AXSubrole") is not ("AXCloseButton" or "AXMinimizeButton" or "AXZoomButton" or "AXFullScreenButton"))
            children.Add(Read(child, ref budget));
        }
      } finally {
        CFRelease(list);
      }

    return new(role, string.IsNullOrEmpty(name) ? null : name, states, children);
  }

  private static string? Text(nint element, string attribute) {
    var value = Copy(element, attribute);
    if (value == 0)
      return null;

    try {
      if (CFGetTypeID(value) != CFStringGetTypeID())
        return null;

      var buffer = new byte[CFStringGetLength(value) * 4 + 1];
      return CFStringGetCString(value, buffer, buffer.Length, _Utf8) == 0 ? null : System.Text.Encoding.UTF8.GetString(buffer, 0, Array.IndexOf(buffer, (byte)0));
    } finally {
      CFRelease(value);
    }
  }

  private static long? Number(nint element, string attribute) {
    var value = Copy(element, attribute);
    if (value == 0)
      return null;

    try {
      var type = CFGetTypeID(value);
      if (type == CFBooleanGetTypeID())
        return CFBooleanGetValue(value);

      return type == CFNumberGetTypeID() && CFNumberGetValue(value, _Int64, out var number) != 0 ? number : null;
    } finally {
      CFRelease(value);
    }
  }

  /// <summary>An attribute's value, which the caller releases; 0 for one the element does not have.</summary>
  private static nint Copy(nint element, string attribute) {
    var name = CFStringCreateWithCString(0, attribute, _Utf8);
    try {
      return AXUIElementCopyAttributeValue(element, name, out var value) == 0 ? value : 0;
    } finally {
      CFRelease(name);
    }
  }

  [LibraryImport(_Services)]
  private static partial byte AXIsProcessTrusted();

  [LibraryImport(_Services)]
  private static partial nint AXUIElementCreateApplication(int process);

  [LibraryImport(_Services)]
  private static partial int AXUIElementCopyAttributeValue(nint element, nint attribute, out nint value);

  [LibraryImport(_Foundation)]
  private static partial void CFRelease(nint instance);

  [LibraryImport(_Foundation)]
  private static partial nint CFGetTypeID(nint instance);

  [LibraryImport(_Foundation)]
  private static partial nint CFArrayGetCount(nint array);

  [LibraryImport(_Foundation)]
  private static partial nint CFArrayGetValueAtIndex(nint array, nint index);

  [LibraryImport(_Foundation, StringMarshalling = StringMarshalling.Utf8)]
  private static partial nint CFStringCreateWithCString(nint allocator, string text, uint encoding);

  [LibraryImport(_Foundation)]
  private static partial nint CFStringGetTypeID();

  [LibraryImport(_Foundation)]
  private static partial nint CFStringGetLength(nint text);

  [LibraryImport(_Foundation)]
  private static partial byte CFStringGetCString(nint text, [Out] byte[] buffer, nint size, uint encoding);

  [LibraryImport(_Foundation)]
  private static partial nint CFBooleanGetTypeID();

  [LibraryImport(_Foundation)]
  private static partial byte CFBooleanGetValue(nint value);

  [LibraryImport(_Foundation)]
  private static partial nint CFNumberGetTypeID();

  [LibraryImport(_Foundation)]
  private static partial byte CFNumberGetValue(nint number, nint type, out long value);
}
