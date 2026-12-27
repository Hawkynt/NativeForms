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

  /// <summary>Letter Small.</summary>
  LetterSmall = 2,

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

  /// <summary>A4 Small.</summary>
  A4Small = 10,

  /// <summary>A5, 148 × 210 mm.</summary>
  A5 = 11,

  /// <summary>B4 (JIS), 257 × 364 mm.</summary>
  B4 = 12,

  /// <summary>B5 (JIS), 182 × 257 mm.</summary>
  B5 = 13,

  /// <summary>Folio, 8.5 × 13 in.</summary>
  Folio = 14,

  /// <summary>Quarto.</summary>
  Quarto = 15,

  /// <summary>10 × 14 in.</summary>
  Standard10x14 = 16,

  /// <summary>11 × 17 in.</summary>
  Standard11x17 = 17,

  /// <summary>Note.</summary>
  Note = 18,

  /// <summary>#9 Envelope.</summary>
  Number9Envelope = 19,

  /// <summary>#10 envelope, 4.125 × 9.5 in.</summary>
  Number10Envelope = 20,

  /// <summary>#11 Envelope.</summary>
  Number11Envelope = 21,

  /// <summary>#12 Envelope.</summary>
  Number12Envelope = 22,

  /// <summary>#14 Envelope.</summary>
  Number14Envelope = 23,

  /// <summary>C size sheet, 17 × 22 in.</summary>
  CSheet = 24,

  /// <summary>D size sheet, 22 × 34 in.</summary>
  DSheet = 25,

  /// <summary>E size sheet, 34 × 44 in.</summary>
  ESheet = 26,

  /// <summary>DL envelope, 110 × 220 mm.</summary>
  DLEnvelope = 27,

  /// <summary>C5 envelope, 162 × 229 mm.</summary>
  C5Envelope = 28,

  /// <summary>C3 Envelope.</summary>
  C3Envelope = 29,

  /// <summary>C4 Envelope.</summary>
  C4Envelope = 30,

  /// <summary>C6 Envelope.</summary>
  C6Envelope = 31,

  /// <summary>C65 Envelope.</summary>
  C65Envelope = 32,

  /// <summary>B4 Envelope.</summary>
  B4Envelope = 33,

  /// <summary>B5 Envelope.</summary>
  B5Envelope = 34,

  /// <summary>B6 Envelope.</summary>
  B6Envelope = 35,

  /// <summary>Italy Envelope.</summary>
  ItalyEnvelope = 36,

  /// <summary>Monarch Envelope.</summary>
  MonarchEnvelope = 37,

  /// <summary>Personal Envelope.</summary>
  PersonalEnvelope = 38,

  /// <summary>US Standard Fanfold.</summary>
  USStandardFanfold = 39,

  /// <summary>German Standard Fanfold.</summary>
  GermanStandardFanfold = 40,

  /// <summary>German Legal Fanfold.</summary>
  GermanLegalFanfold = 41,

  /// <summary>B4 (ISO).</summary>
  IsoB4 = 42,

  /// <summary>Japanese Postcard.</summary>
  JapanesePostcard = 43,

  /// <summary>9 × 11 in.</summary>
  Standard9x11 = 44,

  /// <summary>10 × 11 in.</summary>
  Standard10x11 = 45,

  /// <summary>15 × 11 in.</summary>
  Standard15x11 = 46,

  /// <summary>Invite Envelope.</summary>
  InviteEnvelope = 47,

  /// <summary>Letter Extra.</summary>
  LetterExtra = 50,

  /// <summary>Legal Extra.</summary>
  LegalExtra = 51,

  /// <summary>Tabloid Extra.</summary>
  TabloidExtra = 52,

  /// <summary>A4 Extra.</summary>
  A4Extra = 53,

  /// <summary>Letter Transverse.</summary>
  LetterTransverse = 54,

  /// <summary>A4 Transverse.</summary>
  A4Transverse = 55,

  /// <summary>Letter Extra Transverse.</summary>
  LetterExtraTransverse = 56,

  /// <summary>SuperA.</summary>
  APlus = 57,

  /// <summary>SuperB.</summary>
  BPlus = 58,

  /// <summary>Letter Plus.</summary>
  LetterPlus = 59,

  /// <summary>A4 Plus.</summary>
  A4Plus = 60,

  /// <summary>A5 Transverse.</summary>
  A5Transverse = 61,

  /// <summary>B5 Transverse.</summary>
  B5Transverse = 62,

  /// <summary>A3 Extra.</summary>
  A3Extra = 63,

  /// <summary>A5 Extra.</summary>
  A5Extra = 64,

  /// <summary>B5 Extra.</summary>
  B5Extra = 65,

  /// <summary>A2.</summary>
  A2 = 66,

  /// <summary>A3 Transverse.</summary>
  A3Transverse = 67,

  /// <summary>A3 Extra Transverse.</summary>
  A3ExtraTransverse = 68,

  /// <summary>Japanese Double Postcard.</summary>
  JapaneseDoublePostcard = 69,

  /// <summary>A6, 105 × 148 mm.</summary>
  A6 = 70,

  /// <summary>Japanese Envelope Kaku #2.</summary>
  JapaneseEnvelopeKakuNumber2 = 71,

  /// <summary>Japanese Envelope Kaku #3.</summary>
  JapaneseEnvelopeKakuNumber3 = 72,

  /// <summary>Japanese Envelope Chou #3.</summary>
  JapaneseEnvelopeChouNumber3 = 73,

  /// <summary>Japanese Envelope Chou #4.</summary>
  JapaneseEnvelopeChouNumber4 = 74,

  /// <summary>Letter Rotated.</summary>
  LetterRotated = 75,

  /// <summary>A3 Rotated.</summary>
  A3Rotated = 76,

  /// <summary>A4 Rotated.</summary>
  A4Rotated = 77,

  /// <summary>A5 Rotated.</summary>
  A5Rotated = 78,

  /// <summary>B4 (JIS) Rotated.</summary>
  B4JisRotated = 79,

  /// <summary>B5 (JIS) Rotated.</summary>
  B5JisRotated = 80,

  /// <summary>Japanese Postcard Rotated.</summary>
  JapanesePostcardRotated = 81,

  /// <summary>Japanese Double Postcard Rotated.</summary>
  JapaneseDoublePostcardRotated = 82,

  /// <summary>A6 Rotated.</summary>
  A6Rotated = 83,

  /// <summary>Japanese Envelope Kaku #2 Rotated.</summary>
  JapaneseEnvelopeKakuNumber2Rotated = 84,

  /// <summary>Japanese Envelope Kaku #3 Rotated.</summary>
  JapaneseEnvelopeKakuNumber3Rotated = 85,

  /// <summary>Japanese Envelope Chou #3 Rotated.</summary>
  JapaneseEnvelopeChouNumber3Rotated = 86,

  /// <summary>Japanese Envelope Chou #4 Rotated.</summary>
  JapaneseEnvelopeChouNumber4Rotated = 87,

  /// <summary>B6 (JIS).</summary>
  B6Jis = 88,

  /// <summary>B6 (JIS) Rotated.</summary>
  B6JisRotated = 89,

  /// <summary>12 × 11 in.</summary>
  Standard12x11 = 90,

  /// <summary>Japanese Envelope You #4.</summary>
  JapaneseEnvelopeYouNumber4 = 91,

  /// <summary>Japanese Envelope You #4 Rotated.</summary>
  JapaneseEnvelopeYouNumber4Rotated = 92,

  /// <summary>PRC 16K.</summary>
  Prc16K = 93,

  /// <summary>PRC 32K.</summary>
  Prc32K = 94,

  /// <summary>PRC 32K (big).</summary>
  Prc32KBig = 95,

  /// <summary>PRC Envelope #1.</summary>
  PrcEnvelopeNumber1 = 96,

  /// <summary>PRC Envelope #2.</summary>
  PrcEnvelopeNumber2 = 97,

  /// <summary>PRC Envelope #3.</summary>
  PrcEnvelopeNumber3 = 98,

  /// <summary>PRC Envelope #4.</summary>
  PrcEnvelopeNumber4 = 99,

  /// <summary>PRC Envelope #5.</summary>
  PrcEnvelopeNumber5 = 100,

  /// <summary>PRC Envelope #6.</summary>
  PrcEnvelopeNumber6 = 101,

  /// <summary>PRC Envelope #7.</summary>
  PrcEnvelopeNumber7 = 102,

  /// <summary>PRC Envelope #8.</summary>
  PrcEnvelopeNumber8 = 103,

  /// <summary>PRC Envelope #9.</summary>
  PrcEnvelopeNumber9 = 104,

  /// <summary>PRC Envelope #10.</summary>
  PrcEnvelopeNumber10 = 105,

  /// <summary>PRC 16K Rotated.</summary>
  Prc16KRotated = 106,

  /// <summary>PRC 32K Rotated.</summary>
  Prc32KRotated = 107,

  /// <summary>PRC 32K (big) Rotated.</summary>
  Prc32KBigRotated = 108,

  /// <summary>PRC Envelope #1 Rotated.</summary>
  PrcEnvelopeNumber1Rotated = 109,

  /// <summary>PRC Envelope #2 Rotated.</summary>
  PrcEnvelopeNumber2Rotated = 110,

  /// <summary>PRC Envelope #3 Rotated.</summary>
  PrcEnvelopeNumber3Rotated = 111,

  /// <summary>PRC Envelope #4 Rotated.</summary>
  PrcEnvelopeNumber4Rotated = 112,

  /// <summary>PRC Envelope #5 Rotated.</summary>
  PrcEnvelopeNumber5Rotated = 113,

  /// <summary>PRC Envelope #6 Rotated.</summary>
  PrcEnvelopeNumber6Rotated = 114,

  /// <summary>PRC Envelope #7 Rotated.</summary>
  PrcEnvelopeNumber7Rotated = 115,

  /// <summary>PRC Envelope #8 Rotated.</summary>
  PrcEnvelopeNumber8Rotated = 116,

  /// <summary>PRC Envelope #9 Rotated.</summary>
  PrcEnvelopeNumber9Rotated = 117,

  /// <summary>PRC Envelope #10 Rotated.</summary>
  PrcEnvelopeNumber10Rotated = 118,
}

/// <summary>
/// Where a printer takes its paper from; the values are those of <c>System.Drawing.Printing.PaperSourceKind</c> (and of the
/// Win32 <c>DMBIN_</c> constants). A driver numbers its own trays from <see cref="Custom"/> up.
/// </summary>
public enum PaperSourceKind {
  /// <summary>The upper bin, or the only one.</summary>
  Upper = 1,

  /// <summary>The lower bin.</summary>
  Lower = 2,

  /// <summary>The middle bin.</summary>
  Middle = 3,

  /// <summary>Paper fed by hand.</summary>
  Manual = 4,

  /// <summary>An envelope.</summary>
  Envelope = 5,

  /// <summary>An envelope fed by hand.</summary>
  ManualFeed = 6,

  /// <summary>The automatic feed.</summary>
  AutomaticFeed = 7,

  /// <summary>A tractor feed.</summary>
  TractorFeed = 8,

  /// <summary>Small-format paper.</summary>
  SmallFormat = 9,

  /// <summary>Large-format paper.</summary>
  LargeFormat = 10,

  /// <summary>The large-capacity bin.</summary>
  LargeCapacity = 11,

  /// <summary>A paper cassette.</summary>
  Cassette = 14,

  /// <summary>The printer's default bin, chosen by the form (the paper) asked for.</summary>
  FormSource = 15,

  /// <summary>A bin the printer driver defines; its own numbers start here.</summary>
  Custom = 257,
}

/// <summary>How finely a printer prints; the values are those of <c>System.Drawing.Printing.PrinterResolutionKind</c> (the Win32 <c>DMRES_</c> constants).</summary>
public enum PrinterResolutionKind {
  /// <summary>The printer's high resolution.</summary>
  High = -4,

  /// <summary>Its medium resolution.</summary>
  Medium = -3,

  /// <summary>Its low resolution.</summary>
  Low = -2,

  /// <summary>Draft quality.</summary>
  Draft = -1,

  /// <summary>A resolution in dots per inch, <see cref="PrinterResolution.X"/> by <see cref="PrinterResolution.Y"/>.</summary>
  Custom = 0,
}

/// <summary>The units <see cref="PrinterUnitConvert"/> converts between; the values are those of <c>System.Drawing.Printing.PrinterUnit</c>.</summary>
public enum PrinterUnit {
  /// <summary>Hundredths of an inch, the unit of every page length in this namespace.</summary>
  Display = 0,

  /// <summary>Thousandths of an inch.</summary>
  ThousandthsOfAnInch = 1,

  /// <summary>Hundredths of a millimetre.</summary>
  HundredthsOfAMillimeter = 2,

  /// <summary>Tenths of a millimetre.</summary>
  TenthsOfAMillimeter = 3,
}
