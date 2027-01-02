namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// <c>--a11y-show NAME</c>: shows a window for an accessibility client in another process. NAME is <c>gallery</c>,
/// <c>actions</c>, an entry of <see cref="AccessibilityCases"/> or a case of <see cref="SiblingOrder.ReadingForm"/>.
/// </summary>
/// <remarks>
/// <c>AccessibilityTreeTests</c> starts this on macOS and reads the window as VoiceOver does. AppKit creates windows only on a
/// process's main thread, which a test runner's thread is not; Linux and Windows show theirs inside the test process. Each time the window
/// stands, this writes <c>ready SECTION</c> to the standard output and goes on after a line on the standard input.
/// </remarks>
internal static class AccessibilityTree {
  /// <summary>Shows the window <paramref name="name"/>; returns the exit code.</summary>
  public static int Show(string name) {
    // The order of siblings is read as added, and again after the last one was brought to the front.
    if (SiblingOrder.ReadingForm(name) is { } siblings)
      return Show(siblings.Form, 2, (_, read) => {
        if (read == 0)
          return "case " + name;

        siblings.Last.BringToFront();
        return "raised " + name;
      });

    switch (name) {
      case "gallery": {
        var gallery = new MainForm();
        return Show(gallery, gallery.Tabs.TabPages.Count, static (form, page) => {
          ((MainForm)form).OpenPage(page);
          return "page " + page;
        });
      }

      case "actions":
        return Show(ActionsForm(), 1, static (_, _) => "actions");
    }

    var found = AccessibilityCases.All.FirstOrDefault(c => c.Name == name);
    if (found.Create is null) {
      Console.Error.WriteLine($"No accessibility case \"{name}\".");
      return 2;
    }

    return Show(AccessibilityCases.FormFor(name, found.Create()), 1, (_, _) => "case " + name);
  }

  /// <summary>Controls a client presses and slides, native and painted, and a label that says which button was clicked.</summary>
  private static Form ActionsForm() {
    var form = new Form { Text = "a11y actions", ClientSize = new(300, 420) };
    var status = new Label { Text = "nothing", AccessibleName = "Status" };
    var sizes = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Painted size", UseNativeWidget = false };
    sizes.Items.AddRange(["Small", "Large"]);
    sizes.SelectedIndex = 1;
    Control[] controls = [
      new Button { Text = "Native button" }, new Button { Text = "Painted button", UseNativeWidget = false },
      new Button { Text = "Painted disabled", UseNativeWidget = false, Enabled = false },
      new CheckBox { Text = "Native check" }, new CheckBox { Text = "Painted check", UseNativeWidget = false },
      new RadioButton { Text = "Painted radio", UseNativeWidget = false }, new ToggleSwitch { AccessibleName = "Switch" },
      new TrackBar { Maximum = 10, Value = 3, AccessibleName = "Painted volume", UseNativeWidget = false }, sizes, status,
    ];
    for (var i = 0; i < controls.Length; ++i) {
      controls[i].Bounds = new(10, 10 + i * 40, 200, 32);
      if (controls[i] is Button button)
        button.Click += (_, _) => status.Text = button.Text + " clicked";
    }

    form.Controls.AddRange(controls);
    return form;
  }

  private static int Show(Form form, int reads, Func<Form, int, string> prepare) {
    var (ticks, read, answered) = (0, 0, 0);
    string? section = null;
    form.Load += (_, _) => {
      var timer = new Timer { Interval = 200 };
      timer.Tick += (_, _) => {
        if (++ticks < 5 || read > Volatile.Read(ref answered))
          return; // AppKit still lays the window out, or the client still reads

        if (section is not null) {
          ++read;
          Console.Out.WriteLine("ready " + section);
          section = null;
        } else if (read < reads)
          section = prepare(form, read);
        else {
          timer.Stop();
          form.Close();
        }
      };
      timer.Start();
    };

    new Thread(() => {
      while (Console.In.ReadLine() is not null)
        Interlocked.Increment(ref answered);

      Volatile.Write(ref answered, int.MaxValue); // the client is gone
    }) { IsBackground = true }.Start();

    Application.Run(form);
    return 0;
  }
}
