using System.Collections.ObjectModel;
using System.Windows.Input;

namespace Hawkynt.NativeForms.ComponentModel;

/// <summary>
/// A key, or a click, that runs a command while the focus (or the pointer) is in the control that has it or in one inside it; add
/// it to <see cref="ControlCommands.GetInputBindings"/>. On the form it is a shortcut of the whole window.
/// </summary>
/// <remarks>
/// The key goes to the command also while that cannot run, and to nobody else. Keys a text box edits with stay its own, unless the
/// binding is on the text box itself.
/// </remarks>
/// <example><code>form.GetInputBindings().Add(new(model.Save, Keys.Control | Keys.S));</code></example>
public partial class InputBinding {
  /// <summary>Creates a binding without a command yet.</summary>
  /// <param name="keys">The key with its modifiers.</param>
  public InputBinding(Keys keys) => this.Keys = keys;

  /// <summary>Creates a binding of a key.</summary>
  /// <param name="command">The command.</param>
  /// <param name="keys">The key with its modifiers.</param>
  public InputBinding(ICommand? command, Keys keys) => (this.Command, this.Keys) = (command, keys);

  /// <summary>Creates a binding of a mouse button.</summary>
  /// <param name="button">The button.</param>
  /// <param name="clicks">1 for a click, 2 for a double click.</param>
  /// <param name="modifiers">The keys that are held: <see cref="Keys.Control"/>, <see cref="Keys.Shift"/>, <see cref="Keys.Alt"/>.</param>
  public InputBinding(MouseButtons button, int clicks = 1, Keys modifiers = Keys.None) => (this.Button, this.Clicks, this.Keys) = (button, clicks, modifiers & Keys.Modifiers);

  /// <summary>The key with its modifiers; the modifiers alone for a mouse button.</summary>
  public Keys Keys { get; set; }

  /// <summary>The mouse button; <see cref="MouseButtons.None"/> for a key.</summary>
  public MouseButtons Button { get; }

  /// <summary>The clicks it takes.</summary>
  public int Clicks { get; }

  /// <summary>The command; <see langword="null"/> takes no key.</summary>
  public ICommand? Command { get; set; }

  /// <summary>Its argument.</summary>
  public object? CommandParameter { get; set; }

  /// <summary>Where a <see cref="RoutedCommand"/> starts; the control that has the binding without one.</summary>
  public Control? CommandTarget { get; set; }
}

/// <summary>The input bindings of a control. Of two for the same key the later one counts.</summary>
public partial class InputBindingCollection : Collection<InputBinding> {
  internal InputBindingCollection() { }

  /// <inheritdoc/>
  protected override void InsertItem(int index, InputBinding item) {
    ArgumentNullException.ThrowIfNull(item);
    base.InsertItem(index, item);
  }

  /// <inheritdoc/>
  protected override void SetItem(int index, InputBinding item) {
    ArgumentNullException.ThrowIfNull(item);
    base.SetItem(index, item);
  }

  internal InputBinding? Find(Keys keys, MouseButtons button = MouseButtons.None, int clicks = 0) {
    for (var i = this.Count - 1; i >= 0; --i)
      if (this[i] is { Command: not null } found && found.Keys == keys && found.Button == button && found.Clicks == clicks)
        return found;

    return null;
  }
}

/// <summary>The commands a control runs and the keys it runs them by. A control that has none pays nothing for them.</summary>
public static class ControlCommands {
  /// <summary>What the control does for commands that start at it or inside it.</summary>
  /// <param name="control">The control; the form for the whole window.</param>
  public static CommandBindingCollection GetCommandBindings(this Control control) => CommandRouting.CommandBindingsOf(control);

  /// <summary>The keys and clicks that run a command while the focus or the pointer is at the control or inside it.</summary>
  /// <param name="control">The control; the form for the whole window.</param>
  public static InputBindingCollection GetInputBindings(this Control control) => CommandRouting.InputBindingsOf(control);
}
