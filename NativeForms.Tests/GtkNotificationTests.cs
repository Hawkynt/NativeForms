using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#463: on GTK a balloon tip is a desktop notification; the <c>Notify</c> call it makes is built
/// from GLib alone, so it is checked without a session bus or a display.</summary>
[TestFixture]
internal sealed class GtkNotificationTests {
  [OneTimeSetUp]
  public void RequireGLib() {
    if (!OperatingSystem.IsLinux() || !NativeLibrary.TryLoad("libglib-2.0.so.0", out _))
      Assert.Ignore("Builds GVariants through GLib.");
  }

  [Test]
  public void Given_ABalloon_Then_TheNotifyArgumentsFollowTheFreedesktopSignature() {
    var arguments = NativeMethods.g_variant_ref_sink(GtkNotifyIconPeer.BuildNotify("Shop", 7, "dialog-warning", "Sync", "Disk \"C\" full", 3000));
    var printed = NativeMethods.g_variant_print(arguments, true);
    var text = Marshal.PtrToStringUTF8(printed);
    NativeMethods.g_free(printed);
    NativeMethods.g_variant_unref(arguments);

    Assert.That(text, Is.EqualTo("""('Shop', uint32 7, 'dialog-warning', 'Sync', 'Disk "C" full', ['default', ''], @a{sv} {}, 3000)"""));
  }

  [TestCase(ToolTipIcon.None, "")]
  [TestCase(ToolTipIcon.Info, "dialog-information")]
  [TestCase(ToolTipIcon.Warning, "dialog-warning")]
  [TestCase(ToolTipIcon.Error, "dialog-error")]
  public void Given_ABalloonIcon_Then_ItIsTheThemeIconOfThatName(ToolTipIcon icon, string name)
    => Assert.That(GtkNotifyIconPeer.IconName(icon), Is.EqualTo(name));

  [Test]
  public void Given_TheTray_Then_ShowingTheIconStillThrowsButHidingDoesNot() {
    using var peer = new GtkNotifyIconPeer();

    Assert.Multiple(() => {
      Assert.Throws<NotSupportedException>(() => peer.SetVisible(true));
      Assert.DoesNotThrow(() => peer.SetVisible(false));
    });
  }
}
