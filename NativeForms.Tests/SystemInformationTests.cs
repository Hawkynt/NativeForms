using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="SystemInformation.ClientAreaAnimation"/>: whether the user lets applications animate
/// their content — the reduced-motion preference — so a control can skip a fade or a slide.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class SystemInformationTests {
  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  [TestCase(true)]
  [TestCase(false)]
  public void It_reports_the_platform_setting(bool enabled) {
    BackendRegistry.Register(new HeadlessBackend { ClientAreaAnimation = enabled });

    Assert.That(SystemInformation.ClientAreaAnimation, Is.EqualTo(enabled));
  }

  [Test]
  public void A_backend_that_cannot_tell_allows_animation() {
    BackendRegistry.Register(new HeadlessBackend { ClientAreaAnimation = null });

    Assert.That(SystemInformation.ClientAreaAnimation, Is.True);
  }

  [Test]
  public void Without_any_backend_animation_is_allowed_rather_than_throwing()
      => Assert.That(SystemInformation.ClientAreaAnimation, Is.True);

  [Test]
  public void Win32_reads_the_real_setting_without_failing() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Queries SystemParametersInfo.");

    IPlatformBackend backend = new Hawkynt.NativeForms.Backends.Windows.Win32Backend();

    Assert.That(backend.ClientAreaAnimation, Is.Not.Null);
  }
}
