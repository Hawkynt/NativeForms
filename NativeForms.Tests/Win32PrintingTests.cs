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

  [Test]
  public void Given_ABinAndDotsPerInch_When_Written_Then_TheyGoIntoTheirDevmodeFields() {
    var devMode = new byte[220];

    var fields = Win32PrintSystem.WriteSourceAndResolution(devMode, NativeMethods.DM_ORIENTATION, sourceRawKind: 260, resolutionX: 600, resolutionY: 300);

    Assert.Multiple(() => {
      Assert.That(BinaryPrimitives.ReadInt16LittleEndian(devMode.AsSpan(NativeMethods.DM_OFFSET_DEFAULTSOURCE)), Is.EqualTo(260));
      Assert.That(BinaryPrimitives.ReadInt16LittleEndian(devMode.AsSpan(NativeMethods.DM_OFFSET_PRINTQUALITY)), Is.EqualTo(600));
      Assert.That(BinaryPrimitives.ReadInt16LittleEndian(devMode.AsSpan(NativeMethods.DM_OFFSET_YRESOLUTION)), Is.EqualTo(300));
      Assert.That(fields, Is.EqualTo(NativeMethods.DM_ORIENTATION | NativeMethods.DM_DEFAULTSOURCE | NativeMethods.DM_PRINTQUALITY | NativeMethods.DM_YRESOLUTION));
    });
  }

  [Test]
  public void Given_AQualityLevelAndNoBin_When_Written_Then_OnlyThePrintQualityIsSet() {
    var devMode = new byte[220];

    var fields = Win32PrintSystem.WriteSourceAndResolution(devMode, NativeMethods.DM_YRESOLUTION, sourceRawKind: 0, resolutionX: -1, resolutionY: 0);

    Assert.Multiple(() => {
      Assert.That(BinaryPrimitives.ReadInt16LittleEndian(devMode.AsSpan(NativeMethods.DM_OFFSET_PRINTQUALITY)), Is.EqualTo(-1), "DMRES_DRAFT");
      Assert.That(fields, Is.EqualTo(NativeMethods.DM_PRINTQUALITY), "the driver's bin stays, and a quality level has no vertical resolution");
    });
  }
}
