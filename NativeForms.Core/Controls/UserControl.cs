using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The base of a reusable piece of UI that is designed like a form: a <see cref="Panel"/> with its own
/// <c>InitializeComponent</c> in a <c>.Designer.cs</c>, placed on forms like any control. Derive from it,
/// design it in the NativeForms Designer, and other forms show it with its own design. It is not in the
/// toolbox itself; the project's user controls are.
/// </summary>
/// <example>
/// <code>
/// public partial class AddressBox : UserControl {
///   public AddressBox() => this.InitializeComponent();
///
///   public string? Caption { get; set; }
/// }
/// </code>
/// </example>
[DesignerBrowsable(false)]
public class UserControl : Panel {
  /// <summary>
  /// The size of the area its controls are laid out in, which a <c>.Designer.cs</c> sets as for a form.
  /// The same as <see cref="Control.Size"/>, as for a <see cref="Form"/>.
  /// </summary>
  public Size ClientSize {
    get => this.Size;
    set => this.Size = value;
  }
}
