using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Tests;

/// <summary>What the toolkit supplies itself where a framework lacks it; on a newer framework the same tests ask that framework.</summary>
[TestFixture]
internal sealed class OlderRuntimeTests {
  [TestCase("a, b ,,c ", "a|b|c")]
  [TestCase("  ", "")]
  [TestCase("", "")]
  public void Given_AList_When_ItIsSplit_Then_ThePartsAreTrimmedAndNoneIsEmpty(string text, string parts)
    => Assert.That(string.Join("|", TrimmedSplit.Split(text, ',')), Is.EqualTo(parts));

  [Test]
  public void Given_AList_When_AllPartsAreAskedFor_Then_TheEmptyOnesStay()
    => Assert.That(TrimmedSplit.SplitAll("a, ,b", ','), Is.EqualTo(new[] { "a", "", "b" }));

  // The week's year is the one its Thursday lies in.
  [TestCase(2020, 12, 31, 53)]
  [TestCase(2021, 1, 3, 53)]
  [TestCase(2021, 1, 4, 1)]
  [TestCase(2024, 12, 30, 1)]
  [TestCase(2026, 12, 30, 53)]
  public void Given_ADateAtTheTurnOfTheYear_Then_ItsIsoWeekIsKnown(int year, int month, int day, int week)
    => Assert.That(ISOWeek.GetWeekOfYear(new DateTime(year, month, day)), Is.EqualTo(week));

  [TestCase(0)]
  [TestCase(1)]
  [TestCase(5553)]
  [TestCase(200_000)]
  public void Given_Data_When_ItIsCompressedAndRead_Then_ItIsTheSame(int length) {
    var data = new byte[length];
    new Random(1).NextBytes(data);
    using var read = new MemoryStream();
    using (var stream = Zlib.Open(new MemoryStream(Zlib.Compress(data))))
      stream.CopyTo(read);

    Assert.That(read.ToArray(), Is.EqualTo(data));
  }

  [Test]
  public void Given_AStreamAnotherToolWrote_Then_ItIsRead() {
    // python3 -c "import zlib; print(zlib.compress(b'toolkit', 9).hex())"
    using var stream = Zlib.Open(new MemoryStream([0x78, 0xDA, 0x2B, 0xC9, 0xCF, 0xCF, 0xC9, 0xCE, 0x2C, 0x01, 0x00, 0x0C, 0x2F, 0x03, 0x07]));
    using var reader = new StreamReader(stream, Encoding.ASCII);
    Assert.That(reader.ReadToEnd(), Is.EqualTo("toolkit"));
  }

  [Test]
  public void Given_AGermanUser_When_TextIsFormattedInvariantly_Then_TheNumbersHavePoints() {
    var before = CultureInfo.CurrentCulture;
    var german = (CultureInfo)CultureInfo.InvariantCulture.Clone(); // the only culture the tests have
    german.NumberFormat.NumberDecimalSeparator = ",";
    CultureInfo.CurrentCulture = german;
    try {
      Assert.That($"{1.5}", Is.EqualTo("1,5"));
      Assert.That(Culture.Format(CultureInfo.InvariantCulture, $"{1.5}"), Is.EqualTo("1.5"));
    } finally {
      CultureInfo.CurrentCulture = before;
    }
  }

#if NETFRAMEWORK
  [TestCase("plain", "plain")]
  [TestCase("two words", "\"two words\"")]
  [TestCase("", "\"\"")]
  [TestCase("say \"hi\"", "\"say \\\"hi\\\"\"")]
  [TestCase("C:\\my dir\\", "\"C:\\my dir\\\\\"")]
  public void Given_AnArgument_When_TheCommandLineIsJoined_Then_WindowsReadsItBackUnchanged(string argument, string joined)
    => Assert.That(CommandLine.Join([argument]), Is.EqualTo(joined));
#endif
}
