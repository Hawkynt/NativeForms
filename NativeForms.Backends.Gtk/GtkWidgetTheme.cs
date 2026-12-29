using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// Dresses native widgets in a theme the application set (<see cref="Application.Theme"/> or
/// <see cref="Control.ThemeOverride"/>), whatever the desktop's theme looks like (#1198).
/// </summary>
/// <remarks>
/// <para>
/// A colour override alone is not enough: a GTK theme draws most faces as a <c>background-image</c>, which covers the
/// background colour, and the parts inside a widget (the text of a text view, the button of a combo box, the box of a
/// check button) have rules of their own. So a theme becomes one style sheet for this process, and a widget wears it by
/// a style class. Nothing else changes: the desktop's settings, GTK's own dialogs and the widgets of a form without a
/// theme keep the desktop's look.
/// </para>
/// <para>
/// The rules sit on the widget itself, and the parts inside it inherit or let it show through, so a colour the
/// application gives one control still wins over the theme.
/// </para>
/// </remarks>
internal static class GtkWidgetTheme {
  /// <summary>The colours a style sheet is made of; two themes with the same ones share it.</summary>
  private readonly record struct Palette(Color Control, Color Text, Color Disabled, Color Field, Color Accent, Color Selection, Color SelectionText, Color Border);

  private static readonly Dictionary<Palette, string> _classes = [];

  /// <summary>The style class that gives a widget the colours of <paramref name="theme"/>, made on first use.</summary>
  internal static string ClassOf(ITheme theme) {
    var palette = new Palette(theme.ControlBackground, theme.ControlText, theme.DisabledText, theme.FieldBackground, theme.Accent, theme.SelectionBackground, theme.SelectionText, theme.Border);
    if (_classes.TryGetValue(palette, out var name))
      return name;

    name = "nativeforms-theme-" + _classes.Count.ToString(CultureInfo.InvariantCulture);
    _classes.Add(palette, name);

    var screen = NativeMethods.gdk_screen_get_default();
    if (screen == 0)
      return name;

    var provider = NativeMethods.gtk_css_provider_new();
    NativeMethods.gtk_css_provider_load_from_data(provider, Sheet("." + name, palette), -1, 0);
    NativeMethods.gtk_style_context_add_provider_for_screen(screen, provider, NativeMethods.GTK_STYLE_PROVIDER_PRIORITY_APPLICATION);
    NativeMethods.g_object_unref(provider);
    return name;
  }

  /// <summary>Takes the class <paramref name="old"/> off the widget and puts <paramref name="name"/> on it.</summary>
  internal static void Apply(nint widget, string? old, string? name) {
    if (widget == 0)
      return;

    var context = NativeMethods.gtk_widget_get_style_context(widget);
    if (old is not null)
      NativeMethods.gtk_style_context_remove_class(context, old);
    if (name is not null)
      NativeMethods.gtk_style_context_add_class(context, name);
  }

  private static string Sheet(string c, Palette p) {
    const string plain = "background-image: none; border-image: none; box-shadow: none; text-shadow: none; -gtk-icon-shadow: none;";
    var (control, text, disabled, field, border) = (Css(p.Control), Css(p.Text), Css(p.Disabled), Css(p.Field), Css(p.Border));
    var (selection, selectionText, accent) = (Css(p.Selection), Css(p.SelectionText), Css(p.Accent));
    var (hover, bar) = (Css(Mix(p.Control, p.Text, 10)), Css(Mix(p.Control, p.Text, 40)));

    return $$"""
      button{{c}}:not(.link), combobox{{c}} button { {{plain}} background-color: {{control}}; border-color: {{border}}; }
      button{{c}}:not(.link):hover, combobox{{c}} button:hover { background-color: {{hover}}; }
      button{{c}}:not(.link):active, button{{c}}:not(.link):checked { background-color: {{selection}}; color: {{selectionText}}; }
      button{{c}}:not(.link), checkbutton{{c}}, radiobutton{{c}}, label{{c}}, combobox{{c}}, menu{{c}} { color: {{text}}; text-shadow: none; }
      button{{c}}:not(.link):active, button{{c}}:not(.link):checked { color: {{selectionText}}; }
      button{{c}}:not(.link):disabled, checkbutton{{c}}:disabled, radiobutton{{c}}:disabled, label{{c}}:disabled, combobox{{c}}:disabled { color: {{disabled}}; }
      button{{c}}:not(.link) label, checkbutton{{c}} label, radiobutton{{c}} label, combobox{{c}} * { color: inherit; text-shadow: none; }

      button{{c}}:link, button{{c}}:visited, button{{c}}:link label, button{{c}}:visited label { color: {{accent}}; text-shadow: none; }
      button{{c}}.link:disabled { color: {{disabled}}; }

      checkbutton{{c}} check, radiobutton{{c}} radio { {{plain}} -gtk-icon-source: builtin; background-color: {{field}}; border: 1px solid {{border}}; color: {{text}}; }
      radiobutton{{c}} radio { border-radius: 100%; }
      checkbutton{{c}} check:hover, radiobutton{{c}} radio:hover { border-color: {{accent}}; }
      checkbutton{{c}} check:checked, checkbutton{{c}} check:indeterminate, radiobutton{{c}} radio:checked { background-color: {{accent}}; border-color: {{accent}}; color: {{selectionText}}; }
      checkbutton{{c}} check:disabled, radiobutton{{c}} radio:disabled { background-color: {{control}}; border-color: {{border}}; color: {{disabled}}; }

      entry{{c}}, scrolledwindow{{c}} { {{plain}} background-color: {{field}}; border-color: {{border}}; color: {{text}}; caret-color: {{text}}; }
      entry{{c}}:focus { border-color: {{accent}}; }
      entry{{c}}:disabled, scrolledwindow{{c}}:disabled { background-color: {{control}}; color: {{disabled}}; }
      scrolledwindow{{c}} textview, scrolledwindow{{c}} textview text, scrolledwindow{{c}} treeview { background-image: none; background-color: transparent; color: inherit; caret-color: {{text}}; }
      entry{{c}} selection, scrolledwindow{{c}} textview text selection, scrolledwindow{{c}} treeview:selected, scrolledwindow{{c}} treeview.view:selected { background-image: none; background-color: {{selection}}; color: {{selectionText}}; }

      menu{{c}} { {{plain}} background-color: {{field}}; border-color: {{border}}; }
      menu{{c}} menuitem { {{plain}} background-color: transparent; color: inherit; }
      menu{{c}} menuitem:hover { background-color: {{selection}}; color: {{selectionText}}; }
      menu{{c}} menuitem * { color: inherit; }

      scrollbar{{c}}, scrolledwindow{{c}} scrollbar, scrollbar{{c}} trough, scrolledwindow{{c}} scrollbar trough { {{plain}} background-color: {{control}}; border-color: {{border}}; }
      scrollbar{{c}} slider, scrolledwindow{{c}} scrollbar slider { {{plain}} background-color: {{bar}}; border-color: transparent; }
      scrollbar{{c}} button, scrolledwindow{{c}} scrollbar button { {{plain}} -gtk-icon-source: builtin; background-color: {{control}}; border-color: {{border}}; color: {{text}}; }

      progressbar{{c}} trough, scale{{c}} trough { {{plain}} background-color: {{field}}; border-color: {{border}}; }
      progressbar{{c}} progress, scale{{c}} highlight { {{plain}} background-color: {{accent}}; border-color: {{accent}}; }
      scale{{c}} slider { {{plain}} border-radius: 3px; background-color: {{bar}}; border-color: {{border}}; }
      scale{{c}} marks, scale{{c}} value { color: {{text}}; }

      frame{{c}} > border { border-color: {{border}}; }
      frame{{c}} > label { color: {{text}}; text-shadow: none; }
      """;
  }

  private static string Css(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

  private static Color Mix(Color from, Color to, int percent) => Color.FromArgb(
      from.R + (((to.R - from.R) * percent) / 100),
      from.G + (((to.G - from.G) * percent) / 100),
      from.B + (((to.B - from.B) * percent) / 100));
}
