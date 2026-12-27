namespace Hawkynt.NativeForms.Design.Tests;

/// <summary><c>WindowsFormsSynchronizationContext</c> (#769) converts to <see cref="NativeFormsSynchronizationContext"/>, unguarded.</summary>
[TestFixture]
internal sealed class WinFormsSynchronizationContextTests {
  [Test]
  public void The_synchronization_context_converts_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Threading;
        using System.Windows.Forms;
        class Main : Form {
          void Go() {
            WindowsFormsSynchronizationContext.AutoInstall = false;
            using (var context = new WindowsFormsSynchronizationContext())
              context.Post(_ => Text = "posted", null);
            System.Windows.Forms.WindowsFormsSynchronizationContext.Uninstall();
            if (SynchronizationContext.Current is WindowsFormsSynchronizationContext) Text = "ui";
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL").And.Contain("NativeFormsSynchronizationContext.AutoInstall = false"), result.Files["Main.cs"]);
  }
}
