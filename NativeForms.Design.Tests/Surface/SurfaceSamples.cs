namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Designer files for the design-surface tests, in the shape the toolkit's own designer writes.</summary>
internal static class SurfaceSamples {
  /// <summary>
  /// A 400×300 form: a panel (200,20 150×120), a button (20,20 75×23) and a label (40,100 50×20) on the
  /// form, and a timer in the tray. The edges are far enough apart that a 10 px move snaps to nothing.
  /// </summary>
  public const string Editor = """
    namespace Sample;

    partial class Editor
    {
        private void InitializeComponent()
        {
            this.panel1 = new Panel();
            this.button1 = new Button();
            this.label1 = new Label();
            this.timer1 = new Timer();
            this.SuspendLayout();
            //
            // panel1
            //
            this.panel1.Location = new Point(200, 20);
            this.panel1.Name = "panel1";
            this.panel1.Size = new Size(150, 120);
            //
            // button1
            //
            this.button1.Location = new Point(20, 20);
            this.button1.Name = "button1";
            this.button1.Size = new Size(75, 23);
            this.button1.Text = "OK";
            //
            // label1
            //
            this.label1.AutoSize = false;
            this.label1.Location = new Point(40, 100);
            this.label1.Name = "label1";
            this.label1.Size = new Size(50, 20);
            this.label1.Text = "Hello";
            //
            // Editor
            //
            this.ClientSize = new Size(400, 300);
            this.Controls.Add(this.panel1);
            this.Controls.Add(this.button1);
            this.Controls.Add(this.label1);
            this.Text = "Editor";
            this.ResumeLayout(false);
        }

        private Panel panel1;
        private Button button1;
        private Label label1;
        private Timer timer1;
    }
    """;

  /// <summary>A form with a panel docked to the top (height 40) holding a button anchored to the right, and a panel filling the rest.</summary>
  public const string Docked = """
    namespace Sample;

    partial class Docked
    {
        private void InitializeComponent()
        {
            this.top = new Panel();
            this.fill = new Panel();
            this.ok = new Button();
            this.SuspendLayout();
            this.top.Controls.Add(this.ok);
            this.top.Dock = DockStyle.Top;
            this.top.Size = new Size(300, 40);
            this.ok.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            this.ok.Location = new Point(200, 8);
            this.ok.Size = new Size(75, 23);
            this.fill.Dock = DockStyle.Fill;
            this.ClientSize = new Size(300, 200);
            this.Controls.Add(this.fill);
            this.Controls.Add(this.top);
            this.ResumeLayout(false);
        }

        private Panel top;
        private Panel fill;
        private Button ok;
    }
    """;

  /// <summary>An empty 300×200 form with one panel at (50,50) sized 100×80.</summary>
  public const string PanelOnly = """
    namespace Sample;

    partial class Host
    {
        private void InitializeComponent()
        {
            this.panel1 = new Panel();
            this.SuspendLayout();
            //
            // panel1
            //
            this.panel1.Location = new Point(50, 50);
            this.panel1.Name = "panel1";
            this.panel1.Size = new Size(100, 80);
            //
            // Host
            //
            this.ClientSize = new Size(300, 200);
            this.Controls.Add(this.panel1);
            this.ResumeLayout(false);
        }

        private Panel panel1;
    }
    """;

  public static DesignHistory History(string text) => new(DesignDocument.Parse(text));

  public static DesignSurface Surface(string text) => new(History(text), ToolkitCatalog.Catalog);
}
