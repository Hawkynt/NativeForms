using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.MacOS;

// The runtime API seams (#471): DoEvents and Idle on the toolkit's own event loop, the NSScreen monitors, the
// NSEvent keyboard and pointer state, the double-click interval, and the pasteboard's images. SendKeys posts real
// keystrokes (CocoaBackend.SendKeys.cs).
public sealed partial class CocoaBackend {
  private Action? _idle;

  /// <summary>Whether the loop has raised Idle since it last had something to do.</summary>
  private bool _idleRaised;

  /// <inheritdoc/>
  /// <remarks>Runs the work posted from other threads, then <see cref="PumpEvents"/>, then the timers that are due.</remarks>
  public void DoEvents() {
    using var turn = CocoaLifetime.Turn();
    while (_posted.TryDequeue(out var action))
      action();
    this.PumpEvents();
    this.RunDueTicks();
  }

  /// <inheritdoc/>
  /// <remarks>The loop in <see cref="Run"/> calls it when it finds nothing waiting, once until something happens again.</remarks>
  public bool SetIdleHandler(Action? handler) {
    _idle = handler;
    _idleRaised = false;
    return true;
  }

  /// <summary>Called by the loop: whether it found work (<paramref name="busy"/>) or is about to wait.</summary>
  private void LoopTurned(bool busy) {
    if (busy) {
      _idleRaised = false;
      return;
    }
    if (_idleRaised || _idle is not { } idle)
      return;
    _idleRaised = true;
    idle();
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <c>+[NSScreen screens]</c>, the menu-bar screen first: <c>frame</c> and <c>visibleFrame</c>, flipped from Cocoa's
  /// bottom-left origin against the menu-bar screen's height.
  /// </remarks>
  public IReadOnlyList<ScreenInfo>? GetScreens() {
    var array = CocoaRuntime.SendToClass("NSScreen", "screens");
    if (array == 0)
      return null;

    var count = (int)CocoaRuntime.SendInteger(array, CocoaRuntime.sel_registerName("count"));
    if (count <= 0)
      return null;

    var objectAt = CocoaRuntime.sel_registerName("objectAtIndex:");
    var frame = CocoaRuntime.sel_registerName("frame");
    var visible = CocoaRuntime.sel_registerName("visibleFrame");
    var primaryHeight = CocoaRuntime.SendRect(CocoaRuntime.SendIndex(array, objectAt, 0), frame).Height;
    var screens = new List<ScreenInfo>(count);
    for (var i = 0; i < count; ++i) {
      var screen = CocoaRuntime.SendIndex(array, objectAt, i);
      if (screen == 0)
        continue;
      screens.Add(new(Flip(CocoaRuntime.SendRect(screen, frame), primaryHeight), Flip(CocoaRuntime.SendRect(screen, visible), primaryHeight),
        i == 0, ScreenName(screen) ?? $"DISPLAY{i + 1}"));
    }

    return screens.Count > 0 ? screens : null;
  }

  private static Rectangle Flip(CocoaRuntime.CGRect r, double primaryHeight)
      => new((int)Math.Round(r.X), (int)Math.Round(primaryHeight - (r.Y + r.Height)), (int)Math.Round(r.Width), (int)Math.Round(r.Height));

  private static string? ScreenName(nint screen) {
    if (!CocoaRuntime.Responds(screen, "localizedName"))
      return null;
    var name = CocoaRuntime.SendPointer(screen, CocoaRuntime.sel_registerName("localizedName"));
    var utf8 = name == 0 ? 0 : CocoaRuntime.SendPointer(name, CocoaRuntime.sel_registerName("UTF8String"));
    return utf8 == 0 ? null : Marshal.PtrToStringUTF8(utf8);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <c>+[NSEvent doubleClickInterval]</c>, in seconds; the animation switches off while "Reduce motion" is on; the power
  /// line and the battery's remaining time from <c>IOPSGetTimeRemainingEstimate</c> (#769).
  /// </remarks>
  public int? GetSystemMetric(SystemMetric metric) {
    switch (metric) {
      case SystemMetric.ComboBoxAnimation or SystemMetric.MenuAnimation or SystemMetric.ToolTipAnimation
        or SystemMetric.MinimizeRestoreAnimation or SystemMetric.UIEffects:
        return this.ClientAreaAnimation is { } animate ? (animate ? 1 : 0) : null;
      case SystemMetric.PowerLineStatus or SystemMetric.BatteryLifeRemaining:
        // kIOPSTimeRemainingUnlimited (-2): on mains power; kIOPSTimeRemainingUnknown (-1): on battery, still estimating.
        var estimate = CocoaPowerNative.IOPSGetTimeRemainingEstimate();
        return metric == SystemMetric.PowerLineStatus ? (estimate <= -2 ? 1 : 0) : estimate >= 0 ? (int)estimate : -1;
      case not SystemMetric.DoubleClickTime:
        return null;
    }
    var nsEvent = CocoaRuntime.objc_getClass("NSEvent");
    return nsEvent == 0 ? null : (int)Math.Round(CocoaRuntime.SendDouble(nsEvent, CocoaRuntime.sel_registerName("doubleClickInterval")) * 1000);
  }

  /// <inheritdoc/>
  /// <remarks>Caps Lock is <c>NSEventModifierFlagCapsLock</c> of <c>+[NSEvent modifierFlags]</c>; a Mac keyboard has
  /// no Num Lock, Scroll Lock or Insert toggle, so those are always off.</remarks>
  public bool IsKeyLocked(Keys key) {
    if (key != Keys.CapsLock)
      return false;

    var nsEvent = CocoaRuntime.objc_getClass("NSEvent");
    return nsEvent != 0 && ((long)CocoaRuntime.SendInteger(nsEvent, CocoaRuntime.sel_registerName("modifierFlags")) & (1L << 16)) != 0;
  }

  /// <inheritdoc/>
  /// <remarks><c>+[NSEvent modifierFlags]</c>; Command counts as nothing, as WinForms has no key for it.</remarks>
  public Keys GetModifierKeys() {
    var nsEvent = CocoaRuntime.objc_getClass("NSEvent");
    if (nsEvent == 0)
      return Keys.None;
    var flags = (long)CocoaRuntime.SendInteger(nsEvent, CocoaRuntime.sel_registerName("modifierFlags"));
    return ((flags & (1L << 17)) != 0 ? Keys.Shift : Keys.None) | ((flags & (1L << 18)) != 0 ? Keys.Control : Keys.None)
           | ((flags & (1L << 19)) != 0 ? Keys.Alt : Keys.None);
  }

  /// <inheritdoc/>
  /// <remarks><c>+[NSEvent pressedMouseButtons]</c>: bit 0 the left button, 1 the right, 2 the middle, 3 and 4 the side buttons.</remarks>
  public MouseButtons GetMouseButtons() => PressedButtons();

  /// <summary>The buttons <c>+[NSEvent pressedMouseButtons]</c> reports down.</summary>
  internal static MouseButtons PressedButtons() {
    var nsEvent = CocoaRuntime.objc_getClass("NSEvent");
    if (nsEvent == 0)
      return MouseButtons.None;
    var pressed = (long)CocoaRuntime.SendInteger(nsEvent, CocoaRuntime.sel_registerName("pressedMouseButtons"));
    return ((pressed & 1) != 0 ? MouseButtons.Left : MouseButtons.None) | ((pressed & 2) != 0 ? MouseButtons.Right : MouseButtons.None)
           | ((pressed & 4) != 0 ? MouseButtons.Middle : MouseButtons.None) | ((pressed & 8) != 0 ? MouseButtons.XButton1 : MouseButtons.None)
           | ((pressed & 16) != 0 ? MouseButtons.XButton2 : MouseButtons.None);
  }

  /// <inheritdoc/>
  /// <remarks><c>-[NSPasteboard clearContents]</c> on the general pasteboard.</remarks>
  public void ClearClipboard() {
    var board = CocoaRuntime.SendToClass("NSPasteboard", "generalPasteboard");
    if (board != 0)
      CocoaRuntime.SendPointer(board, CocoaRuntime.sel_registerName("clearContents"));
  }

  /// <inheritdoc/>
  /// <remarks>The pixels as an <c>NSBitmapImageRep</c>'s <c>TIFFRepresentation</c>, under <c>public.tiff</c>.</remarks>
  public bool SetClipboardImage(IImage image) {
    if (image is not CocoaImage source)
      return false;

    var board = CocoaRuntime.SendToClass("NSPasteboard", "generalPasteboard");
    if (board == 0)
      return false;
    CocoaRuntime.SendPointer(board, CocoaRuntime.sel_registerName("clearContents"));
    return PutImage(board, source);
  }

  /// <summary>Writes <paramref name="source"/> to <paramref name="board"/> as TIFF next to what it holds; whether it did.</summary>
  internal static bool PutImage(nint board, CocoaImage source) {
    var picture = CocoaImage.CreateCGImage(source.Width, source.Height, source.Pixels);
    if (picture == 0)
      return false;

    var allocated = CocoaRuntime.Allocate("NSBitmapImageRep");
    var representation = allocated == 0 ? 0 : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("initWithCGImage:"), picture);
    CocoaNative.CGImageRelease(picture);
    if (representation == 0)
      return false;

    var type = CocoaRuntime.NSString("public.tiff");
    try {
      var data = CocoaRuntime.SendPointer(representation, CocoaRuntime.sel_registerName("TIFFRepresentation"));
      if (data == 0 || type == 0)
        return false;
      // A BOOL comes back in the low byte only.
      return (CocoaRuntime.SendPointer(board, CocoaRuntime.sel_registerName("setData:forType:"), data, type) & 0xFF) != 0;
    } finally {
      if (type != 0)
        CocoaNative.CFRelease(type);
      CocoaRuntime.SendVoid(representation, CocoaRuntime.sel_registerName("release"));
    }
  }

  /// <inheritdoc/>
  /// <remarks>Every part on the general pasteboard after one <c>clearContents</c> (see <see cref="CocoaClipboard"/>).</remarks>
  public bool? SetClipboardContent(ClipboardContent content) => CocoaClipboard.Set(content);

  /// <inheritdoc/>
  public byte[]? GetClipboardFormat(string format) => CocoaClipboard.Get(format);

  /// <inheritdoc/>
  public string[]? GetClipboardFiles() => CocoaClipboard.GetFiles();

  /// <inheritdoc/>
  /// <remarks>
  /// The pasteboard's TIFF or PNG through <c>+[NSBitmapImageRep imageRepWithData:]</c>, drawn into a bitmap
  /// context of the toolkit's own pixel format and read back with the alpha taken out again.
  /// </remarks>
  public unsafe IImage? GetClipboardImage() {
    var board = CocoaRuntime.SendToClass("NSPasteboard", "generalPasteboard");
    if (board == 0)
      return null;

    var data = PasteboardData(board, "public.tiff");
    if (data == 0)
      data = PasteboardData(board, "public.png");
    var repClass = data == 0 ? 0 : CocoaRuntime.objc_getClass("NSBitmapImageRep");
    var representation = repClass == 0 ? 0 : CocoaRuntime.SendPointer(repClass, CocoaRuntime.sel_registerName("imageRepWithData:"), data);
    var picture = representation == 0 ? 0 : CocoaRuntime.SendPointer(representation, CocoaRuntime.sel_registerName("CGImage"));
    if (picture == 0)
      return null;

    var width = (int)CocoaRuntime.SendInteger(representation, CocoaRuntime.sel_registerName("pixelsWide"));
    var height = (int)CocoaRuntime.SendInteger(representation, CocoaRuntime.sel_registerName("pixelsHigh"));
    return FromCGImage(picture, width, height);
  }

  /// <summary>
  /// <paramref name="picture"/> (a <c>CGImage</c>) drawn into a bitmap context of the toolkit's own pixel format at
  /// <paramref name="width"/> × <paramref name="height"/> and read back with the alpha taken out again.
  /// </summary>
  internal static unsafe CocoaImage? FromCGImage(nint picture, int width, int height) {
    if (picture == 0 || width <= 0 || height <= 0)
      return null;

    var space = CocoaNative.CGColorSpaceCreateDeviceRGB();
    if (space == 0)
      return null;

    // The format CocoaImage.CreateCGImage writes: premultiplied 0xAARRGGBB words.
    var context = CocoaNative.CGBitmapContextCreate(0, width, height, 8, width * 4, space, 2 | (2u << 12));
    CocoaNative.CGColorSpaceRelease(space);
    if (context == 0)
      return null;

    try {
      CocoaNative.CGContextDrawImage(context, new CocoaRuntime.CGRect(0, 0, width, height), picture);
      var rows = (byte*)CocoaNative.CGBitmapContextGetData(context);
      if (rows == null)
        return null;

      var stride = Math.Max((int)CocoaNative.CGBitmapContextGetBytesPerRow(context), width * 4);
      var argb = new int[width * height];
      for (var y = 0; y < height; ++y) {
        var row = (int*)(rows + ((nint)y * stride));
        for (var x = 0; x < width; ++x)
          argb[(y * width) + x] = Straight(row[x]);
      }

      return new CocoaImage(width, height, argb);
    } finally {
      CocoaNative.CGContextRelease(context);
    }
  }

  private static nint PasteboardData(nint board, string uti) {
    var type = CocoaRuntime.NSString(uti);
    if (type == 0)
      return 0;
    try {
      return CocoaRuntime.SendPointer(board, CocoaRuntime.sel_registerName("dataForType:"), type);
    } finally {
      CocoaNative.CFRelease(type);
    }
  }

  /// <summary>One premultiplied pixel with its colour divided by its alpha again.</summary>
  private static int Straight(int pixel) {
    var alpha = (pixel >> 24) & 0xFF;
    if (alpha is 0 or 0xFF)
      return alpha == 0 ? 0 : pixel;

    var red = Math.Min(255, ((pixel >> 16) & 0xFF) * 255 / alpha);
    var green = Math.Min(255, ((pixel >> 8) & 0xFF) * 255 / alpha);
    var blue = Math.Min(255, (pixel & 0xFF) * 255 / alpha);
    return (alpha << 24) | (red << 16) | (green << 8) | blue;
  }
}

/// <summary>IOKit's power source estimate.</summary>
internal static partial class CocoaPowerNative {
  [System.Runtime.InteropServices.LibraryImport("/System/Library/Frameworks/IOKit.framework/IOKit")]
  internal static partial double IOPSGetTimeRemainingEstimate();
}
