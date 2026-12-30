using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// An icon of a <see cref="TaskDialogPage"/> or <see cref="TaskDialogFootnote"/>: one the system draws
/// (<see cref="Information"/>, <see cref="Warning"/>, the shields, …) or an image of the application's.
/// </summary>
/// <remarks>
/// Windows Forms builds a custom icon from a <c>Bitmap</c>, an <c>Icon</c> or a handle; here it is an
/// <see cref="IImage"/>, which is what both of the former become in a converted project. A decoded image
/// (<see cref="AnimatedImage"/>) shows its first frame in the platform dialog and animates in the composed one.
/// </remarks>
public partial class TaskDialogIcon : IDisposable {
  /// <summary>No icon.</summary>
  public static readonly TaskDialogIcon None = new(TaskDialogStandardIcon.None);

  /// <summary>An information symbol.</summary>
  public static readonly TaskDialogIcon Information = new(TaskDialogStandardIcon.Information);

  /// <summary>A warning symbol.</summary>
  public static readonly TaskDialogIcon Warning = new(TaskDialogStandardIcon.Warning);

  /// <summary>An error symbol.</summary>
  public static readonly TaskDialogIcon Error = new(TaskDialogStandardIcon.Error);

  /// <summary>A security shield.</summary>
  public static readonly TaskDialogIcon Shield = new(TaskDialogStandardIcon.Shield);

  /// <summary>A shield, with a blue bar across the top of the dialog.</summary>
  public static readonly TaskDialogIcon ShieldBlueBar = new(TaskDialogStandardIcon.ShieldBlueBar);

  /// <summary>A shield, with a gray bar across the top of the dialog.</summary>
  public static readonly TaskDialogIcon ShieldGrayBar = new(TaskDialogStandardIcon.ShieldGrayBar);

  /// <summary>A warning shield, with a yellow bar across the top of the dialog.</summary>
  public static readonly TaskDialogIcon ShieldWarningYellowBar = new(TaskDialogStandardIcon.ShieldWarningYellowBar);

  /// <summary>An error shield, with a red bar across the top of the dialog.</summary>
  public static readonly TaskDialogIcon ShieldErrorRedBar = new(TaskDialogStandardIcon.ShieldErrorRedBar);

  /// <summary>A success shield, with a green bar across the top of the dialog.</summary>
  public static readonly TaskDialogIcon ShieldSuccessGreenBar = new(TaskDialogStandardIcon.ShieldSuccessGreenBar);

  private TaskDialogIcon(TaskDialogStandardIcon standardIcon) => this.StandardIcon = standardIcon;

  /// <summary>An icon showing <paramref name="image"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="image"/> is <see langword="null"/>.</exception>
  public TaskDialogIcon(IImage image) {
    ArgumentNullException.ThrowIfNull(image);
    this.Image = image;
  }

  /// <summary>The system icon, or <see cref="TaskDialogStandardIcon.None"/> for an image.</summary>
  internal TaskDialogStandardIcon StandardIcon { get; }

  /// <summary>The application's image, or <see langword="null"/> for a system icon.</summary>
  internal IImage? Image { get; }

  /// <summary>Nothing to release: the image belongs to whoever made it. Kept so code written for Windows Forms' handle-owning icon compiles.</summary>
  public void Dispose() => GC.SuppressFinalize(this);
}
