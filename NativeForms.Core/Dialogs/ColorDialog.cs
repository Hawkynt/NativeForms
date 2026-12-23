using System.Drawing;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>
/// The platform's native color picker. <see cref="Color"/> seeds the initial selection and carries
/// the chosen color after <see cref="DialogResult.OK"/>.
/// </summary>
/// <remarks>
/// The options follow <c>System.Windows.Forms.ColorDialog</c> with the same defaults; which platform
/// honours which is listed in <c>docs/backends.md</c>.
/// </remarks>
public sealed class ColorDialog : CommonDialog {
  private ColorDialogFlags _flags = ColorDialogFlags.AllowFullOpen;

  /// <inheritdoc cref="CommonDialog()"/>
  public ColorDialog() { }

  /// <inheritdoc cref="CommonDialog(IPlatformBackend)"/>
  internal ColorDialog(IPlatformBackend backend) : base(backend) { }

  /// <summary>The chosen color after OK; pre-selects the picker before.</summary>
  public Color Color { get; set; } = Color.Black;

  /// <summary>Whether the user may open the custom-colour editor. Default <see langword="true"/>.</summary>
  public bool AllowFullOpen {
    get => this.Get(ColorDialogFlags.AllowFullOpen);
    set => this.Set(ColorDialogFlags.AllowFullOpen, value);
  }

  /// <summary>Whether the custom-colour editor is open when the dialog appears. Default <see langword="false"/>.</summary>
  public bool FullOpen {
    get => this.Get(ColorDialogFlags.FullOpen);
    set => this.Set(ColorDialogFlags.FullOpen, value);
  }

  /// <summary>Whether every available colour is offered among the basic ones. Default <see langword="false"/>.</summary>
  public bool AnyColor {
    get => this.Get(ColorDialogFlags.AnyColor);
    set => this.Set(ColorDialogFlags.AnyColor, value);
  }

  /// <summary>Whether only solid (undithered) colours may be picked. Default <see langword="false"/>.</summary>
  public bool SolidColorOnly {
    get => this.Get(ColorDialogFlags.SolidColorOnly);
    set => this.Set(ColorDialogFlags.SolidColorOnly, value);
  }

  /// <summary>Whether the dialog shows a Help button, which raises <see cref="CommonDialog.HelpRequest"/>. Default <see langword="false"/>.</summary>
  public bool ShowHelp {
    get => this.Get(ColorDialogFlags.ShowHelp);
    set => this.Set(ColorDialogFlags.ShowHelp, value);
  }

  /// <inheritdoc/>
  private protected override DialogResult RunDialog(IPlatformBackend backend) {
    var options = new ColorDialogOptions {
      Color = this.Color,
      Flags = _flags,
      HelpRequested = this.ShowHelp ? this.RaiseHelpRequest : null,
    };

    var color = backend.ShowColorDialog(in options);
    if (color is null)
      return DialogResult.Cancel;

    this.Color = color.Value;
    return DialogResult.OK;
  }

  private bool Get(ColorDialogFlags flag) => (_flags & flag) != 0;

  private void Set(ColorDialogFlags flag, bool value) => _flags = value ? _flags | flag : _flags & ~flag;
}
