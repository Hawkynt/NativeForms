using System.Collections.Specialized;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The data object model (#764, PRD §8): <see cref="DataObject"/> as Windows Forms' <c>DataStore</c> answers — by the exact
/// format name, then, when converting is allowed, by its other names — the typed and text-format accessors, file lists and
/// audio, <see cref="DataFormats.GetFormat(string)"/> numbering, the default members of <see cref="IDataObject"/>,
/// <see cref="IDropTarget"/> on every control, and <see cref="DragDropEffects.Scroll"/>.
/// </summary>
[TestFixture]
internal sealed partial class DataObjectTests {
  private sealed class Payload;

  /// <summary>An <see cref="IDataObject"/> that implements only the four members it must.</summary>
  private sealed partial class MinimalData : IDataObject {
    private readonly Dictionary<string, object> _store = new(StringComparer.OrdinalIgnoreCase);

    public object? GetData(string format) => _store.GetValueOrDefault(format);
    public bool GetDataPresent(string format) => _store.ContainsKey(format);
    public string[] GetFormats() => [.. _store.Keys];
    public void SetData(string format, object data) => _store[format] = data;
  }

  [Test]
  public void Given_text_stored_with_converting_when_read_under_another_text_name_then_it_is_found_only_while_converting() {
    var data = new DataObject();
    data.SetData(DataFormats.Text, "cat");

    Assert.Multiple(() => {
      Assert.That(data.GetData(DataFormats.UnicodeText), Is.EqualTo("cat"));
      Assert.That(data.GetData(DataFormats.StringFormat), Is.EqualTo("cat"));
      Assert.That(data.GetData(DataFormats.UnicodeText, false), Is.Null);
      Assert.That(data.GetDataPresent(DataFormats.UnicodeText), Is.True);
      Assert.That(data.GetDataPresent(DataFormats.UnicodeText, false), Is.False);
      Assert.That(data.GetFormats(false), Is.EqualTo(new[] { DataFormats.Text }));
      Assert.That(data.GetFormats(true), Is.EqualTo(new[] { DataFormats.Text, DataFormats.StringFormat, DataFormats.UnicodeText }));
      Assert.That(data.GetData("TEXT"), Is.EqualTo("cat"), "names ignore case");
    });
  }

  [Test]
  public void Given_data_stored_without_converting_when_listed_then_it_offers_only_its_own_name_and_a_converting_read_still_finds_it() {
    var data = new DataObject();
    data.SetData(DataFormats.UnicodeText, false, "cat");

    Assert.Multiple(() => {
      Assert.That(data.GetData(DataFormats.UnicodeText), Is.EqualTo("cat"));
      Assert.That(data.GetData(DataFormats.Text, false), Is.Null);
      Assert.That(data.GetData(DataFormats.Text), Is.EqualTo("cat"), "the reader asked to convert, as in Windows Forms");
      Assert.That(data.GetDataPresent(DataFormats.Text), Is.False, "presence follows the offered formats");
      Assert.That(data.GetFormats(true), Is.EqualTo(new[] { DataFormats.UnicodeText }));
    });
  }

  [Test]
  public void Given_an_object_stored_by_itself_when_read_by_its_type_then_the_same_object_comes_back() {
    var data = new DataObject();
    var payload = new Payload();
    data.SetData(payload);

    Assert.Multiple(() => {
      Assert.That(data.GetData(typeof(Payload)), Is.SameAs(payload));
      Assert.That(data.GetDataPresent(typeof(Payload)), Is.True);
      Assert.That(data.TryGetData(out Payload? typed), Is.True);
      Assert.That(typed, Is.SameAs(payload));
      Assert.That(data.TryGetData(typeof(Payload).FullName!, out string? wrong), Is.False);
      Assert.That(wrong, Is.Null);
    });
  }

  [Test]
  public void Given_a_type_as_the_format_when_stored_then_it_is_kept_under_the_types_full_name() {
    var data = new DataObject();
    data.SetData(typeof(Payload), "under the type");

    Assert.That(data.GetData(typeof(Payload).FullName!), Is.EqualTo("under the type"));
  }

  [Test]
  public void Given_text_in_each_text_format_when_read_then_each_format_keeps_its_own() {
    var data = new DataObject();
    data.SetText(@"{\rtf1 cat}", TextDataFormat.Rtf);
    data.SetText("<b>cat</b>", TextDataFormat.Html);
    data.SetText("a,b", TextDataFormat.CommaSeparatedValue);

    Assert.Multiple(() => {
      Assert.That(data.GetText(TextDataFormat.Rtf), Is.EqualTo(@"{\rtf1 cat}"));
      Assert.That(data.GetData(DataFormats.Rtf), Is.EqualTo(@"{\rtf1 cat}"));
      Assert.That(data.GetText(TextDataFormat.Html), Is.EqualTo("<b>cat</b>"));
      Assert.That(data.GetText(TextDataFormat.CommaSeparatedValue), Is.EqualTo("a,b"));
      Assert.That(data.ContainsText(TextDataFormat.Rtf), Is.True);
      Assert.That(data.ContainsText(TextDataFormat.UnicodeText), Is.False);
      Assert.That(data.GetText(TextDataFormat.Text), Is.Empty);
      Assert.That(() => data.GetText((TextDataFormat)7), Throws.InstanceOf<System.ComponentModel.InvalidEnumArgumentException>());
    });
  }

  [Test]
  public void Given_plain_text_when_stored_then_both_text_names_hold_it_as_before() {
    var data = new DataObject("cat");

    Assert.Multiple(() => {
      Assert.That(data.GetText(), Is.EqualTo("cat"));
      Assert.That(data.GetText(TextDataFormat.Text), Is.EqualTo("cat"));
      Assert.That(data.GetText(TextDataFormat.UnicodeText), Is.EqualTo("cat"));
      Assert.That(data.ContainsText(), Is.True);
    });
  }

  [Test]
  public void Given_a_file_list_when_stored_then_it_is_the_string_array_a_drop_carries() {
    var data = new DataObject();
    var files = new StringCollection { "/a/one.txt", "/a/two.txt" };
    data.SetFileDropList(files);

    Assert.Multiple(() => {
      Assert.That(data.ContainsFileDropList(), Is.True);
      Assert.That(data.GetData(DataFormats.FileDrop), Is.EqualTo(new[] { "/a/one.txt", "/a/two.txt" }));
      Assert.That(data.GetData("FileNameW"), Is.EqualTo(new[] { "/a/one.txt", "/a/two.txt" }), "the shell's other name for it");
      Assert.That(data.GetFileDropList().Cast<string>(), Is.EqualTo(new[] { "/a/one.txt", "/a/two.txt" }));
      Assert.That(new DataObject().GetFileDropList(), Is.Empty);
    });
  }

  [Test]
  public void Given_audio_bytes_when_stored_then_the_audio_stream_reads_them() {
    var data = new DataObject();
    data.SetAudio([1, 2, 3]);

    using var copy = new MemoryStream();
    data.GetAudioStream()!.CopyTo(copy);
    Assert.Multiple(() => {
      Assert.That(data.ContainsAudio(), Is.True);
      Assert.That(copy.ToArray(), Is.EqualTo(new byte[] { 1, 2, 3 }));
      Assert.That(new DataObject().GetAudioStream(), Is.Null);
    });
  }

  [Test]
  public void Given_data_stored_as_JSON_when_read_back_typed_then_this_process_gets_the_object_itself() {
    var data = new DataObject();
    var payload = new Payload();
    data.SetDataAsJson("cats", payload);
    data.SetDataAsJson(42);

    Assert.Multiple(() => {
      Assert.That(data.TryGetData("cats", out Payload? read), Is.True);
      Assert.That(read, Is.SameAs(payload));
      Assert.That(data.TryGetData(out int number), Is.True);
      Assert.That(number, Is.EqualTo(42));
#if NET9_0_OR_GREATER
      Assert.That(data.TryGetData("cats", _ => null, false, out Payload? resolved), Is.True);
      Assert.That(resolved, Is.SameAs(payload));
#endif
    });
  }

  [Test]
  public void Given_another_data_object_when_wrapped_then_every_format_is_carried_over() {
    var inner = new DataObject();
    inner.SetData("Custom", 7);
    inner.SetText("cat");

    var outer = new DataObject(inner);

    Assert.Multiple(() => {
      Assert.That(outer.GetData("Custom"), Is.EqualTo(7));
      Assert.That(outer.GetText(), Is.EqualTo("cat"));
    });
  }

  [Test]
  public void Given_a_minimal_data_object_when_its_default_members_are_used_then_they_fall_back_to_the_four_it_implements() {
    IDataObject data = new MinimalData();
    data.SetData(new Payload());
    data.SetData("Format", true, "converted");
    data.SetData(typeof(int), 5);

    Assert.Multiple(() => {
      Assert.That(data.GetData(typeof(Payload)), Is.InstanceOf<Payload>());
      Assert.That(data.GetDataPresent(typeof(Payload)), Is.True);
      Assert.That(data.GetData("Format", false), Is.EqualTo("converted"));
      Assert.That(data.GetDataPresent("Format", false), Is.True);
      Assert.That(data.GetFormats(true), Has.Length.EqualTo(3));
      Assert.That(data.TryGetData(typeof(int).FullName!, out int five), Is.True);
      Assert.That(five, Is.EqualTo(5));
      Assert.That(data.TryGetData(out Payload? typed), Is.True);
      Assert.That(typed, Is.Not.Null);
      Assert.That(data.TryGetData("Format", true, out int none), Is.False);
      Assert.That(none, Is.Zero);
    });
  }

  [Test]
  public void Given_the_standard_formats_when_looked_up_then_they_carry_the_Win32_numbers() {
    Assert.Multiple(() => {
      Assert.That(DataFormats.GetFormat(DataFormats.Text).Id, Is.EqualTo(1));
      Assert.That(DataFormats.GetFormat(DataFormats.Bitmap).Id, Is.EqualTo(2));
      Assert.That(DataFormats.GetFormat(DataFormats.Dib).Id, Is.EqualTo(8));
      Assert.That(DataFormats.GetFormat(DataFormats.WaveAudio).Id, Is.EqualTo(12));
      Assert.That(DataFormats.GetFormat(DataFormats.UnicodeText).Id, Is.EqualTo(13));
      Assert.That(DataFormats.GetFormat(DataFormats.FileDrop).Id, Is.EqualTo(15));
      Assert.That(DataFormats.GetFormat(DataFormats.Locale).Id, Is.EqualTo(16));
      Assert.That(DataFormats.GetFormat("unicodetext"), Is.SameAs(DataFormats.GetFormat(DataFormats.UnicodeText)));
      Assert.That(DataFormats.GetFormat(13).Name, Is.EqualTo(DataFormats.UnicodeText));
      Assert.That(DataFormats.GetFormat(0x1_0001).Name, Is.EqualTo(DataFormats.Text), "only the low 16 bits count");
    });
  }

  [Test]
  public void Given_a_new_format_name_when_looked_up_twice_then_it_is_registered_once_in_the_registered_range() {
    var name = "NativeForms.Tests." + Guid.NewGuid();

    var first = DataFormats.GetFormat(name);
    var again = DataFormats.GetFormat(name.ToUpperInvariant());

    Assert.Multiple(() => {
      Assert.That(first.Name, Is.EqualTo(name));
      Assert.That(first.Id, Is.GreaterThanOrEqualTo(0xC000));
      Assert.That(again, Is.SameAs(first));
      Assert.That(DataFormats.GetFormat(first.Id), Is.SameAs(first));
      Assert.That(() => DataFormats.GetFormat(" "), Throws.ArgumentException);
    });
  }

  [Test]
  public void Given_a_control_as_a_drop_target_when_its_interface_is_called_then_the_drag_events_are_raised() {
    var control = new Label();
    var events = new List<string>();
    control.DragEnter += (_, _) => events.Add("enter");
    control.DragOver += (_, _) => events.Add("over");
    control.DragLeave += (_, _) => events.Add("leave");
    control.DragDrop += (_, _) => events.Add("drop");
    IDropTarget target = control;
    var e = new DragEventArgs("cat", DragDropEffects.Copy, 0, 0);

    target.OnDragEnter(e);
    target.OnDragOver(e);
    target.OnDragLeave(EventArgs.Empty);
    target.OnDragDrop(e);

    Assert.That(events, Is.EqualTo(new[] { "enter", "over", "leave", "drop" }));
  }

  [Test]
  public void Given_the_one_argument_item_drag_constructor_when_created_then_it_drags_no_particular_item() {
    var e = new ItemDragEventArgs(MouseButtons.Right);

    Assert.Multiple(() => {
      Assert.That(e.Button, Is.EqualTo(MouseButtons.Right));
      Assert.That(e.Item, Is.Null);
    });
  }

  [Test]
  public void Given_the_scroll_effect_when_converted_for_OLE_then_it_is_DROPEFFECT_SCROLL_both_ways() {
    Assert.Multiple(() => {
      Assert.That(unchecked((uint)DragDropEffects.Scroll), Is.EqualTo(0x80000000u));
      Assert.That(Win32FileDragSource.ToDropEffect(DragDropEffects.Copy | DragDropEffects.Scroll), Is.EqualTo(0x80000001u));
      Assert.That(Win32FileDragSource.ToEffects(0x80000002u), Is.EqualTo(DragDropEffects.Move | DragDropEffects.Scroll));
      Assert.That(Win32FileDragSource.ToEffects(0x40u), Is.EqualTo(DragDropEffects.None), "unknown bits are dropped");
    });
  }

  [Test]
  public void Given_a_data_object_seen_as_an_ITypedDataObject_when_read_then_every_overload_returns_the_typed_value() {
    var data = new DataObject();
    data.SetData(DataFormats.Text, "cat");
    data.SetData(new Uri("https://example.org/"));
    ITypedDataObject typed = data;

    var byType = typed.TryGetData(out Uri? uri);
    var byFormat = typed.TryGetData(DataFormats.Text, out string? text);
    var converted = typed.TryGetData(DataFormats.UnicodeText, true, out string? unicode);
#if NET9_0_OR_GREATER
    var resolved = typed.TryGetData(DataFormats.Text, static _ => null, false, out string? viaResolver);
#endif
    var wrongType = typed.TryGetData(DataFormats.Text, out Uri? _);

    Assert.Multiple(() => {
      Assert.That(byType && uri == new Uri("https://example.org/"), Is.True);
      Assert.That(byFormat && text == "cat", Is.True);
      Assert.That(converted && unicode == "cat", Is.True, "autoConvert finds text under its other names");
#if NET9_0_OR_GREATER
      Assert.That(resolved && viaResolver == "cat", Is.True);
#endif
      Assert.That(wrongType, Is.False);
    });
  }
}
