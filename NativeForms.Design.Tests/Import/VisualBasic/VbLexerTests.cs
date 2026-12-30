using Hawkynt.NativeForms.Design.VisualBasic;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>The lexical grammar of the Visual Basic Language Specification, chapter 2.</summary>
[TestFixture]
internal sealed class VbLexerTests {
  private static List<VbToken> Tokens(string text) => VbLexer.Tokenize(text).Where(t => t.Kind is not (VbTokenKind.EndOfLine or VbTokenKind.EndOfFile)).ToList();

  private static VbToken Single(string text) {
    var tokens = Tokens(text);
    Assert.That(tokens, Has.Count.EqualTo(1), string.Join(" | ", tokens.Select(t => t.Kind + ":" + t.Text)));
    return tokens[0];
  }

  [Test]
  public void Keywords_are_case_insensitive_and_canonical() {
    var tokens = Tokens("dim X as INTEGER");
    Assert.That(tokens.Select(t => t.Kind), Is.EqualTo(new[] { VbTokenKind.Keyword, VbTokenKind.Identifier, VbTokenKind.Keyword, VbTokenKind.Keyword }));
    Assert.That(tokens.Select(t => t.Keyword), Is.EqualTo(new[] { "Dim", null, "As", "Integer" }));
  }

  [Test]
  public void Escaped_identifier_is_an_identifier_even_when_it_is_a_keyword() {
    var token = Single("[Class]");
    Assert.That((token.Kind, token.Identifier, token.Escaped), Is.EqualTo((VbTokenKind.Identifier, "Class", true)));
  }

  [Test]
  public void Xml_literal_where_an_expression_starts_is_one_token_comment_marks_and_quotes_included() {
    const string text = "x = <a b='it\"s'>it's \"q\"\n<%= y %></a>.Value";
    var tokens = Tokens(text);
    Assert.Multiple(() => {
      Assert.That(tokens.Select(t => t.Kind), Is.EqualTo(new[] { VbTokenKind.Identifier, VbTokenKind.Punctuation, VbTokenKind.XmlLiteral, VbTokenKind.Punctuation, VbTokenKind.Identifier }));
      Assert.That(tokens[2].Text, Is.EqualTo("<a b='it\"s'>it's \"q\"\n<%= y %></a>"));
      Assert.That(VbLexer.FullText(text, VbLexer.Tokenize(text)), Is.EqualTo(text));
    });
  }

  [Test]
  public void Xml_axis_properties_are_one_token_each_with_their_xml_name() {
    var tokens = Tokens("doc...<p:item>.<first-name>.@<k-1> & e.@id & e.@p:id");
    Assert.Multiple(() => {
      Assert.That(tokens.Select(t => t.Kind), Is.EqualTo(new[] {
        VbTokenKind.Identifier, VbTokenKind.XmlAxis, VbTokenKind.XmlAxis, VbTokenKind.XmlAxis, VbTokenKind.Punctuation, VbTokenKind.Identifier, VbTokenKind.XmlAxis,
        VbTokenKind.Punctuation, VbTokenKind.Identifier, VbTokenKind.XmlAxis }));
      Assert.That(tokens.Where(t => t.Kind == VbTokenKind.XmlAxis).Select(t => t.Text), Is.EqualTo(new[] { "...<p:item>", ".<first-name>", ".@<k-1>", ".@id", ".@p:id" }));
    });
  }

  [TestCase("x.y")]
  [TestCase("a.b < c")]
  [TestCase("x = .5")]
  public void Member_access_and_comparisons_are_no_xml_axis(string text) =>
    Assert.That(Tokens(text).Select(t => t.Kind), Has.No.Member(VbTokenKind.XmlAxis));

  [TestCase("Sub F(<Out> ByRef x As Integer, <MarshalAs(UnmanagedType.LPStr)> s As String)")]
  [TestCase("If a <b Then")]
  [TestCase("<Serializable>\nClass C")]
  public void Attributes_and_comparisons_are_no_xml_literals(string text) =>
    Assert.That(Tokens(text).Select(t => t.Kind), Has.No.Member(VbTokenKind.XmlLiteral));

  [TestCase("count%", "count", "%")]
  [TestCase("total&", "total", "&")]
  [TestCase("price@", "price", "@")]
  [TestCase("ratio!", "ratio", "!")]
  [TestCase("value#", "value", "#")]
  [TestCase("name$", "name", "$")]
  public void Identifier_type_characters_are_split_off(string text, string identifier, string typeCharacter) {
    var token = Single(text);
    Assert.That((token.Identifier, token.TypeCharacter), Is.EqualTo((identifier, typeCharacter)));
  }

  [TestCase("42", 42UL, VbLiteralType.Integer)]
  [TestCase("3000000000", 3000000000UL, VbLiteralType.Long)]
  [TestCase("&HFF", 255UL, VbLiteralType.Integer)]
  [TestCase("&O17", 15UL, VbLiteralType.Integer)]
  [TestCase("&B1010", 10UL, VbLiteralType.Integer)]
  [TestCase("1_000_000", 1000000UL, VbLiteralType.Integer)]
  [TestCase("&HFFFFFFFF", 4294967295UL, VbLiteralType.Integer)]
  [TestCase("7S", 7UL, VbLiteralType.Short)]
  [TestCase("7US", 7UL, VbLiteralType.UShort)]
  [TestCase("7UI", 7UL, VbLiteralType.UInteger)]
  [TestCase("7L", 7UL, VbLiteralType.Long)]
  [TestCase("7UL", 7UL, VbLiteralType.ULong)]
  [TestCase("7&", 7UL, VbLiteralType.Long)]
  [TestCase("7%", 7UL, VbLiteralType.Integer)]
  public void Integer_literals_carry_value_and_type(string text, ulong value, VbLiteralType type) {
    var token = Single(text);
    Assert.That((token.Kind, token.Value, token.LiteralType), Is.EqualTo((VbTokenKind.IntegerLiteral, (object)value, type)));
  }

  [TestCase("1.5", 1.5, VbLiteralType.Double)]
  [TestCase("1.5F", 1.5, VbLiteralType.Single)]
  [TestCase("2R", 2.0, VbLiteralType.Double)]
  [TestCase("1E3", 1000.0, VbLiteralType.Double)]
  [TestCase("2.5!", 2.5, VbLiteralType.Single)]
  public void Floating_literals(string text, double value, VbLiteralType type) {
    var token = Single(text);
    Assert.That((token.Kind, token.Value, token.LiteralType), Is.EqualTo((VbTokenKind.FloatingLiteral, (object)value, type)));
  }

  [TestCase("1.25D")]
  [TestCase("1.25@")]
  public void Decimal_literals(string text) {
    var token = Single(text);
    Assert.That((token.Kind, token.Value), Is.EqualTo((VbTokenKind.DecimalLiteral, (object)1.25m)));
  }

  [Test]
  public void String_doubles_quotes_and_accepts_typographic_quotes() {
    Assert.That(Single("\"say \"\"hi\"\"\"").Value, Is.EqualTo("say \"hi\""));
    Assert.That(Single("\u201Ctext\u201D").Value, Is.EqualTo("text"));
  }

  [Test]
  public void Character_literal() {
    var token = Single("\"x\"c");
    Assert.That((token.Kind, token.Value), Is.EqualTo((VbTokenKind.CharacterLiteral, (object)'x')));
  }

  [TestCase("#1/2/2000#", 2000, 1, 2, 0, 0)]
  [TestCase("#2000-01-02#", 2000, 1, 2, 0, 0)]
  [TestCase("#1/2/2000 3:04:05 PM#", 2000, 1, 2, 15, 4)]
  public void Date_literals(string text, int year, int month, int day, int hour, int minute) {
    var token = Single(text);
    Assert.That((token.Kind, token.Value), Is.EqualTo((VbTokenKind.DateLiteral, (object)new DateTime(year, month, day, hour, minute, minute == 4 ? 5 : 0))));
  }

  [Test]
  public void String_spans_line_breaks_as_Visual_Basic_14_allows() {
    var tokens = Tokens("x = \"one\r\ntwo \"\"q\"\"\"\r\ny = 1");
    Assert.That(tokens.Select(t => t.Kind), Is.EqualTo(new[] {
      VbTokenKind.Identifier, VbTokenKind.Punctuation, VbTokenKind.StringLiteral,
      VbTokenKind.Identifier, VbTokenKind.Punctuation, VbTokenKind.IntegerLiteral }));
    Assert.That((tokens[2].Value, tokens[2].Line, tokens[3].Line), Is.EqualTo(("one\r\ntwo \"q\"", 1, 3)));
  }

  [Test]
  public void Unterminated_string_ends_at_its_line_so_the_next_lines_still_read() {
    var tokens = Tokens("x = \"open\r\ny = 1");
    Assert.That(tokens.Select(t => t.Kind), Is.EqualTo(new[] {
      VbTokenKind.Identifier, VbTokenKind.Punctuation, VbTokenKind.Bad,
      VbTokenKind.Identifier, VbTokenKind.Punctuation, VbTokenKind.IntegerLiteral }));
  }

  [Test]
  public void Interpolated_string_keeps_its_holes() {
    var token = Single("$\"a{x,5:N2}b{{c}}\"");
    Assert.That(token.Kind, Is.EqualTo(VbTokenKind.InterpolatedString));
    var parts = token.Parts!;
    Assert.That(parts.Select(p => p.Text), Is.EqualTo(new[] { "a", null, "b{c}" }));
    Assert.That((parts[1].Alignment, parts[1].Format), Is.EqualTo(("5", "N2")));
  }

  [Test]
  public void Comments_are_trivia_of_the_next_token() {
    var tokens = VbLexer.Tokenize("x = 1 ' note\nREM old\ny = 2");
    var comments = tokens.SelectMany(t => t.Leading).Where(t => t.Kind == VbTriviaKind.Comment).ToList();
    Assert.That(comments, Has.Count.EqualTo(2));
    Assert.That(Tokens("x = 1 ' note\nREM old\ny = 2").Select(t => t.Text), Is.EqualTo(new[] { "x", "=", "1", "y", "=", "2" }));
  }

  [Test]
  public void Documentation_comment_is_its_own_trivia() {
    var tokens = VbLexer.Tokenize("''' <summary>x</summary>\nSub A()\nEnd Sub");
    Assert.That(tokens.SelectMany(t => t.Leading).Any(t => t.Kind == VbTriviaKind.DocumentationComment));
  }

  [Test]
  public void Explicit_continuation_removes_the_line_end() {
    var tokens = VbLexer.Tokenize("x = 1 + _\n    2");
    Assert.That(tokens.Count(t => t.Kind == VbTokenKind.EndOfLine), Is.Zero);
    Assert.That(tokens.SelectMany(t => t.Leading).Any(t => t.Kind == VbTriviaKind.LineContinuation));
  }

  [Test]
  public void Line_ends_stay_tokens_for_implicit_continuation() {
    var tokens = VbLexer.Tokenize("Foo(1,\n    2)");
    Assert.That(tokens.Count(t => t.Kind == VbTokenKind.EndOfLine), Is.EqualTo(1));
  }

  [Test]
  public void Full_width_punctuation_reads_as_its_ascii_sign() {
    const string text = "Foo\uFF08a\uFF0C 1\uFF09\uFF1Ax \uFF1C\uFF1D 2";
    var tokens = VbLexer.Tokenize(text);
    Assert.That(tokens.Where(t => t.Kind == VbTokenKind.Punctuation).Select(t => t.Text), Is.EqualTo(new[] { "(", ",", ")", "<=" }));
    Assert.That(tokens.Count(t => t.Kind == VbTokenKind.Colon), Is.EqualTo(1));
    Assert.That(VbLexer.FullText(text, tokens), Is.EqualTo(text));
  }

  [Test]
  public void Lines_and_columns_are_one_based() {
    var y = VbLexer.Tokenize("x = 1\n  y = 2").First(t => t.Identifier == "y");
    Assert.That((y.Line, y.Column), Is.EqualTo((2, 3)));
  }

  [Test]
  public void Symbolic_if_block_stays_in_the_token_stream() {
    var tokens = Tokens("#If DEBUG Then\nx = 1\n#End If");
    Assert.That(tokens.Select(t => t.Text), Is.EqualTo(new[] { "x", "=", "1" }));
  }

  [Test]
  public void Evaluated_if_excludes_the_false_branch() {
    var options = new VbLexerOptions { Constants = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) { ["_MyType"] = "WindowsForms" } };
    var tokens = VbLexer.Tokenize("#If _MyType = \"Console\" Then\nx = 1\n#Else\ny = 2\n#End If", options)
      .Where(t => t.Kind is not (VbTokenKind.EndOfLine or VbTokenKind.EndOfFile));
    Assert.That(tokens.Select(t => t.Text), Is.EqualTo(new[] { "y", "=", "2" }));
  }

  [TestCase("Module M\r\n    Sub A() ' c\r\n        x = &H1F + 1.5D & \"s\"\"\" ' t\r\n    End Sub\r\nEnd Module\r\n")]
  [TestCase("#Region \"R\"\n''' doc\nDim a = $\"{1}\" : Dim b = #1/1/2000# _\n  ' tail\n#End Region")]
  [TestCase("x = 1 REM comment\n#If A Then\nfoo\n#Else\nbar\n#End If\n")]
  public void Full_text_round_trips(string text)
    => Assert.That(VbLexer.FullText(text, VbLexer.Tokenize(text)), Is.EqualTo(text));
}
