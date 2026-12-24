using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The control properties a <see cref="Binding"/> finds by name without reflection: a <c>[Bindable]</c> control's
/// own lookup first, then the properties Windows Forms projects bind on the toolkit's controls, each with the
/// change event that reports an edit (<c>TextChanged</c> for <c>Text</c>, <c>ValueChanged</c> for <c>Value</c>, …).
/// </summary>
/// <remarks>
/// The members are made once, on first use, and shared by every binding. A property not listed here binds through
/// a compiled <see cref="Binding.PropertyMember"/>, which the WinForms importer writes for it.
/// </remarks>
internal static class ControlBindingMembers {
  /// <summary>The control's property <paramref name="name"/>, matched ignoring case, or <see langword="null"/>.</summary>
  public static BindableMember? Find(Control control, string name) {
    if ((control as IBindableItem)?.FindBindableMember(name) is { } own)
      return own;

    return Normalize(name) switch {
      "text" => Members.Text,
      "enabled" => Members.Enabled,
      "visible" => Members.Visible,
      "tag" => Members.Tag,
      "backcolor" => Members.BackColor,
      "forecolor" => Members.ForeColor,
      "font" => Members.Font,
      "checked" => control switch {
        CheckBox => Members.CheckBoxChecked,
        RadioButton => Members.RadioButtonChecked,
        ToggleSwitch => Members.ToggleSwitchChecked,
        DateTimePicker => Members.DateTimePickerChecked,
        _ => null,
      },
      "checkstate" => control is CheckBox ? Members.CheckState : null,
      "value" => control switch {
        NumericUpDown => Members.NumericUpDownValue,
        DateTimePicker => Members.DateTimePickerValue,
        TrackBar => Members.TrackBarValue,
        ScrollBar => Members.ScrollBarValue,
        ProgressBar => Members.ProgressBarValue,
        _ => null,
      },
      "selectedindex" => control switch {
        ListBox => Members.ListBoxSelectedIndex,
        ComboBox => Members.ComboBoxSelectedIndex,
        TabControl => Members.TabControlSelectedIndex,
        _ => null,
      },
      "selecteditem" => control switch {
        ListBox => Members.ListBoxSelectedItem,
        ComboBox => Members.ComboBoxSelectedItem,
        _ => null,
      },
      "selectedvalue" => control is ListControl ? Members.SelectedValue : null,
      "image" => control is PictureBox ? Members.Image : null,
      _ => null,
    };
  }

  /// <summary>The names of the properties every control offers by name, and those of particular controls; what the importer leaves to the run-time lookup.</summary>
  internal static readonly string[] Names = ["Text", "Enabled", "Visible", "Tag", "BackColor", "ForeColor", "Font", "Checked", "CheckState", "Value", "SelectedIndex", "SelectedItem", "SelectedValue", "Image"];

  private static string Normalize(string name) {
    foreach (var known in Names)
      if (string.Equals(known, name, StringComparison.OrdinalIgnoreCase))
        return known.ToLowerInvariant();

    return string.Empty;
  }

  /// <summary>Holds the members, so none is made until a binding names a control property.</summary>
  private static class Members {
    public static readonly BindableMember Text = BindableMember.Create<Control, string>("Text", static c => c.Text, static (c, v) => c.Text = v ?? string.Empty, static (c, h) => c.TextChanged += h, static (c, h) => c.TextChanged -= h);
    public static readonly BindableMember Enabled = BindableMember.Create<Control, bool>("Enabled", static c => c.Enabled, static (c, v) => c.Enabled = v, static (c, h) => c.EnabledChanged += h, static (c, h) => c.EnabledChanged -= h);
    public static readonly BindableMember Visible = BindableMember.Create<Control, bool>("Visible", static c => c.Visible, static (c, v) => c.Visible = v, static (c, h) => c.VisibleChanged += h, static (c, h) => c.VisibleChanged -= h);
    public static readonly BindableMember Tag = BindableMember.Create<Control, object?>("Tag", static c => c.Tag, static (c, v) => c.Tag = v);
    public static readonly BindableMember BackColor = BindableMember.Create<Control, Color>("BackColor", static c => c.BackColor, static (c, v) => c.BackColor = v, static (c, h) => c.BackColorChanged += h, static (c, h) => c.BackColorChanged -= h);
    public static readonly BindableMember ForeColor = BindableMember.Create<Control, Color>("ForeColor", static c => c.ForeColor, static (c, v) => c.ForeColor = v, static (c, h) => c.ForeColorChanged += h, static (c, h) => c.ForeColorChanged -= h);
    public static readonly BindableMember Font = BindableMember.Create<Control, Font>("Font", static c => c.Font, static (c, v) => c.Font = v, static (c, h) => c.FontChanged += h, static (c, h) => c.FontChanged -= h);
    public static readonly BindableMember CheckBoxChecked = BindableMember.Create<CheckBox, bool>("Checked", static c => c.Checked, static (c, v) => c.Checked = v, static (c, h) => c.CheckedChanged += h, static (c, h) => c.CheckedChanged -= h);
    public static readonly BindableMember RadioButtonChecked = BindableMember.Create<RadioButton, bool>("Checked", static c => c.Checked, static (c, v) => c.Checked = v, static (c, h) => c.CheckedChanged += h, static (c, h) => c.CheckedChanged -= h);
    public static readonly BindableMember ToggleSwitchChecked = BindableMember.Create<ToggleSwitch, bool>("Checked", static c => c.Checked, static (c, v) => c.Checked = v, static (c, h) => c.CheckedChanged += h, static (c, h) => c.CheckedChanged -= h);
    public static readonly BindableMember DateTimePickerChecked = BindableMember.Create<DateTimePicker, bool>("Checked", static c => c.Checked, static (c, v) => c.Checked = v, static (c, h) => c.ValueChanged += h, static (c, h) => c.ValueChanged -= h);
    public static readonly BindableMember CheckState = BindableMember.Create<CheckBox, CheckState>("CheckState", static c => c.CheckState, static (c, v) => c.CheckState = v, static (c, h) => c.CheckStateChanged += h, static (c, h) => c.CheckStateChanged -= h);
    public static readonly BindableMember NumericUpDownValue = BindableMember.Create<NumericUpDown, decimal>("Value", static c => c.Value, static (c, v) => c.Value = v, static (c, h) => c.ValueChanged += h, static (c, h) => c.ValueChanged -= h);
    public static readonly BindableMember DateTimePickerValue = BindableMember.Create<DateTimePicker, DateTime>("Value", static c => c.Value, static (c, v) => c.Value = v, static (c, h) => c.ValueChanged += h, static (c, h) => c.ValueChanged -= h);
    public static readonly BindableMember TrackBarValue = BindableMember.Create<TrackBar, int>("Value", static c => c.Value, static (c, v) => c.Value = v, static (c, h) => c.ValueChanged += h, static (c, h) => c.ValueChanged -= h);
    public static readonly BindableMember ScrollBarValue = BindableMember.Create<ScrollBar, int>("Value", static c => c.Value, static (c, v) => c.Value = v, static (c, h) => c.ValueChanged += h, static (c, h) => c.ValueChanged -= h);
    public static readonly BindableMember ProgressBarValue = BindableMember.Create<ProgressBar, int>("Value", static c => c.Value, static (c, v) => c.Value = v, static (c, h) => c.ValueChanged += h, static (c, h) => c.ValueChanged -= h);
    public static readonly BindableMember ListBoxSelectedIndex = BindableMember.Create<ListBox, int>("SelectedIndex", static c => c.SelectedIndex, static (c, v) => c.SelectedIndex = v, static (c, h) => c.SelectedIndexChanged += h, static (c, h) => c.SelectedIndexChanged -= h);
    public static readonly BindableMember ComboBoxSelectedIndex = BindableMember.Create<ComboBox, int>("SelectedIndex", static c => c.SelectedIndex, static (c, v) => c.SelectedIndex = v, static (c, h) => c.SelectedIndexChanged += h, static (c, h) => c.SelectedIndexChanged -= h);
    public static readonly BindableMember TabControlSelectedIndex = BindableMember.Create<TabControl, int>("SelectedIndex", static c => c.SelectedIndex, static (c, v) => c.SelectedIndex = v, static (c, h) => c.SelectedIndexChanged += h, static (c, h) => c.SelectedIndexChanged -= h);
    public static readonly BindableMember ListBoxSelectedItem = BindableMember.Create<ListBox, object?>("SelectedItem", static c => c.SelectedItem, static (c, v) => c.SelectedItem = v, static (c, h) => c.SelectedIndexChanged += h, static (c, h) => c.SelectedIndexChanged -= h);
    public static readonly BindableMember ComboBoxSelectedItem = BindableMember.Create<ComboBox, object?>("SelectedItem", static c => c.SelectedItem, static (c, v) => c.SelectedItem = v, static (c, h) => c.SelectedIndexChanged += h, static (c, h) => c.SelectedIndexChanged -= h);
    public static readonly BindableMember SelectedValue = BindableMember.Create<ListControl, object?>("SelectedValue", static c => c.SelectedValue, static (c, v) => c.SelectedValue = v, static (c, h) => c.SelectedValueChanged += h, static (c, h) => c.SelectedValueChanged -= h);
    public static readonly BindableMember Image = BindableMember.Create<PictureBox, IImage?>("Image", static c => c.Image, static (c, v) => c.Image = v);
  }
}
