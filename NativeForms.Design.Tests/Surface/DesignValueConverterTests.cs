using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#112: document values are replayed onto live controls; values outside the subset are refused, not guessed.</summary>
[TestFixture]
internal sealed class DesignValueConverterTests {
  private static object? Convert(string code, Type target, Func<string, object?>? resolve = null) {
    var value = DesignValue.Parse(code);
    Assert.That(DesignValueConverter.TryConvert(value, target, resolve, out var result), Is.True, code);
    return result;
  }

  private static bool Refuses(string code, Type target)
    => !DesignValueConverter.TryConvert(DesignValue.Parse(code), target, null, out _);

  [TestCase("\"OK\"", typeof(string), "OK")]
  [TestCase("42", typeof(int), 42)]
  [TestCase("-7", typeof(int), -7)]
  [TestCase("true", typeof(bool), true)]
  [TestCase("9F", typeof(float), 9f)]
  [TestCase("1.5", typeof(double), 1.5)]
  [TestCase("'x'", typeof(char), 'x')]
  [TestCase("3", typeof(double), 3.0)]
  [TestCase("((byte)(255))", typeof(int), 255)]
  public void Given_Literal_When_Converted_Then_TheTargetTypesValue(string code, Type target, object expected)
    => Assert.That(Convert(code, target), Is.EqualTo(expected));

  [Test]
  public void Given_NumbersAndGradients_When_Converted_Then_TheValues() {
    var linear = (Drawing.LinearGradientFill)Convert("new Hawkynt.NativeForms.Drawing.LinearGradientFill(new PointF(0F, 0.5F), new PointF(1F, 2F), new Hawkynt.NativeForms.Drawing.GradientStop(Color.Red, 0.25F)) { Spread = Hawkynt.NativeForms.Drawing.GradientSpread.Repeat }", typeof(Drawing.GradientFill))!;
    var radial = (Drawing.RadialGradientFill)Convert("new RadialGradientFill(new PointF(0F, 0F), new PointF(1F, 1F), 0.5F, 2)", typeof(Drawing.GradientFill))!;

    using (Assert.EnterMultipleScope()) {
      Assert.That(Convert("new float[] { 4F, 2, 0.5F }", typeof(float[])), Is.EqualTo(new[] { 4f, 2f, 0.5f }));
      Assert.That((linear.Start, linear.End, linear.Spread, linear.Stops.Single().Offset, linear.Stops[0].Color.ToArgb()), Is.EqualTo((new PointF(0, 0.5f), new PointF(1, 2), Drawing.GradientSpread.Repeat, 0.25f, Color.Red.ToArgb())));
      Assert.That((radial.Origin, radial.RadiusX, radial.RadiusY, radial.Stops.Count, radial.Spread), Is.EqualTo((new PointF(1, 1), 0.5f, 2f, 0, Drawing.GradientSpread.Pad)));
      Assert.That(Refuses("new LinearGradientFill(new PointF(0F, 0F), 1F)", typeof(Drawing.GradientFill)), Is.True);
      Assert.That((DesignPropertyText.Format(new[] { 4f, 0.5f }), DesignPropertyText.Format(linear)), Is.EqualTo(("4, 0.5", "LinearGradientFill, 1 stops")));
    }
  }

  [Test]
  public void Given_EnumMember_When_Converted_Then_TheMember()
    => Assert.That(Convert("DockStyle.Fill", typeof(DockStyle)), Is.EqualTo(DockStyle.Fill));

  [Test]
  public void Given_QualifiedEnumMember_When_Converted_Then_TheMember()
    => Assert.That(Convert("System.Windows.Forms.DockStyle.Top", typeof(DockStyle)), Is.EqualTo(DockStyle.Top));

  [Test]
  public void Given_FlagsWithCasts_When_Converted_Then_TheCombination()
    => Assert.That(
      Convert("((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)))", typeof(AnchorStyles)),
      Is.EqualTo(AnchorStyles.Bottom | AnchorStyles.Right));

  [Test]
  public void Given_NullableEnumTarget_When_Converted_Then_TheMember()
    => Assert.That(Convert("DockStyle.Left", typeof(DockStyle?)), Is.EqualTo(DockStyle.Left));

  [Test]
  public void Given_NamedColor_When_Converted_Then_TheKnownColor()
    => Assert.That(((Color)Convert("System.Drawing.Color.Red", typeof(Color))!).ToArgb(), Is.EqualTo(Color.Red.ToArgb()));

  [Test]
  public void Given_SystemColor_When_Converted_Then_TheSystemColor()
    => Assert.That(Convert("SystemColors.Control", typeof(Color)), Is.EqualTo(Color.FromKnownColor(KnownColor.Control)));

  [Test]
  public void Given_FromArgbWithCasts_When_Converted_Then_TheColor()
    => Assert.That(
      ((Color)Convert("System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(128)))), ((int)(((byte)(0)))))", typeof(Color))!).ToArgb(),
      Is.EqualTo(Color.FromArgb(255, 128, 0).ToArgb()));

  [Test]
  public void Given_FromArgbWithAlpha_When_Converted_Then_TheColor()
    => Assert.That(((Color)Convert("Color.FromArgb(128, 1, 2, 3)", typeof(Color))!).ToArgb(), Is.EqualTo(Color.FromArgb(128, 1, 2, 3).ToArgb()));

  [Test]
  public void Given_Geometry_When_Converted_Then_TheValues() {
    Assert.Multiple(() => {
      Assert.That(Convert("new System.Drawing.Point(197, 226)", typeof(Point)), Is.EqualTo(new Point(197, 226)));
      Assert.That(Convert("new Size(75, 23)", typeof(Size)), Is.EqualTo(new Size(75, 23)));
      Assert.That(Convert("new Rectangle(1, 2, 3, 4)", typeof(Rectangle)), Is.EqualTo(new Rectangle(1, 2, 3, 4)));
      Assert.That(Convert("new Padding(3)", typeof(Padding)), Is.EqualTo(new Padding(3)));
      Assert.That(Convert("new Padding(1, 2, 3, 4)", typeof(Padding)), Is.EqualTo(new Padding(1, 2, 3, 4)));
      Assert.That(Convert("new PointF(1.5F, 2F)", typeof(PointF)), Is.EqualTo(new PointF(1.5f, 2f)));
      Assert.That(Convert("new Point(-3, 0)", typeof(Point)), Is.EqualTo(new Point(-3, 0)));
    });
  }

  [Test]
  public void Given_ComponentReference_When_Resolved_Then_TheLiveInstance() {
    var button = new Button();
    var value = DesignValue.Reference("ok");

    var converted = DesignValueConverter.TryConvert(value, typeof(Control), n => n == "ok" ? button : null, out var result);

    Assert.Multiple(() => {
      Assert.That(converted, Is.True);
      Assert.That(result, Is.SameAs(button));
    });
  }

  [Test]
  public void Given_ComponentReferenceOfTheWrongType_When_Converted_Then_Refused()
    => Assert.That(DesignValueConverter.TryConvert(DesignValue.Reference("ok"), typeof(Button), _ => new Label(), out _), Is.False);

  [Test]
  public void Given_UnresolvedReference_When_Converted_Then_Refused()
    => Assert.That(DesignValueConverter.TryConvert(DesignValue.Reference("ok"), typeof(Control), null, out _), Is.False);

  [Test]
  public void Given_Null_When_ConvertedToAReferenceType_Then_Null() {
    var converted = DesignValueConverter.TryConvert(DesignValue.Null, typeof(string), null, out var result);
    Assert.Multiple(() => {
      Assert.That(converted, Is.True);
      Assert.That(result, Is.Null);
    });
  }

  [Test]
  public void Given_Null_When_ConvertedToAValueType_Then_Refused()
    => Assert.That(DesignValueConverter.TryConvert(DesignValue.Null, typeof(int), null, out _), Is.False);

  [Test]
  public void Given_Font_When_Converted_Then_ItIsBuiltWithItsStyle() {
    var converted = DesignValueConverter.TryConvert(DesignValue.Parse("new System.Drawing.Font(\"Segoe UI\", 9F, System.Drawing.FontStyle.Bold | System.Drawing.FontStyle.Italic)"), typeof(Hawkynt.NativeForms.Drawing.Font), null, out var font);
    Assert.Multiple(() => {
      Assert.That(converted, Is.True);
      Assert.That(font, Is.EqualTo(new Hawkynt.NativeForms.Drawing.Font("Segoe UI", 9, Hawkynt.NativeForms.Drawing.FontStyle.Bold | Hawkynt.NativeForms.Drawing.FontStyle.Italic)));
    });
  }

  [Test]
  public void Given_Font_without_a_size_When_Converted_Then_RefusedSoTheDefaultStays()
    => Assert.That(Refuses("new Font(\"Segoe UI\")", typeof(Hawkynt.NativeForms.Drawing.Font)), Is.True);

  [Test]
  public void Given_StringForAnInt_When_Converted_Then_Refused()
    => Assert.That(Refuses("\"ten\"", typeof(int)), Is.True);

  [Test]
  public void Given_UnknownEnumMember_When_Converted_Then_Refused()
    => Assert.That(Refuses("DockStyle.Sideways", typeof(DockStyle)), Is.True);

  [Test]
  public void Given_PointForASize_When_Converted_Then_Refused()
    => Assert.That(Refuses("new Point(1, 2)", typeof(Size)), Is.True);

  [Test]
  public void Given_Overflow_When_Converted_Then_Refused()
    => Assert.That(Refuses("300", typeof(byte)), Is.True);

  [Test]
  public void Given_NullArguments_When_Converted_Then_Refused() {
    Assert.Multiple(() => {
      Assert.Throws<ArgumentNullException>(() => DesignValueConverter.TryConvert(null!, typeof(int), null, out _));
      Assert.Throws<ArgumentNullException>(() => DesignValueConverter.TryConvert(DesignValue.Int(1), null!, null, out _));
    });
  }
}
