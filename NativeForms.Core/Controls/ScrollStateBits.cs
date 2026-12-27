namespace Hawkynt.NativeForms;

/// <summary>The bits of Windows Forms' <c>ScrollableControl.GetScrollState</c>/<c>SetScrollState</c>, with their values.</summary>
internal static class ScrollStateBits {
  public const int AutoScrolling = 0x0001;
  public const int HScrollVisible = 0x0002;
  public const int VScrollVisible = 0x0004;
  public const int UserHasScrolled = 0x0008;
  public const int FullDrag = 0x0010;
}
