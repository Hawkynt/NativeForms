using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Cursor.Position"/> reads the pointer's screen position outside any mouse event — the
/// input <see cref="Control.PointToClient"/> needs to answer "is the pointer over this part?" from a
/// paint or timer handler.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class CursorPositionTests {
  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  [TestCase(0, 0)]
  [TestCase(1234, 567)]
  [TestCase(-1920, -40)]
  public void Position_reports_the_backends_pointer(int x, int y) {
    BackendRegistry.Register(new HeadlessBackend { CursorPosition = new Point(x, y) });

    Assert.That(Cursor.Position, Is.EqualTo(new Point(x, y)));
  }

  [Test]
  public void A_backend_that_cannot_report_the_pointer_says_so() {
    BackendRegistry.Register(new HeadlessBackend { CursorPosition = null });

    Assert.Throws<NotSupportedException>(() => _ = Cursor.Position);
  }

  [Test]
  public void Without_any_backend_the_registry_explains_what_is_missing()
      => Assert.Throws<PlatformNotSupportedException>(() => _ = Cursor.Position);

  [Test]
  public void PointToClient_of_the_cursor_gives_the_pointer_in_a_control() {
    var backend = new HeadlessBackend();
    BackendRegistry.Register(backend);
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    var button = new Button { Bounds = new(10, 20, 80, 24) };
    form.Controls.Add(button);
    form.RealizeWindow(backend);
    backend.CursorPosition = button.PointToScreen(new Point(5, 6));

    Assert.That(button.PointToClient(Cursor.Position), Is.EqualTo(new Point(5, 6)));
  }

  [Test]
  public void The_Win32_backend_reads_the_real_pointer() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Reads the real Win32 pointer.");

    var position = new Hawkynt.NativeForms.Backends.Windows.Win32Backend().GetCursorPosition();

    Assert.That(position, Is.Not.Null);
  }
}
