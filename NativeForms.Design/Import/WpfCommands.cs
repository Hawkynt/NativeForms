using System.Text;
using System.Text.RegularExpressions;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// What WPF's commands (#485) have that the toolkit's need: names of keys and mouse actions, the library commands, and the types
/// of <c>System.Windows.Input</c> that the code of a project is written against.
/// </summary>
/// <remarks>The names, keys and texts are those of dotnet/wpf (MIT).</remarks>
internal static partial class WpfCommands {
  /// <summary>Where the toolkit's commands are.</summary>
  internal const string Space = "Hawkynt.NativeForms.ComponentModel";

  private const string _input = "System.Windows.Input";
  private static readonly string[] _application = [
    "Cut", "Copy", "Paste", "Undo", "Redo", "Delete", "Find", "Replace", "SelectAll", "Help", "New", "Open", "Close", "Save", "SaveAs", "Print", "CancelPrint", "PrintPreview", "Properties", "ContextMenu", "CorrectionList", "Stop", "NotACommand",
  ];

  private static readonly (string Name, string Text, string Keys)[] _navigation = [
    ("BrowseBack", "Back", "Alt+Left;Backspace"), ("BrowseForward", "Forward", "Alt+Right;Shift+Backspace"), ("BrowseHome", "Home", "Alt+Home;BrowserHome"), ("BrowseStop", "Stop", "Alt+Esc;BrowserStop"),
    ("Refresh", "Refresh", "F5"), ("Favorites", "Favorites", "Ctrl+I"), ("Search", "Search", "F3"), ("IncreaseZoom", "Increase Zoom", ""), ("DecreaseZoom", "Decrease Zoom", ""), ("Zoom", "Zoom", ""),
    ("NextPage", "Next Page", ""), ("PreviousPage", "Previous Page", ""), ("FirstPage", "First Page", ""), ("LastPage", "Last Page", ""), ("GoToPage", "Go To Page", ""), ("NavigateJournal", "Navigate Journal", ""),
  ];

  /// <summary>The types that are the toolkit's own under WPF's names.</summary>
  private static readonly string[] _same = [
    "ApplicationCommands", "CanExecuteRoutedEventArgs", "CanExecuteRoutedEventHandler", "CommandBinding", "CommandBindingCollection", "ExecutedRoutedEventArgs", "ExecutedRoutedEventHandler",
    "InputBinding", "InputBindingCollection", "RoutedCommand", "RoutedUICommand",
  ];

  /// <summary>A command of WPF's libraries: its code and the text menus show for it; <see langword="null"/> for one the import does not have.</summary>
  /// <param name="name"><c>ApplicationCommands.Copy</c>, or <c>Copy</c>, which XAML takes too.</param>
  internal static (string Code, string Text)? Library(string name) {
    var dot = name.LastIndexOf('.');
    var (owner, member) = dot < 0 ? ("", name) : (name[..dot], name[(dot + 1)..]);
    if (owner is "" or "ApplicationCommands" && Array.IndexOf(_application, member) >= 0)
      return ($"{Space}.ApplicationCommands.{member}", Words(member));
    return owner is "" or "NavigationCommands" && Array.Find(_navigation, n => n.Name == member) is { Name: not null } found ? ($"{_input}.NavigationCommands.{member}", found.Text) : null;
  }

  /// <summary><c>SaveAs</c> as <c>Save As</c>.</summary>
  private static string Words(string name) {
    var result = new StringBuilder(name.Length + 2);
    foreach (var letter in name)
      (char.IsUpper(letter) && result.Length > 0 ? result.Append(' ') : result).Append(letter);
    return result.ToString();
  }

  /// <summary>A key by the name WPF has for it; <see langword="null"/> for one the toolkit does not have.</summary>
  internal static Keys? Key(string name) {
    name = name.Trim();
    name = name.ToUpperInvariant() switch {
      [>= '0' and <= '9' and var digit] => "D" + digit,
      "ESC" => "Escape", "DEL" => "Delete", "INS" => "Insert", "BS" or "BKSP" or "BACKSPACE" => "Back", "PGUP" or "PRIOR" => "PageUp", "PGDN" or "NEXT" => "PageDown",
      "PRTSC" => "PrintScreen", "BREAK" => "Cancel", "WIN" or "WINDOWS" => "LWin",
      _ => name,
    };
    return name.Length > 0 && char.IsLetter(name[0]) && Enum.TryParse<Keys>(name, true, out var key) && key is not (Keys.None or Keys.Modifiers or Keys.KeyCode or Keys.Control or Keys.Shift or Keys.Alt) && !name.Contains(',') ? key : null;
  }

  /// <summary>Modifiers such as <c>Ctrl+Shift</c>; <see langword="null"/> where one is none, or the Windows key, which the toolkit does not report.</summary>
  internal static Keys? Modifiers(string text) {
    var result = Keys.None;
    foreach (var part in text.Split(['+', ','], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
      switch (part.ToUpperInvariant()) {
        case "CTRL" or "CONTROL": result |= Keys.Control; break;
        case "SHIFT": result |= Keys.Shift; break;
        case "ALT": result |= Keys.Alt; break;
        case "NONE": break;
        default: return null;
      }

    return result;
  }

  /// <summary>Splits <c>Ctrl+S</c> into what goes before the last plus and what comes after it. What is after a comma is only shown.</summary>
  private static (string Modifiers, string Last) Parts(string gesture) {
    gesture = gesture.Split(',')[0].Trim();
    var plus = gesture.LastIndexOf('+');
    return plus < 0 ? ("", gesture) : (gesture[..plus], gesture[(plus + 1)..]);
  }

  /// <summary>The keys of a gesture such as <c>Ctrl+S</c>.</summary>
  internal static Keys? Gesture(string text) => Parts(text) is var (modifiers, key) ? Modifiers(modifiers) | Key(key) : null;

  /// <summary>A mouse action such as <c>Ctrl+LeftDoubleClick</c>; <see langword="null"/> for the wheel, which clicks nothing here.</summary>
  internal static (MouseButtons Button, int Clicks, Keys Modifiers)? MouseGesture(string text) {
    var (modifiers, action) = Parts(text);
    if (Modifiers(modifiers) is not { } held)
      return null;

    (MouseButtons, int)? found = action.Trim().ToUpperInvariant() switch {
      "LEFTCLICK" => (MouseButtons.Left, 1), "RIGHTCLICK" => (MouseButtons.Right, 1), "MIDDLECLICK" => (MouseButtons.Middle, 1),
      "LEFTDOUBLECLICK" => (MouseButtons.Left, 2), "RIGHTDOUBLECLICK" => (MouseButtons.Right, 2), "MIDDLEDOUBLECLICK" => (MouseButtons.Middle, 2),
      _ => null,
    };
    return found is var (button, clicks) ? (button, clicks, held) : null;
  }

  /// <summary>Keys as code.</summary>
  internal static string Code(Keys keys) {
    var parts = new List<string>();
    foreach (var modifier in (ReadOnlySpan<Keys>)[Keys.Control, Keys.Shift, Keys.Alt])
      if ((keys & modifier) != 0)
        parts.Add("Keys." + modifier);
    if ((keys & Keys.KeyCode) != 0 || parts.Count == 0)
      parts.Add("Keys." + (keys & Keys.KeyCode));
    return string.Join(" | ", parts);
  }

  /// <summary>Whether code needs <see cref="Types"/>.</summary>
  internal static bool AreUsedIn(string code) => code.Contains(_input, StringComparison.Ordinal) && Names().IsMatch(code);

  [GeneratedRegex(@"\b(ApplicationCommands|CanExecuteRoutedEvent\w+|CommandBinding\w*|CommandManager|ExecutedRoutedEvent\w+|InputBinding\w*|InputGestureCollection|Key|Keyboard|KeyBinding|KeyGesture|ModifierKeys|NavigationCommands|RoutedCommand|RoutedUICommand)\b", RegexOptions.CultureInvariant)]
  private static partial Regex Names();

  /// <summary>The types of WPF's commands that a project's code uses, on those of the toolkit.</summary>
  internal static string Types => field ??= $$"""
    // WPF's commands, which are the toolkit's here.
    {{string.Concat(_same.Select(static n => $"global using {n} = {Space}.{n};\n"))}}
    namespace {{_input}} {
      /// <summary>Asks the commands again whether they can run, each time the application is idle and when it is told to.</summary>
      public static class CommandManager {
        public static event System.EventHandler RequerySuggested {
          add => {{Space}}.CommandRequery.Suggested += value;
          remove => {{Space}}.CommandRequery.Suggested -= value;
        }

        public static void InvalidateRequerySuggested() => {{Space}}.CommandRequery.Suggest();
      }

      [System.Flags]
      public enum ModifierKeys { None, Alt, Control, Shift = 4 }

      /// <summary>The keys that are held down.</summary>
      public static class Keyboard {
        public static ModifierKeys Modifiers {
          get {
            var held = Hawkynt.NativeForms.Control.ModifierKeys;
            return ((held & Hawkynt.NativeForms.Keys.Control) != 0 ? ModifierKeys.Control : 0) | ((held & Hawkynt.NativeForms.Keys.Shift) != 0 ? ModifierKeys.Shift : 0) | ((held & Hawkynt.NativeForms.Keys.Alt) != 0 ? ModifierKeys.Alt : 0);
          }
        }
      }

      public enum Key { None, {{string.Join(", ", KeyNames().Select(static k => $"{k.Name} = {(int)k.Key}"))}} }

      public class KeyGesture(Key key, ModifierKeys modifiers, string displayString) {
        public KeyGesture(Key key) : this(key, ModifierKeys.None, "") { }
        public KeyGesture(Key key, ModifierKeys modifiers) : this(key, modifiers, "") { }
        public Key Key => key;
        public ModifierKeys Modifiers => modifiers;
        public string DisplayString => displayString;

        public static implicit operator Hawkynt.NativeForms.Keys(KeyGesture gesture) => Of(gesture.Key, gesture.Modifiers);

        internal static Hawkynt.NativeForms.Keys Of(Key key, ModifierKeys modifiers) => (Hawkynt.NativeForms.Keys)(int)key
          | ((modifiers & ModifierKeys.Control) != 0 ? Hawkynt.NativeForms.Keys.Control : 0)
          | ((modifiers & ModifierKeys.Shift) != 0 ? Hawkynt.NativeForms.Keys.Shift : 0)
          | ((modifiers & ModifierKeys.Alt) != 0 ? Hawkynt.NativeForms.Keys.Alt : 0);
      }

      public class InputGestureCollection : System.Collections.Generic.List<Hawkynt.NativeForms.Keys> {
        public InputGestureCollection() { }
        public InputGestureCollection(System.Collections.IList gestures) {
          foreach (var gesture in gestures)
            this.Add(gesture is KeyGesture keys ? keys : (Hawkynt.NativeForms.Keys)gesture);
        }
      }

      public class KeyBinding : {{Space}}.InputBinding {
        public KeyBinding() : base(Hawkynt.NativeForms.Keys.None) { }
        public KeyBinding(ICommand command, KeyGesture gesture) : base(command, gesture) { }
        public KeyBinding(ICommand command, Key key, ModifierKeys modifiers) : base(command, KeyGesture.Of(key, modifiers)) { }
        public Key Key { get; set { field = value; this.Keys = KeyGesture.Of(value, this.Modifiers); } }
        public ModifierKeys Modifiers { get; set { field = value; this.Keys = KeyGesture.Of(this.Key, value); } }
      }

      /// <summary>Commands nothing in the toolkit answers: a <c>CommandBinding</c> of the application says what they do.</summary>
      public static class NavigationCommands {
    {{string.Concat(_navigation.Select(static n => $"    public static {Space}.RoutedUICommand {n.Name} {{ get; }} = new(\"{n.Text}\", \"{n.Name}\"{string.Concat(n.Keys.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(static k => $", {string.Join(" | ", Code(Gesture(k)!.Value).Split(" | ").Select(static c => "Hawkynt.NativeForms." + c))}"))});\n"))}}  }
    }
    """;

  /// <summary>The names of WPF's keys that the toolkit has keys for.</summary>
  private static IEnumerable<(string Name, Keys Key)> KeyNames() => XamlDialect.Wpf.Find("Key")!.Values!.Select(static v => (v.Name, Key: Key(v.Name))).Where(static k => k.Key is not null).Select(static k => (k.Name, k.Key!.Value));
}
