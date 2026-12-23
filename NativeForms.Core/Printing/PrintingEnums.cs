namespace Hawkynt.NativeForms.Printing;

/// <summary>Which pages of a document the user chose to print; the values are those of <c>System.Drawing.Printing.PrintRange</c>.</summary>
public enum PrintRange {
  /// <summary>Every page.</summary>
  AllPages = 0,

  /// <summary>The selection the application has; it decides what that is.</summary>
  Selection = 1,

  /// <summary>The pages from <see cref="PrinterSettings.FromPage"/> to <see cref="PrinterSettings.ToPage"/>.</summary>
  SomePages = 2,

  /// <summary>The page the application shows; it decides which that is.</summary>
  CurrentPage = 0x400000,
}

/// <summary>Whether and how a printer prints on both sides of the paper; the values are those of <c>System.Drawing.Printing.Duplex</c>.</summary>
public enum Duplex {
  /// <summary>The printer's own setting.</summary>
  Default = -1,

  /// <summary>One side only.</summary>
  Simplex = 1,

  /// <summary>Both sides, turned over on the long edge of a portrait page (a book).</summary>
  Vertical = 2,

  /// <summary>Both sides, turned over on the short edge of a portrait page (a notepad).</summary>
  Horizontal = 3,
}

/// <summary>Where a print run goes; the values are those of <c>System.Drawing.Printing.PrintAction</c>.</summary>
public enum PrintAction {
  /// <summary>To a file the printer driver writes.</summary>
  PrintToFile = 0,

  /// <summary>To a print preview.</summary>
  PrintToPreview = 1,

  /// <summary>To a printer.</summary>
  PrintToPrinter = 2,
}

/// <summary>
/// The standard paper sizes; the values are those of <c>System.Drawing.Printing.PaperKind</c> (and of the
/// Win32 <c>DMPAPER_</c> constants), so a size round-trips through a Windows printer driver unchanged.
/// </summary>
public enum PaperKind {
  /// <summary>A size the paper's name and dimensions describe.</summary>
  Custom = 0,

  /// <summary>Letter, 8.5 × 11 in.</summary>
  Letter = 1,

  /// <summary>Tabloid, 11 × 17 in.</summary>
  Tabloid = 3,

  /// <summary>Ledger, 17 × 11 in.</summary>
  Ledger = 4,

  /// <summary>Legal, 8.5 × 14 in.</summary>
  Legal = 5,

  /// <summary>Statement, 5.5 × 8.5 in.</summary>
  Statement = 6,

  /// <summary>Executive, 7.25 × 10.5 in.</summary>
  Executive = 7,

  /// <summary>A3, 297 × 420 mm.</summary>
  A3 = 8,

  /// <summary>A4, 210 × 297 mm.</summary>
  A4 = 9,

  /// <summary>A5, 148 × 210 mm.</summary>
  A5 = 11,

  /// <summary>B4 (JIS), 257 × 364 mm.</summary>
  B4 = 12,

  /// <summary>B5 (JIS), 182 × 257 mm.</summary>
  B5 = 13,

  /// <summary>Folio, 8.5 × 13 in.</summary>
  Folio = 14,

  /// <summary>#10 envelope, 4.125 × 9.5 in.</summary>
  Number10Envelope = 20,

  /// <summary>DL envelope, 110 × 220 mm.</summary>
  DLEnvelope = 27,

  /// <summary>C5 envelope, 162 × 229 mm.</summary>
  C5Envelope = 28,

  /// <summary>A6, 105 × 148 mm.</summary>
  A6 = 70,
}
