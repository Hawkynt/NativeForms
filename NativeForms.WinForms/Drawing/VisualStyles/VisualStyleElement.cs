namespace Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

/// <summary>
/// WinForms' <c>System.Windows.Forms.VisualStyles.VisualStyleElement</c>: the class, part and state of a piece of
/// chrome a <see cref="VisualStyleRenderer"/> draws (<c>new VisualStyleRenderer(VisualStyleElement.Button.PushButton.Normal)</c>).
/// The catalogue keeps the uxtheme class names and part and state numbers of WinForms; the renderer draws each
/// through the toolkit's theme parts and colours, so it looks native on every backend.
/// </summary>
/// <remarks>The catalogue is converted from dotnet/winforms (MIT), see <c>THIRD-PARTY-NOTICE.winforms.txt</c>.</remarks>
public sealed class VisualStyleElement {
  private VisualStyleElement(string className, int part, int state) {
    ArgumentNullException.ThrowIfNull(className);
    (this.ClassName, this.Part, this.State) = (className, part, state);
  }

  /// <summary>An element of any class, part and state, such as one WinForms does not list.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="className"/> is <see langword="null"/>.</exception>
  public static VisualStyleElement CreateElement(string className, int part, int state) => new(className, part, state);

  /// <summary>The uxtheme class name (<c>BUTTON</c>, <c>EDIT</c>, …).</summary>
  public string ClassName { get; }

  /// <summary>The part number within the class.</summary>
  public int Part { get; }

  /// <summary>The state number within the part.</summary>
  public int State { get; }

  /// <summary>The <c>BUTTON</c> class.</summary>
  public static class Button {
    private const string ClassName = "BUTTON";

    /// <summary>The <c>BUTTON</c> class's part 1.</summary>
    public static class PushButton {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Default { get; } = new(ClassName, Part, 5);
    }

    /// <summary>The <c>BUTTON</c> class's part 2.</summary>
    public static class RadioButton {
      private const int Part = 2;

      public static VisualStyleElement UncheckedNormal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement UncheckedHot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement UncheckedPressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement UncheckedDisabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement CheckedNormal { get; } = new(ClassName, Part, 5);
      public static VisualStyleElement CheckedHot { get; } = new(ClassName, Part, 6);
      public static VisualStyleElement CheckedPressed { get; } = new(ClassName, Part, 7);
      public static VisualStyleElement CheckedDisabled { get; } = new(ClassName, Part, 8);
    }

    /// <summary>The <c>BUTTON</c> class's part 3.</summary>
    public static class CheckBox {
      private const int Part = 3;

      public static VisualStyleElement UncheckedNormal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement UncheckedHot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement UncheckedPressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement UncheckedDisabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement CheckedNormal { get; } = new(ClassName, Part, 5);
      public static VisualStyleElement CheckedHot { get; } = new(ClassName, Part, 6);
      public static VisualStyleElement CheckedPressed { get; } = new(ClassName, Part, 7);
      public static VisualStyleElement CheckedDisabled { get; } = new(ClassName, Part, 8);
      public static VisualStyleElement MixedNormal { get; } = new(ClassName, Part, 9);
      public static VisualStyleElement MixedHot { get; } = new(ClassName, Part, 10);
      public static VisualStyleElement MixedPressed { get; } = new(ClassName, Part, 11);
      public static VisualStyleElement MixedDisabled { get; } = new(ClassName, Part, 12);
    }

    /// <summary>The <c>BUTTON</c> class's part 4.</summary>
    public static class GroupBox {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 2);
    }

    /// <summary>The <c>BUTTON</c> class's part 5.</summary>
    public static class UserButton {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>COMBOBOX</c> class.</summary>
  public static class ComboBox {
    private const string ClassName = "COMBOBOX";

    /// <summary>The <c>COMBOBOX</c> class's part 1.</summary>
    public static class DropDownButton {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }
  }

  /// <summary>The <c>PAGE</c> class.</summary>
  public static class Page {
    private const string ClassName = "PAGE";

    /// <summary>The <c>PAGE</c> class's part 1.</summary>
    public static class Up {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>PAGE</c> class's part 2.</summary>
    public static class Down {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>PAGE</c> class's part 3.</summary>
    public static class UpHorizontal {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>PAGE</c> class's part 4.</summary>
    public static class DownHorizontal {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }
  }

  /// <summary>The <c>SPIN</c> class.</summary>
  public static class Spin {
    private const string ClassName = "SPIN";

    /// <summary>The <c>SPIN</c> class's part 1.</summary>
    public static class Up {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>SPIN</c> class's part 2.</summary>
    public static class Down {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>SPIN</c> class's part 3.</summary>
    public static class UpHorizontal {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>SPIN</c> class's part 4.</summary>
    public static class DownHorizontal {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }
  }

  /// <summary>The <c>SCROLLBAR</c> class.</summary>
  public static class ScrollBar {
    private const string ClassName = "SCROLLBAR";

    /// <summary>The <c>SCROLLBAR</c> class's part 1.</summary>
    public static class ArrowButton {
      private const int Part = 1;

      public static VisualStyleElement UpNormal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement UpHot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement UpPressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement UpDisabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement DownNormal { get; } = new(ClassName, Part, 5);
      public static VisualStyleElement DownHot { get; } = new(ClassName, Part, 6);
      public static VisualStyleElement DownPressed { get; } = new(ClassName, Part, 7);
      public static VisualStyleElement DownDisabled { get; } = new(ClassName, Part, 8);
      public static VisualStyleElement LeftNormal { get; } = new(ClassName, Part, 9);
      public static VisualStyleElement LeftHot { get; } = new(ClassName, Part, 10);
      public static VisualStyleElement LeftPressed { get; } = new(ClassName, Part, 11);
      public static VisualStyleElement LeftDisabled { get; } = new(ClassName, Part, 12);
      public static VisualStyleElement RightNormal { get; } = new(ClassName, Part, 13);
      public static VisualStyleElement RightHot { get; } = new(ClassName, Part, 14);
      public static VisualStyleElement RightPressed { get; } = new(ClassName, Part, 15);
      public static VisualStyleElement RightDisabled { get; } = new(ClassName, Part, 16);
    }

    /// <summary>The <c>SCROLLBAR</c> class's part 2.</summary>
    public static class ThumbButtonHorizontal {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>SCROLLBAR</c> class's part 3.</summary>
    public static class ThumbButtonVertical {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>SCROLLBAR</c> class's part 4.</summary>
    public static class RightTrackHorizontal {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>SCROLLBAR</c> class's part 5.</summary>
    public static class LeftTrackHorizontal {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>SCROLLBAR</c> class's part 6.</summary>
    public static class LowerTrackVertical {
      private const int Part = 6;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>SCROLLBAR</c> class's part 7.</summary>
    public static class UpperTrackVertical {
      private const int Part = 7;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>SCROLLBAR</c> class's part 8.</summary>
    public static class GripperHorizontal {
      private const int Part = 8;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>SCROLLBAR</c> class's part 9.</summary>
    public static class GripperVertical {
      private const int Part = 9;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>SCROLLBAR</c> class's part 10.</summary>
    public static class SizeBox {
      private const int Part = 10;

      public static VisualStyleElement RightAlign { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement LeftAlign { get; } = new(ClassName, Part, 2);
    }
  }

  /// <summary>The <c>TAB</c> class.</summary>
  public static class Tab {
    private const string ClassName = "TAB";

    /// <summary>The <c>TAB</c> class's part 1.</summary>
    public static class TabItem {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>TAB</c> class's part 2.</summary>
    public static class TabItemLeftEdge {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>TAB</c> class's part 3.</summary>
    public static class TabItemRightEdge {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>TAB</c> class's part 4.</summary>
    public static class TabItemBothEdges {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TAB</c> class's part 5.</summary>
    public static class TopTabItem {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>TAB</c> class's part 6.</summary>
    public static class TopTabItemLeftEdge {
      private const int Part = 6;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>TAB</c> class's part 7.</summary>
    public static class TopTabItemRightEdge {
      private const int Part = 7;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>TAB</c> class's part 8.</summary>
    public static class TopTabItemBothEdges {
      private const int Part = 8;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TAB</c> class's part 9.</summary>
    public static class Pane {
      private const int Part = 9;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TAB</c> class's part 10.</summary>
    public static class Body {
      private const int Part = 10;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>EXPLORERBAR</c> class.</summary>
  public static class ExplorerBar {
    private const string ClassName = "EXPLORERBAR";

    /// <summary>The <c>EXPLORERBAR</c> class's part 1.</summary>
    public static class HeaderBackground {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>EXPLORERBAR</c> class's part 2.</summary>
    public static class HeaderClose {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>EXPLORERBAR</c> class's part 3.</summary>
    public static class HeaderPin {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement SelectedNormal { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement SelectedHot { get; } = new(ClassName, Part, 5);
      public static VisualStyleElement SelectedPressed { get; } = new(ClassName, Part, 6);
    }

    /// <summary>The <c>EXPLORERBAR</c> class's part 4.</summary>
    public static class IEBarMenu {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>EXPLORERBAR</c> class's part 5.</summary>
    public static class NormalGroupBackground {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>EXPLORERBAR</c> class's part 6.</summary>
    public static class NormalGroupCollapse {
      private const int Part = 6;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>EXPLORERBAR</c> class's part 7.</summary>
    public static class NormalGroupExpand {
      private const int Part = 7;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>EXPLORERBAR</c> class's part 8.</summary>
    public static class NormalGroupHead {
      private const int Part = 8;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>EXPLORERBAR</c> class's part 9.</summary>
    public static class SpecialGroupBackground {
      private const int Part = 9;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>EXPLORERBAR</c> class's part 10.</summary>
    public static class SpecialGroupCollapse {
      private const int Part = 10;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>EXPLORERBAR</c> class's part 11.</summary>
    public static class SpecialGroupExpand {
      private const int Part = 11;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>EXPLORERBAR</c> class's part 12.</summary>
    public static class SpecialGroupHead {
      private const int Part = 12;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>HEADER</c> class.</summary>
  public static class Header {
    private const string ClassName = "HEADER";

    /// <summary>The <c>HEADER</c> class's part 1.</summary>
    public static class Item {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>HEADER</c> class's part 2.</summary>
    public static class ItemLeft {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>HEADER</c> class's part 3.</summary>
    public static class ItemRight {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>HEADER</c> class's part 4.</summary>
    public static class SortArrow {
      private const int Part = 4;

      public static VisualStyleElement SortedUp { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement SortedDown { get; } = new(ClassName, Part, 2);
    }
  }

  /// <summary>The <c>LISTVIEW</c> class.</summary>
  public static class ListView {
    private const string ClassName = "LISTVIEW";

    /// <summary>The <c>LISTVIEW</c> class's part 1.</summary>
    public static class Item {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Selected { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement SelectedNotFocus { get; } = new(ClassName, Part, 5);
    }

    /// <summary>The <c>LISTVIEW</c> class's part 2.</summary>
    public static class Group {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>LISTVIEW</c> class's part 3.</summary>
    public static class Detail {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>LISTVIEW</c> class's part 4.</summary>
    public static class SortedDetail {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>LISTVIEW</c> class's part 5.</summary>
    public static class EmptyText {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>MENUBAND</c> class.</summary>
  public static class MenuBand {
    private const string ClassName = "MENUBAND";

    /// <summary>The <c>MENUBAND</c> class's part 1.</summary>
    public static class NewApplicationButton {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Checked { get; } = new(ClassName, Part, 5);
      public static VisualStyleElement HotChecked { get; } = new(ClassName, Part, 6);
    }

    /// <summary>The <c>MENUBAND</c> class's part 2.</summary>
    public static class Separator {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>MENU</c> class.</summary>
  public static class Menu {
    private const string ClassName = "MENU";

    /// <summary>The <c>MENU</c> class's part 1.</summary>
    public static class Item {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Selected { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Demoted { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>MENU</c> class's part 2.</summary>
    public static class DropDown {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>MENU</c> class's part 3.</summary>
    public static class BarItem {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>MENU</c> class's part 4.</summary>
    public static class BarDropDown {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>MENU</c> class's part 5.</summary>
    public static class Chevron {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>MENU</c> class's part 6.</summary>
    public static class Separator {
      private const int Part = 6;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>PROGRESS</c> class.</summary>
  public static class ProgressBar {
    private const string ClassName = "PROGRESS";

    /// <summary>The <c>PROGRESS</c> class's part 1.</summary>
    public static class Bar {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>PROGRESS</c> class's part 2.</summary>
    public static class BarVertical {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>PROGRESS</c> class's part 3.</summary>
    public static class Chunk {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>PROGRESS</c> class's part 4.</summary>
    public static class ChunkVertical {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>REBAR</c> class.</summary>
  public static class Rebar {
    private const string ClassName = "REBAR";

    /// <summary>The <c>REBAR</c> class's part 1.</summary>
    public static class Gripper {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>REBAR</c> class's part 2.</summary>
    public static class GripperVertical {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>REBAR</c> class's part 3.</summary>
    public static class Band {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>REBAR</c> class's part 4.</summary>
    public static class Chevron {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>REBAR</c> class's part 5.</summary>
    public static class ChevronVertical {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }
  }

  /// <summary>The <c>STARTPANEL</c> class.</summary>
  public static class StartPanel {
    private const string ClassName = "STARTPANEL";

    /// <summary>The <c>STARTPANEL</c> class's part 1.</summary>
    public static class UserPane {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>STARTPANEL</c> class's part 2.</summary>
    public static class MorePrograms {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>STARTPANEL</c> class's part 3.</summary>
    public static class MoreProgramsArrow {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>STARTPANEL</c> class's part 4.</summary>
    public static class ProgList {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>STARTPANEL</c> class's part 5.</summary>
    public static class ProgListSeparator {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>STARTPANEL</c> class's part 6.</summary>
    public static class PlaceList {
      private const int Part = 6;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>STARTPANEL</c> class's part 7.</summary>
    public static class PlaceListSeparator {
      private const int Part = 7;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>STARTPANEL</c> class's part 8.</summary>
    public static class LogOff {
      private const int Part = 8;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>STARTPANEL</c> class's part 9.</summary>
    public static class LogOffButtons {
      private const int Part = 9;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>STARTPANEL</c> class's part 10.</summary>
    public static class UserPicture {
      private const int Part = 10;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>STARTPANEL</c> class's part 11.</summary>
    public static class Preview {
      private const int Part = 11;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>STATUS</c> class.</summary>
  public static class Status {
    private const string ClassName = "STATUS";

    /// <summary>The <c>STATUS</c> class's part 0.</summary>
    public static class Bar {
      private const int Part = 0;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>STATUS</c> class's part 1.</summary>
    public static class Pane {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>STATUS</c> class's part 2.</summary>
    public static class GripperPane {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>STATUS</c> class's part 3.</summary>
    public static class Gripper {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>TASKBAND</c> class.</summary>
  public static class TaskBand {
    private const string ClassName = "TASKBAND";

    /// <summary>The <c>TASKBAND</c> class's part 1.</summary>
    public static class GroupCount {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TASKBAND</c> class's part 2.</summary>
    public static class FlashButton {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TASKBAND</c> class's part 3.</summary>
    public static class FlashButtonGroupMenu {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>CLOCK</c> class.</summary>
  public static class TaskbarClock {
    private const string ClassName = "CLOCK";

    /// <summary>The <c>CLOCK</c> class's part 1.</summary>
    public static class Time {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
    }
  }

  /// <summary>The <c>TASKBAR</c> class.</summary>
  public static class Taskbar {
    private const string ClassName = "TASKBAR";

    /// <summary>The <c>TASKBAR</c> class's part 1.</summary>
    public static class BackgroundBottom {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TASKBAR</c> class's part 2.</summary>
    public static class BackgroundRight {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TASKBAR</c> class's part 3.</summary>
    public static class BackgroundTop {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TASKBAR</c> class's part 4.</summary>
    public static class BackgroundLeft {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TASKBAR</c> class's part 5.</summary>
    public static class SizingBarBottom {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TASKBAR</c> class's part 6.</summary>
    public static class SizingBarRight {
      private const int Part = 6;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TASKBAR</c> class's part 7.</summary>
    public static class SizingBarTop {
      private const int Part = 7;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TASKBAR</c> class's part 8.</summary>
    public static class SizingBarLeft {
      private const int Part = 8;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>TOOLBAR</c> class.</summary>
  public static class ToolBar {
    private const string ClassName = "TOOLBAR";

    /// <summary>The <c>TOOLBAR</c> class's part 1.</summary>
    public static class Button {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Checked { get; } = new(ClassName, Part, 5);
      public static VisualStyleElement HotChecked { get; } = new(ClassName, Part, 6);
    }

    /// <summary>The <c>TOOLBAR</c> class's part 2.</summary>
    public static class DropDownButton {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Checked { get; } = new(ClassName, Part, 5);
      public static VisualStyleElement HotChecked { get; } = new(ClassName, Part, 6);
    }

    /// <summary>The <c>TOOLBAR</c> class's part 3.</summary>
    public static class SplitButton {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Checked { get; } = new(ClassName, Part, 5);
      public static VisualStyleElement HotChecked { get; } = new(ClassName, Part, 6);
    }

    /// <summary>The <c>TOOLBAR</c> class's part 4.</summary>
    public static class SplitButtonDropDown {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Checked { get; } = new(ClassName, Part, 5);
      public static VisualStyleElement HotChecked { get; } = new(ClassName, Part, 6);
    }

    /// <summary>The <c>TOOLBAR</c> class's part 5.</summary>
    public static class SeparatorHorizontal {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TOOLBAR</c> class's part 6.</summary>
    public static class SeparatorVertical {
      private const int Part = 6;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>TOOLTIP</c> class.</summary>
  public static class ToolTip {
    private const string ClassName = "TOOLTIP";

    /// <summary>The <c>TOOLTIP</c> class's part 1.</summary>
    public static class Standard {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Link { get; } = new(ClassName, Part, 2);
    }

    /// <summary>The <c>TOOLTIP</c> class's part 2.</summary>
    public static class StandardTitle {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TOOLTIP</c> class's part 3.</summary>
    public static class Balloon {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Link { get; } = new(ClassName, Part, 2);
    }

    /// <summary>The <c>TOOLTIP</c> class's part 4.</summary>
    public static class BalloonTitle {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TOOLTIP</c> class's part 5.</summary>
    public static class Close {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
    }
  }

  /// <summary>The <c>TRACKBAR</c> class.</summary>
  public static class TrackBar {
    private const string ClassName = "TRACKBAR";

    /// <summary>The <c>TRACKBAR</c> class's part 1.</summary>
    public static class Track {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
    }

    /// <summary>The <c>TRACKBAR</c> class's part 2.</summary>
    public static class TrackVertical {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
    }

    /// <summary>The <c>TRACKBAR</c> class's part 3.</summary>
    public static class Thumb {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Focused { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 5);
    }

    /// <summary>The <c>TRACKBAR</c> class's part 4.</summary>
    public static class ThumbBottom {
      private const int Part = 4;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Focused { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 5);
    }

    /// <summary>The <c>TRACKBAR</c> class's part 5.</summary>
    public static class ThumbTop {
      private const int Part = 5;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Focused { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 5);
    }

    /// <summary>The <c>TRACKBAR</c> class's part 6.</summary>
    public static class ThumbVertical {
      private const int Part = 6;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Focused { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 5);
    }

    /// <summary>The <c>TRACKBAR</c> class's part 7.</summary>
    public static class ThumbLeft {
      private const int Part = 7;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Focused { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 5);
    }

    /// <summary>The <c>TRACKBAR</c> class's part 8.</summary>
    public static class ThumbRight {
      private const int Part = 8;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Focused { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 5);
    }

    /// <summary>The <c>TRACKBAR</c> class's part 9.</summary>
    public static class Ticks {
      private const int Part = 9;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
    }

    /// <summary>The <c>TRACKBAR</c> class's part 10.</summary>
    public static class TicksVertical {
      private const int Part = 10;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
    }
  }

  /// <summary>The <c>TREEVIEW</c> class.</summary>
  public static class TreeView {
    private const string ClassName = "TREEVIEW";

    /// <summary>The <c>TREEVIEW</c> class's part 1.</summary>
    public static class Item {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Selected { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement SelectedNotFocus { get; } = new(ClassName, Part, 5);
    }

    /// <summary>The <c>TREEVIEW</c> class's part 2.</summary>
    public static class Glyph {
      private const int Part = 2;

      public static VisualStyleElement Closed { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Opened { get; } = new(ClassName, Part, 2);
    }

    /// <summary>The <c>TREEVIEW</c> class's part 3.</summary>
    public static class Branch {
      private const int Part = 3;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>EDIT</c> class.</summary>
  public static class TextBox {
    private const string ClassName = "EDIT";

    /// <summary>The <c>EDIT</c> class's part 1.</summary>
    public static class TextEdit {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Selected { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
      public static VisualStyleElement Focused { get; } = new(ClassName, Part, 5);
      public static VisualStyleElement ReadOnly { get; } = new(ClassName, Part, 6);
      public static VisualStyleElement Assist { get; } = new(ClassName, Part, 7);
    }

    /// <summary>The <c>EDIT</c> class's part 2.</summary>
    public static class Caret {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>TRAYNOTIFY</c> class.</summary>
  public static class TrayNotify {
    private const string ClassName = "TRAYNOTIFY";

    /// <summary>The <c>TRAYNOTIFY</c> class's part 1.</summary>
    public static class Background {
      private const int Part = 1;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>TRAYNOTIFY</c> class's part 2.</summary>
    public static class AnimateBackground {
      private const int Part = 2;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }

  /// <summary>The <c>WINDOW</c> class.</summary>
  public static class Window {
    private const string ClassName = "WINDOW";

    /// <summary>The <c>WINDOW</c> class's part 1.</summary>
    public static class Caption {
      private const int Part = 1;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>WINDOW</c> class's part 2.</summary>
    public static class SmallCaption {
      private const int Part = 2;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>WINDOW</c> class's part 3.</summary>
    public static class MinCaption {
      private const int Part = 3;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>WINDOW</c> class's part 4.</summary>
    public static class SmallMinCaption {
      private const int Part = 4;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>WINDOW</c> class's part 5.</summary>
    public static class MaxCaption {
      private const int Part = 5;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>WINDOW</c> class's part 6.</summary>
    public static class SmallMaxCaption {
      private const int Part = 6;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 3);
    }

    /// <summary>The <c>WINDOW</c> class's part 7.</summary>
    public static class FrameLeft {
      private const int Part = 7;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
    }

    /// <summary>The <c>WINDOW</c> class's part 8.</summary>
    public static class FrameRight {
      private const int Part = 8;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
    }

    /// <summary>The <c>WINDOW</c> class's part 9.</summary>
    public static class FrameBottom {
      private const int Part = 9;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
    }

    /// <summary>The <c>WINDOW</c> class's part 10.</summary>
    public static class SmallFrameLeft {
      private const int Part = 10;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
    }

    /// <summary>The <c>WINDOW</c> class's part 11.</summary>
    public static class SmallFrameRight {
      private const int Part = 11;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
    }

    /// <summary>The <c>WINDOW</c> class's part 12.</summary>
    public static class SmallFrameBottom {
      private const int Part = 12;

      public static VisualStyleElement Active { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Inactive { get; } = new(ClassName, Part, 2);
    }

    /// <summary>The <c>WINDOW</c> class's part 13.</summary>
    public static class SysButton {
      private const int Part = 13;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 14.</summary>
    public static class MdiSysButton {
      private const int Part = 14;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 15.</summary>
    public static class MinButton {
      private const int Part = 15;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 16.</summary>
    public static class MdiMinButton {
      private const int Part = 16;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 17.</summary>
    public static class MaxButton {
      private const int Part = 17;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 18.</summary>
    public static class CloseButton {
      private const int Part = 18;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 19.</summary>
    public static class SmallCloseButton {
      private const int Part = 19;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 20.</summary>
    public static class MdiCloseButton {
      private const int Part = 20;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 21.</summary>
    public static class RestoreButton {
      private const int Part = 21;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 22.</summary>
    public static class MdiRestoreButton {
      private const int Part = 22;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 23.</summary>
    public static class HelpButton {
      private const int Part = 23;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 24.</summary>
    public static class MdiHelpButton {
      private const int Part = 24;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 25.</summary>
    public static class HorizontalScroll {
      private const int Part = 25;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 26.</summary>
    public static class HorizontalThumb {
      private const int Part = 26;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 27.</summary>
    public static class VerticalScroll {
      private const int Part = 27;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 28.</summary>
    public static class VerticalThumb {
      private const int Part = 28;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 1);
      public static VisualStyleElement Hot { get; } = new(ClassName, Part, 2);
      public static VisualStyleElement Pressed { get; } = new(ClassName, Part, 3);
      public static VisualStyleElement Disabled { get; } = new(ClassName, Part, 4);
    }

    /// <summary>The <c>WINDOW</c> class's part 29.</summary>
    public static class Dialog {
      private const int Part = 29;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>WINDOW</c> class's part 30.</summary>
    public static class CaptionSizingTemplate {
      private const int Part = 30;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>WINDOW</c> class's part 31.</summary>
    public static class SmallCaptionSizingTemplate {
      private const int Part = 31;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>WINDOW</c> class's part 32.</summary>
    public static class FrameLeftSizingTemplate {
      private const int Part = 32;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>WINDOW</c> class's part 33.</summary>
    public static class SmallFrameLeftSizingTemplate {
      private const int Part = 33;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>WINDOW</c> class's part 34.</summary>
    public static class FrameRightSizingTemplate {
      private const int Part = 34;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>WINDOW</c> class's part 35.</summary>
    public static class SmallFrameRightSizingTemplate {
      private const int Part = 35;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>WINDOW</c> class's part 36.</summary>
    public static class FrameBottomSizingTemplate {
      private const int Part = 36;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }

    /// <summary>The <c>WINDOW</c> class's part 37.</summary>
    public static class SmallFrameBottomSizingTemplate {
      private const int Part = 37;

      public static VisualStyleElement Normal { get; } = new(ClassName, Part, 0);
    }
  }
}
