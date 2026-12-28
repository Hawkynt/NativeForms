namespace Hawkynt.NativeForms.Demo;

// The dialog keys and clicks of the native controls, typed through the system's own input queue (#1061).
internal static partial class Shoot {
  /// <summary>Goes through <see cref="NativeDialogKeyScenario"/> and says which steps went otherwise than in Windows Forms.</summary>
  public static void DialogKeys(Form owner, Action<string> note, ref int failures) {
    if (!InjectionAvailable) {
      note("  dialog keys: skipped, this session delivers no input");
      return;
    }

    Action<Control> click = static control => InjectClick(control.PointToScreen(new(12, control.Height / 2)));
    var scenario = new NativeDialogKeyScenario {
      Press = static key => {
        if (OperatingSystem.IsWindows())
          ShootInput.Press(key);
        else
          ShootInputMac.Press(key);
      },
      Click = click,
      OpenList = OperatingSystem.IsMacOS() ? click : null, // a pop-up button does not open on Windows' keys
      ShowsChecked = static control => OperatingSystem.IsWindows() ? ShootInput.IsChecked(control.Handle) : ShootInputMac.IsChecked(control.Handle),
    };
    scenario.Run(form => {
      if (OperatingSystem.IsWindows())
        form.Shown += (_, _) => ShootInput.Activate(form.Text);
      else
        form.Shown += static (_, _) => ShootInputMac.Activate();
      form.ShowDialog(owner);
    });
    foreach (var (step, expected) in NativeDialogKeyScenario.Expected) {
      var seen = scenario.Seen(step);
      if (seen == expected)
        continue;

      ++failures;
      note($"  dialog keys: FAILED: {step}: \"{seen}\" instead of \"{expected}\"");
    }

    note($"  dialog keys: {NativeDialogKeyScenario.Expected.Length} steps");
  }
}
