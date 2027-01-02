using System.Collections.ObjectModel;

namespace Hawkynt.NativeForms.ComponentModel;

/// <summary>Runs a <see cref="RoutedCommand"/>.</summary>
/// <param name="sender">The control with the <see cref="CommandBinding"/>.</param>
/// <param name="e">The command, its argument and where it started.</param>
public delegate void ExecutedRoutedEventHandler(object sender, ExecutedRoutedEventArgs e);

/// <summary>Says whether a <see cref="RoutedCommand"/> can run.</summary>
/// <param name="sender">The control with the <see cref="CommandBinding"/>.</param>
/// <param name="e">Takes the answer.</param>
public delegate void CanExecuteRoutedEventHandler(object sender, CanExecuteRoutedEventArgs e);

/// <summary>A <see cref="RoutedCommand"/> on its way from a control to the form.</summary>
public class ExecutedRoutedEventArgs : EventArgs {
  internal ExecutedRoutedEventArgs(RoutedCommand command, object? parameter, Control source) => (this.Command, this.Parameter, this.Source) = (command, parameter, source);

  /// <summary>The command.</summary>
  public RoutedCommand Command { get; }

  /// <summary>Its argument.</summary>
  public object? Parameter { get; }

  /// <summary>The control it started at.</summary>
  public Control Source { get; }

  /// <summary>The control it started at, under WPF's other name for it.</summary>
  public Control OriginalSource => this.Source;

  /// <summary>Whether the way ends here. The toolkit sets it after a handler ran.</summary>
  public bool Handled { get; set; }
}

/// <summary>The question whether a <see cref="RoutedCommand"/> can run.</summary>
public class CanExecuteRoutedEventArgs : EventArgs {
  internal CanExecuteRoutedEventArgs(RoutedCommand command, object? parameter, Control source) => (this.Command, this.Parameter, this.Source) = (command, parameter, source);

  /// <summary>The command.</summary>
  public RoutedCommand Command { get; }

  /// <summary>Its argument.</summary>
  public object? Parameter { get; }

  /// <summary>The control it starts at.</summary>
  public Control Source { get; }

  /// <summary>The control it starts at, under WPF's other name for it.</summary>
  public Control OriginalSource => this.Source;

  /// <summary>The answer. <see langword="false"/> asks the next control on the way, unless <see cref="Handled"/> is set.</summary>
  public bool CanExecute { get; set; }

  /// <summary>Whether a key that stands for the command still reaches the others while it cannot run.</summary>
  public bool ContinueRouting { get; set; }

  /// <summary>Whether the answer is final.</summary>
  public bool Handled { get; set; }
}

/// <summary>What a control does for a <see cref="RoutedCommand"/>; add it to <see cref="ControlCommands.GetCommandBindings"/>.</summary>
public partial class CommandBinding {
  /// <summary>Creates a binding.</summary>
  /// <param name="command">The command.</param>
  /// <param name="executed">Runs it.</param>
  /// <param name="canExecute">Says whether it can run; without one it always can.</param>
  public CommandBinding(RoutedCommand command, ExecutedRoutedEventHandler? executed = null, CanExecuteRoutedEventHandler? canExecute = null) {
    ArgumentNullException.ThrowIfNull(command);
    this.Command = command;
    this.Executed += executed;
    this.CanExecute += canExecute;
  }

  /// <summary>The command.</summary>
  public RoutedCommand Command { get; }

  /// <summary>Runs the command.</summary>
  public event ExecutedRoutedEventHandler? Executed;

  /// <summary>Says whether the command can run.</summary>
  public event CanExecuteRoutedEventHandler? CanExecute;

  internal void Ask(Control sender, CanExecuteRoutedEventArgs e) {
    if (this.CanExecute is { } ask)
      ask(sender, e);
    else if (this.Executed is not null)
      e.CanExecute = true;
    e.Handled |= e.CanExecute;
  }

  internal void Run(Control sender, ExecutedRoutedEventArgs e) {
    if (this.Executed is not { } run)
      return;

    var question = new CanExecuteRoutedEventArgs(e.Command, e.Parameter, e.Source);
    this.Ask(sender, question);
    if (!question.CanExecute)
      return;

    run(sender, e);
    e.Handled = true;
  }
}

/// <summary>The command bindings of a control.</summary>
public partial class CommandBindingCollection : Collection<CommandBinding> {
  internal CommandBindingCollection() { }

  /// <inheritdoc/>
  protected override void InsertItem(int index, CommandBinding item) {
    ArgumentNullException.ThrowIfNull(item);
    base.InsertItem(index, item);
  }

  /// <inheritdoc/>
  protected override void SetItem(int index, CommandBinding item) {
    ArgumentNullException.ThrowIfNull(item);
    base.SetItem(index, item);
  }
}
