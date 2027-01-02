using System.Windows.Input;

namespace Hawkynt.NativeForms.ComponentModel;

/// <summary>Takes a <see cref="RoutedCommand"/> from a control to its form, and a key or a click to the command it stands for. The rules are those of WPF's <c>CommandManager</c>.</summary>
internal static class CommandRouting {
  private static readonly AttachedProperty<CommandBindingCollection?> _commands = new();
  private static readonly AttachedProperty<InputBindingCollection?> _inputs = new();
  private static readonly RoutedCommand[] _editing = [
    ApplicationCommands.Copy, ApplicationCommands.Cut, ApplicationCommands.Paste, ApplicationCommands.Undo, ApplicationCommands.Redo, ApplicationCommands.SelectAll,
  ];

  /// <summary>Whether a control has bindings at all, so that a key does not look for them in vain.</summary>
  private static bool _hasBindings;
  private static bool _hasInputs;
  private static (MouseButtons Button, System.Drawing.Point At, long Ticks) _lastPress;
  private static readonly WeakReference<Control?> _lastPressed = new(null);

  internal static CommandBindingCollection CommandBindingsOf(Control control) {
    if (_commands.Get(control) is not { } bindings)
      _commands.Set(control, bindings = new());
    _hasBindings = true;
    return bindings;
  }

  internal static InputBindingCollection InputBindingsOf(Control control) {
    if (_inputs.Get(control) is not { } bindings)
      _inputs.Set(control, bindings = new());
    _hasBindings = _hasInputs = true;
    return bindings;
  }

  // --- Where a command starts ------------------------------------------------------------------------

  /// <summary>The control with the focus in the active window.</summary>
  internal static Control? Focused => FocusedIn(Form.ActiveForm);

  /// <summary>The control with the focus in a window, or the window.</summary>
  internal static Control? FocusedIn(Form? form) => form is null ? null : DropDownSurface.FocusedOver(form) ?? form.ActiveControl ?? form;

  /// <summary>Whether the control itself runs a command.</summary>
  internal static bool Runs(Control control, ICommand? command) {
    if (_commands.Get(control) is { } bindings)
      foreach (var binding in bindings)
        if (ReferenceEquals(binding.Command, command))
          return true;

    return false;
  }

  internal static bool CanExecute(ICommand command, object? parameter, Control? target)
    => command is RoutedCommand routed ? CanExecute(routed, parameter, target, out _) : command.CanExecute(parameter);

  internal static void Execute(ICommand command, object? parameter, Control? target) {
    if (command is RoutedCommand routed)
      Execute(routed, parameter, target);
    else
      command.Execute(parameter);
  }

  // --- The way up ------------------------------------------------------------------------------------

  internal static bool CanExecute(RoutedCommand command, object? parameter, Control? target, out bool continues) {
    continues = false;
    if (target is null)
      return false;

    var e = new CanExecuteRoutedEventArgs(command, parameter, target);
    for (var at = target; at is not null && !e.Handled; at = at.Parent) {
      if (_commands.Get(at) is { } bindings)
        for (var i = 0; i < bindings.Count && !e.Handled; ++i)
          if (ReferenceEquals(bindings[i].Command, command))
            bindings[i].Ask(at, e);

      if (!e.Handled && Edits(at, command) is { } can)
        (e.CanExecute, e.Handled) = (can, true);
    }

    continues = e.ContinueRouting;
    return e.CanExecute;
  }

  internal static void Execute(RoutedCommand command, object? parameter, Control? target) {
    if (target is null)
      return;

    var e = new ExecutedRoutedEventArgs(command, parameter, target);
    for (var at = target; at is not null && !e.Handled; at = at.Parent) {
      if (_commands.Get(at) is { } bindings)
        for (var i = 0; i < bindings.Count && !e.Handled; ++i)
          if (ReferenceEquals(bindings[i].Command, command))
            bindings[i].Run(at, e);

      if (!e.Handled && Edits(at, command) is { } can) {
        e.Handled = true;
        if (can)
          Edit(at, command);
      }
    }
  }

  // --- What text boxes do themselves ------------------------------------------------------------------

  private static TextBox? BoxOf(Control control) => control as TextBox ?? (control as ComboBox)?.EditorBox;

  /// <summary>Whether a text box can run an editing command now; <see langword="null"/> when that is for the controls around it to say.</summary>
  private static bool? Edits(Control control, RoutedCommand command) {
    if (Array.IndexOf(_editing, command) < 0 || !control.Enabled)
      return null;

    if (BoxOf(control) is { } box) {
      var isMasked = box.UseSystemPasswordChar || box.PasswordChar != '\0';
      return command == ApplicationCommands.Copy ? !isMasked && box.SelectionLength > 0
        : command == ApplicationCommands.SelectAll ? true
        : command == ApplicationCommands.Undo ? box.CanUndo ? true : null
        : command == ApplicationCommands.Redo ? box is RichTextBox { CanRedo: true } ? true : null
        : box.ReadOnly ? null
        : command != ApplicationCommands.Cut || !isMasked && box.SelectionLength > 0;
    }

    return control is not CodeTextBox code ? null
      : command == ApplicationCommands.Copy ? code.SelectionLength > 0
      : command == ApplicationCommands.SelectAll ? true
      : command == ApplicationCommands.Undo ? code.CanUndo ? true : null
      : command == ApplicationCommands.Redo ? code.CanRedo ? true : null
      : code.ReadOnly ? null
      : command != ApplicationCommands.Cut || code.SelectionLength > 0;
  }

  private static void Edit(Control control, RoutedCommand command) {
    var (box, code) = (BoxOf(control), control as CodeTextBox);
    if (command == ApplicationCommands.Copy) {
      box?.Copy();
      code?.Copy();
    } else if (command == ApplicationCommands.Cut) {
      box?.Cut();
      code?.Cut();
    } else if (command == ApplicationCommands.Paste) {
      box?.Paste();
      code?.Paste();
    } else if (command == ApplicationCommands.SelectAll) {
      box?.SelectAll();
      code?.SelectAll();
    } else if (command == ApplicationCommands.Undo) {
      box?.Undo();
      code?.Undo();
    } else {
      (box as RichTextBox)?.Redo();
      code?.Redo();
    }
  }

  /// <summary>Whether a control acts on a key itself, which a binding of the controls around it must not take.</summary>
  private static bool KeepsKey(Control control, Keys keys) {
    if (control is DataGridView)
      return keys is Keys.Delete or Keys.F2 or (Keys.Control | Keys.C) or (Keys.Control | Keys.Insert);
    if (BoxOf(control) is null && control is not CodeTextBox)
      return false;

    foreach (var command in _editing)
      if (command.InputGestures.Contains(keys))
        return true;

    return (keys & Keys.Alt) == 0 && (keys & Keys.KeyCode) switch {
      Keys.Back or Keys.Delete or Keys.Insert or Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End => true,
      Keys.PageUp or Keys.PageDown => (keys & Keys.Control) == 0,
      Keys.Enter => control is CodeTextBox or TextBox { Multiline: true },
      _ => false,
    };
  }

  // --- Keys and clicks --------------------------------------------------------------------------------

  /// <summary>Runs the command a key stands for at the control with the focus or around it; whether one took the key.</summary>
  internal static bool ProcessKey(Control source, Keys keys) {
    if (!_hasBindings)
      return false;

    for (var at = source; at is not null; at = at.Parent) {
      var input = _inputs.Get(at)?.Find(keys);
      var command = input?.Command;
      if (command is null) {
        if (KeepsKey(at, keys))
          return false;

        command = CommandOf(at, keys);
      }

      if (command is not null && Take(command, input, at))
        return true;
    }

    return false;
  }

  /// <summary>The first command the control runs that has the key among its own.</summary>
  private static RoutedCommand? CommandOf(Control control, Keys keys) {
    if (_commands.Get(control) is { } bindings)
      foreach (var binding in bindings)
        if (binding.Command.InputGestures.Contains(keys))
          return binding.Command;

    return null;
  }

  /// <summary>Runs the command a click stands for. What takes the focus by a click keeps the click from the controls around it.</summary>
  internal static void ProcessClick(Control source, MouseEventArgs e) {
    if (!_hasInputs)
      return;

    var (now, last) = (Environment.TickCount64, _lastPress);
    var clicks = _lastPressed.TryGetTarget(out var pressed) && ReferenceEquals(pressed, source) && last.Button == e.Button && now - last.Ticks <= Control.DoubleClickTime
      && Math.Abs(e.X - last.At.X) <= Control.DoubleClickSlop && Math.Abs(e.Y - last.At.Y) <= Control.DoubleClickSlop ? 2 : 1;
    // A third press begins a new pair.
    _lastPress = clicks == 2 ? default : (e.Button, e.Location, now);
    _lastPressed.SetTarget(source);
    for (var at = source; at is not null; at = at.Parent)
      if (_inputs.Get(at)?.Find((Keys)((int)e.Modifiers << 16), e.Button, clicks) is { } input && Take(input.Command!, input, at) || at.CanSelect)
        return;
  }

  /// <summary>Runs a command if it can run; whether its key is used up, which it is also when it cannot.</summary>
  private static bool Take(ICommand command, InputBinding? input, Control at) {
    if (ReferenceEquals(command, ApplicationCommands.NotACommand))
      return false;

    var (parameter, target) = (input?.CommandParameter, input?.CommandTarget ?? at);
    if (command is RoutedCommand routed) {
      if (!CanExecute(routed, parameter, target, out var continues))
        return !continues;
    } else if (!command.CanExecute(parameter))
      return true;

    Execute(command, parameter, target);
    return true;
  }
}
