namespace Hawkynt.NativeForms;

/// <summary>Mouse buttons, combinable, matching <c>System.Windows.Forms.MouseButtons</c>.</summary>
[Flags]
public enum MouseButtons {
  /// <summary>No button.</summary>
  None = 0,

  /// <summary>The left button.</summary>
  Left = 1,

  /// <summary>The right button.</summary>
  Right = 2,

  /// <summary>The middle button.</summary>
  Middle = 4,

  /// <summary>The first side button, which desktops conventionally map to "back".</summary>
  XButton1 = 8,

  /// <summary>The second side button, conventionally "forward".</summary>
  XButton2 = 16,
}

/// <summary>Keyboard modifier flags.</summary>
[Flags]
public enum KeyModifiers {
  /// <summary>No modifier.</summary>
  None = 0,

  /// <summary>Shift held.</summary>
  Shift = 1,

  /// <summary>Control held.</summary>
  Control = 2,

  /// <summary>Alt held.</summary>
  Alt = 4,
}

/// <summary>
/// Virtual key codes for the keys the toolkit reacts to. Values follow the Win32 virtual-key numbers
/// so backends can forward them directly; letters and digits use their ASCII code. Like its Windows
/// Forms namesake the enum doubles as key <em>data</em>: the <see cref="Shift"/>/<see cref="Control"/>/
/// <see cref="Alt"/> modifier bits combine with a key code to describe a chord such as
/// <c>Keys.Control | Keys.S</c> for menu shortcuts.
/// </summary>
[Flags]
public enum Keys {
  /// <summary>No key.</summary>
  None = 0,

  /// <summary>Backspace.</summary>
  Back = 0x08,

  /// <summary>Tab.</summary>
  Tab = 0x09,

  /// <summary>Enter/Return.</summary>
  Enter = 0x0D,

  /// <summary>Enter/Return — the classic alias for <see cref="Enter"/>, kept for ported code.</summary>
  Return = Enter,

  /// <summary>The Shift key itself (either side), as opposed to the <see cref="Shift"/> modifier bit.</summary>
  ShiftKey = 0x10,

  /// <summary>The Ctrl key itself (either side), as opposed to the <see cref="Control"/> modifier bit.</summary>
  ControlKey = 0x11,

  /// <summary>The Alt key itself — <c>VK_MENU</c>, hence the classic name.</summary>
  Menu = 0x12,

  /// <summary>Escape.</summary>
  Escape = 0x1B,

  /// <summary>Spacebar.</summary>
  Space = 0x20,

  /// <summary>Page Up.</summary>
  PageUp = 0x21,

  /// <summary>Page Down.</summary>
  PageDown = 0x22,

  /// <summary>End.</summary>
  End = 0x23,

  /// <summary>Home.</summary>
  Home = 0x24,

  /// <summary>Left arrow.</summary>
  Left = 0x25,

  /// <summary>Up arrow.</summary>
  Up = 0x26,

  /// <summary>Right arrow.</summary>
  Right = 0x27,

  /// <summary>Down arrow.</summary>
  Down = 0x28,

  /// <summary>Insert.</summary>
  Insert = 0x2D,

  /// <summary>F4 (toggles combo drop-downs, like the classic toolkits).</summary>
  F4 = 0x73,

  /// <summary>Delete.</summary>
  Delete = 0x2E,

  /// <summary>The context-menu (application) key.</summary>
  Apps = 0x5D,

  /// <summary>Numeric-keypad 0.</summary>
  NumPad0 = 0x60,

  /// <summary>Numeric-keypad 1.</summary>
  NumPad1 = 0x61,

  /// <summary>Numeric-keypad 2.</summary>
  NumPad2 = 0x62,

  /// <summary>Numeric-keypad 3.</summary>
  NumPad3 = 0x63,

  /// <summary>Numeric-keypad 4.</summary>
  NumPad4 = 0x64,

  /// <summary>Numeric-keypad 5.</summary>
  NumPad5 = 0x65,

  /// <summary>Numeric-keypad 6.</summary>
  NumPad6 = 0x66,

  /// <summary>Numeric-keypad 7.</summary>
  NumPad7 = 0x67,

  /// <summary>Numeric-keypad 8.</summary>
  NumPad8 = 0x68,

  /// <summary>Numeric-keypad 9.</summary>
  NumPad9 = 0x69,

  /// <summary>Numeric-keypad multiply (*).</summary>
  Multiply = 0x6A,

  /// <summary>Numeric-keypad add (+).</summary>
  Add = 0x6B,

  /// <summary>Numeric-keypad subtract (−).</summary>
  Subtract = 0x6D,

  /// <summary>Numeric-keypad decimal separator (.).</summary>
  Decimal = 0x6E,

  /// <summary>Numeric-keypad divide (/).</summary>
  Divide = 0x6F,

  /// <summary>The =/+ key on the main keyboard row (<c>VK_OEM_PLUS</c>).</summary>
  Oemplus = 0xBB,

  /// <summary>The -/_ key on the main keyboard row (<c>VK_OEM_MINUS</c>).</summary>
  OemMinus = 0xBD,

  /// <summary>The comma key (<c>VK_OEM_COMMA</c>).</summary>
  Oemcomma = 0xBC,

  /// <summary>The period key (<c>VK_OEM_PERIOD</c>).</summary>
  OemPeriod = 0xBE,

  /// <summary>The ;/: key on a US keyboard (<c>VK_OEM_1</c>).</summary>
  OemSemicolon = 0xBA,

  /// <summary>Alias of <see cref="OemSemicolon"/> (<c>VK_OEM_1</c>).</summary>
  Oem1 = OemSemicolon,

  /// <summary>The //? key on a US keyboard (<c>VK_OEM_2</c>).</summary>
  OemQuestion = 0xBF,

  /// <summary>Alias of <see cref="OemQuestion"/> (<c>VK_OEM_2</c>).</summary>
  Oem2 = OemQuestion,

  /// <summary>The `/~ key on a US keyboard (<c>VK_OEM_3</c>).</summary>
  Oemtilde = 0xC0,

  /// <summary>Alias of <see cref="Oemtilde"/> (<c>VK_OEM_3</c>).</summary>
  Oem3 = Oemtilde,

  /// <summary>The [/{ key on a US keyboard (<c>VK_OEM_4</c>).</summary>
  OemOpenBrackets = 0xDB,

  /// <summary>Alias of <see cref="OemOpenBrackets"/> (<c>VK_OEM_4</c>).</summary>
  Oem4 = OemOpenBrackets,

  /// <summary>The \/| key on a US keyboard (<c>VK_OEM_5</c>).</summary>
  OemPipe = 0xDC,

  /// <summary>Alias of <see cref="OemPipe"/> (<c>VK_OEM_5</c>).</summary>
  Oem5 = OemPipe,

  /// <summary>The ]/} key on a US keyboard (<c>VK_OEM_6</c>).</summary>
  OemCloseBrackets = 0xDD,

  /// <summary>Alias of <see cref="OemCloseBrackets"/> (<c>VK_OEM_6</c>).</summary>
  Oem6 = OemCloseBrackets,

  /// <summary>The '/" key on a US keyboard (<c>VK_OEM_7</c>).</summary>
  OemQuotes = 0xDE,

  /// <summary>Alias of <see cref="OemQuotes"/> (<c>VK_OEM_7</c>).</summary>
  Oem7 = OemQuotes,

  /// <summary>The layout-specific OEM key 8 (<c>VK_OEM_8</c>).</summary>
  Oem8 = 0xDF,

  /// <summary>The extra &lt;/&gt; key of 102-key keyboards (<c>VK_OEM_102</c>).</summary>
  OemBackslash = 0xE2,

  /// <summary>Alias of <see cref="OemBackslash"/> (<c>VK_OEM_102</c>).</summary>
  Oem102 = OemBackslash,

  /// <summary>The digit 0.</summary>
  D0 = 0x30,

  /// <summary>The digit 1.</summary>
  D1 = 0x31,

  /// <summary>The digit 2.</summary>
  D2 = 0x32,

  /// <summary>The digit 3.</summary>
  D3 = 0x33,

  /// <summary>The digit 4.</summary>
  D4 = 0x34,

  /// <summary>The digit 5.</summary>
  D5 = 0x35,

  /// <summary>The digit 6.</summary>
  D6 = 0x36,

  /// <summary>The digit 7.</summary>
  D7 = 0x37,

  /// <summary>The digit 8.</summary>
  D8 = 0x38,

  /// <summary>The digit 9.</summary>
  D9 = 0x39,

  /// <summary>The letter A.</summary>
  A = 0x41,

  /// <summary>The letter B.</summary>
  B = 0x42,

  /// <summary>The letter C.</summary>
  C = 0x43,

  /// <summary>The letter D.</summary>
  D = 0x44,

  /// <summary>The letter E.</summary>
  E = 0x45,

  /// <summary>The letter F.</summary>
  F = 0x46,

  /// <summary>The letter G.</summary>
  G = 0x47,

  /// <summary>The letter H.</summary>
  H = 0x48,

  /// <summary>The letter I.</summary>
  I = 0x49,

  /// <summary>The letter J.</summary>
  J = 0x4A,

  /// <summary>The letter K.</summary>
  K = 0x4B,

  /// <summary>The letter L.</summary>
  L = 0x4C,

  /// <summary>The letter M.</summary>
  M = 0x4D,

  /// <summary>The letter N.</summary>
  N = 0x4E,

  /// <summary>The letter O.</summary>
  O = 0x4F,

  /// <summary>The letter P.</summary>
  P = 0x50,

  /// <summary>The letter Q.</summary>
  Q = 0x51,

  /// <summary>The letter R.</summary>
  R = 0x52,

  /// <summary>The letter S.</summary>
  S = 0x53,

  /// <summary>The letter T.</summary>
  T = 0x54,

  /// <summary>The letter U.</summary>
  U = 0x55,

  /// <summary>The letter V.</summary>
  V = 0x56,

  /// <summary>The letter W.</summary>
  W = 0x57,

  /// <summary>The letter X.</summary>
  X = 0x58,

  /// <summary>The letter Y.</summary>
  Y = 0x59,

  /// <summary>The letter Z.</summary>
  Z = 0x5A,

  /// <summary>F1.</summary>
  F1 = 0x70,

  /// <summary>F2.</summary>
  F2 = 0x71,

  /// <summary>F3.</summary>
  F3 = 0x72,

  /// <summary>F5.</summary>
  F5 = 0x74,

  /// <summary>F6.</summary>
  F6 = 0x75,

  /// <summary>F7.</summary>
  F7 = 0x76,

  /// <summary>F8.</summary>
  F8 = 0x77,

  /// <summary>F9.</summary>
  F9 = 0x78,

  /// <summary>F10.</summary>
  F10 = 0x79,

  /// <summary>F11.</summary>
  F11 = 0x7A,

  /// <summary>F12.</summary>
  F12 = 0x7B,

  /// <summary>The left mouse button (<c>VK_LBUTTON</c>).</summary>
  LButton = 0x01,

  /// <summary>The right mouse button (<c>VK_RBUTTON</c>).</summary>
  RButton = 0x02,

  /// <summary>Ctrl+Break (<c>VK_CANCEL</c>).</summary>
  Cancel = 0x03,

  /// <summary>The middle mouse button (<c>VK_MBUTTON</c>).</summary>
  MButton = 0x04,

  /// <summary>The first side mouse button (<c>VK_XBUTTON1</c>).</summary>
  XButton1 = 0x05,

  /// <summary>The second side mouse button (<c>VK_XBUTTON2</c>).</summary>
  XButton2 = 0x06,

  /// <summary>Line feed.</summary>
  LineFeed = 0x0A,

  /// <summary>Clear (keypad 5 without Num Lock).</summary>
  Clear = 0x0C,

  /// <summary>Pause.</summary>
  Pause = 0x13,

  /// <summary>Caps Lock (<c>VK_CAPITAL</c>).</summary>
  Capital = 0x14,

  /// <summary>Alias of <see cref="Capital"/>.</summary>
  CapsLock = Capital,

  /// <summary>IME Kana mode.</summary>
  KanaMode = 0x15,

  /// <summary>IME Hanguel mode, alias of <see cref="KanaMode"/>.</summary>
  HanguelMode = KanaMode,

  /// <summary>IME Hangul mode, alias of <see cref="KanaMode"/>.</summary>
  HangulMode = KanaMode,

  /// <summary>IME Junja mode.</summary>
  JunjaMode = 0x17,

  /// <summary>IME final mode.</summary>
  FinalMode = 0x18,

  /// <summary>IME Hanja mode.</summary>
  HanjaMode = 0x19,

  /// <summary>IME Kanji mode, alias of <see cref="HanjaMode"/>.</summary>
  KanjiMode = HanjaMode,

  /// <summary>IME convert.</summary>
  IMEConvert = 0x1C,

  /// <summary>IME nonconvert.</summary>
  IMENonconvert = 0x1D,

  /// <summary>IME accept.</summary>
  IMEAccept = 0x1E,

  /// <summary>The misspelt WinForms alias of <see cref="IMEAccept"/>.</summary>
  IMEAceept = IMEAccept,

  /// <summary>IME mode change.</summary>
  IMEModeChange = 0x1F,

  /// <summary>Select.</summary>
  Select = 0x29,

  /// <summary>Print.</summary>
  Print = 0x2A,

  /// <summary>Execute.</summary>
  Execute = 0x2B,

  /// <summary>Print Screen (<c>VK_SNAPSHOT</c>).</summary>
  Snapshot = 0x2C,

  /// <summary>Alias of <see cref="Snapshot"/>.</summary>
  PrintScreen = Snapshot,

  /// <summary>Help.</summary>
  Help = 0x2F,

  /// <summary>The left Windows (Super) key.</summary>
  LWin = 0x5B,

  /// <summary>The right Windows (Super) key.</summary>
  RWin = 0x5C,

  /// <summary>Sleep.</summary>
  Sleep = 0x5F,

  /// <summary>The keypad separator.</summary>
  Separator = 0x6C,

  /// <summary>F13.</summary>
  F13 = 0x7C,

  /// <summary>F14.</summary>
  F14 = 0x7D,

  /// <summary>F15.</summary>
  F15 = 0x7E,

  /// <summary>F16.</summary>
  F16 = 0x7F,

  /// <summary>F17.</summary>
  F17 = 0x80,

  /// <summary>F18.</summary>
  F18 = 0x81,

  /// <summary>F19.</summary>
  F19 = 0x82,

  /// <summary>F20.</summary>
  F20 = 0x83,

  /// <summary>F21.</summary>
  F21 = 0x84,

  /// <summary>F22.</summary>
  F22 = 0x85,

  /// <summary>F23.</summary>
  F23 = 0x86,

  /// <summary>F24.</summary>
  F24 = 0x87,

  /// <summary>Num Lock.</summary>
  NumLock = 0x90,

  /// <summary>Scroll Lock.</summary>
  Scroll = 0x91,

  /// <summary>Browser back.</summary>
  BrowserBack = 0xA6,

  /// <summary>Browser forward.</summary>
  BrowserForward = 0xA7,

  /// <summary>Browser refresh.</summary>
  BrowserRefresh = 0xA8,

  /// <summary>Browser stop.</summary>
  BrowserStop = 0xA9,

  /// <summary>Browser search.</summary>
  BrowserSearch = 0xAA,

  /// <summary>Browser favorites.</summary>
  BrowserFavorites = 0xAB,

  /// <summary>Browser home.</summary>
  BrowserHome = 0xAC,

  /// <summary>Volume mute.</summary>
  VolumeMute = 0xAD,

  /// <summary>Volume down.</summary>
  VolumeDown = 0xAE,

  /// <summary>Volume up.</summary>
  VolumeUp = 0xAF,

  /// <summary>Media next track.</summary>
  MediaNextTrack = 0xB0,

  /// <summary>Media previous track.</summary>
  MediaPreviousTrack = 0xB1,

  /// <summary>Media stop.</summary>
  MediaStop = 0xB2,

  /// <summary>Media play/pause.</summary>
  MediaPlayPause = 0xB3,

  /// <summary>Launch mail.</summary>
  LaunchMail = 0xB4,

  /// <summary>Select media.</summary>
  SelectMedia = 0xB5,

  /// <summary>Launch application 1.</summary>
  LaunchApplication1 = 0xB6,

  /// <summary>Launch application 2.</summary>
  LaunchApplication2 = 0xB7,

  /// <summary>IME process key.</summary>
  ProcessKey = 0xE5,

  /// <summary>A Unicode character passed as a key (<c>VK_PACKET</c>).</summary>
  Packet = 0xE7,

  /// <summary>Attn.</summary>
  Attn = 0xF6,

  /// <summary>CrSel.</summary>
  Crsel = 0xF7,

  /// <summary>ExSel.</summary>
  Exsel = 0xF8,

  /// <summary>Erase EOF.</summary>
  EraseEof = 0xF9,

  /// <summary>Play.</summary>
  Play = 0xFA,

  /// <summary>Zoom.</summary>
  Zoom = 0xFB,

  /// <summary>Reserved (<c>VK_NONAME</c>).</summary>
  NoName = 0xFC,

  /// <summary>PA1.</summary>
  Pa1 = 0xFD,

  /// <summary>Clear (<c>VK_OEM_CLEAR</c>).</summary>
  OemClear = 0xFE,

  /// <summary>The bit mask extracting the key code from key data.</summary>
  KeyCode = 0xFFFF,

  /// <summary>The bit mask extracting the modifier bits from key data.</summary>
  Modifiers = ~0xFFFF,

  /// <summary>The Shift modifier bit.</summary>
  Shift = 0x10000,

  /// <summary>The Control modifier bit.</summary>
  Control = 0x20000,

  /// <summary>The Alt modifier bit.</summary>
  Alt = 0x40000,
}
