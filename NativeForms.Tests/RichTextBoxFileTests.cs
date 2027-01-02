using System.ComponentModel;
using System.Text;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Tests;

/// <summary><see cref="RichTextBox.LoadFile(Stream, RichTextBoxStreamType)"/>, <see cref="RichTextBox.SaveFile(Stream, RichTextBoxStreamType)"/> and their file overloads (#766).</summary>
[TestFixture]
internal sealed class RichTextBoxFileTests {
  private const string Document = @"{\rtf1\ansi\deff0{\fonttbl{\f0\fnil;}}\pard\ql {\b bold} and plain}";

  private string _directory = null!;

  [SetUp]
  public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("nf-rtf-").FullName;

  [TearDown]
  public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

  private static HeadlessBackend Realize(RichTextBox box) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    return backend;
  }

  private static MemoryStream Bytes(string text, Encoding encoding) => new(encoding.GetBytes(text));

  [Test]
  public void The_stream_types_have_the_WinForms_values()
    => Assert.That(
      new[] { RichTextBoxStreamType.RichText, RichTextBoxStreamType.PlainText, RichTextBoxStreamType.RichNoOleObjs, RichTextBoxStreamType.TextTextOleObjs, RichTextBoxStreamType.UnicodePlainText }.Select(static t => (int)t),
      Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));

  [Test]
  public void Loading_rich_text_from_a_stream_takes_the_document_with_its_format() {
    var box = new RichTextBox();
    Realize(box);

    box.LoadFile(Bytes(Document, Encoding.ASCII), RichTextBoxStreamType.RichText);

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("bold and plain"));
      Assert.That(RtfSerializer.Parse(box.Rtf).Paragraphs.Single().Runs[0].Style, Is.EqualTo(FontStyle.Bold));
    });
  }

  [Test]
  public void Loading_rich_text_that_is_not_rtf_throws_and_keeps_the_content() {
    var box = new RichTextBox { Text = "kept" };

    Assert.Multiple(() => {
      Assert.That(() => box.LoadFile(Bytes("plain words", Encoding.ASCII), RichTextBoxStreamType.RichText), Throws.ArgumentException);
      Assert.That(box.Text, Is.EqualTo("kept"));
    });
  }

  [Test]
  public void Loading_plain_text_takes_it_as_it_is_even_when_it_looks_like_rtf() {
    var box = new RichTextBox();

    box.LoadFile(Bytes("{\\rtf1 not parsed}\r\nsecond ü", Encoding.UTF8), RichTextBoxStreamType.PlainText);

    Assert.That(box.Text, Is.EqualTo("{\\rtf1 not parsed}\nsecond ü"));
  }

  [Test]
  public void Loading_plain_text_reads_a_byte_order_mark_and_falls_back_to_latin_1() {
    var unicode = new RichTextBox();
    var latin = new RichTextBox();

    unicode.LoadFile(new MemoryStream([.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("wide ß")]), RichTextBoxStreamType.PlainText);
    latin.LoadFile(new MemoryStream([(byte)'c', (byte)'a', (byte)'f', 0xE9]), RichTextBoxStreamType.PlainText);

    Assert.Multiple(() => {
      Assert.That(unicode.Text, Is.EqualTo("wide ß"));
      Assert.That(latin.Text, Is.EqualTo("café"));
    });
  }

  [Test]
  public void Loading_unicode_plain_text_reads_utf_16_with_or_without_a_byte_order_mark() {
    var bare = new RichTextBox();
    var marked = new RichTextBox();

    bare.LoadFile(Bytes("ünï", Encoding.Unicode), RichTextBoxStreamType.UnicodePlainText);
    marked.LoadFile(new MemoryStream([.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("ünï")]), RichTextBoxStreamType.UnicodePlainText);

    Assert.Multiple(() => {
      Assert.That(bare.Text, Is.EqualTo("ünï"));
      Assert.That(marked.Text, Is.EqualTo("ünï"));
    });
  }

  [Test]
  public void Loading_reads_the_stream_from_its_position_and_leaves_it_open() {
    var box = new RichTextBox();
    var stream = Bytes("skip|kept", Encoding.ASCII);
    stream.Position = 5;

    box.LoadFile(stream, RichTextBoxStreamType.PlainText);

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("kept"));
      Assert.That(stream.CanRead, Is.True);
    });
  }

  [Test]
  public void Saving_rich_text_writes_the_document_and_no_ole_objects_writes_the_same() {
    var box = new RichTextBox { Rtf = Document };
    Realize(box);
    var rich = new MemoryStream();
    var noObjects = new MemoryStream();

    box.SaveFile(rich, RichTextBoxStreamType.RichText);
    box.SaveFile(noObjects, RichTextBoxStreamType.RichNoOleObjs);

    var written = Encoding.ASCII.GetString(rich.ToArray());
    Assert.Multiple(() => {
      Assert.That(written, Is.EqualTo(box.Rtf));
      Assert.That(noObjects.ToArray(), Is.EqualTo(rich.ToArray()));
      Assert.That(rich.CanWrite, Is.True);
    });
  }

  [Test]
  public void Saving_plain_text_writes_utf_8_without_a_mark_and_unicode_writes_utf_16() {
    var box = new RichTextBox { Text = "a\nü" };
    var plain = new MemoryStream();
    var unicode = new MemoryStream();
    var objects = new MemoryStream();

    box.SaveFile(plain, RichTextBoxStreamType.PlainText);
    box.SaveFile(unicode, RichTextBoxStreamType.UnicodePlainText);
    box.SaveFile(objects, RichTextBoxStreamType.TextTextOleObjs);

    Assert.Multiple(() => {
      Assert.That(plain.ToArray(), Is.EqualTo(Encoding.UTF8.GetBytes("a\nü")));
      Assert.That(unicode.ToArray(), Is.EqualTo(Encoding.Unicode.GetBytes("a\nü")));
      Assert.That(objects.ToArray(), Is.EqualTo(plain.ToArray()));
    });
  }

  [Test]
  public void A_file_round_trips_and_the_one_argument_overloads_mean_rich_text() {
    var path = Path.Combine(_directory, "doc.rtf");
    var source = new RichTextBox { Rtf = Document };
    var target = new RichTextBox();

    source.SaveFile(path);
    target.LoadFile(path);

    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(path), Does.StartWith(@"{\rtf1"));
      Assert.That(target.Text, Is.EqualTo("bold and plain"));
      Assert.That(RtfSerializer.Parse(target.Rtf).Paragraphs.Single().Runs[0].Style, Is.EqualTo(FontStyle.Bold));
    });
  }

  [Test]
  public void A_file_saved_as_plain_text_loads_back_as_plain_text() {
    var path = Path.Combine(_directory, "doc.txt");
    var source = new RichTextBox { Text = "line one\nline two" };
    var target = new RichTextBox();

    source.SaveFile(path, RichTextBoxStreamType.PlainText);
    target.LoadFile(path, RichTextBoxStreamType.PlainText);

    Assert.That(target.Text, Is.EqualTo("line one\nline two"));
  }

  [Test]
  public void Saving_replaces_an_existing_file() {
    var path = Path.Combine(_directory, "doc.txt");
    File.WriteAllText(path, "a much longer previous content");

    new RichTextBox { Text = "short" }.SaveFile(path, RichTextBoxStreamType.PlainText);

    Assert.That(File.ReadAllText(path), Is.EqualTo("short"));
  }

  [Test]
  public void An_undefined_stream_type_throws_an_invalid_enum_argument_exception() {
    var box = new RichTextBox();

    Assert.Multiple(() => {
      Assert.That(() => box.LoadFile(new MemoryStream(), (RichTextBoxStreamType)9), Throws.TypeOf<InvalidEnumArgumentException>());
      Assert.That(() => box.SaveFile(new MemoryStream(), (RichTextBoxStreamType)9), Throws.TypeOf<InvalidEnumArgumentException>());
    });
  }

  [Test]
  public void Null_paths_and_streams_throw() {
    var box = new RichTextBox();

    Assert.Multiple(() => {
      Assert.That(() => box.LoadFile((string)null!), Throws.ArgumentNullException);
      Assert.That(() => box.LoadFile((Stream)null!, RichTextBoxStreamType.RichText), Throws.ArgumentNullException);
      Assert.That(() => box.SaveFile((string)null!), Throws.ArgumentNullException);
      Assert.That(() => box.SaveFile((Stream)null!, RichTextBoxStreamType.RichText), Throws.ArgumentNullException);
    });
  }
}
