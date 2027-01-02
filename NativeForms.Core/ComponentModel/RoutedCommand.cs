using System.Windows.Input;

namespace Hawkynt.NativeForms.ComponentModel;

/// <summary>
/// A command without code of its own, as WPF's: who runs it is decided when it runs. It asks the control it starts at and then
/// each control around it, up to the form, for a <see cref="CommandBinding"/>; the text boxes of the toolkit answer the
/// clipboard and undo commands of <see cref="ApplicationCommands"/> themselves.
/// </summary>
/// <remarks>
/// <para>It starts at the <c>CommandTarget</c> of the button or menu item. Without one a button starts at itself, and an item of a
/// menu or bar at the control with the focus.</para>
/// <para>Whether it can run is asked again when the application has nothing else to do (<see cref="CommandRequery"/>), so nobody
/// has to report a change.</para>
/// </remarks>
/// <example>
/// <code>
/// static readonly RoutedCommand Reply = new("Reply", Keys.Control | Keys.R);
///
/// form.GetCommandBindings().Add(new(Reply, (_, _) =&gt; this.Answer(), (_, e) =&gt; e.CanExecute = this.list.SelectedIndex &gt;= 0));
/// replyButton.Command = Reply;   // enabled while a mail is selected; Ctrl+R runs it too
/// </code>
/// </example>
public partial class RoutedCommand : ICommand {
  /// <summary>Creates a command.</summary>
  /// <param name="name">Its name, for logs and for people; two commands of one name stay two.</param>
  /// <param name="inputGestures">The keys that run it wherever a <see cref="CommandBinding"/> for it is around the focus.</param>
  public RoutedCommand(string name = "", params Keys[] inputGestures) : this(name, null, inputGestures) { }

  /// <summary>Creates a command that says which class it belongs to, as WPF's do.</summary>
  /// <param name="name">Its name.</param>
  /// <param name="ownerType">The class that has it.</param>
  /// <param name="inputGestures">The keys that run it.</param>
  public RoutedCommand(string name, Type? ownerType, IEnumerable<Keys>? inputGestures = null) {
    ArgumentNullException.ThrowIfNull(name);
    this.Name = name;
    this.OwnerType = ownerType;
    this.InputGestures = [.. inputGestures ?? []];
  }

  /// <summary>The command's name.</summary>
  public string Name { get; }

  /// <summary>The class that has the command, where it was told.</summary>
  public Type? OwnerType { get; }

  /// <summary>The keys that run it wherever a <see cref="CommandBinding"/> for it is around the focus.</summary>
  public List<Keys> InputGestures { get; }

  /// <summary>Raised whenever the answer of <see cref="CanExecute(object?, Control?)"/> may be another one (<see cref="CommandRequery.Suggested"/>).</summary>
  public event EventHandler? CanExecuteChanged {
    add => CommandRequery.Suggested += value;
    remove => CommandRequery.Suggested -= value;
  }

  /// <summary>Whether somebody on the way from <paramref name="target"/> to its form can run the command.</summary>
  /// <param name="parameter">The argument of the command.</param>
  /// <param name="target">Where it starts; the control with the focus without one.</param>
  public bool CanExecute(object? parameter, Control? target) => CommandRouting.CanExecute(this, parameter, target ?? CommandRouting.Focused, out _);

  /// <summary>Runs the command at the first control on the way from <paramref name="target"/> to its form that can.</summary>
  /// <param name="parameter">The argument of the command.</param>
  /// <param name="target">Where it starts; the control with the focus without one.</param>
  public void Execute(object? parameter, Control? target) => CommandRouting.Execute(this, parameter, target ?? CommandRouting.Focused);

  /// <inheritdoc/>
  bool ICommand.CanExecute(object? parameter) => this.CanExecute(parameter, null);

  /// <inheritdoc/>
  void ICommand.Execute(object? parameter) => this.Execute(parameter, null);

  /// <summary>The <see cref="Name"/>.</summary>
  public override string ToString() => this.Name;
}

/// <summary>A <see cref="RoutedCommand"/> with a text for the menus and buttons that start it.</summary>
public partial class RoutedUICommand : RoutedCommand {
  /// <summary>Creates a command.</summary>
  /// <param name="text">What menus and buttons show.</param>
  /// <param name="name">Its name.</param>
  /// <param name="inputGestures">The keys that run it wherever a <see cref="CommandBinding"/> for it is around the focus.</param>
  public RoutedUICommand(string text = "", string name = "", params Keys[] inputGestures) : this(text, name, null, inputGestures) { }

  /// <summary>Creates a command that says which class it belongs to, as WPF's do.</summary>
  /// <param name="text">What menus and buttons show.</param>
  /// <param name="name">Its name.</param>
  /// <param name="ownerType">The class that has it.</param>
  /// <param name="inputGestures">The keys that run it.</param>
  public RoutedUICommand(string text, string name, Type? ownerType, IEnumerable<Keys>? inputGestures = null) : base(name, ownerType, inputGestures) {
    ArgumentNullException.ThrowIfNull(text);
    this.Text = text;
  }

  /// <summary>What menus and buttons show.</summary>
  public string Text { get; set; }
}
