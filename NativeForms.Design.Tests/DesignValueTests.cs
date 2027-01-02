namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#110: the value factories write valid C#, and parsing classifies the readable subset.</summary>
[TestFixture]
internal sealed class DesignValueTests {
  [TestCase("OK", "\"OK\"")]
  [TestCase("", "\"\"")]
  [TestCase("a\"b\\c\n", "\"a\\\"b\\\\c\\n\"")]
  [TestCase("Grüße", "\"Grüße\"")]
  public void Given_String_When_Created_Then_ItIsAnEscapedLiteral(string value, string code)
    => Assert.That(DesignValue.String(value), Is.EqualTo(new DesignValue(DesignValueKind.Literal, code)));

  [TestCase(0, "0")]
  [TestCase(-5, "-5")]
  [TestCase(int.MaxValue, "2147483647")]
  [TestCase(int.MinValue, "-2147483648")]
  public void Given_Int_When_Created_Then_ItIsAnInvariantLiteral(int value, string code)
    => Assert.That(DesignValue.Int(value).Code, Is.EqualTo(code));

  [Test]
  public void Given_Factories_When_Created_Then_KindsAndCodeAreCanonical() {
    Assert.That(DesignValue.Bool(true), Is.EqualTo(new DesignValue(DesignValueKind.Literal, "true")));
    Assert.That(DesignValue.Null, Is.EqualTo(new DesignValue(DesignValueKind.Null, "null")));
    Assert.That(DesignValue.Enum("AnchorStyles", "Top", "Left"), Is.EqualTo(new DesignValue(DesignValueKind.Enum, "AnchorStyles.Top | AnchorStyles.Left")));
    Assert.That(DesignValue.Point(-1, 2), Is.EqualTo(new DesignValue(DesignValueKind.Constructed, "new Point(-1, 2)")));
    Assert.That(DesignValue.Size(3, 4), Is.EqualTo(new DesignValue(DesignValueKind.Constructed, "new Size(3, 4)")));
    Assert.That(DesignValue.Reference("class"), Is.EqualTo(new DesignValue(DesignValueKind.ComponentReference, "this.@class")));
  }

  [Test]
  public void Given_EnumWithoutMembers_When_Created_Then_Throws()
    => Assert.That(() => DesignValue.Enum("AnchorStyles"), Throws.ArgumentException);

  [TestCase("42", DesignValueKind.Literal)]
  [TestCase("-1.5F", DesignValueKind.Literal)]
  [TestCase("'x'", DesignValueKind.Literal)]
  [TestCase("null", DesignValueKind.Null)]
  [TestCase("DockStyle.Fill", DesignValueKind.Enum)]
  [TestCase("AnchorStyles.Top | AnchorStyles.Left", DesignValueKind.Enum)]
  [TestCase("Color.Red", DesignValueKind.Color)]
  [TestCase("SystemColors.Control", DesignValueKind.Color)]
  [TestCase("Color.FromArgb(1, 2, 3)", DesignValueKind.Color)]
  [TestCase("new Padding(4)", DesignValueKind.Constructed)]
  [TestCase("new Rectangle(0, 0, 10, 10)", DesignValueKind.Constructed)]
  [TestCase("new float[] { 4F, 2 }", DesignValueKind.Constructed)]
  [TestCase("new LinearGradientFill(new PointF(0F, 0F), new PointF(1F, 1F), new GradientStop(Color.Red, 0F)) { Spread = GradientSpread.Repeat }", DesignValueKind.Constructed)]
  [TestCase("new RadialGradientFill(new PointF(0F, 0F), new PointF(1F, 1F), 0.5F, 0.5F)", DesignValueKind.Constructed)]
  [TestCase("new Font(\"Arial\", 9F, FontStyle.Bold | FontStyle.Italic)", DesignValueKind.Constructed)]
  public void Given_ReadableExpression_When_Parsed_Then_ItIsClassified(string code, DesignValueKind kind)
    => Assert.That(DesignValue.Parse(code), Is.EqualTo(new DesignValue(kind, code)));

  [TestCase("Compute()")]
  [TestCase("new Point(x, 2)")]
  [TestCase("new float[] { x }")]
  [TestCase("new LinearGradientFill(new PointF(0F, 0F), new PointF(1F, 1F), stops)")]
  [TestCase("new LinearGradientFill(new PointF(0F, 0F), new PointF(1F, 1F)) { Other = 1 }")]
  [TestCase("new Widget()")]
  [TestCase("a + b")]
  [TestCase("1 +")]
  [TestCase("")]
  public void Given_ExpressionOutsideTheSubset_When_Parsed_Then_Throws(string code)
    => Assert.That(() => DesignValue.Parse(code), Throws.ArgumentException);
}
