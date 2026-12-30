using Hawkynt.NativeForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>The <see cref="ImeMode"/> enum (#766) keeps the WinForms names and values, so imported code that carries one compiles and compares alike.</summary>
[TestFixture]
internal sealed class ImeModeTests {
  [Test]
  public void The_values_are_the_WinForms_ones() {
    Assert.That(
      new[] {
        (int)ImeMode.Inherit, (int)ImeMode.NoControl, (int)ImeMode.On, (int)ImeMode.Off, (int)ImeMode.Disable, (int)ImeMode.Hiragana,
        (int)ImeMode.Katakana, (int)ImeMode.KatakanaHalf, (int)ImeMode.AlphaFull, (int)ImeMode.Alpha, (int)ImeMode.HangulFull,
        (int)ImeMode.Hangul, (int)ImeMode.Close, (int)ImeMode.OnHalf,
      },
      Is.EqualTo(new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }));
  }
}
