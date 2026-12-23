using System.Buffers.Binary;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#353: the Win32 print structures' layouts and the DEVMODE writes, which run on any platform.</summary>
[TestFixture]
internal sealed unsafe class Win32PrintingTests {
  [Test]
  public void Given_The64BitHeaders_Then_TheDialogAndJobStructuresHaveTheirSizes() {
    if (!Environment.Is64BitProcess)
      Assert.Ignore("The sizes are those of a 64-bit build.");

    Assert.Multiple(() => {
      Assert.That(sizeof(NativeMethods.PRINTDLGW), Is.EqualTo(120));
      Assert.That(sizeof(NativeMethods.PRINTDLGEXW), Is.EqualTo(136));
      Assert.That(sizeof(NativeMethods.PAGESETUPDLGW), Is.EqualTo(128));
      Assert.That(sizeof(NativeMethods.DOCINFOW), Is.EqualTo(40));
    });
  }

  [Test]
  public void Given_AStandardPaper_When_Written_Then_ItGoesByItsNumber() {
    var devMode = new byte[220];

    var fields = Win32PrintSystem.WritePage(devMode, NativeMethods.DM_PAPERWIDTH, landscape: true, rawKind: 9, width: 827, height: 1169);

    Assert.Multiple(() => {
      Assert.That(BinaryPrimitives.ReadInt16LittleEndian(devMode.AsSpan(NativeMethods.DM_OFFSET_ORIENTATION)), Is.EqualTo(NativeMethods.DMORIENT_LANDSCAPE));
      Assert.That(BinaryPrimitives.ReadInt16LittleEndian(devMode.AsSpan(NativeMethods.DM_OFFSET_PAPERSIZE)), Is.EqualTo(9));
      Assert.That(fields, Is.EqualTo(NativeMethods.DM_ORIENTATION | NativeMethods.DM_PAPERSIZE));
    });
  }

  [Test]
  public void Given_ACustomPaper_When_Written_Then_ItGoesByItsSizeInTenthsOfAMillimetre() {
    var devMode = new byte[220];

    var fields = Win32PrintSystem.WritePage(devMode, 0, landscape: false, rawKind: 0, width: 400, height: 600);

    Assert.Multiple(() => {
      Assert.That(BinaryPrimitives.ReadInt16LittleEndian(devMode.AsSpan(NativeMethods.DM_OFFSET_PAPERWIDTH)), Is.EqualTo(1016));
      Assert.That(BinaryPrimitives.ReadInt16LittleEndian(devMode.AsSpan(NativeMethods.DM_OFFSET_PAPERLENGTH)), Is.EqualTo(1524));
      Assert.That(fields, Is.EqualTo(NativeMethods.DM_ORIENTATION | NativeMethods.DM_PAPERWIDTH | NativeMethods.DM_PAPERLENGTH));
    });
  }
}
