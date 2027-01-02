namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>What a colour curve adjusts, GDI+'s <c>CurveAdjustments</c>.</summary>
internal enum CurveAdjustment {
  Exposure,
  Density,
  Contrast,
  Highlight,
  Shadow,
  Midtone,
  WhiteSaturation,
  BlackSaturation,
}

/// <summary>
/// The 256-entry colour tables of GDI+'s effects (#768): brightness and contrast, levels, colour balance and the eight
/// curve adjustments. A curve is 23 evenly spaced control points an adjustment moves and a natural cubic spline
/// through them, kept from falling. Implemented from a description of what GDI+ 10.0.26100 calculates and checked
/// against tables captured from it.
/// </summary>
internal static class EffectTables {
  private const int Points = 23;

  /// <summary>The distance between two control points, 255 / 22.</summary>
  private const float Step = 11.590909f;

  // How far a full contrast, highlight or shadow adjustment (100) moves a control point across the diagonal.
  private const float ContrastReach = 0.41141f;
  private const float ToneReach = 0.360624f;

  private static readonly FloorSingle[] Knots = CreateKnots();
  private static readonly FloorSingle[] ContrastWeights = CreateContrastWeights();
  private static readonly FloorSingle[] HighlightWeights = CreateHighlightWeights();
  private static readonly FloorSingle[] ShadowWeights = CreateShadowWeights();

  /// <summary>Brightness (-255 to 255) and contrast (-100 to 100): a straight line turned about the middle.</summary>
  public static byte[] BrightnessContrast(int brightness, int contrast) {
    var table = new byte[256];
    var middle = ((FloorSingle)brightness + 255f) / 510f;
    var amount = (FloorSingle)contrast / 100f;
    // At full contrast the line would be vertical.
    if (amount >= 1f)
      amount = 0.999999f;

    if (amount > 0f) {
      var width = 1f - amount;
      var start = (1f - middle - (width * middle)) * 255f;
      for (var i = 0; i < 256; ++i)
        table[i] = ((i - start) / width).ToByte();
    } else {
      var slope = amount + 1f;
      var start = (middle - ((1f - middle) * slope)) * 255f;
      for (var i = 0; i < 256; ++i)
        table[i] = ((i * slope) + start).ToByte();
    }

    return table;
  }

  /// <summary>
  /// Levels: values up to <paramref name="shadow"/> percent are black, from <paramref name="highlight"/> percent on
  /// white, and between them follow the gamma of <paramref name="midtone"/>. With the shadow above the highlight the
  /// result is inverted; with both equal it is a threshold.
  /// </summary>
  public static byte[] Levels(int highlight, int midtone, int shadow) {
    var black = (FloorSingle)shadow * 255f / 100f;
    var white = (FloorSingle)highlight * 255f / 100f;
    FloorSingle start = 0f;
    if (white < black) {
      (black, white) = (white, black);
      start = 255f;
    } else if (white <= black) {
      if (white <= 127f)
        black = white - 1f;
      else
        (black, white) = (white, black + 1f);
    }

    var gamma = Gamma(midtone);
    var table = new byte[256];
    var i = 0;
    var first = start.ToByte();
    if (black >= 0f)
      do
        table[i] = first;
      while (++i < 256 && i <= black.Value);

    var scale = i < 256 ? 1f / (white - black) : 0f;
    for (; i < 256 && i < white.Value; ++i) {
      var value = start - (FloorSingle.Pow((i - black) * scale, gamma) * 255f);
      table[i] = new FloorSingle(MathF.Abs(value.Value)).ToByte();
    }

    table.AsSpan(i).Fill((byte)~first);
    return table;
  }

  /// <summary>One channel's part of a colour balance (-100 to 100): the value times 1 + <paramref name="amount"/> / 100.</summary>
  public static byte[] Balance(int amount) {
    var table = new byte[256];
    var scale = ((FloorSingle)amount / 100f) + 1f;
    for (var i = 0; i < 256; ++i)
      table[i] = (i * scale).ToByte();
    return table;
  }

  /// <summary>The table of one curve adjustment.</summary>
  public static byte[] Curve(CurveAdjustment adjustment, int value) {
    var y = (FloorSingle[])Knots.Clone();
    switch (adjustment) {
      case CurveAdjustment.Exposure when value != 0:
        var identity = Fit(Knots);
        for (var i = 0; i < Points; ++i)
          y[i] = identity[Math.Clamp((Knots[i] + value).Round(), 0, 255)];
        break;
      case CurveAdjustment.Density:
        foreach (ref var point in y.AsSpan())
          point = Hold(value + point);
        break;
      case CurveAdjustment.Contrast when value != 0:
        MoveAcross(y, ContrastWeights, value * (FloorSingle)ContrastReach);
        break;
      case CurveAdjustment.Highlight when value != 0:
        MoveAcross(y, HighlightWeights, value * (FloorSingle)ToneReach);
        break;
      case CurveAdjustment.Shadow when value != 0:
        MoveAcross(y, ShadowWeights, value * (FloorSingle)(-ToneReach));
        break;
      case CurveAdjustment.Midtone when value != 0:
        var gamma = Gamma(value);
        for (var i = 0; i < Points; ++i) {
          y[i] = FloorSingle.Min(255f, FloorSingle.Pow(y[i] * 0.003921569f, gamma) * 255f);
          if (i > 0 && y[i] <= y[i - 1])
            y[i] = y[i - 1] + 0.01f;
        }

        break;
      case CurveAdjustment.WhiteSaturation when value != 255:
        Stretch(y, 0, value);
        break;
      case CurveAdjustment.BlackSaturation when value != 0:
        Stretch(y, value, 255);
        break;
    }

    var fitted = Fit(y);
    var table = new byte[256];
    for (var i = 0; i < 256; ++i)
      table[i] = fitted[i].ToByte();
    return table;
  }

  /// <summary>The gamma a midtone adjustment of -100 to 100 stands for: 2 at -50, 10 at -100, and their reciprocals above 0.</summary>
  private static FloorSingle Gamma(int midtone) {
    var amount = (FloorSingle)Math.Abs(midtone) / 100f;
    // Pieces that double their slope while the way left to 1 halves, so the gamma nears 1 / (1 - amount).
    var gamma = amount.Value switch {
      < 0.5f => amount + amount + 1f,
      < 0.75f => amount * 4f,
      < 0.875f => (amount * 8f) - 3f,
      < 0.9375f => (amount * 16f) - 10f,
      < 0.96875f => (amount * 32f) - 25f,
      < 0.984375f => (amount * 64f) - 56f,
      < 0.9921875f => (amount * 128f) - 119f,
      _ => 10f,
    };
    return midtone >= 0 ? 1f / gamma : gamma;
  }

  private static FloorSingle Hold(FloorSingle value) => FloorSingle.Min(255f, FloorSingle.Max(0f, value));

  /// <summary>Maps <paramref name="black"/> to 0 and <paramref name="white"/> to 255 and stretches the points between.</summary>
  private static void Stretch(Span<FloorSingle> y, int black, int white) {
    var scale = (FloorSingle)255f / (white - black);
    foreach (ref var point in y)
      point = point <= (FloorSingle)black ? 0f : point < (FloorSingle)white ? (point - black) * scale : 255f;
  }

  /// <summary>
  /// Moves each point at right angles to the diagonal by its weight times <paramref name="amount"/> and reads the
  /// moved curve back at the control points. The middle point then bounds both halves. A curve that would fold back
  /// is left as it was.
  /// </summary>
  private static void MoveAcross(Span<FloorSingle> y, ReadOnlySpan<FloorSingle> weights, FloorSingle amount) {
    Span<FloorSingle> movedX = stackalloc FloorSingle[Points];
    Span<FloorSingle> movedY = stackalloc FloorSingle[Points];
    for (var i = 0; i < Points; ++i) {
      var middle = (y[i] + Knots[i]) * 0.5f;
      var across = (amount * weights[i]) + ((y[i] - Knots[i]) * 0.5f);
      movedX[i] = middle - across;
      movedY[i] = Hold(across + middle);
      if (i > 0 && movedX[i] - movedX[i - 1] < 0f)
        return;
    }

    var at = 1;
    for (var i = 1; i < Points; ++i) {
      while (at < Points - 1 && movedX[at] < Knots[i])
        ++at;

      var left = movedX[at] - Knots[i];
      var rise = movedY[at] - movedY[at - 1];
      y[i] = left.Value < 0.001 || rise.Value < 0.001 ? movedY[at] : movedY[at] - (left / (movedX[at] - movedX[at - 1]) * rise);
    }

    const int half = Points / 2;
    for (var i = 0; i < half; ++i)
      y[i] = FloorSingle.Min(y[i], y[half]);
    for (var i = half + 1; i < Points; ++i)
      y[i] = FloorSingle.Max(y[i], y[half]);
  }

  /// <summary>The natural cubic spline through the control points at 0 to 255, held to that range and never falling.</summary>
  private static FloorSingle[] Fit(ReadOnlySpan<FloorSingle> y) {
    var h = Knots[1] - Knots[0];
    Span<FloorSingle> diagonal = stackalloc FloorSingle[Points];
    Span<FloorSingle> right = stackalloc FloorSingle[Points];
    Span<FloorSingle> bend = stackalloc FloorSingle[Points];
    for (var i = 1; i < Points - 1; ++i) {
      diagonal[i] = h * 4f;
      right[i] = (y[i + 1] - y[i] - y[i] + y[i - 1]) * 6f / h;
    }

    for (var i = 1; i < Points - 2; ++i) {
      right[i + 1] -= h * right[i] / diagonal[i];
      diagonal[i + 1] -= h * h / diagonal[i];
    }

    bend[0] = bend[Points - 1] = 0f;
    bend[Points - 2] = right[Points - 2] / diagonal[Points - 2];
    for (var i = Points - 3; i > 0; --i)
      bend[i] = (right[i] - (h * bend[i + 1])) / diagonal[i];

    var result = new FloorSingle[256];
    var at = 1;
    for (var i = 0; i < 256; ++i) {
      while (at < Points - 1 && Knots[at].Value <= i)
        ++at;

      var a = (i - Knots[at - 1]) / h;
      var b = (Knots[at - 1] + h - i) / h;
      result[i] = Hold((a * y[at]) + (b * y[at - 1]) - (((a - (a * a * a)) * bend[at] + ((b - (b * b * b)) * bend[at - 1])) * (h * h / 6f)));
      if (i > 0 && result[i] < result[i - 1])
        result[i] = result[i - 1];
    }

    return result;
  }

  private static FloorSingle[] CreateKnots() {
    var knots = new FloorSingle[Points];
    for (var i = 1; i < Points; ++i)
      knots[i] = knots[i - 1] + Step;
    return knots;
  }

  /// <summary>One turn of a sine: the lower half moves one way, the upper half the other.</summary>
  private static FloorSingle[] CreateContrastWeights() {
    var weights = new FloorSingle[Points];
    FloorSingle angle = 0f;
    for (var i = 0; i < Points; ++i) {
      weights[i] = FloorSingle.Of(-Math.Sin(angle.Value));
      angle += 0.28559935f;
    }

    return weights;
  }

  /// <summary>How fast the bell of the highlights and shadows falls off, pi over 5.5 squared.</summary>
  private static double Bell(int distance) => Math.Exp(-((FloorSingle)(distance * distance) * (MathF.PI / ((FloorSingle)5.5f * 5.5f))).Value);

  /// <summary>A hump over the upper half: a bell up to three quarters, half a sine beyond.</summary>
  private static FloorSingle[] CreateHighlightWeights() {
    var weights = new FloorSingle[Points];
    for (var i = 0; i < 6; ++i)
      weights[17 - i] = FloorSingle.Of(Bell(i));
    for (var i = 6; i < 11; ++i)
      weights[12 + i] = FloorSingle.Of(Math.Sin(i * Math.PI / 10));
    return weights;
  }

  /// <summary>The hump over the lower half: half a sine up to a quarter, a bell beyond.</summary>
  private static FloorSingle[] CreateShadowWeights() {
    var weights = new FloorSingle[Points];
    for (var i = 0; i < 6; ++i)
      weights[i] = FloorSingle.Of(-Math.Sin(i * Math.PI / 10));
    for (var i = 6; i < 11; ++i)
      weights[i] = FloorSingle.Of(-Math.Exp(-(i - 6) * (i - 6) * Math.PI / (5.5 * 5.5)));
    return weights;
  }
}
