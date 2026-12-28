using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The runtime API seams (#471) on real GTK: monitors, metrics, the keyboard and pointer state, DoEvents, Idle,
/// clipboard images, Activate and SendKeys into a native entry, observed from inside a running loop.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class GtkRuntimeApiTests {
  private static string? _skipReason;
  private static Observations? _observed;

  private sealed class Observations {
    public int Screens;
    public bool PrimaryFirst;
    public Rectangle PrimaryWorkingArea;
    public Size PrimaryBounds;
    public int DoubleClickTime;
    public Keys Modifiers;
    public MouseButtons Buttons;
    public int IdleCount;
    public Size? ClipboardImage;
    public bool HadImageAfterClear;
    public string? RichText;
    public string[]? Files;
    public byte[]? Custom;
    public object? Owned;
    public string? PlainNextToRichText;
    public string? Typed;
    public List<int> FilteredWhileTyping = [];
    public string? Shifted;
    public string? AfterSelectAllAndDelete;
    public string? TypedBesideAnotherBackendsForm;
    public bool DoEventsRan;
    public string? Failure;
  }

  [OneTimeSetUp]
  public void RunTheFormOnce() {
    if (!OperatingSystem.IsLinux()) {
      _skipReason = "GTK is only exercised on Linux.";
      return;
    }

    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))) {
      _skipReason = "No DISPLAY: these assertions need a real GTK loop.";
      return;
    }

    BackendRegistry.Clear();
    BackendRegistry.Register(new GtkBackend());
    var observed = new Observations();
    var form = new Form { Text = "runtime", Width = 300, Height = 200 };
    var box = new TextBox { Bounds = new(10, 10, 200, 24) };
    form.Controls.Add(box);
    void OnIdle(object? sender, EventArgs e) => ++observed.IdleCount;

    var timer = new Timer { Interval = 400 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        var screens = Screen.AllScreens;
        observed.Screens = screens.Length;
        observed.PrimaryFirst = screens[0].Primary;
        observed.PrimaryWorkingArea = Screen.PrimaryScreen.WorkingArea;
        observed.PrimaryBounds = Screen.PrimaryScreen.Bounds.Size;
        observed.DoubleClickTime = SystemInformation.DoubleClickTime;
        observed.Modifiers = Control.ModifierKeys;
        observed.Buttons = Control.MouseButtons;

        var pixels = new int[4 * 3];
        Array.Fill(pixels, unchecked((int)0xFF3366CC));
        using var image = Application.Current!.CreateImage(4, 3, pixels);
        Clipboard.SetImage(image);
        using (var read = Clipboard.GetImage())
          observed.ClipboardImage = read is null ? null : new Size(read.Width, read.Height);
        Clipboard.Clear();
        observed.HadImageAfterClear = Clipboard.ContainsImage();

        // Every part of one data object through gtk_clipboard_set_with_data, read back through the selection (#764).
        var data = new DataObject();
        data.SetText("plain");
        data.SetText(@"{\rtf1 rich}", TextDataFormat.Rtf);
        data.SetData("Custom", new byte[] { 1, 2, 3 });
        data.SetData("Owned", observed);
        Clipboard.SetDataObject(data);
        observed.PlainNextToRichText = Clipboard.GetText();
        observed.RichText = Clipboard.GetText(TextDataFormat.Rtf);
        observed.Custom = Application.Current.GetClipboardFormat("Custom");
        observed.Owned = Clipboard.GetData("Owned");
        Clipboard.SetFileDropList(["/tmp/one file.txt", "/tmp/two.txt"]);
        observed.Files = Application.Current.GetClipboardFiles();
        Clipboard.Clear();

        form.Activate();
        box.Focus();
        Application.DoEvents();
        var filter = new KeyRecorder();
        Application.AddMessageFilter(filter);
        try {
          SendKeys.SendWait("ok");
        } finally {
          Application.RemoveMessageFilter(filter);
        }

        observed.Typed = box.Text;
        observed.FilteredWhileTyping = filter.Seen;

        // Shift through the keymap, and Control+A as GTK's own key binding of the entry: real keystrokes, not text.
        box.Text = "";
        SendKeys.SendWait("+ab");
        observed.Shifted = box.Text;
        SendKeys.SendWait("^a{DEL}");
        observed.AfterSelectAllAndDelete = box.Text;

        // A focused form of another backend, opened last: its handle is no GtkWidget, and GTK crashed on it (#1076).
        var strayBox = new TextBox();
        var stray = new Form { Controls = { strayBox } };
        stray.RealizeWindow(new HeadlessBackend());
        try {
          strayBox.Focus();
          SendKeys.SendWait("ok");
          observed.TypedBesideAnotherBackendsForm = box.Text;
        } finally {
          stray.Close();
        }

        observed.DoEventsRan = true;
      } catch (Exception exception) {
        observed.Failure = exception.ToString();
      } finally {
        Application.Idle -= OnIdle;
        form.Close();
      }
    };

    form.Load += (_, _) => {
      Application.Idle += OnIdle;
      timer.Start();
    };
    Application.Run(form);
    _observed = observed;
  }

  [OneTimeTearDown]
  public void Unregister() => BackendRegistry.Clear();

  private static Observations Result() {
    if (_skipReason is { } reason)
      Assert.Ignore(reason);

    Assert.That(_observed, Is.Not.Null, "the GTK loop never reached the observation tick.");
    Assert.That(_observed!.Failure, Is.Null, _observed.Failure);
    return _observed;
  }

  [Test]
  public void The_monitors_come_from_GDK_primary_first() {
    var observed = Result();

    Assert.That(observed.Screens, Is.GreaterThanOrEqualTo(1));
    Assert.That(observed.PrimaryFirst, Is.True);
    Assert.That(observed.PrimaryBounds.Width, Is.GreaterThan(0));
    Assert.That(observed.PrimaryWorkingArea.Width, Is.InRange(1, observed.PrimaryBounds.Width));
  }

  [Test]
  public void The_double_click_time_is_the_GTK_setting() => Assert.That(Result().DoubleClickTime, Is.GreaterThan(0));

  [Test]
  public void Nothing_is_held_down_in_an_untouched_session() {
    var observed = Result();

    Assert.That((observed.Modifiers, observed.Buttons), Is.EqualTo((Keys.None, MouseButtons.None)));
  }

  [Test]
  public void Idle_is_raised_by_the_GLib_loop() => Assert.That(Result().IdleCount, Is.GreaterThan(0));

  [Test]
  public void An_image_round_trips_through_the_clipboard_and_Clear_empties_it() {
    var observed = Result();

    Assert.That(observed.ClipboardImage, Is.EqualTo(new Size(4, 3)));
    Assert.That(observed.HadImageAfterClear, Is.False);
  }

  [Test]
  public void A_data_object_offers_every_part_on_the_GTK_clipboard() {
    var observed = Result();

    Assert.Multiple(() => {
      Assert.That(observed.PlainNextToRichText, Is.EqualTo("plain"));
      Assert.That(observed.RichText, Is.EqualTo(@"{\rtf1 rich}"));
      Assert.That(observed.Custom, Is.EqualTo(new byte[] { 1, 2, 3 }));
      Assert.That(observed.Owned, Is.SameAs(observed));
      Assert.That(observed.Files, Is.EqualTo(new[] { "/tmp/one file.txt", "/tmp/two.txt" }));
    });
  }

  [Test]
  public void SendKeys_types_into_the_focused_native_entry() => Assert.That(Result().Typed, Is.EqualTo("ok"));

  [Test]
  public void SendKeys_keys_are_real_key_events_the_message_filters_see()
    => Assert.That(Result().FilteredWhileTyping, Is.EqualTo(new[] { 0x0100, 0x0102, 0x0101, 0x0100, 0x0102, 0x0101 }));

  [Test]
  public void SendKeys_shift_types_the_shifted_letter() => Assert.That(Result().Shifted, Is.EqualTo("Ab"));

  [Test]
  public void SendKeys_control_A_runs_the_entry_s_own_select_all() => Assert.That(Result().AfterSelectAllAndDelete, Is.Empty);

  [Test]
  public void SendKeys_leaves_a_form_of_another_backend_alone() => Assert.That(Result().TypedBesideAnotherBackendsForm, Is.EqualTo("ok"));

  /// <summary>Records the key messages the filters are offered.</summary>
  private sealed class KeyRecorder : IMessageFilter {
    public readonly List<int> Seen = [];

    public bool PreFilterMessage(ref Message m) {
      if (m.Msg is >= 0x0100 and <= 0x0106)
        this.Seen.Add(m.Msg);
      return false;
    }
  }
}
