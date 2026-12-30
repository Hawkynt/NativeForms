namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// The <c>Application</c> members an app reaches for outside the loop (#769) convert unguarded: the data folders and
/// registry keys, culture and input language, Restart, the modal events, the message loop callback, the idle raiser,
/// the DPI mode, the caption format, the visual style state and SetSuspendState.
/// </summary>
[TestFixture]
internal sealed class WinFormsApplicationMembersTests {
  [Test]
  public void Application_members_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System;
        using System.Windows.Forms;
        class Main : Form {
          void Go() {
            var paths = Application.CommonAppDataPath + Application.LocalUserAppDataPath + Application.UserAppDataPath;
            var keys = Application.UserAppDataRegistry.Name + Application.CommonAppDataRegistry.Name;
            var culture = Application.CurrentCulture;
            Application.CurrentCulture = culture;
            var language = Application.CurrentInputLanguage;
            var quit = Application.AllowQuit && Application.UseVisualStyles;
            if (Application.VisualStyleState != System.Windows.Forms.VisualStyles.VisualStyleState.NoneEnabled)
              Application.VisualStyleState = System.Windows.Forms.VisualStyles.VisualStyleState.ClientAreaEnabled;
            var dpi = Application.HighDpiMode == HighDpiMode.PerMonitorV2;
            Application.SafeTopLevelCaptionFormat = "{0}";
            Application.EnterThreadModal += (s, e) => { };
            Application.LeaveThreadModal += (s, e) => { };
            Application.MessageLoopCallback running = () => true;
            Application.RegisterMessageLoop(running);
            Application.UnregisterMessageLoop();
            Application.RaiseIdle(EventArgs.Empty);
            var message = new Message();
            Application.FilterMessage(ref message);
            Application.SetSuspendState(PowerState.Suspend, false, false);
            Application.Restart();
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL").And.Contain("Application.Restart()"), result.Files["Main.cs"]);
  }
}
