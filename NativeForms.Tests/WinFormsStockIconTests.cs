using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #768: GDI+'s <c>SystemIcons.GetStockIcon</c>: the stock icons with a <see cref="SystemIcons"/> counterpart give the
/// platform's own icon at the size asked for, the rest the application icon; each call a new image.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsStockIconTests {
  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private static HeadlessBackend Registered() {
    var backend = new HeadlessBackend();
    backend.SystemIconFactory = (_, size) => backend.CreateImage(size, size, new int[size * size]);
    BackendRegistry.Register(backend);
    return backend;
  }

  [TestCase(StockIconId.Shield, SystemIcon.Shield)]
  [TestCase(StockIconId.Warning, SystemIcon.Warning)]
  [TestCase(StockIconId.Info, SystemIcon.Information)]
  [TestCase(StockIconId.Error, SystemIcon.Error)]
  [TestCase(StockIconId.Help, SystemIcon.Question)]
  [TestCase(StockIconId.Application, SystemIcon.Application)]
  [TestCase(StockIconId.DesktopPC, SystemIcon.WinLogo)]
  [TestCase(StockIconId.MobilePC, SystemIcon.WinLogo)]
  [TestCase(StockIconId.Folder, SystemIcon.Application)]
  [TestCase(StockIconId.ZipFile, SystemIcon.Application)]
  public void Given_AStockIcon_When_GetStockIcon_Then_ThePlatformIconItStandsForIsLoadedAtTheSystemSize(StockIconId id, SystemIcon expected) {
    var backend = Registered();

    using var image = SystemIcons.GetStockIcon(id);

    Assert.That(backend.SystemIconRequests, Is.EqualTo(new[] { (expected, SystemIcons.Size) }));
  }

  [Test]
  public void Given_SmallIconOrASize_When_GetStockIcon_Then_TheIconHasThatSize() {
    var backend = Registered();

    var small = SystemIcons.GetStockIcon(StockIconId.Shield, StockIconOptions.SmallIcon | StockIconOptions.LinkOverlay);
    var large = SystemIcons.GetStockIcon(StockIconId.Shield, 48);

    Assert.Multiple(() => {
      Assert.That((small.Width, small.Height), Is.EqualTo((16, 16)));
      Assert.That((large.Width, large.Height), Is.EqualTo((48, 48)));
      Assert.That(backend.SystemIconRequests.Select(static r => r.Size), Is.EqualTo(new[] { 16, 48 }));
    });
  }

  [Test]
  public void Given_ABackendWithoutTheIcon_When_GetStockIcon_Then_ANewCopyOfTheGlyphAtTheSizeStandsIn() {
    var backend = new HeadlessBackend();
    BackendRegistry.Register(backend);

    var first = SystemIcons.GetStockIcon(StockIconId.Warning, StockIconOptions.SmallIcon);
    var second = SystemIcons.GetStockIcon(StockIconId.Warning);

    Assert.Multiple(() => {
      Assert.That((first.Width, second.Width), Is.EqualTo((16, SystemIcons.Size)));
      Assert.That(second, Is.Not.SameAs(SystemIcons.Get(SystemIcon.Warning, backend)), "the caller owns and disposes it");
    });
  }

  [TestCase(0)]
  [TestCase(-1)]
  public void Given_ASizeThatIsNotPositive_When_GetStockIcon_Then_ItThrows(int size) {
    Registered();

    Assert.That(() => SystemIcons.GetStockIcon(StockIconId.Shield, size), Throws.TypeOf<ArgumentOutOfRangeException>());
  }

  [Test]
  public void Given_TheEnumerations_Then_TheyCarryGdiPlusValues() => Assert.Multiple(() => {
    Assert.That(Enum.GetValues<StockIconId>(), Has.Length.EqualTo(93));
    Assert.That((int)StockIconId.Shield, Is.EqualTo(77));
    Assert.That((int)StockIconId.DesktopPC, Is.EqualTo(94));
    Assert.That((int)StockIconId.ClusteredDrive, Is.EqualTo(140));
    Assert.That((int)StockIconOptions.SmallIcon, Is.EqualTo(1));
    Assert.That((int)StockIconOptions.Selected, Is.EqualTo(0x10000));
  });
}
