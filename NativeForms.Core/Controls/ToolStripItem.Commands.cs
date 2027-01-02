using System.Windows.Input;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

public abstract partial class ToolStripItem {
  /// <summary>What <see cref="Enabled"/> said last.</summary>
  private bool _lastEnabled = true;

  /// <summary>Whether <see cref="Enabled"/> said something else since the strip was last told to repaint for the command.</summary>
  private bool _enabledTurned;

  /// <summary>A parameter together with the rarely set target, which so costs the other items nothing.</summary>
  private sealed record TargetedParameter(object? Parameter, Control Target);

  private bool Answer(bool enabled) {
    _enabledTurned |= enabled != _lastEnabled;
    return _lastEnabled = enabled;
  }

  /// <summary>The command's guard changed; the effective <see cref="Enabled"/> may differ now.</summary>
  private void OnCanExecuteChanged(object? sender, EventArgs e) {
    // A command that is asked whenever the application is idle must not repaint each time: that is no idle.
    _ = this.Enabled;
    if (_enabledTurned || !CommandRequery.IsAsking) {
      _enabledTurned = false;
      this.NotifyOwner();
    }

    this.OnCommandCanExecuteChanged(e);
  }

  /// <summary>
  /// The control a <see cref="RoutedCommand"/> in <see cref="Command"/> starts at. Without one it is the control with the focus: in
  /// the window of the strip, or in that of the control a <see cref="ContextMenuStrip"/> was opened for. Other commands do not
  /// use it.
  /// </summary>
  public Control? CommandTarget {
    get => (_settings?.CommandParameter as TargetedParameter)?.Target;
    set {
      if (ReferenceEquals(this.CommandTarget, value))
        return;

      var parameter = this.CommandParameter;
      this.Settings.CommandParameter = value is null ? parameter : new TargetedParameter(parameter, value);
      this.NotifyOwner();
    }
  }

  private bool CanRun(ICommand command) => CommandRouting.CanExecute(command, this.CommandParameter, this.CommandSource(command));

  /// <summary>Where a command of the item starts.</summary>
  private Control? CommandSource(ICommand command) {
    if (command is not RoutedCommand || this.CommandTarget is not null)
      return this.CommandTarget;

    var owner = this.Owner;
    while (owner is ToolStripDropDown { OwnerItem: { } opener })
      owner = opener.Owner;
    if (owner is ContextMenuStrip { SourceControl: { } source })
      return CommandRouting.FocusedIn(source.FindForm()) ?? source;
    if (owner is not ToolStripBase strip)
      return CommandRouting.Focused;
    if (CommandRouting.Runs(strip, command))
      return strip;

    // A menu bar has the focus itself while it is used.
    var focused = CommandRouting.FocusedIn(strip.FindForm());
    return ReferenceEquals(focused, strip) ? strip.FocusReturn ?? strip : focused ?? strip;
  }
}
