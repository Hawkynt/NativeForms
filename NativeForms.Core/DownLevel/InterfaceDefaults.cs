#if !SUPPORTS_DEFAULT_INTERFACE_METHODS
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;
using System.Collections.Specialized;
using System.Numerics;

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

  internal static bool IControlPeer_SetTheme(IControlPeer @this, ITheme? theme) => false;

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

  internal static void ICanvasPeer_ReleaseCapture(ICanvasPeer @this) { }

  internal static string? IPlatformBackend_WebViewVersion(IPlatformBackend @this) => null;

  internal static IImage? IPlatformBackend_GetSystemIcon(IPlatformBackend @this, SystemIcon icon, int size)
      => null;

  internal static IImage? IPlatformBackend_GetFileIcon(IPlatformBackend @this, string path, int size)
      => null;

  internal static IGraphics? IPlatformBackend_CreateWindowGraphics(IPlatformBackend @this, IControlPeer peer)
      => null;

  internal static bool IPlatformBackend_SetCursorPosition(IPlatformBackend @this, Point screen)
      => false;

  internal static bool IPlatformBackend_SetCursorClip(IPlatformBackend @this, Rectangle? screen)
      => false;

  internal static Rectangle? IPlatformBackend_GetCursorClip(IPlatformBackend @this)
      => null;

  internal static void IPlatformBackend_Beep(IPlatformBackend @this) { }

  internal static Size IPlatformBackend_MeasureLabelText(IPlatformBackend @this, string text, Font font)
      => @this.MeasureText(text, font);

  internal static byte[]? IPlatformBackend_GetFontTable(IPlatformBackend @this, Font font, string tag)
      => null;

  internal static IReadOnlyList<string> IPlatformBackend_GetFontFamilies(IPlatformBackend @this)
      => [];

  internal static bool IPlatformBackend_AddFont(IPlatformBackend @this, byte[] file, string? path)
      => false;

  internal static ITaskDialogPeer? IPlatformBackend_CreateTaskDialog(IPlatformBackend @this)
      => null;

  internal static FileDialogFlags IPlatformBackend_HandledFileDialogFlags(IPlatformBackend @this, in FileDialogOptions options)
      => FileDialogFlags.None;

  internal static Color? IPlatformBackend_ShowColorDialog(IPlatformBackend @this, in ColorDialogOptions options)
      => @this.ShowColorDialog(options.Color);

  internal static FontDialogResult? IPlatformBackend_ShowFontDialog(IPlatformBackend @this, in FontDialogOptions options)
      => @this.ShowFontDialog(options.Font) is { } font ? new FontDialogResult(font, options.Color) : null;

  internal static double IPlatformBackend_TextUnitsPerPoint(IPlatformBackend @this) => @this.GetDpiScale() * 96 / 72;

  internal static IPrintSystem? IPlatformBackend_Printing(IPlatformBackend @this) => null;

  internal static bool IPlatformBackend_OpenUri(IPlatformBackend @this, string uri)
      => false;

  internal static bool IPlatformBackend_SetSuspendState(IPlatformBackend @this, bool hibernate, bool force, bool disableWakeEvent)
      => false;

  internal static void IPlatformBackend_DoEvents(IPlatformBackend @this) { }

  internal static bool IPlatformBackend_SynthesizesWindowMessages(IPlatformBackend @this) => false;

  internal static bool IPlatformBackend_SetIdleHandler(IPlatformBackend @this, Action? handler)
      => false;

  internal static DialogResult IPlatformBackend_ShowMessageBox(IPlatformBackend @this, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon,
      MessageBoxDefaultButton defaultButton, MessageBoxOptions options, IWindowPeer? owner)
      => @this.ShowMessageBox(text, caption, buttons, icon, owner);

  internal static IReadOnlyList<ScreenInfo>? IPlatformBackend_GetScreens(IPlatformBackend @this)
      => null;

  internal static int? IPlatformBackend_GetSystemMetric(IPlatformBackend @this, SystemMetric metric)
      => null;

  internal static int? IPlatformBackend_GetSystemMetricForDpi(IPlatformBackend @this, SystemMetric metric, int dpi)
      => null;

  internal static InputLanguage? IPlatformBackend_GetInputLanguage(IPlatformBackend @this, bool systemDefault)
      => null;

  internal static IReadOnlyList<InputLanguage>? IPlatformBackend_GetInputLanguages(IPlatformBackend @this)
      => null;

  internal static void IPlatformBackend_SetInputLanguage(IPlatformBackend @this, InputLanguage language) { }

  internal static Keys IPlatformBackend_GetModifierKeys(IPlatformBackend @this)
      => Keys.None;

  internal static bool IPlatformBackend_IsKeyLocked(IPlatformBackend @this, Keys key)
      => false;

  internal static MouseButtons IPlatformBackend_GetMouseButtons(IPlatformBackend @this)
      => MouseButtons.None;

  internal static void IPlatformBackend_ClearClipboard(IPlatformBackend @this) { }

  internal static bool IPlatformBackend_SetClipboardImage(IPlatformBackend @this, IImage image)
      => false;

  internal static IImage? IPlatformBackend_GetClipboardImage(IPlatformBackend @this)
      => null;

  internal static int IPlatformBackend_RegisterClipboardFormat(IPlatformBackend @this, string format)
      => 0;

  internal static string? IPlatformBackend_GetClipboardFormatName(IPlatformBackend @this, int id)
      => null;

  internal static bool? IPlatformBackend_SetClipboardContent(IPlatformBackend @this, ClipboardContent content)
      => null;

  internal static byte[]? IPlatformBackend_GetClipboardFormat(IPlatformBackend @this, string format)
      => null;

  internal static string[]? IPlatformBackend_GetClipboardFiles(IPlatformBackend @this)
      => null;

  internal static bool IPlatformBackend_SendKeys(IPlatformBackend @this, ReadOnlySpan<KeyStroke> strokes)
      => false;

  internal static PaperSize? IPrintSystem_DefaultPaperSize(IPrintSystem @this) => null;

  internal static PrinterCapabilities? IPrintSystem_GetCapabilities(IPrintSystem @this, string printerName)
      => null;

  internal static void IControlPeer_NotifyLiveRegion(IControlPeer @this, string text, AutomationLiveSetting setting) { }

  internal static bool IControlPeer_NotifyAutomation(IControlPeer @this, AccessibleObject element, AutomationNotificationKind kind, AutomationNotificationProcessing processing, string text) {
    @this.NotifyLiveRegion(text, processing is AutomationNotificationProcessing.ImportantAll or AutomationNotificationProcessing.ImportantMostRecent
        ? AutomationLiveSetting.Assertive
        : AutomationLiveSetting.Polite);
    return true;
  }

  internal static void IContainerPeer_BringChildToFront(IContainerPeer @this, IControlPeer child) { }

  internal static void IWindowPeer_ShowWithoutActivation(IWindowPeer @this)
      => @this.Show();

  internal static void IWindowPeer_Activate(IWindowPeer @this) { }

  internal static void IWindowPeer_SetBackgroundImage(IWindowPeer @this, IImage? image, ImageLayout layout) { }

  internal static void IWindowPeer_SetBackgroundImageArea(IWindowPeer @this, Rectangle area) { }

  internal static void IWindowPeer_SetControlBox(IWindowPeer @this, bool visible) { }

  internal static void IWindowPeer_SetHelpButton(IWindowPeer @this, bool visible) { }

  internal static void IWindowPeer_SetShowIcon(IWindowPeer @this, bool visible) { }

  internal static void IWindowPeer_SetShowInTaskbar(IWindowPeer @this, bool visible) { }

  internal static void IWindowPeer_SetSizeGrip(IWindowPeer @this, bool visible) { }

  internal static void IWindowPeer_SetTransparencyKey(IWindowPeer @this, Color key) { }

  internal static void IWindowPeer_SetScreenCaptureMode(IWindowPeer @this, ScreenCaptureMode mode) { }

  internal static void IWindowPeer_SetMaximizedBounds(IWindowPeer @this, Rectangle bounds) { }

  internal static void IWindowPeer_SetChromeColors(IWindowPeer @this, Color border, Color captionBack, Color captionText) { }

  internal static void IWindowPeer_SetCornerPreference(IWindowPeer @this, FormCornerPreference preference) { }

  internal static void IWindowPeer_InvokeWhenPainted(IWindowPeer @this, Action action)
      => action();

  internal static UICues IWindowPeer_UICues(IWindowPeer @this) => UICues.Shown;

  internal static void ILabelPeer_SetAutoEllipsis(ILabelPeer @this, bool autoEllipsis) { }

  internal static void ITextBoxPeer_SetTextAlign(ITextBoxPeer @this, ContentAlignment alignment) { }

  internal static void ITextBoxPeer_SetWordWrap(ITextBoxPeer @this, bool wordWrap) { }

  internal static void ITextBoxPeer_SetScrollBars(ITextBoxPeer @this, ScrollBars scrollBars, bool forced) { }

  internal static void ITextBoxPeer_SetHideSelection(ITextBoxPeer @this, bool hideSelection) { }

  internal static void ITextBoxPeer_SetShortcutsEnabled(ITextBoxPeer @this, bool enabled) { }

  internal static bool ITextBoxPeer_ReplaceSelection(ITextBoxPeer @this, string text)
      => false;

  internal static bool ITextBoxPeer_HasUndo(ITextBoxPeer @this) => false;

  internal static bool ITextBoxPeer_CanUndo(ITextBoxPeer @this) => false;

  internal static void ITextBoxPeer_Undo(ITextBoxPeer @this) { }

  internal static void ITextBoxPeer_ClearUndo(ITextBoxPeer @this) { }

  internal static void ITextBoxPeer_ScrollToCaret(ITextBoxPeer @this) { }

  internal static int ITextBoxPeer_GetLineFromCharIndex(ITextBoxPeer @this, int index)
      => Text.TextLines.LineOf(@this.GetText(), index);

  internal static int ITextBoxPeer_GetFirstCharIndexFromLine(ITextBoxPeer @this, int line)
      => Text.TextLines.FirstCharOf(@this.GetText(), line);

  internal static System.Drawing.Point? ITextBoxPeer_GetPositionFromCharIndex(ITextBoxPeer @this, int index)
      => null;

  internal static int ITextBoxPeer_GetCharIndexFromPosition(ITextBoxPeer @this, System.Drawing.Point point)
      => -1;

  internal static void ITextBoxPeer_DiscardTypedCharacter(ITextBoxPeer @this) { }

  internal static string IRichTextBoxPeer_GetSelectedRtf(IRichTextBoxPeer @this) {
    var (start, length) = @this.GetSelection();
    return Text.RtfSerializer.Slice(@this.GetRtf(), start, length);
  }

  internal static void IRichTextBoxPeer_SetSelectedRtf(IRichTextBoxPeer @this, string rtf) {
    var (start, length) = @this.GetSelection();
    @this.SetRtf(Text.RtfSerializer.Splice(@this.GetRtf(), start, length, rtf, out var inserted));
    @this.SetSelection(start + inserted, 0);
  }

  internal static (int Indent, int Hanging, int Right) IRichTextBoxPeer_GetSelectionIndents(IRichTextBoxPeer @this)
      => Text.RtfSerializer.IndentsAt(@this.GetRtf(), @this.GetSelection().Start);

  internal static void IRichTextBoxPeer_SetSelectionIndents(IRichTextBoxPeer @this, int? indent, int? hanging, int? right) {
    var (start, length) = @this.GetSelection();
    @this.SetRtf(Text.RtfSerializer.WithIndents(@this.GetRtf(), start, length, indent, hanging, right));
    @this.SetSelection(start, length);
  }

  internal static int[] IRichTextBoxPeer_GetSelectionTabs(IRichTextBoxPeer @this)
      => Text.RtfSerializer.TabsAt(@this.GetRtf(), @this.GetSelection().Start);

  internal static void IRichTextBoxPeer_SetSelectionTabs(IRichTextBoxPeer @this, int[] tabs) {
    var (start, length) = @this.GetSelection();
    @this.SetRtf(Text.RtfSerializer.WithTabs(@this.GetRtf(), start, length, tabs));
    @this.SetSelection(start, length);
  }

  internal static Text.RichCharFormat IRichTextBoxPeer_GetSelectionCharFormat(IRichTextBoxPeer @this) {
    var (start, length) = @this.GetSelection();
    return Text.RtfSerializer.CharFormatOf(@this.GetRtf(), start, length);
  }

  internal static void IRichTextBoxPeer_SetSelectionFont(IRichTextBoxPeer @this, string family, float sizeInPoints, FontStyle style)
      => IRichTextBoxPeer_FormatSelection(@this, run => new(run.Text, style, run.Color, sizeInPoints, family, run.BackColor, run.Offset));

  internal static void IRichTextBoxPeer_SetSelectionBackColor(IRichTextBoxPeer @this, Color color)
      => IRichTextBoxPeer_FormatSelection(@this, run => new(run.Text, run.Style, run.Color, run.FontSize, run.FontFamily, color, run.Offset));

  internal static void IRichTextBoxPeer_SetSelectionCharOffset(IRichTextBoxPeer @this, int pixels)
      => IRichTextBoxPeer_FormatSelection(@this, run => new(run.Text, run.Style, run.Color, run.FontSize, run.FontFamily, run.BackColor, pixels));

  private static void IRichTextBoxPeer_FormatSelection(IRichTextBoxPeer @this, Func<Text.RichTextRun, Text.RichTextRun> format) {
    var (start, length) = @this.GetSelection();
    if (length == 0)
      return;

    @this.SetRtf(Text.RtfSerializer.WithCharFormat(@this.GetRtf(), start, length, format));
    @this.SetSelection(start, length);
  }

  internal static void IRichTextBoxPeer_SetAutoWordSelection(IRichTextBoxPeer @this, bool enabled) { }

  internal static void IRichTextBoxPeer_SetBulletIndent(IRichTextBoxPeer @this, int pixels) { }

  internal static void IRichTextBoxPeer_SetLanguageOptions(IRichTextBoxPeer @this, int options) { }

  internal static int? IRichTextBoxPeer_GetLanguageOptions(IRichTextBoxPeer @this)
      => null;

  internal static bool IRichTextBoxPeer_CanRedo(IRichTextBoxPeer @this) => false;

  internal static void IRichTextBoxPeer_Redo(IRichTextBoxPeer @this) { }

  internal static int IRichTextBoxPeer_UndoActionId(IRichTextBoxPeer @this) => 0;

  internal static int IRichTextBoxPeer_RedoActionId(IRichTextBoxPeer @this) => 0;

  internal static void IRichTextBoxPeer_SetEnableAutoDragDrop(IRichTextBoxPeer @this, bool enabled) { }

  internal static void IRichTextBoxPeer_SetRightMargin(IRichTextBoxPeer @this, int pixels) { }

  internal static void IRichTextBoxPeer_SetShowSelectionMargin(IRichTextBoxPeer @this, bool show) { }

  internal static void IRichTextBoxPeer_SetSelectionProtected(IRichTextBoxPeer @this, bool protect) { }

  internal static void INotifyIconPeer_ShowBalloonTip(INotifyIconPeer @this, string title, string text, ToolTipIcon icon, int timeout) { }

  internal static void IGroupBoxPeer_SetFrameTop(IGroupBoxPeer @this, int pixels) { }

  internal static bool IGroupBoxPeer_DrawsFrame(IGroupBoxPeer @this) => true;

  internal static void IListBoxPeer_SetTopIndex(IListBoxPeer @this, int index)
      => @this.ScrollIntoView(index);

  internal static void IWebViewPeer_EnableMessages(IWebViewPeer @this) { }

  internal static void IWebViewPeer_Navigate(IWebViewPeer @this, string url, byte[]? postData, string? headers)
      => @this.Navigate(url);

  internal static void IWebViewPeer_Stop(IWebViewPeer @this) { }

  internal static void IWebViewPeer_SetDocumentScript(IWebViewPeer @this, string? script) { }

  internal static BindableMember? IBindableItem_FindBindableMember(IBindableItem @this, string memberName)
      => @this.FindMember(memberName) is { } get ? BindableMember.ReadOnly(memberName, get) : null;

  internal static IReadOnlyList<BindableMember> IBindableItem_GetBindableMembers(IBindableItem @this)
      => [];

  internal static void IToolStrip_OnItemAdded(IToolStrip @this, ToolStripItem item) { }

  internal static void IToolStrip_OnItemRemoved(IToolStrip @this, ToolStripItem item) { }

  internal static ToolStripItem IToolStrip_CreateDefaultItem(IToolStrip @this, string? text, Drawing.IImage? image, EventHandler? onClick)
      => ToolStripItemFactory.CreateButtonItem(text, image, onClick);

  internal static object? IDataObject_GetData(IDataObject @this, string format, bool autoConvert)
      => @this.GetData(format);

  internal static object? IDataObject_GetData(IDataObject @this, Type format)
      => format is null ? null : @this.GetData(format.FullName!);

  internal static bool IDataObject_GetDataPresent(IDataObject @this, string format, bool autoConvert)
      => @this.GetDataPresent(format);

  internal static bool IDataObject_GetDataPresent(IDataObject @this, Type format)
      => format is not null && @this.GetDataPresent(format.FullName!);

  internal static string[] IDataObject_GetFormats(IDataObject @this, bool autoConvert)
      => @this.GetFormats();

  internal static void IDataObject_SetData(IDataObject @this, object data)
      => @this.SetData(data.GetType().FullName!, data);

  internal static void IDataObject_SetData(IDataObject @this, string format, bool autoConvert, object data)
      => @this.SetData(format, data);

  internal static void IDataObject_SetData(IDataObject @this, Type format, object data)
      => @this.SetData(format.FullName!, data);

  internal static void IGraphics_DrawImageMirrored(IGraphics @this, IImage image, Rectangle bounds, ImageScaling scaling)
      => @this.DrawImage(image, bounds, scaling);

  internal static void IGraphics_PushClip(IGraphics @this, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => @this.PushClip(Clips.Bounds(points));

  internal static void IGraphics_DrawTextRotated(IGraphics @this, string text, Font font, Color color, Rectangle bounds, bool clockwise)
      => @this.DrawText(text, font, color, bounds, ContentAlignment.MiddleCenter);

  internal static void IGraphics_DrawText(IGraphics @this, string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, Matrix3x2 transform) {
    if (Transforms.IsTranslation(transform)) {
      @this.DrawText(text, font, color, Transforms.Offset(bounds, transform), alignment, trimming);
      return;
    }

    @this.DrawText(text, font, color, Transforms.Bounds(bounds, transform), alignment, trimming);
  }

  internal static void IGraphics_DrawImage(IGraphics @this, IImage image, Rectangle bounds, ImageScaling scaling, Matrix3x2 transform)
      => Transforms.DrawImage(@this, image, bounds, scaling, transform);

  internal static void IGraphics_FillPath(IGraphics @this, Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => Strokes.FillPath(@this, color, points, figureLengths, fillMode);

  internal static void IGraphics_FillPath(IGraphics @this, in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => Patterns.FillPath(@this, pattern, points, figureLengths, fillMode);

  internal static bool IImage_TryCopyPixels(IImage @this, Span<int> argb) {
    if (@this is not IBitmapSurface surface || argb.Length < @this.Width * @this.Height)
      return false;

    surface.CopyPixels(argb);
    return true;
  }

  internal static Color ITheme_WindowFrame(ITheme @this) => @this.IsHighContrast
      ? @this.ControlText
      : Color.FromArgb(0xFF, (@this.Border.R + @this.ControlText.R) / 2, (@this.Border.G + @this.ControlText.G) / 2, (@this.Border.B + @this.ControlText.B) / 2);

  internal static void ITextEditorHost_OnEditorLostFocus(ITextEditorHost @this, EventArgs e) { }

  internal static bool IPopupPeer_DropShadow(IPopupPeer @this) => false;

  internal static bool IPopupPeer_HostsControls(IPopupPeer @this) => false;
}
#endif
