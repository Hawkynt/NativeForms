namespace Hawkynt.NativeForms;

/// <summary>
/// A link in the commands pane of a <see cref="PropertyGrid"/>: an action on the selected object, such as
/// "Edit items…" or "Reset to defaults". The pane shows while
/// <see cref="PropertyGrid.CommandsVisibleIfAvailable"/> is set and <see cref="PropertyGrid.Commands"/>
/// holds at least one command.
/// </summary>
/// <param name="text">The link text.</param>
/// <param name="execute">What a click on the link runs.</param>
public sealed class PropertyGridCommand(string text, Action execute) {
  /// <summary>The link text.</summary>
  public string Text { get; set; } = text ?? throw new ArgumentNullException(nameof(text));

  /// <summary>What a click on the link runs.</summary>
  public Action Execute { get; set; } = execute ?? throw new ArgumentNullException(nameof(execute));

  /// <summary>Whether the link can be clicked; a disabled one paints in
  /// <see cref="PropertyGrid.CommandsDisabledLinkColor"/>. Defaults to <see langword="true"/>.</summary>
  public bool Enabled { get; set; } = true;
}
