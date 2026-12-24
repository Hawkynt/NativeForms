namespace Hawkynt.NativeForms;

/// <summary>
/// A range of a <see cref="LinkLabel"/>'s text, counted in text elements (what a reader sees as one
/// character): where it starts and how long it is. A <see cref="Length"/> of -1 runs to the end of the
/// text. The counterpart of <c>System.Windows.Forms.LinkArea</c>.
/// </summary>
public readonly record struct LinkArea(int Start, int Length) {
  /// <summary>Whether the area is (0, 0), which <see cref="LinkLabel.LinkArea"/> reads as "no link".</summary>
  public bool IsEmpty => this.Start == 0 && this.Length == 0;

  /// <inheritdoc/>
  public override string ToString() => $"{{Start={this.Start}, Length={this.Length}}}";
}

/// <summary>What <see cref="LinkLabel.LinkClicked"/> reports: the link that was activated and the mouse
/// button that did it (<see cref="MouseButtons.Left"/> for the keyboard).</summary>
public sealed class LinkLabelLinkClickedEventArgs(LinkLabel.Link? link, MouseButtons button) : EventArgs {
  /// <summary>Reports an activation by the primary button or the keyboard.</summary>
  public LinkLabelLinkClickedEventArgs(LinkLabel.Link? link) : this(link, MouseButtons.Left) { }

  /// <summary>The activated link, with its <see cref="LinkLabel.Link.LinkData"/>.</summary>
  public LinkLabel.Link? Link { get; } = link;

  /// <summary>The mouse button that activated the link.</summary>
  public MouseButtons Button { get; } = button;
}
