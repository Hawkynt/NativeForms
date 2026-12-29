using System.Globalization;

namespace Hawkynt.NativeForms.StartupProbe;

/// <summary>
/// The <c>held</c> scenario (#1087): what <see cref="ManagedHeap"/> reads for a tree of controls, and for the same tree
/// with extra objects kept alive for every control, as a leak would. <c>ManagedHeapTests</c> runs it under both collectors.
/// </summary>
internal static class HeldObjects {
  /// <summary>The controls in the tree, and the objects of 256 bytes each of them keeps in the second reading.</summary>
  private const int Controls = 1000, ObjectsEach = 4;

  /// <summary>Starts the line with the two readings, in bytes: <c>held PLAIN WITH-EXTRA EXTRA</c>.</summary>
  public const string Prefix = "held ";

  /// <summary>Writes the readings.</summary>
  public static void Report() {
    var panel = new Panel();
    for (var i = 0; i < Controls; ++i)
      panel.Controls.Add(new Button());

    var kept = new object[Controls * ObjectsEach];
    var plain = ManagedHeap.LiveBytes();
    for (var i = 0; i < kept.Length; ++i) {
      kept[i] = new byte[232]; // 256 with its header, type and length
      _ = new byte[232]; // the same again as garbage, which must not count
    }

    var leaking = ManagedHeap.LiveBytes();
    GC.KeepAlive(kept);
    GC.KeepAlive(panel);
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{Prefix}{plain} {leaking} {kept.Length * 256}"));
  }
}
