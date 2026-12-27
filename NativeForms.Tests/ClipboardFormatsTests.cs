using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Text;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The clipboard beyond text and images (#764, PRD §8): text formats, files, audio and named formats placed at once
/// through <see cref="IPlatformBackend.SetClipboardContent"/>, read back from what another application placed, objects
/// kept in this process for as long as the clipboard holds its content, and the retries of
/// <see cref="Clipboard.SetDataObject(object, bool, int, int)"/>. The headless backend stands in for the platform.
/// </summary>
[TestFixture]
internal sealed class ClipboardFormatsTests {
  private sealed class Payload;

  private static HeadlessBackend Run(Action<HeadlessBackend> action, bool carries = true) {
    var backend = new HeadlessBackend { CarriesClipboardContent = carries };
    backend.RunAction = () => action(backend);
    Application.Run(new Form(), backend);
    return backend;
  }

  private static string Utf8(byte[] bytes) => Encoding.UTF8.GetString(bytes);

  [Test]
  public void Given_rich_text_when_set_then_the_platform_gets_it_in_UTF8_and_it_reads_back_in_its_format_only() {
    string? rtf = null, html = null;
    bool containsRtf = false, containsHtml = true;
    var backend = Run(_ => {
      Clipboard.SetText(@"{\rtf1 Kätzchen}", TextDataFormat.Rtf);
      rtf = Clipboard.GetText(TextDataFormat.Rtf);
      html = Clipboard.GetText(TextDataFormat.Html);
      containsRtf = Clipboard.ContainsText(TextDataFormat.Rtf);
      containsHtml = Clipboard.ContainsText(TextDataFormat.Html);
    });

    var placed = backend.ClipboardContents.Single();
    Assert.Multiple(() => {
      Assert.That(Utf8(placed.Formats.Single(f => f.Key == DataFormats.Rtf).Value), Is.EqualTo(@"{\rtf1 Kätzchen}"));
      Assert.That(placed.Formats.Select(f => f.Key), Does.Contain(Clipboard.OwnerFormat));
      Assert.That(placed.Text, Is.Null, "rich text is not plain text");
      Assert.That(rtf, Is.EqualTo(@"{\rtf1 Kätzchen}"));
      Assert.That(html, Is.Empty);
      Assert.That(containsRtf, Is.True);
      Assert.That(containsHtml, Is.False);
    });
  }

  [Test]
  public void Given_formats_another_application_placed_when_read_then_text_formats_are_strings_and_others_streams() {
    object? html = null, custom = null, files = null;
    Run(backend => {
      backend.ClipboardFormats[DataFormats.Html] = Encoding.UTF8.GetBytes("<b>cat</b>\0");
      backend.ClipboardFormats["Custom"] = [1, 2, 3];
      backend.ClipboardFiles = ["/tmp/a.txt"];
      html = Clipboard.GetData(DataFormats.Html);
      custom = Clipboard.GetData("Custom");
      files = Clipboard.GetFileDropList().Cast<string>().ToArray();
    });

    Assert.Multiple(() => {
      Assert.That(html, Is.EqualTo("<b>cat</b>"));
      Assert.That(((MemoryStream)custom!).ToArray(), Is.EqualTo(new byte[] { 1, 2, 3 }));
      Assert.That(files, Is.EqualTo(new[] { "/tmp/a.txt" }));
    });
  }

  [Test]
  public void Given_an_object_placed_by_this_process_when_read_back_then_it_is_the_same_object_until_another_application_replaces_it() {
    var payload = new Payload();
    object? before = null, after = null;
    bool present = false, typed = false;
    var backend = Run(backend => {
      Clipboard.SetData("Cats", payload);
      before = Clipboard.GetData("Cats");
      present = Clipboard.ContainsData("Cats");
      typed = Clipboard.TryGetData("Cats", out Payload? _);
      backend.ClipboardFormats.Clear(); // another application copies something
      backend.ClipboardFormats["Other"] = [1];
      after = Clipboard.GetData("Cats");
    });

    Assert.Multiple(() => {
      Assert.That(before, Is.SameAs(payload));
      Assert.That(present, Is.True);
      Assert.That(typed, Is.True);
      Assert.That(after, Is.Null);
      Assert.That(backend.ClipboardContents.Single().Formats.Select(f => f.Key), Is.EqualTo(new[] { Clipboard.OwnerFormat }),
          "an object only this process knows is not offered to others");
    });
  }

  [Test]
  public void Given_bytes_strings_and_streams_under_names_when_placed_then_other_applications_get_their_bytes() {
    var backend = Run(_ => {
      var data = new DataObject();
      data.SetData("Bytes", new byte[] { 9, 8 });
      data.SetData("Name", "Kater");
      var stream = new MemoryStream([7, 6, 5]) { Position = 2 };
      data.SetData("Stream", stream);
      Clipboard.SetDataObject(data);
    });

    var formats = backend.ClipboardContents.Single().Formats.ToDictionary(f => f.Key, f => f.Value);
    Assert.Multiple(() => {
      Assert.That(formats["Bytes"], Is.EqualTo(new byte[] { 9, 8 }));
      Assert.That(Utf8(formats["Name"]), Is.EqualTo("Kater"));
      Assert.That(formats["Stream"], Is.EqualTo(new byte[] { 7, 6, 5 }), "the whole stream, from its start");
    });
  }

  [Test]
  public void Given_a_file_list_when_set_then_the_platform_gets_the_files_and_bad_lists_are_refused() {
    string[]? read = null;
    bool contains = false;
    Exception? empty = null, relative = null;
    var root = Path.GetFullPath(Path.GetTempPath());
    var backend = Run(_ => {
      Clipboard.SetFileDropList([Path.Combine(root, "a.txt"), Path.Combine(root, "b.txt")]);
      read = Clipboard.GetFileDropList().Cast<string>().ToArray();
      contains = Clipboard.ContainsFileDropList();
      empty = Catch(() => Clipboard.SetFileDropList([]));
      relative = Catch(() => Clipboard.SetFileDropList(["relative.txt"]));
    });

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardContents.Single().Files, Is.EqualTo(new[] { Path.Combine(root, "a.txt"), Path.Combine(root, "b.txt") }));
      Assert.That(read, Is.EqualTo(new[] { Path.Combine(root, "a.txt"), Path.Combine(root, "b.txt") }));
      Assert.That(contains, Is.True);
      Assert.That(empty, Is.InstanceOf<ArgumentException>());
      Assert.That(relative, Is.InstanceOf<ArgumentException>());
    });
  }

  [Test]
  public void Given_audio_when_set_then_it_goes_out_as_WaveAudio_and_reads_back() {
    byte[]? read = null;
    bool contains = false;
    var backend = Run(_ => {
      Clipboard.SetAudio([1, 2, 3, 4]);
      contains = Clipboard.ContainsAudio();
      using var copy = new MemoryStream();
      Clipboard.GetAudioStream()!.CopyTo(copy);
      read = copy.ToArray();
    });

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardContents.Single().Formats.Single(f => f.Key == DataFormats.WaveAudio).Value, Is.EqualTo(new byte[] { 1, 2, 3, 4 }));
      Assert.That(contains, Is.True);
      Assert.That(read, Is.EqualTo(new byte[] { 1, 2, 3, 4 }));
    });
  }

  [Test]
  public void Given_a_busy_clipboard_when_set_then_it_is_retried_and_gives_up_with_an_ExternalException() {
    Exception? gaveUp = null, negative = null;
    var backend = Run(backend => {
      backend.ClipboardBusyFor = 2;
      Clipboard.SetDataObject("first", true, 2, 0);
      backend.ClipboardBusyFor = 5;
      gaveUp = Catch(() => Clipboard.SetDataObject("second", true, 1, 0));
      negative = Catch(() => Clipboard.SetDataObject("third", true, -1, 0));
    });

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardContents.Select(c => c.Text), Is.EqualTo(new[] { "first" }));
      Assert.That(gaveUp, Is.InstanceOf<ExternalException>());
      Assert.That(negative, Is.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Given_data_placed_as_JSON_when_read_typed_then_this_process_gets_the_object_itself() {
    var payload = new Payload();
    Payload? read = null;
    bool found = false, wrongType = true;
    Run(_ => {
      Clipboard.SetDataAsJson("cats", payload);
      found = Clipboard.TryGetData("cats", out read);
      wrongType = Clipboard.TryGetData("cats", out string? _);
    });

    Assert.Multiple(() => {
      Assert.That(found, Is.True);
      Assert.That(read, Is.SameAs(payload));
      Assert.That(wrongType, Is.False);
    });
  }

  [Test]
  public void Given_the_data_object_this_process_placed_when_asked_then_it_comes_back_and_a_foreign_one_is_read_out() {
    var placed = new DataObject();
    placed.SetText("cat");
    IDataObject? own = null, foreign = null;
    Run(backend => {
      Clipboard.SetDataObject(placed);
      own = Clipboard.GetDataObject();
      backend.ClipboardFormats.Clear();
      backend.ClipboardText = "dog";
      backend.ClipboardFormats[DataFormats.Rtf] = Encoding.UTF8.GetBytes(@"{\rtf1 dog}");
      foreign = Clipboard.GetDataObject();
    });

    Assert.Multiple(() => {
      Assert.That(own, Is.SameAs(placed));
      Assert.That(foreign!.GetData(DataFormats.Text), Is.EqualTo("dog"));
      Assert.That(foreign.GetData(DataFormats.Rtf), Is.EqualTo(@"{\rtf1 dog}"));
    });
  }

  [Test]
  public void Given_a_backend_that_places_only_text_when_a_data_object_is_set_then_its_text_goes_out_as_before() {
    var backend = Run(_ => {
      var data = new DataObject();
      data.SetText("cat");
      data.SetText(@"{\rtf1 cat}", TextDataFormat.Rtf);
      Clipboard.SetDataObject(data);
    }, carries: false);

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts, Is.EqualTo(new[] { "cat" }));
      Assert.That(backend.ClipboardContents, Is.Empty);
    });
  }

  private static Exception? Catch(Action action) {
    try {
      action();
      return null;
    } catch (Exception exception) {
      return exception;
    }
  }
}
