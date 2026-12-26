namespace Hawkynt.NativeForms;

/// <summary>
/// Something <see cref="Binding"/>s bind the properties of: a <see cref="Control"/> or a <see cref="ToolStripItem"/>,
/// as in Windows Forms.
/// </summary>
public interface IBindableComponent {
  /// <summary>The component's simple data bindings.</summary>
  ControlBindingsCollection DataBindings { get; }

  /// <summary>The currencies the component's bindings follow.</summary>
  BindingContext? BindingContext { get; set; }

  /// <summary>Raised when <see cref="BindingContext"/> changed.</summary>
  event EventHandler? BindingContextChanged;
}
