#if !SUPPORTS_DEFAULT_INTERFACE_METHODS
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The default implementations the backend and drawing interfaces carry on frameworks that support
/// default interface members, for the frameworks that do not.
/// </summary>
/// <remarks>
/// .NET Framework and .NET Standard 2.0 cannot load an interface member with a body, so there these
/// members are plain abstract ones. An implementer that does not implement one gets an explicit
/// implementation forwarding here from the repository's down-level generator; each method is named
/// <c>Interface_Member</c> and does what the interface's own body does on the newer frameworks.
/// </remarks>
internal static class InterfaceDefaults {
  internal static ICheckBoxPeer? IPlatformBackend_CreateCheckBox(IPlatformBackend @this)
      => null;

  internal static bool IPlatformBackend_ButtonRendersImageWithText(IPlatformBackend @this) => false;

  internal static IProgressBarPeer? IPlatformBackend_CreateProgressBar(IPlatformBackend @this)
      => null;

  internal static ITrackBarPeer? IPlatformBackend_CreateTrackBar(IPlatformBackend @this, bool vertical)
      => null;

  internal static IRadioButtonPeer? IPlatformBackend_CreateRadioButton(IPlatformBackend @this)
      => null;

  internal static IScrollBarPeer? IPlatformBackend_CreateScrollBar(IPlatformBackend @this, bool vertical)
      => null;

  internal static IGroupBoxPeer? IPlatformBackend_CreateGroupBox(IPlatformBackend @this)
      => null;

  internal static IComboBoxPeer? IPlatformBackend_CreateComboBox(IPlatformBackend @this)
      => null;

  internal static IListBoxPeer? IPlatformBackend_CreateListBox(IPlatformBackend @this)
      => null;

  internal static ILinkLabelPeer? IPlatformBackend_CreateLinkLabel(IPlatformBackend @this)
      => null;

  internal static bool IPlatformBackend_IsWebViewAvailable(IPlatformBackend @this) => false;

  internal static IWebViewPeer? IPlatformBackend_CreateWebView(IPlatformBackend @this)
      => null;

  internal static IBitmapSurface IPlatformBackend_CreateBitmapSurface(IPlatformBackend @this, int width, int height, Color background)
      => throw new NotSupportedException($"The {@this.Name} backend has no off-screen bitmap surfaces.");

  internal static Color IPlatformBackend_SampleScreenPixel(IPlatformBackend @this, Point screen)
      => Color.Empty;

  internal static Point? IPlatformBackend_GetCursorPosition(IPlatformBackend @this)
      => null;

  internal static bool? IPlatformBackend_ClientAreaAnimation(IPlatformBackend @this) => null;

  internal static bool? IPlatformBackend_IsRemoteSession(IPlatformBackend @this) => null;

  internal static void IPlatformBackend_SetApplicationAppearance(IPlatformBackend @this, bool? dark) { }

  internal static void IPlatformBackend_SetLiteRendering(IPlatformBackend @this, bool lite) { }

  internal static void IPopupPeer_Resize(IPopupPeer @this, Size size) { }

  internal static void IPopupPeer_ExpectGrabHandoff(IPopupPeer @this) { }

  internal static void IPopupPeer_Regrab(IPopupPeer @this) { }

  internal static void IPopupPeer_SetParentPopup(IPopupPeer @this, IPopupPeer parent) { }

  internal static void IPopupPeer_SetOpacity(IPopupPeer @this, double opacity) { }

  internal static nint IControlPeer_NativeHandle(IControlPeer @this) => 0;

  internal static void ILabelPeer_SetWordWrap(ILabelPeer @this, bool wrap) { }

  internal static void IControlPeer_SetAccessibleInfo(IControlPeer @this, string? name, string? description, AccessibleRole role) { }

  internal static void IControlPeer_AttachAccessible(IControlPeer @this, Control owner) { }

  internal static void IControlPeer_NotifyAccessible(IControlPeer @this, AccessibleEvent kind, AccessibleObject element) { }

  internal static void IWindowPeer_SetOwner(IWindowPeer @this, IWindowPeer? owner) { }

  internal static void ICheckBoxPeer_SetThreeState(ICheckBoxPeer @this, bool value) { }

  internal static void ICheckBoxPeer_SetCheckState(ICheckBoxPeer @this, CheckState value)
      => @this.SetChecked(value is not CheckState.Unchecked);

  internal static CheckState ICheckBoxPeer_GetCheckState(ICheckBoxPeer @this)
      => @this.GetChecked() ? CheckState.Checked : CheckState.Unchecked;

  internal static void IWebViewPeer_Print(IWebViewPeer @this) { }

  internal static void IWebViewPeer_ExecuteScript(IWebViewPeer @this, string script, Action<string?, Exception?> completed)
      => completed(null, new NotSupportedException("This browser engine cannot run scripts."));

  internal static void IWebViewPeer_SetZoomFactor(IWebViewPeer @this, double factor) { }

  internal static void IGraphics_DrawImage(IGraphics @this, IImage image, Rectangle bounds, ImageScaling scaling)
      => @this.DrawImage(image, bounds);

  internal static double IGraphics_DeviceScale(IGraphics @this) => 1.0;

  internal static void IGraphics_DrawText(IGraphics @this, string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming) {
    if (trimming == TextTrimming.Ellipsis) {
      text = @this.Ellipsize(text, font, bounds.Width);
      if (text.Length == 0)
        return;
    }

    @this.DrawText(text, font, color, bounds, alignment);
  }

  internal static string IGraphics_Ellipsize(IGraphics @this, string text, Font font, int maxWidth)
      => TextTrim.ToWidth(@this, text, font, maxWidth);

  internal static void IGraphics_FillGradient(IGraphics @this, Color start, Color end, Rectangle bounds, GradientDirection direction, int radius)
      => Shading.FillGradient(@this, start, end, bounds, direction, radius);

  internal static void IGraphics_DrawShadow(IGraphics @this, Rectangle shape, int radius, Point offset, int blur, Color color)
      => Shading.DrawShadow(@this, shape, radius, offset, blur, color);

  internal static bool IGraphics_DrawThemePart(IGraphics @this, ThemePart part, ThemePartState state, Rectangle bounds)
      => false;

  internal static void IGraphics_DrawLine(IGraphics @this, Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle) {
    if (dashStyle == DashStyle.Solid) {
      @this.DrawLine(color, x1, y1, x2, y2, thickness);
      return;
    }

    ReadOnlySpan<Point> ends = [new(x1, y1), new(x2, y2)];
    @this.DrawPolyline(color, ends, thickness, dashStyle);
  }

  internal static void IGraphics_DrawPolyline(IGraphics @this, Color color, ReadOnlySpan<Point> points, int thickness, DashStyle dashStyle)
      => Strokes.Polyline(@this, color, points, thickness, dashStyle, closed: false);

  internal static void IGraphics_DrawPolygon(IGraphics @this, Color color, ReadOnlySpan<Point> points, int thickness, DashStyle dashStyle)
      => Strokes.Polyline(@this, color, points, thickness, dashStyle, closed: true);

  internal static void IGraphics_FillPolygon(IGraphics @this, Color color, ReadOnlySpan<Point> points)
      => Strokes.FillPolygon(@this, color, points);

  internal static void IGraphics_DrawBezier(IGraphics @this, Color color, Point start, Point control1, Point control2, Point end, int thickness, DashStyle dashStyle)
      => Strokes.Bezier(@this, color, start, control1, control2, end, thickness, dashStyle);

  internal static IImage? IImage_DisabledImage(IImage @this) => null;

  internal static int ITheme_ButtonCornerRadius(ITheme @this) => 0;

  internal static int ITheme_CheckBoxSize(ITheme @this) => GlyphRenderer.CheckBoxSize;
}
#endif
