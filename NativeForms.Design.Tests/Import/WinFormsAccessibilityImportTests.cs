namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #269: a project with accessibility code of its own — a custom control publishing its painted parts through a
/// <c>Control.ControlAccessibleObject</c> subclass with screen bounds, hit testing and navigation, raising
/// <c>AccessibleEvents</c> — converts to code that compiles against NativeForms.
/// </summary>
[TestFixture]
internal sealed class WinFormsAccessibilityImportTests {
  private const string Strip = """
    using System.Drawing;
    using System.Windows.Forms;
    using System.Windows.Forms.Automation;
    namespace Docking;
    public class TabStrip : Control, IAutomationLiveRegion {
      public AutomationLiveSetting LiveSetting { get; set; }
      public Rectangle TabBounds(int index) => new(index * 60, 0, 60, 20);
      protected override AccessibleObject CreateAccessibilityInstance() => new StripAccessibleObject(this);
      public void Activate(int index) {
        AccessibilityNotifyClients(AccessibleEvents.Focus, index);
        AccessibilityNotifyClients(AccessibleEvents.SelectionAdd, -4, index);
        AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent, "Activated");
      }

      public class StripAccessibleObject : Control.ControlAccessibleObject {
        private readonly TabStrip _strip;
        public StripAccessibleObject(TabStrip strip) : base(strip) => _strip = strip;
        public override AccessibleRole Role => AccessibleRole.PageTabList;
        public override int GetChildCount() => 3;
        public override AccessibleObject GetChild(int index) => new TabAccessibleObject(_strip, index, this);
        public override AccessibleObject HitTest(int x, int y) {
          for (var i = 0; i < 3; ++i)
            if (_strip.RectangleToScreen(_strip.TabBounds(i)).Contains(x, y))
              return GetChild(i);
          return null;
        }
        public void Changed() => NotifyClients(AccessibleEvents.Reorder);
      }

      private sealed class TabAccessibleObject : AccessibleObject {
        private readonly TabStrip _strip;
        private readonly int _index;
        private readonly AccessibleObject _parent;
        public TabAccessibleObject(TabStrip strip, int index, AccessibleObject parent) { _strip = strip; _index = index; _parent = parent; }
        public override Rectangle Bounds => _strip.RectangleToScreen(_strip.TabBounds(_index));
        public override string Name { get => "Tab " + _index; set { } }
        public override AccessibleRole Role => AccessibleRole.PageTab;
        public override AccessibleStates State => AccessibleStates.Selectable | AccessibleStates.Focusable | AccessibleStates.HotTracked;
        public override AccessibleObject Parent => _parent;
        public override AccessibleObject Navigate(AccessibleNavigation navdir)
          => navdir == AccessibleNavigation.Next && _index < 2 ? new TabAccessibleObject(_strip, _index + 1, _parent) : null;
        public override void Select(AccessibleSelection flags) {
          if ((flags & AccessibleSelection.TakeSelection) != 0) _strip.Activate(_index);
        }
      }
    }

    public class Spinner : DomainUpDown {
      protected override AccessibleObject CreateAccessibilityInstance() => new SpinnerAccessibleObject(this);
      private sealed class SpinnerAccessibleObject : DomainUpDown.DomainUpDownAccessibleObject {
        public SpinnerAccessibleObject(Spinner owner) : base(owner) { }
        public override AccessibleRole Role => AccessibleRole.SpinButton;
        public override AccessibleObject GetChild(int index) => new DomainUpDown.DomainItemAccessibleObject("Item " + index, this);
      }
    }
    """;

  [Test]
  public void Given_A_custom_control_with_its_own_accessible_objects_When_imported_Then_it_compiles_against_the_toolkit() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["TabStrip.cs"] = Strip },
      referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["TabStrip.cs"];
    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("ControlAccessibleObject"));
      Assert.That(code, Does.Not.Contain("Control.ControlAccessibleObject"));
      Assert.That(code, Does.Not.Contain("DomainUpDownAccessibleObject"));
      Assert.That(code, Does.Contain("AccessibleEvent.Focus"));
      Assert.That(code, Does.Not.Contain("AccessibleEvents"));
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"));
    });
  }

  private const string Grid = """
    using System.Drawing;
    using System.Windows.Forms;
    namespace Orders;
    public class OrderGrid : DataGridView {
      public string Describe(int row) {
        var check = (DataGridViewCheckBoxCell.DataGridViewCheckBoxCellAccessibleObject)this[1, row].AccessibilityObject;
        var element = (DataGridViewRow.DataGridViewRowAccessibleObject)Rows[row].AccessibilityObject;
        var table = (DataGridView.DataGridViewAccessibleObject)AccessibilityObject;
        return element.Name + ": " + check.State + " of " + table.GetChildCount();
      }

      public void Announce(int column, int row) {
        AccessibilityNotifyCurrentCellChanged(new Point(column, row));
        this[column, row].AccessibilityObject.Select(AccessibleSelection.TakeFocus | AccessibleSelection.TakeSelection);
      }
    }
    """;

  [Test]
  public void Given_A_grid_reading_its_parts_accessible_objects_When_imported_Then_it_compiles_against_the_toolkit() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["OrderGrid.cs"] = Grid },
      referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["OrderGrid.cs"];
    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("DataGridViewCheckBoxCell.DataGridViewCheckBoxCellAccessibleObject"));
      Assert.That(code, Does.Contain("DataGridViewRow.DataGridViewRowAccessibleObject"));
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"));
    });
  }
}
