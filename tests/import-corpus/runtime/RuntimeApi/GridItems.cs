using System;
using System.Windows.Forms;

namespace RuntimeApi {
  // An inspector that names the selected item, resets it from a menu, and logs each change with its item.
  public class Inspector : PropertyGrid {
    public string Status { get; private set; } = "";

    public Inspector() {
      DrawFlatToolbar = true;
      PropertyValueChanged += Inspector_PropertyValueChanged;
    }

    public bool CanReset {
      get { return SelectedGridItem != null && SelectedGridItem.GridItemType == GridItemType.Property && !SelectedGridItem.Expandable; }
    }

    public void ResetCurrent() {
      if (CanReset)
        ResetSelectedProperty();
    }

    public void SelectFirst(GridItemCollection items) {
      if (items.Count > 0)
        items[0].Select();
    }

    // Opens the item the user is on and goes to its first part, or back to what it is a part of.
    public string Dive(GridItem item) {
      if (!item.Expandable)
        return item.Parent == null ? item.Label : item.Parent.Label;

      item.Expanded = true;
      foreach (GridItem part in item.GridItems)
        if (part.Select())
          return item.Label + "." + part.Label;

      return item.Label;
    }

    protected override void OnSelectedGridItemChanged(SelectedGridItemChangedEventArgs e) {
      base.OnSelectedGridItemChanged(e);
      Status = e.NewSelection == null ? "" : e.NewSelection.Label + " = " + e.NewSelection.Value;
    }

    private void Inspector_PropertyValueChanged(object s, PropertyValueChangedEventArgs e) {
      var tagged = e.ChangedItem.Tag as string;
      Status = (tagged ?? e.ChangedItem.Label) + " was " + e.OldValue + (CanShowCommands ? " (commands)" : "");
    }
  }
}
