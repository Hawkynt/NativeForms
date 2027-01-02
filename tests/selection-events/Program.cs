using System.Globalization;

// Runs every case of Cases.cs on Windows Forms, before the control has a window and after, and writes the events it raised.
// The result is the oracle of SelectionEventTests: NativeForms.Tests/Fixtures/SelectionEvents.txt.
internal static class Program {
  [STAThread]
  private static void Main() {
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    foreach (var item in SelectionEventCases.All)
      foreach (var shown in new[] { false, true }) {
        var result = item.Run(shown, static form => {
          form.Show();
          Application.DoEvents();
        });
        Console.WriteLine($"{item.Name} | {(shown ? "shown" : "unshown")} => {result}");
      }
  }
}
