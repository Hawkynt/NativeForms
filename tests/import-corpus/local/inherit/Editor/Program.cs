using System;
using System.Windows.Forms;

namespace Editor
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.Run(new EditForm());
        }
    }
}
