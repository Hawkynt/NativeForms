using System.Drawing;
using System.Numerics;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s <c>Matrix</c> made from a parallelogram or a <see cref="Matrix3x2"/>, and <c>VectorTransformPoints</c>.</summary>
[TestFixture]
internal sealed class WinFormsMatrixTests {
  [Test]
  public void Given_ARectangleAndAParallelogram_When_AMatrixIsMade_Then_ItMapsTheCornersOntoThePoints() {
    using var matrix = new G.Matrix(new Rectangle(10, 20, 100, 50), new Point(0, 0), new Point(200, 0), new Point(30, 100));
    PointF[] corners = [new(10, 20), new(110, 20), new(10, 70), new(110, 70)];

    matrix.TransformPoints(corners);

    Assert.That(corners, Is.EqualTo(new PointF[] { new(0, 0), new(200, 0), new(30, 100), new(230, 100) }));
  }

  [Test]
  public void Given_AParallelogramOfOtherThanThreePointsOrAnEmptyRectangle_Then_ItIsRefused() {
    Assert.Multiple(() => {
      Assert.That(() => new G.Matrix(new RectangleF(0, 0, 1, 1), new PointF(0, 0), new PointF(1, 0)), Throws.ArgumentException);
      Assert.That(() => new G.Matrix(new Rectangle(0, 0, 0, 1), new Point(0, 0), new Point(1, 0), new Point(0, 1)), Throws.ArgumentException);
    });
  }

  [Test]
  public void Given_AMatrix3x2_Then_ItIsTheMatrixAndItsElementsReadBack() {
    var value = new Matrix3x2(2, 0, 0, 3, 5, 7);
    using var matrix = new G.Matrix(value);
    Point[] vectors = [new(1, 1)];

    matrix.VectorTransformPoints(vectors);
    matrix.MatrixElements = Matrix3x2.CreateTranslation(1, 2);

    Assert.Multiple(() => {
      Assert.That(vectors, Is.EqualTo(new[] { new Point(2, 3) }), "a vector ignores the translation");
      Assert.That(matrix.Elements, Is.EqualTo(new[] { 1f, 0f, 0f, 1f, 1f, 2f }));
      Assert.That(matrix.MatrixElements, Is.EqualTo(Matrix3x2.CreateTranslation(1, 2)));
    });
  }
}
