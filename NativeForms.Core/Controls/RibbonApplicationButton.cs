using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The accent-coloured "File" tab at the left end of a <see cref="Ribbon"/>'s tab strip. A press opens
/// its <see cref="Backstage"/> over the whole window, or else drops its <see cref="Menu"/> (typically an
/// <see cref="ApplicationMenu"/>) below it, and always raises <see cref="Click"/>. Assign it to
/// <see cref="Ribbon.ApplicationButton"/>.
/// </summary>
public sealed class RibbonApplicationButton {
  internal Ribbon? Owner;
  internal int CachedWidth = -1;

  /// <summary>Creates an application button with the given caption.</summary>
  public RibbonApplicationButton(string text = "File") => this.Text = text;

  /// <summary>The caption; empty for an image-only button.</summary>
  public string Text {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>An icon drawn before the caption, or <see langword="null"/>.</summary>
  public IImage? Image {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The tab colour, or <see langword="null"/> for the theme accent.</summary>
  public Color? BackColor {
    get => field;
    set {
      field = value;
      this.Owner?.Invalidate();
    }
  }

  /// <summary>Whether the button reacts to presses.</summary>
  public bool Enabled {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Owner?.Invalidate();
    }
  } = true;

  /// <summary>The full-window page a press opens. Takes precedence over <see cref="Menu"/>.</summary>
  public Backstage? Backstage { get; set; }

  /// <summary>The menu a press drops when there is no <see cref="Backstage"/>.</summary>
  public ContextMenuStrip? Menu { get; set; }

  /// <summary>A form-wide chord that presses the button, such as Alt+F; <see cref="Keys.None"/> (the
  /// default) for none.</summary>
  public Keys ShortcutKeys { get; set; }

  /// <summary>Raised on every press, before the backstage or menu opens.</summary>
  public event EventHandler? Click;

  /// <summary>Presses the button: raises <see cref="Click"/>, then opens the backstage or the menu.
  /// A no-op while disabled.</summary>
  public void PerformClick() {
    if (!this.Enabled)
      return;

    this.Click?.Invoke(this, EventArgs.Empty);
    this.Owner?.OpenApplicationSurface(this);
  }

  private void Changed() {
    this.CachedWidth = -1;
    this.Owner?.Invalidate();
  }
}
