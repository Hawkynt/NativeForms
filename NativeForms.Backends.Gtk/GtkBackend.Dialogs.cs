using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The native common dialogs: <c>GtkMessageDialog</c>, <c>GtkFileChooserDialog</c> and the
/// color/font choosers. Each is driven by <c>gtk_dialog_run</c>, which nests its own modal main
/// loop and blocks until the user responds. Buttons are added individually with the matching
/// <see cref="DialogResult"/> value as the response id, so the answer maps back by cast.
/// </summary>
public sealed partial class GtkBackend {
  /// <inheritdoc/>
  public DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, IWindowPeer? owner = null)
      => ShowMessageBox(text, caption, buttons, icon, owner, null, rightToLeft: false);

  /// <inheritdoc/>
  /// <remarks>
  /// The default button becomes the dialog's default response, which Enter activates; right-to-left reading mirrors
  /// the dialog. Right alignment and the desktop options have no GTK counterpart.
  /// </remarks>
  public DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon,
      MessageBoxDefaultButton defaultButton, MessageBoxOptions options, IWindowPeer? owner) {
    // WinForms counts the buttons in its own order, whatever order the platform shows them in.
    DialogResult[] order = buttons switch {
      MessageBoxButtons.OKCancel => [DialogResult.OK, DialogResult.Cancel],
      MessageBoxButtons.AbortRetryIgnore => [DialogResult.Abort, DialogResult.Retry, DialogResult.Ignore],
      MessageBoxButtons.YesNoCancel => [DialogResult.Yes, DialogResult.No, DialogResult.Cancel],
      MessageBoxButtons.YesNo => [DialogResult.Yes, DialogResult.No],
      MessageBoxButtons.RetryCancel => [DialogResult.Retry, DialogResult.Cancel],
      MessageBoxButtons.CancelTryContinue => [DialogResult.Cancel, DialogResult.TryAgain, DialogResult.Continue],
      _ => [DialogResult.OK],
    };
    var index = (int)defaultButton >> 8;
    return ShowMessageBox(text, caption, buttons, icon, owner, index < order.Length ? order[index] : null,
      rightToLeft: (options & MessageBoxOptions.RtlReading) != 0);
  }

  private static DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, IWindowPeer? owner,
      DialogResult? focus, bool rightToLeft) {
    EnsureInitialized();

    var type = icon switch {
      MessageBoxIcon.Information => NativeMethods.GTK_MESSAGE_INFO,
      MessageBoxIcon.Warning => NativeMethods.GTK_MESSAGE_WARNING,
      MessageBoxIcon.Question => NativeMethods.GTK_MESSAGE_QUESTION,
      MessageBoxIcon.Error => NativeMethods.GTK_MESSAGE_ERROR,
      _ => NativeMethods.GTK_MESSAGE_OTHER,
    };

    var dialog = NativeMethods.gtk_message_dialog_new(
        0, NativeMethods.GTK_DIALOG_MODAL, type, NativeMethods.GTK_BUTTONS_NONE, 0);
    try {
      // Centring the box is otherwise left to the window manager, and without one (a kiosk
      // session, a bare X server) it opens at the screen's top-left corner, far from its owner.
      if (owner is GtkControlPeer ownerPeer && ownerPeer.WidgetHandle != 0) {
        NativeMethods.gtk_window_set_transient_for(dialog, ownerPeer.WidgetHandle);
        NativeMethods.gtk_window_set_position(dialog, NativeMethods.GTK_WIN_POS_CENTER_ON_PARENT);
      } else
        NativeMethods.gtk_window_set_position(dialog, NativeMethods.GTK_WIN_POS_CENTER);

      NativeMethods.g_object_set_string(dialog, "text", text, 0);
      NativeMethods.gtk_window_set_title(dialog, caption);

      // Affirmative button last, per the GNOME HIG; each response id is the DialogResult value.
      switch (buttons) {
        case MessageBoxButtons.OKCancel:
          AddButton(dialog, "_Cancel", DialogResult.Cancel);
          AddButton(dialog, "_OK", DialogResult.OK);
          break;
        case MessageBoxButtons.AbortRetryIgnore:
          AddButton(dialog, "_Ignore", DialogResult.Ignore);
          AddButton(dialog, "_Retry", DialogResult.Retry);
          AddButton(dialog, "_Abort", DialogResult.Abort);
          break;
        case MessageBoxButtons.YesNoCancel:
          AddButton(dialog, "_Cancel", DialogResult.Cancel);
          AddButton(dialog, "_No", DialogResult.No);
          AddButton(dialog, "_Yes", DialogResult.Yes);
          break;
        case MessageBoxButtons.YesNo:
          AddButton(dialog, "_No", DialogResult.No);
          AddButton(dialog, "_Yes", DialogResult.Yes);
          break;
        case MessageBoxButtons.RetryCancel:
          AddButton(dialog, "_Cancel", DialogResult.Cancel);
          AddButton(dialog, "_Retry", DialogResult.Retry);
          break;
        case MessageBoxButtons.CancelTryContinue:
          AddButton(dialog, "_Cancel", DialogResult.Cancel);
          AddButton(dialog, "_Try Again", DialogResult.TryAgain);
          AddButton(dialog, "C_ontinue", DialogResult.Continue);
          break;
        default:
          AddButton(dialog, "_OK", DialogResult.OK);
          break;
      }

      if (focus is { } response0)
        NativeMethods.gtk_dialog_set_default_response(dialog, (int)response0);
      if (rightToLeft)
        GtkRuntimeNative.gtk_widget_set_direction(dialog, 2);

      var response = NativeMethods.gtk_dialog_run(dialog);
      if (response > 0)
        return (DialogResult)response;

      // Closed via the window manager: OK-only reports OK (as Win32 does), Yes/No has no
      // escape hatch and reports No, Abort/Retry/Ignore reports the mild Ignore (Win32
      // disables the close box outright there), everything else means Cancel.
      return buttons switch {
        MessageBoxButtons.OK => DialogResult.OK,
        MessageBoxButtons.YesNo => DialogResult.No,
        MessageBoxButtons.AbortRetryIgnore => DialogResult.Ignore,
        _ => DialogResult.Cancel,
      };
    } finally {
      NativeMethods.gtk_widget_destroy(dialog);
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <para>
  /// <c>gtk_dialog_run</c> returns without destroying the chooser, so a response that must not close it
  /// — Help, or a confirmed choice <see cref="FileDialogOptions.Validate"/> refuses — simply runs it
  /// again, and the user finds the dialog exactly as they left it. GTK's own overwrite confirmation
  /// is off: the core asks instead, after adding the extension, so the question is about the file
  /// that will actually be written.
  /// </para>
  /// <para>
  /// The read-only box is the chooser's extra widget, the preview an image the chooser's
  /// <c>update-preview</c> signal fills, and a confirmed choice goes into GTK's recent files when
  /// <see cref="FileDialogFlags.AddToRecent"/> asks. Pinned places, the interaction requirement, the
  /// legacy dialog and the save dialog's compact mode have no GTK counterpart (docs/backends.md).
  /// </para>
  /// </remarks>
  public unsafe string[]? ShowFileDialog(in FileDialogOptions options) {
    EnsureInitialized();

    var (action, acceptLabel) = options.Kind switch {
      FileDialogKind.Save => (NativeMethods.GTK_FILE_CHOOSER_ACTION_SAVE, "_Save"),
      FileDialogKind.SelectFolder => (NativeMethods.GTK_FILE_CHOOSER_ACTION_SELECT_FOLDER, "_Select"),
      _ => (NativeMethods.GTK_FILE_CHOOSER_ACTION_OPEN, "_Open"),
    };

    var dialog = NativeMethods.gtk_file_chooser_dialog_new(options.Title ?? string.Empty, ParentOf(options.Owner), action, 0);
    var preview = default(GCHandle);
    try {
      if (options.Has(FileDialogFlags.ShowHelp) && options.HelpRequested is not null)
        NativeMethods.gtk_dialog_add_button(dialog, "_Help", NativeMethods.GTK_RESPONSE_HELP);

      NativeMethods.gtk_dialog_add_button(dialog, "_Cancel", NativeMethods.GTK_RESPONSE_CANCEL);
      NativeMethods.gtk_dialog_add_button(dialog, acceptLabel, NativeMethods.GTK_RESPONSE_ACCEPT);
      NativeMethods.gtk_dialog_set_default_response(dialog, NativeMethods.GTK_RESPONSE_ACCEPT);

      if (!string.IsNullOrEmpty(options.InitialDirectory))
        NativeMethods.gtk_file_chooser_set_current_folder(dialog, options.InitialDirectory);

      if (!string.IsNullOrEmpty(options.RootFolder))
        NativeMethods.gtk_file_chooser_add_shortcut_folder(dialog, options.RootFolder, 0);

      // The custom places become the chooser's shortcut folders; a known folder counts where it maps to a user folder.
      foreach (var place in options.CustomPlaces ?? [])
        if (place.ResolvePath() is { } shortcut && Directory.Exists(shortcut))
          NativeMethods.gtk_file_chooser_add_shortcut_folder(dialog, shortcut, 0);

      NativeMethods.gtk_file_chooser_set_show_hidden(dialog, options.Has(FileDialogFlags.ShowHiddenFiles) ? 1 : 0);

      nint readOnly = 0;
      switch (options.Kind) {
        case FileDialogKind.Save:
          NativeMethods.gtk_file_chooser_set_do_overwrite_confirmation(dialog, 0);
          if (!string.IsNullOrEmpty(options.FileName))
            NativeMethods.gtk_file_chooser_set_current_name(dialog, Path.GetFileName(options.FileName));
          break;
        case FileDialogKind.SelectFolder:
          NativeMethods.gtk_file_chooser_set_create_folders(dialog, options.Has(FileDialogFlags.ShowNewFolderButton) ? 1 : 0);
          break;
        case FileDialogKind.Open:
          if (options.Has(FileDialogFlags.ShowReadOnly)) {
            readOnly = NativeMethods.gtk_check_button_new_with_label("Open as read-only");
            NativeMethods.gtk_toggle_button_set_active(readOnly, options.Has(FileDialogFlags.ReadOnlyChecked) ? 1 : 0);
            NativeMethods.gtk_widget_show(readOnly);
            NativeMethods.gtk_file_chooser_set_extra_widget(dialog, readOnly);
          }

          if (options.Has(FileDialogFlags.ShowPreview)) {
            var image = NativeMethods.gtk_image_new();
            NativeMethods.gtk_file_chooser_set_preview_widget(dialog, image);
            preview = GCHandle.Alloc(new PreviewTarget(image));
            NativeMethods.g_signal_connect_data(dialog, "update-preview",
                OnUpdatePreviewPointer, GCHandle.ToIntPtr(preview), 0, 0);
          }

          break;
      }

      if (options.Multiselect && options.Kind != FileDialogKind.Save)
        NativeMethods.gtk_file_chooser_set_select_multiple(dialog, 1);

      AddFilters(dialog, options.Filters ?? [], options.FilterIndex);

      while (true) {
        var response = NativeMethods.gtk_dialog_run(dialog);
        if (response == NativeMethods.GTK_RESPONSE_HELP) {
          options.HelpRequested?.Invoke();
          continue;
        }

        if (response != NativeMethods.GTK_RESPONSE_ACCEPT)
          return null;

        var paths = options.Multiselect && options.Kind != FileDialogKind.Save ? ReadFilenameList(dialog) : ReadSingleFilename(dialog);
        if (paths is null)
          continue;

        if (options.Validate is { } validate) {
          if (validate(paths) is not { } accepted)
            continue;

          paths = accepted;
        }

        if (readOnly != 0)
          options.ReadOnlyCheckedChanged?.Invoke(NativeMethods.gtk_toggle_button_get_active(readOnly) != 0);

        if (options.Has(FileDialogFlags.AddToRecent))
          AddToRecent(paths);

        return paths;
      }
    } finally {
      NativeMethods.gtk_widget_destroy(dialog);
      if (preview.IsAllocated)
        preview.Free();
    }
  }

  /// <inheritdoc/>
  public FileDialogFlags HandledFileDialogFlags(in FileDialogOptions options) => FileDialogFlags.None;

  /// <summary>The preview pane a chooser's <c>update-preview</c> handler fills.</summary>
  private sealed partial class PreviewTarget(nint image) {
    public nint Image { get; } = image;
  }

  /// <summary>
  /// The chooser's <c>update-preview</c> signal, <c>void (GtkFileChooser*, gpointer)</c>: loads the
  /// selected file into the preview image when it is one GdkPixbuf can read, and hides the pane
  /// otherwise.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
  private static void OnUpdatePreview(nint chooser, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not PreviewTarget target)
        return;

      var shown = false;
      var raw = NativeMethods.gtk_file_chooser_get_preview_filename(chooser);
      if (raw != 0) {
        try {
          var path = Marshal.PtrToStringUTF8(raw);
          var pixbuf = string.IsNullOrEmpty(path) || Directory.Exists(path) ? 0 : NativeMethods.gdk_pixbuf_new_from_file_at_size(path, 160, 160, 0);
          if (pixbuf != 0) {
            NativeMethods.gtk_image_set_from_pixbuf(target.Image, pixbuf);
            NativeMethods.g_object_unref(pixbuf);
            shown = true;
          }
        } finally {
          NativeMethods.g_free(raw);
        }
      }

      NativeMethods.gtk_file_chooser_set_preview_widget_active(chooser, shown ? 1 : 0);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Records confirmed paths in GTK's recent files.</summary>
  private static void AddToRecent(string[] paths) {
    var manager = NativeMethods.gtk_recent_manager_get_default();
    if (manager == 0)
      return;

    foreach (var path in paths) {
      var uri = NativeMethods.g_filename_to_uri(path, 0, 0);
      if (uri == 0)
        continue;

      try {
        if (Marshal.PtrToStringUTF8(uri) is { Length: > 0 } text)
          NativeMethods.gtk_recent_manager_add_item(manager, text);
      } finally {
        NativeMethods.g_free(uri);
      }
    }
  }

  /// <summary>The <c>GtkWindow</c> a dialog is transient for, so the window manager keeps it above: the owner's, or 0.</summary>
  internal static nint ParentOf(IWindowPeer? owner) => owner is GtkControlPeer { WidgetHandle: not 0 } peer ? peer.WidgetHandle : 0;

  /// <inheritdoc/>
  public Color? ShowColorDialog(Color color) => this.ShowColorDialog(new ColorDialogOptions { Color = color, Flags = ColorDialogFlags.AllowFullOpen });

  /// <inheritdoc/>
  /// <remarks>
  /// <see cref="ColorDialogFlags.FullOpen"/> opens the chooser on its custom-colour editor; without
  /// <see cref="ColorDialogFlags.AllowFullOpen"/> the editor is closed again whenever it opens, which
  /// is as close as GTK's chooser gets to hiding its "+" button. Every colour is solid and offered on
  /// a true-colour display, so <see cref="ColorDialogFlags.AnyColor"/> and
  /// <see cref="ColorDialogFlags.SolidColorOnly"/> change nothing here.
  /// </remarks>
  public unsafe Color? ShowColorDialog(in ColorDialogOptions options) {
    EnsureInitialized();

    var color = options.Color;
    var dialog = NativeMethods.gtk_color_chooser_dialog_new("Select color", ParentOf(options.Owner));
    try {
      var initial = new GdkRGBA {
        Red = color.R / 255.0,
        Green = color.G / 255.0,
        Blue = color.B / 255.0,
        Alpha = 1.0,
      };
      NativeMethods.gtk_color_chooser_set_rgba(dialog, in initial);

      if (options.Has(ColorDialogFlags.ShowHelp) && options.HelpRequested is not null)
        NativeMethods.gtk_dialog_add_button(dialog, "_Help", NativeMethods.GTK_RESPONSE_HELP);

      if (options.Has(ColorDialogFlags.AllowFullOpen)) {
        if (options.Has(ColorDialogFlags.FullOpen))
          NativeMethods.g_object_set_int(dialog, "show-editor", 1, 0);
      } else
        NativeMethods.g_signal_connect_data(dialog, "notify::show-editor",
            OnShowEditorPointer, 0, 0, 0);

      var response = NativeMethods.gtk_dialog_run(dialog);
      while (response == NativeMethods.GTK_RESPONSE_HELP) {
        options.HelpRequested?.Invoke();
        response = NativeMethods.gtk_dialog_run(dialog);
      }

      if (response != NativeMethods.GTK_RESPONSE_OK)
        return null;

      NativeMethods.gtk_color_chooser_get_rgba(dialog, out var chosen);
      return ToColor(chosen);
    } finally {
      NativeMethods.gtk_widget_destroy(dialog);
    }
  }

  /// <summary>
  /// The colour chooser's <c>notify::show-editor</c>, <c>void (GObject*, GParamSpec*, gpointer)</c>,
  /// connected while the custom-colour editor is not allowed: it closes the editor again.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
  private static void OnShowEditor(nint dialog, nint spec, nint userData) {
    try {
      if (NativeMethods.g_object_get_bool(dialog, "show-editor"))
        NativeMethods.g_object_set_int(dialog, "show-editor", 0, 0);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  private static Color ToColor(GdkRGBA rgba) => Color.FromArgb(
      (int)Math.Round(rgba.Red * 255.0),
      (int)Math.Round(rgba.Green * 255.0),
      (int)Math.Round(rgba.Blue * 255.0));

  /// <inheritdoc/>
  public Font? ShowFontDialog(Font font)
      => this.ShowFontDialog(new FontDialogOptions { Font = font, Color = Color.Black }) is { } chosen ? chosen.Font : null;

  /// <inheritdoc/>
  /// <remarks>
  /// <para>
  /// Pango font descriptions carry no underline or strikeout, and the chooser has no colour, so
  /// <see cref="FontDialogFlags.ShowEffects"/> adds Underline and Strikeout check boxes — and
  /// <see cref="FontDialogFlags.ShowColor"/> a colour button — below the chooser, which is where the
  /// effects are read from. Apply and Help are response buttons that run the chooser again rather
  /// than closing it. <see cref="FontDialogFlags.FixedPitchOnly"/> is the chooser's filter function
  /// keeping monospaced families only.
  /// </para>
  /// <para>
  /// The chooser lists only installed outline fonts, so a font always exists and vector, vertical,
  /// simulated and script choices are not things it offers; those switches change nothing here. The
  /// size limits are enforced by the core when the dialog answers.
  /// </para>
  /// </remarks>
  public unsafe FontDialogResult? ShowFontDialog(in FontDialogOptions options) {
    EnsureInitialized();

    var font = options.Font;
    var dialog = NativeMethods.gtk_font_chooser_dialog_new("Select font", ParentOf(options.Owner));
    try {
      NativeMethods.gtk_font_chooser_set_font(dialog, BuildPangoDescription(font));
      if (options.Has(FontDialogFlags.FixedPitchOnly))
        NativeMethods.gtk_font_chooser_set_filter_func(dialog, (delegate* unmanaged[Cdecl]<nint, nint, nint, int>)OnlyMonospacePointer, 0, 0);

      if (options.Has(FontDialogFlags.ShowHelp) && options.HelpRequested is not null)
        NativeMethods.gtk_dialog_add_button(dialog, "_Help", NativeMethods.GTK_RESPONSE_HELP);

      if (options.Has(FontDialogFlags.ShowApply) && options.Apply is not null)
        NativeMethods.gtk_dialog_add_button(dialog, "_Apply", NativeMethods.ResponseApply);

      nint underline = 0, strikeout = 0, color = 0;
      if (options.Has(FontDialogFlags.ShowEffects)) {
        var row = NativeMethods.gtk_box_new(NativeMethods.GTK_ORIENTATION_HORIZONTAL, 12);
        underline = NativeMethods.gtk_check_button_new_with_label("Underline");
        NativeMethods.gtk_toggle_button_set_active(underline, (font.Style & FontStyle.Underline) != 0 ? 1 : 0);
        NativeMethods.gtk_box_pack_start(row, underline, 0, 0, 0);
        strikeout = NativeMethods.gtk_check_button_new_with_label("Strikeout");
        NativeMethods.gtk_toggle_button_set_active(strikeout, (font.Style & FontStyle.Strikeout) != 0 ? 1 : 0);
        NativeMethods.gtk_box_pack_start(row, strikeout, 0, 0, 0);
        if (options.Has(FontDialogFlags.ShowColor)) {
          var rgba = new GdkRGBA { Red = options.Color.R / 255.0, Green = options.Color.G / 255.0, Blue = options.Color.B / 255.0, Alpha = 1.0 };
          color = NativeMethods.gtk_color_button_new_with_rgba(in rgba);
          NativeMethods.gtk_box_pack_start(row, color, 0, 0, 0);
        }

        NativeMethods.gtk_box_pack_start(NativeMethods.gtk_dialog_get_content_area(dialog), row, 0, 0, 6);
        NativeMethods.gtk_widget_show_all(row);
      }

      while (true) {
        var response = NativeMethods.gtk_dialog_run(dialog);
        if (response == NativeMethods.GTK_RESPONSE_HELP) {
          options.HelpRequested?.Invoke();
          continue;
        }

        if (response != NativeMethods.GTK_RESPONSE_OK && response != NativeMethods.ResponseApply)
          return null;

        if (ReadFontChoice(dialog, font, underline, strikeout, color, options.Color) is not { } chosen)
          return null;

        if (response == NativeMethods.GTK_RESPONSE_OK)
          return chosen;

        options.Apply?.Invoke(chosen);
      }
    } finally {
      NativeMethods.gtk_widget_destroy(dialog);
    }
  }

  /// <summary>The font chooser's current font, with the effect boxes' underline and strikeout, and the colour button's colour.</summary>
  private static FontDialogResult? ReadFontChoice(nint dialog, Font fallback, nint underline, nint strikeout, nint colorButton, Color color) {
    var raw = NativeMethods.gtk_font_chooser_get_font(dialog);
    if (raw == 0)
      return null;

    Font font;
    try {
      var description = Marshal.PtrToStringUTF8(raw);
      if (string.IsNullOrEmpty(description))
        return null;

      font = ParsePangoDescription(description, fallback);
    } finally {
      NativeMethods.g_free(raw);
    }

    if (underline != 0) {
      var style = font.Style & ~(FontStyle.Underline | FontStyle.Strikeout);
      if (NativeMethods.gtk_toggle_button_get_active(underline) != 0)
        style |= FontStyle.Underline;
      if (NativeMethods.gtk_toggle_button_get_active(strikeout) != 0)
        style |= FontStyle.Strikeout;

      font = font.WithStyle(style);
    }

    if (colorButton != 0) {
      NativeMethods.gtk_color_chooser_get_rgba(colorButton, out var rgba);
      color = ToColor(rgba);
    }

    return new FontDialogResult(font, color);
  }

  /// <summary>The font chooser's filter, <c>gboolean (const PangoFontFamily*, const PangoFontFace*, gpointer)</c>: monospaced families only.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
  private static int OnlyMonospace(nint family, nint face, nint userData) {
    try {
      return family != 0 && NativeMethods.pango_font_family_is_monospace(family) != 0 ? 1 : 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  /// <summary>Adds a dialog button whose response id is the <see cref="DialogResult"/> it stands for.</summary>
  private static void AddButton(nint dialog, string label, DialogResult result)
      => NativeMethods.gtk_dialog_add_button(dialog, label, (int)result);

  /// <summary>Populates the chooser's type drop-down and pre-activates the 1-based
  /// <paramref name="filterIndex"/>; each WinForms pattern list becomes one glob per <c>';'</c> entry.</summary>
  private static void AddFilters(nint dialog, FileDialogFilter[] filters, int filterIndex) {
    if (filters is not { Length: > 0 })
      return;

    for (var i = 0; i < filters.Length; ++i) {
      var filter = NativeMethods.gtk_file_filter_new();
      NativeMethods.gtk_file_filter_set_name(filter, filters[i].Name);
      foreach (var pattern in TrimmedSplit.Split(filters[i].Patterns, ';'))
        NativeMethods.gtk_file_filter_add_pattern(filter, pattern);

      NativeMethods.gtk_file_chooser_add_filter(dialog, filter);
      if (i == filterIndex - 1)
        NativeMethods.gtk_file_chooser_set_filter(dialog, filter);
    }
  }

  /// <summary>Reads the chooser's single selection, or <see langword="null"/> when nothing is selected.</summary>
  private static string[]? ReadSingleFilename(nint dialog) {
    var raw = NativeMethods.gtk_file_chooser_get_filename(dialog);
    if (raw == 0)
      return null;

    try {
      var path = Marshal.PtrToStringUTF8(raw);
      return string.IsNullOrEmpty(path) ? null : [path];
    } finally {
      NativeMethods.g_free(raw);
    }
  }

  /// <summary>Walks the chooser's <c>GSList</c> of selections, freeing every cell and payload.</summary>
  private static unsafe string[]? ReadFilenameList(nint dialog) {
    var list = NativeMethods.gtk_file_chooser_get_filenames(dialog);
    if (list == 0)
      return null;

    var paths = new List<string>();
    try {
      for (var cell = list; cell != 0; cell = ((NativeMethods.GSList*)cell)->Next) {
        var data = ((NativeMethods.GSList*)cell)->Data;
        var path = Marshal.PtrToStringUTF8(data);
        NativeMethods.g_free(data);
        if (!string.IsNullOrEmpty(path))
          paths.Add(path);
      }
    } finally {
      NativeMethods.g_slist_free(list);
    }

    return paths.Count > 0 ? [.. paths] : null;
  }

  /// <summary>Formats a font as a Pango description string, for example <c>"Sans Bold Italic 12"</c>.</summary>
  private static string BuildPangoDescription(Font font) {
    var bold = (font.Style & FontStyle.Bold) != 0 ? " Bold" : string.Empty;
    var italic = (font.Style & FontStyle.Italic) != 0 ? " Italic" : string.Empty;
#if NET6_0_OR_GREATER
    return string.Create(
        CultureInfo.InvariantCulture, $"{font.Family}{bold}{italic} {font.SizeInPoints:0.##}");
#else
    return string.Format(CultureInfo.InvariantCulture, "{0}{1}{2} {3:0.##}", font.Family, bold, italic, font.SizeInPoints);
#endif
  }

  /// <summary>
  /// Parses a Pango description back into a font: the trailing token is the point size, the common
  /// weight/slant keywords before it fold into the style flags, and the remainder is the family.
  /// Unrecognized tokens stay part of the family name.
  /// </summary>
  private static Font ParsePangoDescription(string description, Font fallback) {
    var tokens = description.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    var count = tokens.Length;

    var size = fallback.SizeInPoints;
    if (count > 1 && float.TryParse(tokens[count - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) {
      size = parsed;
      --count;
    }

    var style = FontStyle.Regular;
    while (count > 1) {
      var token = tokens[count - 1];
      if (token.Equals("Bold", StringComparison.OrdinalIgnoreCase))
        style |= FontStyle.Bold;
      else if (token.Equals("Italic", StringComparison.OrdinalIgnoreCase) || token.Equals("Oblique", StringComparison.OrdinalIgnoreCase))
        style |= FontStyle.Italic;
      else if (!token.Equals("Regular", StringComparison.OrdinalIgnoreCase))
        break;

      --count;
    }

    var family = string.Join(" ", tokens, 0, count);
    return new(family.Length == 0 ? fallback.Family : family, size, style);
  }
}
