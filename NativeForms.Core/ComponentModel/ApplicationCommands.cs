namespace Hawkynt.NativeForms.ComponentModel;

/// <summary>
/// The commands most applications have, with WPF's names, texts and keys. They do nothing until a <see cref="CommandBinding"/> runs
/// them, except <see cref="Copy"/>, <see cref="Cut"/>, <see cref="Paste"/>, <see cref="Undo"/>, <see cref="Redo"/> and
/// <see cref="SelectAll"/>, which the text boxes of the toolkit know.
/// </summary>
/// <remarks>A <see cref="TextBox"/> can always paste while it is not read-only: the clipboard is only read when somebody pastes.</remarks>
/// <example><code>copyItem.Command = ApplicationCommands.Copy;   // copies the selection of the text box with the focus</code></example>
public static class ApplicationCommands {
  /// <summary>Cut, <c>Ctrl+X</c>.</summary>
  public static RoutedUICommand Cut { get; } = new("Cut", "Cut", Keys.Control | Keys.X, Keys.Shift | Keys.Delete);

  /// <summary>Copy, <c>Ctrl+C</c>.</summary>
  public static RoutedUICommand Copy { get; } = new("Copy", "Copy", Keys.Control | Keys.C, Keys.Control | Keys.Insert);

  /// <summary>Paste, <c>Ctrl+V</c>.</summary>
  public static RoutedUICommand Paste { get; } = new("Paste", "Paste", Keys.Control | Keys.V, Keys.Shift | Keys.Insert);

  /// <summary>Undo, <c>Ctrl+Z</c>.</summary>
  public static RoutedUICommand Undo { get; } = new("Undo", "Undo", Keys.Control | Keys.Z);

  /// <summary>Redo, <c>Ctrl+Y</c>.</summary>
  public static RoutedUICommand Redo { get; } = new("Redo", "Redo", Keys.Control | Keys.Y);

  /// <summary>Delete, <c>Del</c>.</summary>
  public static RoutedUICommand Delete { get; } = new("Delete", "Delete", Keys.Delete);

  /// <summary>Find, <c>Ctrl+F</c>.</summary>
  public static RoutedUICommand Find { get; } = new("Find", "Find", Keys.Control | Keys.F);

  /// <summary>Replace, <c>Ctrl+H</c>.</summary>
  public static RoutedUICommand Replace { get; } = new("Replace", "Replace", Keys.Control | Keys.H);

  /// <summary>Select all, <c>Ctrl+A</c>.</summary>
  public static RoutedUICommand SelectAll { get; } = new("Select All", "SelectAll", Keys.Control | Keys.A);

  /// <summary>Help, <c>F1</c>.</summary>
  public static RoutedUICommand Help { get; } = new("Help", "Help", Keys.F1);

  /// <summary>New, <c>Ctrl+N</c>.</summary>
  public static RoutedUICommand New { get; } = new("New", "New", Keys.Control | Keys.N);

  /// <summary>Open, <c>Ctrl+O</c>.</summary>
  public static RoutedUICommand Open { get; } = new("Open", "Open", Keys.Control | Keys.O);

  /// <summary>Close, without a key.</summary>
  public static RoutedUICommand Close { get; } = new("Close", "Close");

  /// <summary>Save, <c>Ctrl+S</c>.</summary>
  public static RoutedUICommand Save { get; } = new("Save", "Save", Keys.Control | Keys.S);

  /// <summary>Save as, without a key.</summary>
  public static RoutedUICommand SaveAs { get; } = new("Save As", "SaveAs");

  /// <summary>Print, <c>Ctrl+P</c>.</summary>
  public static RoutedUICommand Print { get; } = new("Print", "Print", Keys.Control | Keys.P);

  /// <summary>Cancel print, without a key.</summary>
  public static RoutedUICommand CancelPrint { get; } = new("Cancel Print", "CancelPrint");

  /// <summary>Print preview, <c>Ctrl+F2</c>.</summary>
  public static RoutedUICommand PrintPreview { get; } = new("Print Preview", "PrintPreview", Keys.Control | Keys.F2);

  /// <summary>Properties, <c>F4</c>.</summary>
  public static RoutedUICommand Properties { get; } = new("Properties", "Properties", Keys.F4);

  /// <summary>Context menu, <c>Shift+F10</c> and the menu key.</summary>
  public static RoutedUICommand ContextMenu { get; } = new("Context Menu", "ContextMenu", Keys.Shift | Keys.F10, Keys.Apps);

  /// <summary>Correction list, without a key.</summary>
  public static RoutedUICommand CorrectionList { get; } = new("Correction List", "CorrectionList");

  /// <summary>Stop, <c>Esc</c>.</summary>
  public static RoutedUICommand Stop { get; } = new("Stop", "Stop", Keys.Escape);

  /// <summary>No command: an <see cref="InputBinding"/> of it leaves the key to the controls around.</summary>
  public static RoutedUICommand NotACommand { get; } = new("Not a Command", "NotACommand");
}
