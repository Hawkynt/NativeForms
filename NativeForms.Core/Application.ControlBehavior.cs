namespace Hawkynt.NativeForms;

/// <summary>Whose peculiarities the controls follow where a change is made in code; see <see cref="Application.ControlBehavior"/>.</summary>
public enum ControlBehavior {
  /// <summary>The toolkit's own: every change is told of when it is made, also before the control is shown, and a removed selection goes to the neighbour.</summary>
  NativeForms,

  /// <summary>Those of Windows Forms, for converted projects.</summary>
  WindowsForms,
}

public static partial class Application {
  private static ControlBehavior? _controlBehavior;
  private static ControlBehavior _defaultControlBehavior;

  /// <summary>
  /// Whether the controls raise the events of a change made in code the way the toolkit documents (the default) or with
  /// the peculiarities of Windows Forms, which converted projects rely on. It covers what is a choice, not a fault, and
  /// applies to the whole application, because a control is set up and tells of changes before it has a parent that could pass
  /// it on.
  /// </summary>
  /// <remarks>
  /// With <see cref="ControlBehavior.WindowsForms"/>:
  /// <list type="bullet">
  /// <item><see cref="TabControl"/> raises no selection event before it is shown, <see cref="ListView"/> and <see cref="TreeView"/> raise theirs when they are;</item>
  /// <item>removing the selected page selects the first one, removing the selected node of a shown tree the next one, removing the selected item of a list none;</item>
  /// <item>removing or replacing a selected list item is told of only once the list is shown, removing that of a combo box never;</item>
  /// <item><c>CheckBox.Checked = true</c> leaves an indeterminate box as it is, an unknown <c>SelectedItem</c> the selection;</item>
  /// <item>a range that takes the value of a <see cref="TrackBar"/> along, a collapse that moves a tree's selection and a new <see cref="SelectionMode"/> raise no event.</item>
  /// </list>
  /// Data bindings follow a change that raises no event all the same. Set it before the first control is made; what is set here
  /// wins over <see cref="SetDefaultControlBehavior"/>. See <c>docs/application.md</c>.
  /// </remarks>
  public static ControlBehavior ControlBehavior {
    get => _controlBehavior ?? _defaultControlBehavior;
    set => _controlBehavior = value;
  }

  /// <summary>
  /// What <see cref="ControlBehavior"/> is where the application sets none: a library that needs a behaviour asks for it
  /// here, from a module initializer, and leaves the last word to the application. Converted projects do.
  /// </summary>
  public static void SetDefaultControlBehavior(ControlBehavior behavior) => _defaultControlBehavior = behavior;

  /// <summary>Whether <see cref="ControlBehavior"/> is that of Windows Forms.</summary>
  internal static bool FollowsWindowsForms => ControlBehavior == ControlBehavior.WindowsForms;

  /// <summary>Takes both back, for a test.</summary>
  internal static void ResetControlBehavior() => (_controlBehavior, _defaultControlBehavior) = (null, default);
}
