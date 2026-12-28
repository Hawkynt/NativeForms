using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;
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

    // The effects through the panel's own menu and colour well, and then the colour panel the well opens (#1047).
    Effects("underlined", panel => ShootMacOS.ChooseEffect(panel, ShootMacOS.Underline), FontStyle.Regular, FontStyle.Underline, Color.Blue, applied: 1);
    Effects("underline taken off", panel => ShootMacOS.ChooseEffect(panel, ShootMacOS.Underline), FontStyle.Underline, FontStyle.Regular, Color.Blue, applied: 1);
    Effects("struck through", panel => ShootMacOS.ChooseEffect(panel, ShootMacOS.Strikethrough), FontStyle.Regular, FontStyle.Strikeout, Color.Blue, applied: 1);
    Effects("red", ShootMacOS.TurnTextRed, FontStyle.Regular, FontStyle.Regular, Color.Red, applied: 1);
    Effects("all three", panel => {
      ShootMacOS.ChooseEffect(panel, ShootMacOS.Underline);
      ShootMacOS.ChooseEffect(panel, ShootMacOS.Strikethrough);
      ShootMacOS.TurnTextRed(panel);
      ShootMacOS.TurnRed(ShootMacOS.ColorPanelInFront());
      ShootMacOS.TurnGreen(ShootMacOS.ColorPanelInFront());
    }, FontStyle.Regular, FontStyle.Underline | FontStyle.Strikeout, Color.Lime, applied: 4);
    Effects("larger, the effects kept", ShootMacOS.SizeUp, FontStyle.Underline, FontStyle.Underline, Color.Blue, applied: 1);
    Effects("effects not offered", panel => {
      ShootMacOS.ChooseEffect(panel, ShootMacOS.Underline);
      ShootMacOS.TurnTextRed(panel);
    }, FontStyle.Strikeout, FontStyle.Strikeout, Color.Blue, applied: 0, offered: false);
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

    void Effects(string name, Action<nint> change, FontStyle given, FontStyle style, Color color, int applied, bool offered = true) {
      using var dialog = new FontDialog { Font = new Font("Helvetica", 12, given), Color = Color.Blue, ShowEffects = offered, ShowColor = offered, ShowApply = true };
      var applies = 0;
      dialog.Apply += (_, _) => ++applies;
      Check($"font panel, {name}", ShootMacOS.ChildPanel, () => dialog.ShowDialog(owner), expected: applied > 0 ? DialogResult.OK : DialogResult.Cancel, first: change);

      const FontStyle lines = FontStyle.Underline | FontStyle.Strikeout;
      var held = $"{dialog.Font.Style & lines}, #{dialog.Color.ToArgb() & 0xFFFFFF:X6}, {applies} time(s) applied";
      if ((dialog.Font.Style & lines) == style && ((dialog.Color.ToArgb() ^ color.ToArgb()) & 0xFFFFFF) == 0 && applies == applied && !ShootMacOS.ColorPanelIsUp()) {
        note($"    holds {held}");
        return;
      }

      ++failed;
      note($"    FAILED: holds {held}, for {style}, #{color.ToArgb() & 0xFFFFFF:X6}, {applied}{(ShootMacOS.ColorPanelIsUp() ? "; the colour panel stayed" : "")}");
    }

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

  /// <summary>Picks green in the colour panel.</summary>
  public static void TurnGreen(nint panel) => Send(panel, sel_registerName("setColor:"), Send(objc_getClass("NSColor"), sel_registerName("greenColor")));

  /// <summary>The colour panel with the keyboard, as after a click into one of its fields.</summary>
  public static nint ColorPanelInFront() {
    var panel = Send(objc_getClass("NSColorPanel"), sel_registerName("sharedColorPanel"));
    Send(panel, sel_registerName("makeKeyAndOrderFront:"), 0);
    return panel;
  }

  /// <summary>Whether the colour panel is on screen.</summary>
  public static bool ColorPanelIsUp()
      => SendBool(objc_getClass("NSColorPanel"), sel_registerName("sharedColorPanelExists"))
         && SendBool(Send(objc_getClass("NSColorPanel"), sel_registerName("sharedColorPanel")), sel_registerName("isVisible"));

  /// <summary>The tags of the font panel's effects menu.</summary>
  public const nint Underline = 4, Strikethrough = 8;

  /// <summary>Chooses an entry of the font panel's effects menu, which turns it on or off.</summary>
  public static void ChooseEffect(nint panel, nint tag) {
    var menu = Send(ToolbarView(panel, "NSFontPanelBIUSToolbarItem"), sel_registerName("menu"));
    var index = Send(menu, sel_registerName("indexOfItemWithTag:"), tag);
    if (menu != 0 && index >= 0)
      Send(menu, sel_registerName("performActionForItemAtIndex:"), index);
  }

  /// <summary>Gives the font panel's text colour well red and has it say so, as it does for a colour picked in it.</summary>
  public static void TurnTextRed(nint panel) {
    var well = ToolbarView(panel, "NSFontPanelTextColorToolbarItem");
    TurnRed(well);
    Send(well, sel_registerName("sendAction:to:"), Send(well, sel_registerName("action")), Send(well, sel_registerName("target")));
  }

  private static nint ToolbarView(nint panel, string identifier) {
    var items = Send(Send(panel, sel_registerName("toolbar")), sel_registerName("items"));
    var count = Send(items, sel_registerName("count"));
    for (nint i = 0; i < count; ++i) {
      var item = Send(items, sel_registerName("objectAtIndex:"), i);
      if (Marshal.PtrToStringUTF8(Send(Send(item, sel_registerName("itemIdentifier")), sel_registerName("UTF8String"))) == identifier)
        return Send(item, sel_registerName("view"));
    }

    return 0;
  }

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
