using System;
using System.Threading;
using System.Windows.Forms;

namespace RuntimeApi {
  internal static class Program {
    [STAThread]
    private static void Main() {
      Application.SetHighDpiMode(HighDpiMode.SystemAware);
      Application.EnableVisualStyles();
      Application.SetCompatibleTextRenderingDefault(false);
      Application.ThreadException += OnThreadException;
      Application.ApplicationExit += OnApplicationExit;
      Application.Idle += OnIdle;
      Application.Run(new MainForm());
    }

    private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
      => MessageBox.Show(e.Exception.Message, Application.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error);

    private static void OnApplicationExit(object sender, EventArgs e) => Console.WriteLine("Bye from " + Application.ExecutablePath);

    private static void OnIdle(object sender, EventArgs e) {
      if (Application.OpenForms.Count == 0)
        Application.Exit();
    }
  }
}
