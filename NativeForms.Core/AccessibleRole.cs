namespace Hawkynt.NativeForms;

/// <summary>
/// What a control <em>is</em>, as far as assistive technology is concerned — the word a screen reader
/// says after the name.
/// </summary>
/// <remarks>
/// Every role Windows Forms (and MSAA) names, so a port reads the same; Windows Forms' <c>Outline</c> and
/// <c>OutlineItem</c> are <see cref="Tree"/> and <see cref="TreeItem"/> here. Each backend maps these onto its
/// own vocabulary (ATK roles on GTK, control types on Windows); a role a platform has no word for degrades
/// to its generic one rather than being dropped.
/// </remarks>
public enum AccessibleRole {
  /// <summary>Let the control decide, which is what every control does unless told otherwise.</summary>
  Default,

  /// <summary>Static text that labels something else.</summary>
  StaticText,

  /// <summary>A push button.</summary>
  PushButton,

  /// <summary>A two-state check box.</summary>
  CheckButton,

  /// <summary>One of a set of mutually exclusive options.</summary>
  RadioButton,

  /// <summary>An editable text field.</summary>
  Text,

  /// <summary>A drop-down list.</summary>
  ComboBox,

  /// <summary>A list of items.</summary>
  List,

  /// <summary>One item of a list.</summary>
  ListItem,

  /// <summary>A hierarchical list.</summary>
  Tree,

  /// <summary>A tabular grid of cells.</summary>
  Table,

  /// <summary>A slider the user drags along a range.</summary>
  Slider,

  /// <summary>A progress indicator.</summary>
  ProgressBar,

  /// <summary>A scroll bar.</summary>
  ScrollBar,

  /// <summary>A hyperlink.</summary>
  Link,

  /// <summary>A group of related controls, usually with a caption.</summary>
  Grouping,

  /// <summary>A set of tab pages.</summary>
  PageTabList,

  /// <summary>One tab page.</summary>
  PageTab,

  /// <summary>A menu bar or menu.</summary>
  MenuBar,

  /// <summary>One menu entry.</summary>
  MenuItem,

  /// <summary>A tool bar.</summary>
  ToolBar,

  /// <summary>A window.</summary>
  Window,

  /// <summary>A container with no meaning of its own.</summary>
  Pane,

  /// <summary>An image.</summary>
  Graphic,

  /// <summary>One row of a <see cref="Table"/>.</summary>
  Row,

  /// <summary>One cell of a <see cref="Row"/>.</summary>
  Cell,

  /// <summary>The header of one column of a table or a multi-column list.</summary>
  ColumnHeader,

  /// <summary>The header of one row of a table.</summary>
  RowHeader,

  /// <summary>One node of a <see cref="Tree"/>; its children are the node's own when it is expanded.</summary>
  TreeItem,

  /// <summary>An alert or condition the user should be told about.</summary>
  Alert,

  /// <summary>An animation whose content changes over time.</summary>
  Animation,

  /// <summary>The main window of an application.</summary>
  Application,

  /// <summary>A window border.</summary>
  Border,

  /// <summary>The system caret.</summary>
  Caret,

  /// <summary>A cartoon-like graphic that gives the user help.</summary>
  Character,

  /// <summary>A graph or chart.</summary>
  Chart,

  /// <summary>A window's client area, where its content is.</summary>
  Client,

  /// <summary>A control that shows the time.</summary>
  Clock,

  /// <summary>One column of a table.</summary>
  Column,

  /// <summary>The mouse pointer.</summary>
  Cursor,

  /// <summary>A diagram of data.</summary>
  Diagram,

  /// <summary>A dial or knob the user turns.</summary>
  Dial,

  /// <summary>A dialog box or message box.</summary>
  Dialog,

  /// <summary>A document window.</summary>
  Document,

  /// <summary>A mathematical equation.</summary>
  Equation,

  /// <summary>A grip the user drags to move or resize something.</summary>
  Grip,

  /// <summary>A help balloon or tip that explains something.</summary>
  HelpBalloon,

  /// <summary>A field the user presses a key combination into.</summary>
  HotkeyField,

  /// <summary>An indicator that points at the current item, such as a pointer graphic.</summary>
  Indicator,

  /// <summary>A field for an Internet Protocol address.</summary>
  IpAddress,

  /// <summary>A menu that drops down or pops up from a menu bar or a button.</summary>
  MenuPopup,

  /// <summary>No role: the element is not exposed as anything.</summary>
  None,

  /// <summary>A button that expands or collapses a node of a tree.</summary>
  OutlineButton,

  /// <summary>A property page: one page of a property sheet.</summary>
  PropertyPage,

  /// <summary>A line or space that divides other elements.</summary>
  Separator,

  /// <summary>A system sound.</summary>
  Sound,

  /// <summary>A spin box: a field with up and down buttons.</summary>
  SpinButton,

  /// <summary>A status bar.</summary>
  StatusBar,

  /// <summary>A window's title bar.</summary>
  TitleBar,

  /// <summary>A tool tip.</summary>
  ToolTip,

  /// <summary>Blank space between other elements.</summary>
  WhiteSpace,
}
