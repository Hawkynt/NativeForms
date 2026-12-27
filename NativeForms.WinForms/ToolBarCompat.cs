using System.Drawing;
using System.Runtime.CompilerServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>How a removed <c>ToolBar</c> drew its buttons (#762); a tool strip draws them flat in the theme either way.</summary>
public enum ToolBarAppearance {
  /// <summary>Raised three-dimensional buttons.</summary>
  Normal = 0,

  /// <summary>Flat buttons that show a border under the pointer.</summary>
  Flat = 1,
}

/// <summary>Where a removed <c>ToolBar</c> put a button's text against its image (#762): the items'
/// <see cref="ToolStripItem.TextImageRelation"/>.</summary>
public enum ToolBarTextAlign {
  /// <summary>Under the image (<see cref="TextImageRelation.ImageAboveText"/>), the default.</summary>
  Underneath = 0,

  /// <summary>Right of the image (<see cref="TextImageRelation.ImageBeforeText"/>).</summary>
  Right = 1,
}

/// <summary>What a removed <c>ToolBarButton</c> was (#762); the importer picks the tool strip item from it.</summary>
public enum ToolBarButtonStyle {
  /// <summary>A <see cref="ToolStripButton"/>.</summary>
  PushButton = 1,

  /// <summary>A <see cref="ToolStripButton"/> that checks on click.</summary>
  ToggleButton = 2,

  /// <summary>A <see cref="ToolStripSeparator"/>.</summary>
  Separator = 3,

  /// <summary>A <see cref="ToolStripSplitButton"/> or <see cref="ToolStripDropDownButton"/>.</summary>
  DropDownButton = 4,
}

/// <summary>
/// The removed <c>ToolBar</c>'s <c>Appearance</c>, <c>TextAlign</c> and <c>ButtonSize</c> on the tool strip it becomes
/// (#762). <c>TextAlign</c> and <c>ButtonSize</c> apply to the items the strip holds when they are set.
/// </summary>
public static class ToolBarCompat {
  /// <summary>The button size WinForms reports for a tool bar that never set one and has no buttons.</summary>
  private static readonly Size DefaultButtonSize = new(24, 22);

  private sealed class Settings {
    public ToolBarAppearance Appearance;
    public ToolBarTextAlign TextAlign;
    public Size ButtonSize;
  }

  private static readonly ConditionalWeakTable<ToolStrip, Settings> _settings = new();

  extension(ToolStrip strip) {
    /// <summary>The look the tool bar asked for; kept, as the strip draws its buttons flat in the theme either way.</summary>
    public ToolBarAppearance Appearance {
      get => _settings.TryGetValue(strip, out var settings) ? settings.Appearance : ToolBarAppearance.Normal;
      set => _settings.GetOrCreateValue(strip).Appearance = value;
    }

    /// <summary>Where the buttons' text goes: under the image, or right of it; setting it sets every item's
    /// <see cref="ToolStripItem.TextImageRelation"/>.</summary>
    public ToolBarTextAlign TextAlign {
      get => _settings.TryGetValue(strip, out var settings) ? settings.TextAlign : ToolBarTextAlign.Underneath;
      set {
        _settings.GetOrCreateValue(strip).TextAlign = value;
        foreach (var item in strip.Items)
          if (item is not ToolStripSeparator)
            item.TextImageRelation = value == ToolBarTextAlign.Right ? TextImageRelation.ImageBeforeText : TextImageRelation.ImageAboveText;
      }
    }

    /// <summary>The size of the buttons: the one set, else the first button's, else 24 × 22; setting it gives every
    /// button but the separators that fixed size.</summary>
    public Size ButtonSize {
      get {
        if (_settings.TryGetValue(strip, out var settings) && !settings.ButtonSize.IsEmpty)
          return settings.ButtonSize;
        foreach (var item in strip.Items)
          if (item is not ToolStripSeparator)
            return item.Size;
        return DefaultButtonSize;
      }
      set {
        ArgumentOutOfRangeException.ThrowIfNegative(value.Width);
        ArgumentOutOfRangeException.ThrowIfNegative(value.Height);
        _settings.GetOrCreateValue(strip).ButtonSize = value;
        foreach (var item in strip.Items)
          if (item is not ToolStripSeparator) {
            item.AutoSize = false;
            item.Size = value;
          }
      }
    }
  }
}
