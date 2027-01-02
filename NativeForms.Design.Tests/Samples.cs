using System.Text;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Hand-written <c>.Designer.cs</c> inputs, in the shapes the code model has to survive.</summary>
internal static class Samples {
  /// <summary>What the WinForms designer itself writes: block namespace, banners with a trailing space,
  /// casts around flags, a container, a component, a standard <c>Dispose</c> and a <c>#region</c>.</summary>
  public const string WinForms = """
    namespace Sample
    {
        partial class MainForm
        {
            /// <summary>
            /// Required designer variable.
            /// </summary>
            private System.ComponentModel.IContainer components = null;

            /// <summary>
            /// Clean up any resources being used.
            /// </summary>
            protected override void Dispose(bool disposing)
            {
                if (disposing && (components != null))
                {
                    components.Dispose();
                }
                base.Dispose(disposing);
            }

            #region Windows Form Designer generated code

            /// <summary>
            /// Required method for Designer support - do not modify
            /// the contents of this method with the code editor.
            /// </summary>
            private void InitializeComponent()
            {
                this.components = new System.ComponentModel.Container();
                this.panel1 = new System.Windows.Forms.Panel();
                this.button1 = new System.Windows.Forms.Button();
                this.label1 = new System.Windows.Forms.Label();
                this.timer1 = new System.Windows.Forms.Timer(this.components);
                this.panel1.SuspendLayout();
                this.SuspendLayout();
                //
                // panel1
                //
                this.panel1.Controls.Add(this.button1);
                this.panel1.Dock = System.Windows.Forms.DockStyle.Fill;
                this.panel1.Location = new System.Drawing.Point(0, 0);
                this.panel1.Name = "panel1";
                this.panel1.Size = new System.Drawing.Size(284, 261);
                this.panel1.TabIndex = 0;
                //
                // button1
                //
                this.button1.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
                this.button1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(128)))), ((int)(((byte)(0)))));
                this.button1.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
                this.button1.ForeColor = System.Drawing.Color.Red;
                this.button1.Location = new System.Drawing.Point(197, 226);
                this.button1.Name = "button1";
                this.button1.Size = new System.Drawing.Size(75, 23);
                this.button1.TabIndex = 0;
                this.button1.Text = "OK";
                this.button1.UseVisualStyleBackColor = true;
                this.button1.Click += new System.EventHandler(this.button1_Click);
                //
                // label1
                //
                this.label1.AutoSize = true;
                this.label1.Location = new System.Drawing.Point(12, 9);
                this.label1.Name = "label1";
                this.label1.Size = new System.Drawing.Size(35, 13);
                this.label1.TabIndex = 1;
                this.label1.Text = "Hello";
                this.label1.Tag = null;
                //
                // timer1
                //
                this.timer1.Interval = 500;
                this.timer1.Tick += this.timer1_Tick;
                //
                // MainForm
                //
                this.AcceptButton = this.button1;
                this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
                this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
                this.ClientSize = new System.Drawing.Size(284, 261);
                this.Controls.Add(this.label1);
                this.Controls.Add(this.panel1);
                this.Name = "MainForm";
                this.Text = "Main";
                this.panel1.ResumeLayout(false);
                this.ResumeLayout(false);
                this.PerformLayout();

            }

            #endregion

            private System.Windows.Forms.Panel panel1;
            private System.Windows.Forms.Button button1;
            private System.Windows.Forms.Label label1;
            private System.Windows.Forms.Timer timer1;
        }
    }
    """;

  /// <summary>Hand-formatted: file-scoped namespace, K&amp;R braces, two-space indent, odd spacing,
  /// comments between and after statements, unqualified names, an opaque statement, a loop, a helper
  /// call and a lambda handler.</summary>
  public const string HandFormatted = """
    using Hawkynt.NativeForms;

    namespace Sample;

    partial class Editor {
      private void InitializeComponent() {
        ok = new Button( );
        list = new ListBox();

        // the OK button
        ok.Text   =   "OK" ;   // keep this trailing comment
        ok.Width = 80;
        ok.Click += OnOk;
        /* a block comment */ ok.Tag = Strings.Ok;
        list.Items.AddRange(new object[] { "a", "b" });
        for (var i = 0; i < 3; ++i) list.Items.Add(i);
        LoadSettings();
        list.SelectedIndexChanged += (s, e) => { };
        Controls.AddRange(new Control[] {
          ok,
          list});
      }

      private Button ok;
      private ListBox list;
    }
    """;

  public const string Empty = """
    namespace Sample;

    partial class Blank {
      private void InitializeComponent() {
      }
    }
    """;

  public const string Missing = """
    namespace Sample;

    partial class Blank {
      private int _count;
    }
    """;

  public const string Generic = """
    namespace Sample;

    [System.Obsolete("legacy")]
    public sealed partial class Picker<T> : Form where T : class, new() {
      private Picker(IRepo r) {
        InitializeComponent();
      }

      private void InitializeComponent() {
        this.ok = new Button();
        this.ok.Text = "Pick";
        this.Controls.Add(this.ok);
      }

      private Button ok;
    }
    """;

  public const string Malformed = """
    namespace Sample;

    partial class Broken {
      private void InitializeComponent() {
        this.ok = new Button(;
        this.ok.Text = "x"
      }
    }
    """;

  /// <summary>A chain of panels <paramref name="depth"/> deep, each holding the next, with a button
  /// in the innermost one — written the way the canonical writer would.</summary>
  public static string Nested(int depth) {
    var sb = new StringBuilder();
    sb.Append("namespace Sample;\n\npartial class Deep {\n  private void InitializeComponent() {\n");
    for (var i = 1; i <= depth; ++i)
      sb.Append($"    this.panel{i} = new Panel();\n");
    sb.Append("    this.button1 = new Button();\n");
    sb.Append("    this.SuspendLayout();\n");
    for (var i = 1; i <= depth; ++i) {
      sb.Append($"    //\n    // panel{i}\n    //\n");
      sb.Append(i < depth ? $"    this.panel{i}.Controls.Add(this.panel{i + 1});\n" : $"    this.panel{i}.Controls.Add(this.button1);\n");
      sb.Append($"    this.panel{i}.Dock = DockStyle.Fill;\n");
    }
    sb.Append("    //\n    // button1\n    //\n    this.button1.Text = \"Deep\";\n");
    sb.Append("    //\n    // Deep\n    //\n    this.Controls.Add(this.panel1);\n    this.ResumeLayout(false);\n  }\n\n");
    for (var i = 1; i <= depth; ++i)
      sb.Append($"  private Panel panel{i};\n");
    sb.Append("  private Button button1;\n}\n");
    return sb.ToString();
  }

  /// <summary><paramref name="count"/> labels on one form.</summary>
  public static string Many(int count) {
    var sb = new StringBuilder();
    sb.Append("namespace Sample;\n\npartial class Big {\n  private void InitializeComponent() {\n");
    for (var i = 0; i < count; ++i)
      sb.Append($"    this.label{i} = new Label();\n");
    sb.Append("    this.SuspendLayout();\n");
    for (var i = 0; i < count; ++i)
      sb.Append($"    //\n    // label{i}\n    //\n    this.label{i}.Text = \"{i}\";\n    this.label{i}.Top = {i * 20};\n");
    sb.Append("    //\n    // Big\n    //\n");
    for (var i = 0; i < count; ++i)
      sb.Append($"    this.Controls.Add(this.label{i});\n");
    sb.Append("    this.ResumeLayout(false);\n  }\n\n");
    for (var i = 0; i < count; ++i)
      sb.Append($"  private Label label{i};\n");
    sb.Append("}\n");
    return sb.ToString();
  }

  public static string ToCrLf(string text) => text.Replace("\r\n", "\n").Replace("\n", "\r\n");

  public static string ToLf(string text) => text.Replace("\r\n", "\n");
}
