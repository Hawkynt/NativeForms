using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>The focus of the stock <c>SCROLLBAR</c> on a real Win32 window (#1075), and the key that then moves it.</summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32ScrollBarFocusTests {
  [Test]
  public void Given_a_native_scroll_bar_When_it_gets_and_loses_the_focus_Then_it_says_so_and_takes_the_arrow_keys() {
    if (!OperatingSystem.IsWindows()) {
      Assert.Ignore("Works in real Win32 windows.");
      return;
    }

    var log = new List<string>();
    (bool Native, bool Focused, bool Active) seen = default;
    var value = 0;
    var thread = new Thread(() => {
      var form = new Form { Text = "scroll bar focus", ClientSize = new(300, 200) };
      var editor = new TextBox { Bounds = new(20, 20, 100, 26), TabIndex = 0 };
      var bar = new VScrollBar { Bounds = new(200, 10, 20, 150), TabIndex = 1 };
      form.Controls.AddRange([editor, bar]);
      bar.GotFocus += (_, _) => log.Add("GotFocus");
      bar.LostFocus += (_, _) => log.Add("LostFocus");
      bar.KeyDown += (_, e) => log.Add($"down {e.KeyCode}");
      bar.KeyUp += (_, e) => log.Add($"up {e.KeyCode}");
      Action[] steps = [
        () => { editor.Focus(); log.Clear(); bar.Focus(); },
        () => {
          seen = (bar.IsNativeWidget, bar.Focused, ReferenceEquals(form.ActiveControl, bar));
          NativeMethods.PostMessageW(bar.Handle, NativeMethods.WM_KEYDOWN, (nint)(int)Keys.Down, 1);
          NativeMethods.PostMessageW(bar.Handle, NativeMethods.WM_KEYUP, (nint)(int)Keys.Down, 1);
        },
        () => { value = bar.Value; editor.Focus(); },
        form.Close,
      ];
      var step = 0;
      var timer = new Timer { Interval = 100 };
      timer.Tick += (_, _) => {
        if (step < steps.Length)
          steps[step++]();
        else
          timer.Stop();
      };
      timer.Start();
      Application.Run(form, new Win32Backend());
    }) { IsBackground = true };
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();

    Assert.That(thread.Join(TimeSpan.FromSeconds(30)), Is.True, "the form did not close");
    Assert.Multiple(() => {
      Assert.That(seen, Is.EqualTo((true, true, true)));
      Assert.That(log, Is.EqualTo(new[] { "GotFocus", "down Down", "up Down", "LostFocus" }));
      Assert.That(value, Is.EqualTo(1));
    });
  }
}
