using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Demo;

// Dialogs with an owner on macOS (#746): each is shown over the gallery window, looked at from a timer that ticks
// inside the dialog's own wait, and closed again as its own Cancel would.
internal static partial class Shoot {
  /// <summary>Shows every common dialog with <paramref name="owner"/> and says how it hung off the owner's window; counts what did not.</summary>
  public static void OwnedDialogs(Form owner, Action<string> note, ref int failures) {
    var failed = 0;
    var window = owner.Handle;

    Check("alert", ShootMacOS.AttachedSheet, () => MessageBox.Show(owner, "Attached?", "Alert", MessageBoxButtons.OKCancel), response: 1001);
    Check("alert chosen", ShootMacOS.AttachedSheet, () => MessageBox.Show(owner, "Attached?", "Alert", MessageBoxButtons.OKCancel), response: 1000, expected: DialogResult.OK);
    Check("open panel", ShootMacOS.AttachedSheet, () => Show(new OpenFileDialog()));
    Check("save panel", ShootMacOS.AttachedSheet, () => Show(new SaveFileDialog()));
    Check("folder panel", ShootMacOS.AttachedSheet, () => Show(new FolderBrowserDialog()));
    // These two have no Cancel: an untouched one answers it. The font of a new dialog is not installed here, so its panel
    // opens on another one, which is no change of the user's either (#1026).
    Check("colour panel", ShootMacOS.ChildPanel, () => Show(new ColorDialog()));
    Check("colour panel, changed", ShootMacOS.ChildPanel, () => Show(new ColorDialog()), expected: DialogResult.OK, first: ShootMacOS.TurnRed);
    Check("font panel", ShootMacOS.ChildPanel, () => Show(new FontDialog()));
    Check("font panel, changed", ShootMacOS.ChildPanel, () => Show(new FontDialog()), expected: DialogResult.OK, first: ShootMacOS.SizeUp);
    Check("page setup", ShootMacOS.AttachedSheet, () => Show(new PageSetupDialog { Document = new PrintDocument() }));
    Check("print panel", ShootMacOS.AttachedSheet, () => Show(new PrintDialog()));

    // A dialog shown from inside a sheet has to hang off that sheet: AppKit would queue it behind the first otherwise,
    // and the first waits for the second.
    var inner = DialogResult.None;
    Check("alert over an alert", ShootMacOS.AttachedSheet, () => MessageBox.Show(owner, "Outer", "Alert", MessageBoxButtons.OKCancel), response: 1001, first: sheet => {
      var was = window;
      window = sheet;
      Check("the inner alert", ShootMacOS.AttachedSheet, () => inner = MessageBox.Show(owner, "Inner", "Alert", MessageBoxButtons.YesNo), response: 1000, expected: DialogResult.Yes);
      window = was;
    });

    using (var form = new Form { Text = "NativeForms - dialog owner", Bounds = new(180, 180, 420, 260) }) {
      var open = new Timer { Interval = 200 };
      open.Tick += (_, _) => {
        open.Stop();
        var was = window;
        window = form.Handle;
        Check("alert over a modal form", ShootMacOS.AttachedSheet, () => MessageBox.Show(form, "Attached?", "Alert", MessageBoxButtons.OKCancel), response: 1001);
        window = was;
        form.Close();
      };
      open.Start();
      form.ShowDialog(owner);
    }

    failures += failed;

    DialogResult Show(CommonDialog dialog) {
      using (dialog)
        return dialog.ShowDialog(owner);
    }

    void Check(string name, Func<nint, nint> attached, Func<DialogResult> show, nint response = 0, DialogResult expected = DialogResult.Cancel, Action<nint>? first = null) {
      // Said before the call, so a dialog that never came back is legible in the log.
      note($"  owned dialog: {name}");
      var parent = window;
      var seen = false;
      var ticks = 0;
      var look = new Timer { Interval = 100 };
      look.Tick += (_, _) => {
        var dialog = attached(parent);
        if (dialog == 0) {
          if (++ticks == 50)
            ShootMacOS.CloseAnyDialog(parent);

          return;
        }

        look.Stop();
        seen = true;
        first?.Invoke(dialog);
        ShootMacOS.CloseDialog(parent, dialog, response);
      };
      look.Start();
      var answered = show();
      look.Stop();
      if (seen && answered == expected && attached(parent) == 0) {
        note($"    attached to its owner's window, answered {answered} and left it");
        return;
      }

      ++failed;
      note($"    FAILED: {(seen ? "attached" : "never attached")}, answered {answered} for {expected}, {(attached(parent) == 0 ? "gone" : "still attached")}");
    }
  }
}

internal static unsafe partial class ShootMacOS {
  /// <summary>The sheet on a window, or 0.</summary>
  public static nint AttachedSheet(nint window) => Send(window, sel_registerName("attachedSheet"));

  /// <summary>The shared colour or font panel among a window's children, or 0.</summary>
  public static nint ChildPanel(nint window) {
    var children = Send(window, sel_registerName("childWindows"));
    var count = children == 0 ? 0 : Send(children, sel_registerName("count"));
    for (nint i = 0; i < count; ++i) {
      var child = Send(children, sel_registerName("objectAtIndex:"), i);
      if (IsKindOf(child, "NSColorPanel") || IsKindOf(child, "NSFontPanel"))
        return child;
    }

    return 0;
  }

  /// <summary>Ends a dialog the way its Cancel or its close box does; an alert answers <paramref name="response"/>.</summary>
  public static void CloseDialog(nint window, nint dialog, nint response) {
    if (IsKindOf(dialog, "NSColorPanel") || IsKindOf(dialog, "NSFontPanel"))
      Send(dialog, sel_registerName("orderOut:"), 0);
    else if (IsKindOf(dialog, "NSSavePanel"))
      Send(dialog, sel_registerName("cancel:"), 0);
    else
      Send(window, sel_registerName("endSheet:returnCode:"), dialog, response);
  }

  /// <summary>Picks red in the colour panel, as a click on a swatch does.</summary>
  public static void TurnRed(nint panel) => Send(panel, sel_registerName("setColor:"), Send(objc_getClass("NSColor"), sel_registerName("redColor")));

  /// <summary>Makes the font panel's font a step larger, as Bigger in a Font menu does.</summary>
  public static void SizeUp(nint panel) {
    const nint NSSizeUpFontAction = 3;
    var item = Send(Send(objc_getClass("NSMenuItem"), sel_registerName("alloc")), sel_registerName("init"));
    Send(item, sel_registerName("setTag:"), NSSizeUpFontAction);
    Send(Send(objc_getClass("NSFontManager"), sel_registerName("sharedFontManager")), sel_registerName("modifyFont:"), item);
    Send(item, sel_registerName("release"));
  }

  /// <summary>Takes down whatever a dialog that did not attach left on screen, so the run goes on.</summary>
  public static void CloseAnyDialog(nint window) {
    if (AttachedSheet(window) is var sheet and not 0)
      CloseDialog(window, sheet, 0);
    foreach (var panel in (ReadOnlySpan<string>)["NSColorPanel", "NSFontPanel"])
      if (SendBool(objc_getClass(panel), sel_registerName(panel == "NSColorPanel" ? "sharedColorPanelExists" : "sharedFontPanelExists")))
        Send(Send(objc_getClass(panel), sel_registerName(panel == "NSColorPanel" ? "sharedColorPanel" : "sharedFontPanel")), sel_registerName("orderOut:"), 0);
  }

  private static bool IsKindOf(nint instance, string name)
      => instance != 0 && SendBool(instance, sel_registerName("isKindOfClass:"), objc_getClass(name));
}
