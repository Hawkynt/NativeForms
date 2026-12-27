using Hawkynt.NativeForms.WinForms;
using V = Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// WinForms' <c>Application.VisualStyleState</c> from the compatibility package (#769): where visual styles apply,
/// client and non-client areas by default; <c>VisualStyleRenderer.IsSupported</c> follows the client area as in
/// WinForms.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ApplicationVisualStyleStateTests {
  [TearDown]
  public void Restore() => Application.VisualStyleState = V.VisualStyleState.ClientAndNonClientAreasEnabled;

  [Test]
  public void Visual_styles_apply_to_client_and_non_client_areas_by_default()
    => Assert.That(Application.VisualStyleState, Is.EqualTo(V.VisualStyleState.ClientAndNonClientAreasEnabled));

  [TestCase(V.VisualStyleState.NoneEnabled, false)]
  [TestCase(V.VisualStyleState.NonClientAreaEnabled, false)]
  [TestCase(V.VisualStyleState.ClientAreaEnabled, true)]
  [TestCase(V.VisualStyleState.ClientAndNonClientAreasEnabled, true)]
  public void The_renderer_is_supported_while_the_client_area_has_visual_styles(V.VisualStyleState state, bool supported) {
    Application.VisualStyleState = state;

    Assert.Multiple(() => {
      Assert.That(Application.VisualStyleState, Is.EqualTo(state));
      Assert.That(V.VisualStyleRenderer.IsSupported, Is.EqualTo(supported));
    });
  }
}
