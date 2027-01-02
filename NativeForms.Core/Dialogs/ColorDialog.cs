using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The platform's native color picker. <see cref="Color"/> seeds the initial selection and carries
/// the chosen color after <see cref="DialogResult.OK"/>.
/// </summary>
/// <remarks>
/// The options follow <c>System.Windows.Forms.ColorDialog</c> with the same defaults; which platform
/// honours which is listed in <c>docs/backends.md</c>.
/// </remarks>
public class ColorDialog : CommonDialog {
  private ColorDialogFlags _flags = ColorDialogFlags.AllowFullOpen;
  private int[] _customColors = WhiteSlots();

  /// <inheritdoc cref="CommonDialog()"/>
  public ColorDialog() { }

  /// <inheritdoc cref="CommonDialog(IPlatformBackend)"/>
  internal ColorDialog(IPlatformBackend backend) : base(backend) { }

  /// <summary>The chosen color after OK; pre-selects the picker before.</summary>
  public Color Color { get; set; } = Color.Black;

  /// <summary>Whether the user may open the custom-colour editor. Default <see langword="true"/>.</summary>
  public virtual bool AllowFullOpen {
    get => this.Get(ColorDialogFlags.AllowFullOpen);
    set => this.Set(ColorDialogFlags.AllowFullOpen, value);
  }

  /// <summary>Whether the custom-colour editor is open when the dialog appears. Default <see langword="false"/>.</summary>
  public virtual bool FullOpen {
    get => this.Get(ColorDialogFlags.FullOpen);
    set => this.Set(ColorDialogFlags.FullOpen, value);
  }

  /// <summary>Whether every available colour is offered among the basic ones. Default <see langword="false"/>.</summary>
  public virtual bool AnyColor {
    get => this.Get(ColorDialogFlags.AnyColor);
    set => this.Set(ColorDialogFlags.AnyColor, value);
  }

  /// <summary>Whether only solid (undithered) colours may be picked. Default <see langword="false"/>.</summary>
  public virtual bool SolidColorOnly {
    get => this.Get(ColorDialogFlags.SolidColorOnly);
    set => this.Set(ColorDialogFlags.SolidColorOnly, value);
  }

  /// <summary>Whether the dialog shows a Help button, which raises <see cref="CommonDialog.HelpRequest"/>. Default <see langword="false"/>.</summary>
  public virtual bool ShowHelp {
    get => this.Get(ColorDialogFlags.ShowHelp);
    set => this.Set(ColorDialogFlags.ShowHelp, value);
  }

  /// <summary>
  /// The 16 custom colour slots of the dialog's colour editor as <c>0x00BBGGRR</c> values (Win32 <c>COLORREF</c>, as in
  /// Windows Forms): the dialog opens with them and, after OK, they carry the user's. Setting fewer than 16 leaves the
  /// rest white; a get hands out a copy. Win32 shows and keeps them; GTK and Cocoa keep their own custom colours, and
  /// the array stays as set there (<c>docs/backends.md</c>).
  /// </summary>
  [DesignerBrowsable(false)]
  public int[] CustomColors {
    get => (int[])_customColors.Clone();
    set {
      var slots = WhiteSlots();
      value?.AsSpan(0, Math.Min(value.Length, slots.Length)).CopyTo(slots);
      _customColors = slots;
    }
  }

  /// <summary>Puts every option back to its default: black, the custom editor allowed but closed, white custom colours.</summary>
  public override void Reset() {
    _flags = ColorDialogFlags.AllowFullOpen;
    this.Color = Color.Black;
    _customColors = WhiteSlots();
  }

  /// <inheritdoc/>
  protected override bool RunDialog(nint hwndOwner) => this.RunOnBackend();

  /// <inheritdoc/>
  private protected override DialogResult RunDialog(IPlatformBackend backend) {
    var custom = (int[])_customColors.Clone();
    var options = new ColorDialogOptions {
      Color = this.Color,
      Flags = Flag(this.AllowFullOpen, ColorDialogFlags.AllowFullOpen) | Flag(this.FullOpen, ColorDialogFlags.FullOpen) | Flag(this.AnyColor, ColorDialogFlags.AnyColor)
        | Flag(this.SolidColorOnly, ColorDialogFlags.SolidColorOnly) | Flag(this.ShowHelp, ColorDialogFlags.ShowHelp),
      HelpRequested = this.ShowHelp ? this.RaiseHelpRequest : null,
      Owner = this.OwnerWindow,
      CustomColors = custom,
    };

    var color = backend.ShowColorDialog(in options);
    if (color is null)
      return DialogResult.Cancel;

    this.Color = color.Value;
    _customColors = custom;
    return DialogResult.OK;
  }

  private static ColorDialogFlags Flag(bool set, ColorDialogFlags flag) => set ? flag : 0;

  /// <summary>Sixteen white slots, as a new Windows Forms dialog has them.</summary>
  private static int[] WhiteSlots() {
    var slots = new int[16];
    Array.Fill(slots, 0xFFFFFF);
    return slots;
  }

  private bool Get(ColorDialogFlags flag) => (_flags & flag) != 0;

  private void Set(ColorDialogFlags flag, bool value) => _flags = value ? _flags | flag : _flags & ~flag;
}
