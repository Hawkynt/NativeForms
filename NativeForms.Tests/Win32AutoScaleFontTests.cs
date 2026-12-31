using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Windows;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #604: <see cref="AutoScaleMode.Font"/> measures through GDI what Windows Forms measures — the
/// fonts every designer file names come out at the dimensions Windows Forms writes for them, so a form
/// designed in that font does not scale and one designed in another scales by Windows Forms' factor.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32AutoScaleFontTests {
  private Win32Backend? _backend;

  [SetUp]
  public void SetUp() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Measures with GDI.");

    _backend = new Win32Backend();
    if (_backend.GetDpiScale() != 1.0)
      Assert.Ignore("The designer dimensions below are the ones Windows Forms writes at 96 dpi.");

    BackendRegistry.Clear();
    BackendRegistry.Register(_backend);
  }

  [TearDown]
  public void TearDown() => BackendRegistry.Clear();

  [TestCase("Segoe UI", 9f, 7f, 15f)]
  [TestCase("Microsoft Sans Serif", 8.25f, 6f, 13f)]
  public void The_current_dimensions_of_a_designer_font_are_the_ones_Windows_Forms_writes(string family, float points, float width, float height) {
    var form = new Form { AutoScaleMode = AutoScaleMode.Font, Font = new Font(family, points) };

    Assert.That(form.CurrentAutoScaleDimensions, Is.EqualTo(new SizeF(width, height)));
  }

  [Test]
  public void Given_a_form_designed_at_6x13_under_Segoe_UI_9_then_its_client_area_is_the_one_Windows_Forms_gives() {
    // The corpus' EditingControlHosting form: 628 x 441 designed, 733 x 509 in Windows Forms.
    var form = new Form {
      AutoScaleDimensions = new SizeF(6f, 13f), AutoScaleMode = AutoScaleMode.Font,
      Font = new Font("Segoe UI", 9f), ClientSize = new(628, 441),
    };

    form.PerformAutoScale();

    Assert.That(form.ClientSize, Is.EqualTo(new Size(733, 509)));
  }
}
