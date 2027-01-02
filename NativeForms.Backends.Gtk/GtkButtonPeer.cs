using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The GTK peer for a push button, wrapping a <c>GtkButton</c>. An image becomes the button's
/// <c>GtkImage</c> child (always shown), positioned relative to the label per the requested
/// <see cref="TextImageRelation"/>; <see cref="TextImageRelation.Overlay"/> renders as image-left, and
/// the image alignment has no GTK mapping and is not rendered.
/// </summary>
internal sealed partial class GtkButtonPeer : GtkControlPeer, IButtonPeer {
  private GtkImage? _image;
  private TextImageRelation _relation;
  private bool _isDefault;

  /// <inheritdoc />
  public event EventHandler? Clicked;

  /// <inheritdoc />
  public void SetDefault(bool isDefault) {
    _isDefault = isDefault;
    if (_widget != 0)
      this.ApplyDefault();
  }

  /// <summary>
  /// Pushes the buffered default state: the button becomes able to default, and grabs it when it is
  /// already inside a toplevel window (grabbing before the window chain is complete only warns). The
  /// theme paints whatever default emphasis it defines for the grabbed widget.
  /// </summary>
  private void ApplyDefault() {
    NativeMethods.gtk_widget_set_can_default(_widget, Bool(_isDefault));
    if (!_isDefault)
      return;

    var toplevel = NativeMethods.gtk_widget_get_toplevel(_widget);
    if (toplevel != 0 && NativeMethods.gtk_widget_is_toplevel(toplevel) != 0)
      NativeMethods.gtk_widget_grab_default(_widget);
  }

  /// <summary>
  /// The style every toolkit button carries over its theme's: no vertical padding and no minimum
  /// size, two pixels of horizontal padding.
  /// </summary>
  /// <remarks>
  /// The toolkit's bounds are the button's allocation (<see cref="GtkControlPeer.ClampAllocation"/>),
  /// so the theme's padding no longer grows the button — it only shrinks the room left for the
  /// caption. Measured with the default font on a WinForms default 75 x 23 button: Adwaita's
  /// text-button padding left the label 41 x 13 pixels and GTK's built-in theme 61 x 9, for text
  /// that needs 17 pixels of height, so "Button" was elided to "But…" or cut off; WinForms draws it
  /// whole. One pixel of border and two of padding leave the caption the room a Win32 push button
  /// gives it. The caption stays centred in whatever room it has, so a button with room to spare
  /// looks exactly as before.
  /// </remarks>
  private const string FitCss = "button { padding: 0 2px; min-height: 0; min-width: 0; }";

  /// <summary>The one provider for <see cref="FitCss"/>, shared by every button.</summary>
  private static nint _fitProvider;

  /// <summary>Puts <see cref="FitCss"/> on <paramref name="button"/>'s own style context.</summary>
  private static void ApplyFit(nint button) {
    if (_fitProvider == 0) {
      var provider = NativeMethods.gtk_css_provider_new();
      NativeMethods.gtk_css_provider_load_from_data(provider, FitCss, -1, 0);
      _fitProvider = provider;
    }

    NativeMethods.gtk_style_context_add_provider(
        NativeMethods.gtk_widget_get_style_context(button),
        _fitProvider,
        NativeMethods.GTK_STYLE_PROVIDER_PRIORITY_APPLICATION);
  }

  /// <inheritdoc />
  private protected override bool ClicksOnSpace => true;

  /// <inheritdoc />
  private protected override bool ShowsBackColor => false;

  /// <inheritdoc />
  protected override nint CreateWidget() {
    var button = NativeMethods.gtk_button_new_with_label(_text);
    ApplyFit(button);
    return button;
  }

  /// <inheritdoc />
  protected override void ApplyText(string text) {
    NativeMethods.gtk_button_set_label(_widget, GtkLabelPeer.TranslateMnemonics(text));
    this.EllipsizeCaption();
  }

  /// <summary>Lets a caption wider than the button end in an ellipsis.</summary>
  /// <remarks>
  /// The toolkit's bounds cap the button (<see cref="GtkControlPeer.ClampAllocation"/>), so the caption has to give way
  /// rather than draw over the neighbouring controls. GTK builds the label anew with every text, image and image
  /// position, so this follows each of them (#1247).
  /// </remarks>
  private void EllipsizeCaption() {
    if (NativeMethods.LabelIn(_widget) is var caption and not 0)
      NativeMethods.gtk_label_set_ellipsize(caption, NativeMethods.PANGO_ELLIPSIZE_END);
  }

  /// <inheritdoc />
  public void SetImage(IImage? image, ContentAlignment imageAlign, TextImageRelation relation) {
    _image = image as GtkImage;
    _relation = relation;
    if (_widget != 0)
      this.ApplyImage();
  }

  /// <inheritdoc />
  private protected override void ApplyFontLines(FontStyle style) => GtkFontLines.ApplyToCaption(_widget, style);

  /// <inheritdoc />
  protected override void OnWidgetRealized() {
    NativeMethods.gtk_button_set_use_underline(_widget, 1);
    this.ApplyText(_text);
    var data = this.PinSelf();
    unsafe {
      var callback = OnClickedPointer;
      NativeMethods.g_signal_connect_data(_widget, "clicked", callback, data, 0, 0);
    }

    if (_image is not null)
      this.ApplyImage();
  }

  /// <inheritdoc/>
  private protected override void OnParented() {
    // Grabbing the default needs the button already inside its window, which it is only after
    // parenting — grabbing in OnWidgetRealized warned "widget not within a GtkWindow".
    if (_isDefault)
      this.ApplyDefault();
  }

  /// <inheritdoc />
  protected override void OnScaleFactorChanged() {
    base.OnScaleFactorChanged();
    if (_image is not null)
      this.ApplyImage();
  }

  /// <summary>Pushes the buffered image (or its removal) onto the live button.</summary>
  private void ApplyImage() {
    if (_image is not { Surface: not 0 } image) {
      NativeMethods.gtk_button_set_image(_widget, 0);
      this.EllipsizeCaption();
      this.RestoreFontLines();
      return;
    }

    // At the window's own pixels: a directly set image is an icon, and a 1× surface on a 2× window
    // would go through Cairo's interpolating filter.
    var scale = Math.Max(1, NativeMethods.gtk_widget_get_scale_factor(_widget));
    NativeMethods.gtk_button_set_image(_widget, NativeMethods.gtk_image_new_from_surface(image.SurfaceAtScale(scale)));
    this.HookScaleFactor();
    NativeMethods.gtk_button_set_image_position(_widget, _relation switch {
      TextImageRelation.TextBeforeImage => NativeMethods.GTK_POS_RIGHT,
      TextImageRelation.ImageAboveText => NativeMethods.GTK_POS_TOP,
      TextImageRelation.TextAboveImage => NativeMethods.GTK_POS_BOTTOM,
      _ => NativeMethods.GTK_POS_LEFT,
    });
    NativeMethods.gtk_button_set_always_show_image(_widget, 1);
    this.EllipsizeCaption();
    this.RestoreFontLines();
  }

  /// <summary>Raises <see cref="Clicked"/>; invoked from the native "clicked" callback.</summary>
  private void RaiseClicked() => Clicked?.Invoke(this, EventArgs.Empty);

  /// <summary>
  /// Native handler for the button's "clicked" signal, shaped as
  /// <c>void (GtkWidget *widget, gpointer user_data)</c>; recovers the peer from
  /// <paramref name="userData"/>.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnClicked(nint widget, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkButtonPeer peer)
        peer.RaiseClicked();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }
}
