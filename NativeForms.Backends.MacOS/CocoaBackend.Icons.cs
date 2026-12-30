using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.MacOS;

public sealed partial class CocoaBackend {
  /// <inheritdoc/>
  /// <remarks>
  /// The application's icon for <see cref="SystemIcon.Application"/>, the computer image for <see cref="SystemIcon.WinLogo"/>,
  /// otherwise the alert icons of <c>-[NSWorkspace iconForFileType:]</c> by their HFS type codes (<c>'stop'</c>,
  /// <c>'caut'</c>, <c>'note'</c>, <c>'lock'</c> from IconsCore.h). Current macOS draws <c>'ques'</c> empty, so the
  /// question icon is the <c>questionmark.circle.fill</c> symbol (macOS 11 and later). An icon that comes out without
  /// a visible pixel is null, so that <see cref="SystemIcons"/> draws its own.
  /// </remarks>
  public IImage? GetSystemIcon(SystemIcon icon, int size) {
    var image = icon switch {
      SystemIcon.Application => CocoaRuntime.SendPointer(CocoaRuntime.SendToClass("NSApplication", "sharedApplication"), CocoaRuntime.sel_registerName("applicationIconImage")),
      SystemIcon.WinLogo => Named("NSComputer"),
      SystemIcon.Error => ForFileType("'stop'"),
      SystemIcon.Warning => ForFileType("'caut'"),
      SystemIcon.Information => ForFileType("'note'"),
      SystemIcon.Question => Symbol("questionmark.circle.fill") is var symbol and not 0 ? symbol : ForFileType("'ques'"),
      SystemIcon.Shield => ForFileType("'lock'"),
      _ => 0,
    };
    return Visible(NSImagePixels(image, size));

    static nint Symbol(string name) {
      var images = CocoaRuntime.objc_getClass("NSImage");
      var selector = CocoaRuntime.sel_registerName("imageWithSystemSymbolName:accessibilityDescription:");
      if (images == 0 || !CocoaRuntime.SendBool(images, CocoaRuntime.sel_registerName("respondsToSelector:"), selector))
        return 0;
      var text = CocoaRuntime.NSString(name);
      try {
        return text == 0 ? 0 : CocoaRuntime.SendPointer(images, selector, text, 0);
      } finally {
        if (text != 0)
          CocoaNative.CFRelease(text);
      }
    }

    static IImage? Visible(IImage? image) {
      if (image is null)
        return null;
      var pixels = new int[image.Width * image.Height];
      if (image.TryCopyPixels(pixels) && Array.Exists(pixels, static p => (p >>> 24) != 0))
        return image;
      image.Dispose();
      return null;
    }

    static nint Named(string name) {
      var text = CocoaRuntime.NSString(name);
      try {
        return text == 0 ? 0 : CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSImage"), CocoaRuntime.sel_registerName("imageNamed:"), text);
      } finally {
        if (text != 0)
          CocoaNative.CFRelease(text);
      }
    }
  }

  /// <inheritdoc/>
  /// <remarks><c>-[NSWorkspace iconForFile:]</c>.</remarks>
  public IImage? GetFileIcon(string path, int size) {
    var text = CocoaRuntime.NSString(path);
    try {
      var workspace = CocoaRuntime.SendToClass("NSWorkspace", "sharedWorkspace");
      var image = text == 0 || workspace == 0 ? 0 : CocoaRuntime.SendPointer(workspace, CocoaRuntime.sel_registerName("iconForFile:"), text);
      return NSImagePixels(image, size);
    } finally {
      if (text != 0)
        CocoaNative.CFRelease(text);
    }
  }

  /// <summary>The workspace's icon for a file type (an extension, a UTI or an HFS code such as <c>'stop'</c>).</summary>
  internal static nint ForFileType(string type) {
    var text = CocoaRuntime.NSString(type);
    try {
      var workspace = CocoaRuntime.SendToClass("NSWorkspace", "sharedWorkspace");
      return text == 0 || workspace == 0 ? 0 : CocoaRuntime.SendPointer(workspace, CocoaRuntime.sel_registerName("iconForFileType:"), text);
    } finally {
      if (text != 0)
        CocoaNative.CFRelease(text);
    }
  }

  /// <summary>An <c>NSImage</c> at <paramref name="size"/> pixels square, through <c>CGImageForProposedRect:context:hints:</c>.</summary>
  internal static unsafe IImage? NSImagePixels(nint image, int size) {
    if (image == 0)
      return null;
    var rect = new CocoaRuntime.CGRect(0, 0, size, size);
    var picture = CocoaRuntime.SendPointer(image, CocoaRuntime.sel_registerName("CGImageForProposedRect:context:hints:"), (nint)(&rect), 0, 0);
    return FromCGImage(picture, size, size);
  }
}
