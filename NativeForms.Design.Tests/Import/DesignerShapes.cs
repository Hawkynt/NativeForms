namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Self-written forms in the shapes older and other designers wrote <c>InitializeComponent</c> in (#476): the
/// .NET 1.1 single file, the VS 2005 partial pair, a VS 2010+ (.NET 4.x) form, the .NET 8 designer without <c>this.</c>, SharpDevelop, a
/// MonoDevelop-style hand-written form and a hand-edited designer file. Each one is a project-relative file set.
/// </summary>
internal static class DesignerShapes {
  /// <summary>Visual Studio .NET 2003: one file, no partial class, the designer region, <c>Main</c> in the form.</summary>
  public const string Net11 = """
    using System;
    using System.Drawing;
    using System.Collections;
    using System.ComponentModel;
    using System.Windows.Forms;
    using System.Data;

    namespace Legacy
    {
    	/// <summary>
    	/// Summary description for Form1.
    	/// </summary>
    	public class Form1 : System.Windows.Forms.Form
    	{
    		private System.Windows.Forms.Button button1;
    		private System.Windows.Forms.Label label1;
    		private System.Windows.Forms.TextBox textBox1;
    		private System.Windows.Forms.ListBox listBox1;
    		private System.Windows.Forms.NumericUpDown numericUpDown1;
    		private System.Windows.Forms.CheckBox checkBox1;
    		/// <summary>
    		/// Required designer variable.
    		/// </summary>
    		private System.ComponentModel.Container components = null;

    		public Form1()
    		{
    			//
    			// Required for Windows Form Designer support
    			//
    			InitializeComponent();

    			//
    			// TODO: Add any constructor code after InitializeComponent call
    			//
    		}

    		/// <summary>
    		/// Clean up any resources being used.
    		/// </summary>
    		protected override void Dispose( bool disposing )
    		{
    			if( disposing )
    			{
    				if (components != null)
    				{
    					components.Dispose();
    				}
    			}
    			base.Dispose( disposing );
    		}

    		#region Windows Form Designer generated code
    		/// <summary>
    		/// Required method for Designer support - do not modify
    		/// the contents of this method with the code editor.
    		/// </summary>
    		private void InitializeComponent()
    		{
    			this.button1 = new System.Windows.Forms.Button();
    			this.label1 = new System.Windows.Forms.Label();
    			this.textBox1 = new System.Windows.Forms.TextBox();
    			this.listBox1 = new System.Windows.Forms.ListBox();
    			this.numericUpDown1 = new System.Windows.Forms.NumericUpDown();
    			this.checkBox1 = new System.Windows.Forms.CheckBox();
    			((System.ComponentModel.ISupportInitialize)(this.numericUpDown1)).BeginInit();
    			this.SuspendLayout();
    			//
    			// button1
    			//
    			this.button1.Location = new System.Drawing.Point(200, 232);
    			this.button1.Name = "button1";
    			this.button1.TabIndex = 0;
    			this.button1.Text = "OK";
    			this.button1.Click += new System.EventHandler(this.button1_Click);
    			//
    			// label1
    			//
    			this.label1.Location = new System.Drawing.Point(8, 8);
    			this.label1.Name = "label1";
    			this.label1.Size = new System.Drawing.Size(100, 16);
    			this.label1.TabIndex = 1;
    			this.label1.Text = "Name:";
    			//
    			// textBox1
    			//
    			this.textBox1.Location = new System.Drawing.Point(112, 8);
    			this.textBox1.Name = "textBox1";
    			this.textBox1.Size = new System.Drawing.Size(160, 20);
    			this.textBox1.TabIndex = 2;
    			this.textBox1.Text = "";
    			this.textBox1.TextChanged += new System.EventHandler(this.textBox1_TextChanged);
    			//
    			// listBox1
    			//
    			this.listBox1.Items.AddRange(new object[] {
    																	"One",
    																	"Two",
    																	"Three"});
    			this.listBox1.Location = new System.Drawing.Point(8, 40);
    			this.listBox1.Name = "listBox1";
    			this.listBox1.Size = new System.Drawing.Size(264, 95);
    			this.listBox1.TabIndex = 3;
    			//
    			// numericUpDown1
    			//
    			this.numericUpDown1.Location = new System.Drawing.Point(8, 144);
    			this.numericUpDown1.Maximum = new System.Decimal(new int[] {
    																			  50,
    																			  0,
    																			  0,
    																			  0});
    			this.numericUpDown1.Name = "numericUpDown1";
    			this.numericUpDown1.TabIndex = 4;
    			//
    			// checkBox1
    			//
    			this.checkBox1.Location = new System.Drawing.Point(8, 176);
    			this.checkBox1.Name = "checkBox1";
    			this.checkBox1.TabIndex = 5;
    			this.checkBox1.Text = "Remember me";
    			//
    			// Form1
    			//
    			this.AutoScaleBaseSize = new System.Drawing.Size(5, 13);
    			this.ClientSize = new System.Drawing.Size(292, 266);
    			this.Controls.AddRange(new System.Windows.Forms.Control[] {
    																		  this.checkBox1,
    																		  this.numericUpDown1,
    																		  this.listBox1,
    																		  this.textBox1,
    																		  this.label1,
    																		  this.button1});
    			this.Name = "Form1";
    			this.Text = "Form1";
    			((System.ComponentModel.ISupportInitialize)(this.numericUpDown1)).EndInit();
    			this.ResumeLayout(false);

    		}
    		#endregion

    		/// <summary>
    		/// The main entry point for the application.
    		/// </summary>
    		[STAThread]
    		static void Main()
    		{
    			Application.Run(new Form1());
    		}

    		private void button1_Click(object sender, System.EventArgs e)
    		{
    			MessageBox.Show(this.textBox1.Text);
    		}

    		private void textBox1_TextChanged(object sender, System.EventArgs e)
    		{
    			this.button1.Enabled = this.textBox1.Text.Length > 0;
    		}
    	}
    }
    """;

  /// <summary>Visual Studio 2005 (.NET 2.0): the partial pair, everything fully qualified, nested regions and layout calls.</summary>
  public const string Net20Designer = """
    namespace Legacy
    {
        partial class Orders
        {
            /// <summary>
            /// Required designer variable.
            /// </summary>
            private System.ComponentModel.IContainer components = null;

            /// <summary>
            /// Clean up any resources being used.
            /// </summary>
            /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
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
                this.comboBox1 = new System.Windows.Forms.ComboBox();
                this.trackBar1 = new System.Windows.Forms.TrackBar();
                this.button1 = new System.Windows.Forms.Button();
                this.timer1 = new System.Windows.Forms.Timer(this.components);
                this.panel1.SuspendLayout();
                ((System.ComponentModel.ISupportInitialize)(this.trackBar1)).BeginInit();
                this.SuspendLayout();
                //
                // panel1
                //
                this.panel1.Controls.Add(this.comboBox1);
                this.panel1.Controls.Add(this.trackBar1);
                this.panel1.Dock = System.Windows.Forms.DockStyle.Top;
                this.panel1.Location = new System.Drawing.Point(0, 0);
                this.panel1.Name = "panel1";
                this.panel1.Size = new System.Drawing.Size(292, 100);
                this.panel1.TabIndex = 0;
                //
                // comboBox1
                //
                this.comboBox1.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
                this.comboBox1.FormattingEnabled = true;
                this.comboBox1.Items.AddRange(new object[] {
                "Open",
                "Closed"});
                this.comboBox1.Location = new System.Drawing.Point(12, 12);
                this.comboBox1.Name = "comboBox1";
                this.comboBox1.Size = new System.Drawing.Size(121, 21);
                this.comboBox1.TabIndex = 0;
                this.comboBox1.SelectedIndexChanged += new System.EventHandler(this.comboBox1_SelectedIndexChanged);
                //
                // trackBar1
                //
                this.trackBar1.Location = new System.Drawing.Point(12, 45);
                this.trackBar1.Maximum = 20;
                this.trackBar1.Name = "trackBar1";
                this.trackBar1.Size = new System.Drawing.Size(268, 45);
                this.trackBar1.TabIndex = 1;
                //
                // button1
                //
                this.button1.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
                this.button1.Location = new System.Drawing.Point(205, 231);
                this.button1.Name = "button1";
                this.button1.Size = new System.Drawing.Size(75, 23);
                this.button1.TabIndex = 1;
                this.button1.Text = "&Close";
                this.button1.UseVisualStyleBackColor = true;
                this.button1.Click += new System.EventHandler(this.button1_Click);
                //
                // timer1
                //
                this.timer1.Interval = 500;
                this.timer1.Tick += new System.EventHandler(this.timer1_Tick);
                //
                // Orders
                //
                this.AcceptButton = this.button1;
                this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
                this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
                this.ClientSize = new System.Drawing.Size(292, 266);
                this.Controls.Add(this.button1);
                this.Controls.Add(this.panel1);
                this.Name = "Orders";
                this.Text = "Orders";
                this.panel1.ResumeLayout(false);
                this.panel1.PerformLayout();
                ((System.ComponentModel.ISupportInitialize)(this.trackBar1)).EndInit();
                this.ResumeLayout(false);

            }

            #endregion

            private System.Windows.Forms.Panel panel1;
            private System.Windows.Forms.ComboBox comboBox1;
            private System.Windows.Forms.TrackBar trackBar1;
            private System.Windows.Forms.Button button1;
            private System.Windows.Forms.Timer timer1;
        }
    }
    """;

  public const string Net20Code = """
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Data;
    using System.Drawing;
    using System.Text;
    using System.Windows.Forms;

    namespace Legacy
    {
        public partial class Orders : Form
        {
            public Orders()
            {
                InitializeComponent();
            }

            private void button1_Click(object sender, EventArgs e)
            {
                this.Close();
            }

            private void comboBox1_SelectedIndexChanged(object sender, EventArgs e)
            {
                this.Text = this.comboBox1.Text;
            }

            private void timer1_Tick(object sender, EventArgs e)
            {
                this.trackBar1.Value = (this.trackBar1.Value + 1) % 20;
            }
        }
    }
    """;

  /// <summary>Visual Studio 2010 to 2019 (.NET 4.x): a menu, a tool tip in <c>components</c>, a picture box between <c>BeginInit</c> and <c>EndInit</c>.</summary>
  public const string Net4xDesigner = """
    namespace Classic
    {
        partial class Editor
        {
            /// <summary>
            /// Required designer variable.
            /// </summary>
            private System.ComponentModel.IContainer components = null;

            /// <summary>
            /// Clean up any resources being used.
            /// </summary>
            /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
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
                this.menuStrip1 = new System.Windows.Forms.MenuStrip();
                this.fileToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
                this.openToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
                this.exitToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
                this.pictureBox1 = new System.Windows.Forms.PictureBox();
                this.toolTip1 = new System.Windows.Forms.ToolTip(this.components);
                this.menuStrip1.SuspendLayout();
                ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).BeginInit();
                this.SuspendLayout();
                // 
                // menuStrip1
                // 
                this.menuStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
                this.fileToolStripMenuItem});
                this.menuStrip1.Location = new System.Drawing.Point(0, 0);
                this.menuStrip1.Name = "menuStrip1";
                this.menuStrip1.Size = new System.Drawing.Size(384, 24);
                this.menuStrip1.TabIndex = 0;
                this.menuStrip1.Text = "menuStrip1";
                // 
                // fileToolStripMenuItem
                // 
                this.fileToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
                this.openToolStripMenuItem,
                this.exitToolStripMenuItem});
                this.fileToolStripMenuItem.Name = "fileToolStripMenuItem";
                this.fileToolStripMenuItem.Size = new System.Drawing.Size(37, 20);
                this.fileToolStripMenuItem.Text = "&File";
                // 
                // openToolStripMenuItem
                // 
                this.openToolStripMenuItem.Name = "openToolStripMenuItem";
                this.openToolStripMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.O)));
                this.openToolStripMenuItem.Size = new System.Drawing.Size(146, 22);
                this.openToolStripMenuItem.Text = "&Open...";
                this.openToolStripMenuItem.Click += new System.EventHandler(this.openToolStripMenuItem_Click);
                // 
                // exitToolStripMenuItem
                // 
                this.exitToolStripMenuItem.Name = "exitToolStripMenuItem";
                this.exitToolStripMenuItem.Size = new System.Drawing.Size(146, 22);
                this.exitToolStripMenuItem.Text = "E&xit";
                this.exitToolStripMenuItem.Click += new System.EventHandler(this.exitToolStripMenuItem_Click);
                // 
                // pictureBox1
                // 
                this.pictureBox1.Dock = System.Windows.Forms.DockStyle.Fill;
                this.pictureBox1.Location = new System.Drawing.Point(0, 24);
                this.pictureBox1.Name = "pictureBox1";
                this.pictureBox1.Size = new System.Drawing.Size(384, 237);
                this.pictureBox1.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
                this.pictureBox1.TabIndex = 1;
                this.pictureBox1.TabStop = false;
                this.toolTip1.SetToolTip(this.pictureBox1, "The picture");
                // 
                // Editor
                // 
                this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
                this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
                this.ClientSize = new System.Drawing.Size(384, 261);
                this.Controls.Add(this.pictureBox1);
                this.Controls.Add(this.menuStrip1);
                this.MainMenuStrip = this.menuStrip1;
                this.Name = "Editor";
                this.Text = "Editor";
                this.menuStrip1.ResumeLayout(false);
                this.menuStrip1.PerformLayout();
                ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).EndInit();
                this.ResumeLayout(false);
                this.PerformLayout();

            }

            #endregion

            private System.Windows.Forms.MenuStrip menuStrip1;
            private System.Windows.Forms.ToolStripMenuItem fileToolStripMenuItem;
            private System.Windows.Forms.ToolStripMenuItem openToolStripMenuItem;
            private System.Windows.Forms.ToolStripMenuItem exitToolStripMenuItem;
            private System.Windows.Forms.PictureBox pictureBox1;
            private System.Windows.Forms.ToolTip toolTip1;
        }
    }
    """;

  public const string Net4xCode = """
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Data;
    using System.Drawing;
    using System.Linq;
    using System.Text;
    using System.Threading.Tasks;
    using System.Windows.Forms;

    namespace Classic
    {
        public partial class Editor : Form
        {
            public Editor()
            {
                InitializeComponent();
            }

            private void openToolStripMenuItem_Click(object sender, EventArgs e)
            {
                this.Text = "Opened";
            }

            private void exitToolStripMenuItem_Click(object sender, EventArgs e)
            {
                this.Close();
            }
        }
    }
    """;

  /// <summary>The .NET 8 designer: no <c>this.</c>, simple names from the implicit usings, method groups.</summary>
  public const string Net8Designer = """
    namespace Modern;

    partial class MainForm
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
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
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            button1 = new Button();
            groupBox1 = new GroupBox();
            radioButton1 = new RadioButton();
            radioButton2 = new RadioButton();
            groupBox1.SuspendLayout();
            SuspendLayout();
            //
            // button1
            //
            button1.Location = new Point(12, 12);
            button1.Name = "button1";
            button1.Size = new Size(75, 23);
            button1.TabIndex = 0;
            button1.Text = "button1";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            //
            // groupBox1
            //
            groupBox1.Controls.Add(radioButton2);
            groupBox1.Controls.Add(radioButton1);
            groupBox1.Location = new Point(12, 50);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(200, 100);
            groupBox1.TabIndex = 1;
            groupBox1.TabStop = false;
            groupBox1.Text = "Mode";
            //
            // radioButton1
            //
            radioButton1.AutoSize = true;
            radioButton1.Checked = true;
            radioButton1.Location = new Point(6, 22);
            radioButton1.Name = "radioButton1";
            radioButton1.Size = new Size(94, 19);
            radioButton1.TabIndex = 0;
            radioButton1.TabStop = true;
            radioButton1.Text = "Simple";
            radioButton1.UseVisualStyleBackColor = true;
            //
            // radioButton2
            //
            radioButton2.AutoSize = true;
            radioButton2.Location = new Point(6, 47);
            radioButton2.Name = "radioButton2";
            radioButton2.Size = new Size(94, 19);
            radioButton2.TabIndex = 1;
            radioButton2.Text = "Expert";
            radioButton2.UseVisualStyleBackColor = true;
            //
            // MainForm
            //
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(groupBox1);
            Controls.Add(button1);
            Name = "MainForm";
            Text = "Main";
            groupBox1.ResumeLayout(false);
            groupBox1.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private Button button1;
        private GroupBox groupBox1;
        private RadioButton radioButton1;
        private RadioButton radioButton2;
    }
    """;

  public const string Net8Code = """
    namespace Modern;

    public partial class MainForm : Form
    {
        public MainForm()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            Text = radioButton1.Checked ? "Simple" : "Expert";
        }
    }
    """;

  /// <summary>SharpDevelop 4: tabs, the nested Dispose check, <c>UseCompatibleTextRendering</c>, <c>Name</c> before <c>Text</c>.</summary>
  public const string SharpDevelopDesigner = """
    /*
     * Created by SharpDevelop.
     * Date: 03.05.2012
     * Time: 14:21
     *
     * To change this template use Tools | Options | Coding | Edit Standard Headers.
     */
    namespace Tools
    {
    	partial class MainForm
    	{
    		/// <summary>
    		/// Designer variable used to keep track of non-visual components.
    		/// </summary>
    		private System.ComponentModel.IContainer components = null;

    		/// <summary>
    		/// Disposes resources used by the form.
    		/// </summary>
    		/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    		protected override void Dispose(bool disposing)
    		{
    			if (disposing) {
    				if (components != null) {
    					components.Dispose();
    				}
    			}
    			base.Dispose(disposing);
    		}

    		/// <summary>
    		/// This method is required for Windows Forms designer support.
    		/// Do not change the method contents inside the source code editor. The Forms designer might
    		/// not be able to load this method if it was changed manually.
    		/// </summary>
    		private void InitializeComponent()
    		{
    			this.button1 = new System.Windows.Forms.Button();
    			this.label1 = new System.Windows.Forms.Label();
    			this.SuspendLayout();
    			//
    			// button1
    			//
    			this.button1.Location = new System.Drawing.Point(12, 12);
    			this.button1.Name = "button1";
    			this.button1.Size = new System.Drawing.Size(75, 23);
    			this.button1.TabIndex = 0;
    			this.button1.Text = "Go";
    			this.button1.UseCompatibleTextRendering = true;
    			this.button1.UseVisualStyleBackColor = true;
    			this.button1.Click += new System.EventHandler(this.Button1Click);
    			//
    			// label1
    			//
    			this.label1.Location = new System.Drawing.Point(12, 48);
    			this.label1.Name = "label1";
    			this.label1.Size = new System.Drawing.Size(260, 23);
    			this.label1.TabIndex = 1;
    			this.label1.Text = "Ready";
    			this.label1.UseCompatibleTextRendering = true;
    			//
    			// MainForm
    			//
    			this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
    			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
    			this.ClientSize = new System.Drawing.Size(284, 262);
    			this.Controls.Add(this.label1);
    			this.Controls.Add(this.button1);
    			this.Name = "MainForm";
    			this.Text = "Tools";
    			this.ResumeLayout(false);
    		}
    		private System.Windows.Forms.Label label1;
    		private System.Windows.Forms.Button button1;
    	}
    }
    """;

  public const string SharpDevelopCode = """
    /*
     * Created by SharpDevelop.
     * Date: 03.05.2012
     * Time: 14:21
     */
    using System;
    using System.Collections.Generic;
    using System.Drawing;
    using System.Windows.Forms;

    namespace Tools
    {
    	/// <summary>
    	/// Description of MainForm.
    	/// </summary>
    	public partial class MainForm : Form
    	{
    		public MainForm()
    		{
    			//
    			// The InitializeComponent() call is required for Windows Forms designer support.
    			//
    			InitializeComponent();
    		}

    		void Button1Click(object sender, EventArgs e)
    		{
    			label1.Text = "Done";
    		}
    	}
    }
    """;

  /// <summary>A MonoDevelop-era hand-written form: usings, no <c>this.</c>, <c>Text</c> before <c>Name</c>, method groups, regions nested in a region.</summary>
  public const string MonoDesigner = """
    using System;
    using System.Drawing;
    using System.Windows.Forms;

    namespace Mono.Sample
    {
    	public partial class Viewer
    	{
    		private System.ComponentModel.IContainer components = null;

    		#region Designer
    		protected override void Dispose (bool disposing)
    		{
    			if (disposing && components != null)
    				components.Dispose ();
    			base.Dispose (disposing);
    		}

    		private void InitializeComponent ()
    		{
    			#region Controls
    			pictureBox = new PictureBox ();
    			statusLabel = new Label ();
    			refresh = new Button ();
    			#endregion
    			SuspendLayout ();
    			/* the picture */
    			pictureBox.Dock = DockStyle.Fill;
    			pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
    			pictureBox.Name = "pictureBox";
    			// status line
    			statusLabel.Text = "No image";
    			statusLabel.Dock = DockStyle.Bottom;
    			statusLabel.Name = "statusLabel";
    			statusLabel.Height = 20;
    			refresh.Text = "Refresh";
    			refresh.Dock = DockStyle.Top;
    			refresh.Name = "refresh";
    			refresh.Click += OnRefresh;
    			#region Form
    			Text = "Viewer";
    			Name = "Viewer";
    			ClientSize = new Size (320, 240);
    			Controls.Add (pictureBox);
    			Controls.Add (statusLabel);
    			Controls.Add (refresh);
    			#endregion
    			ResumeLayout (false);
    			PerformLayout ();
    		}
    		#endregion

    		private PictureBox pictureBox;
    		private Label statusLabel;
    		private Button refresh;
    	}
    }
    """;

  public const string MonoCode = """
    using System;
    using System.Windows.Forms;

    namespace Mono.Sample
    {
    	public partial class Viewer : Form
    	{
    		public Viewer ()
    		{
    			InitializeComponent ();
    		}

    		void OnRefresh (object sender, EventArgs e)
    		{
    			statusLabel.Text = DateTime.Now.ToString ();
    		}
    	}
    }
    """;

  /// <summary>A designer file somebody edited by hand: a loop that adds buttons, a helper call and a local.</summary>
  public const string HandEditedDesigner = """
    namespace Store
    {
        partial class Keypad
        {
            private System.ComponentModel.IContainer components = null;

            protected override void Dispose(bool disposing)
            {
                if (disposing && (components != null))
                {
                    components.Dispose();
                }
                base.Dispose(disposing);
            }

            private void InitializeComponent()
            {
                this.display = new System.Windows.Forms.TextBox();
                this.SuspendLayout();
                //
                // display
                //
                this.display.Location = new System.Drawing.Point(12, 12);
                this.display.Name = "display";
                this.display.Size = new System.Drawing.Size(180, 20);
                this.display.TabIndex = 0;
                // keys 1-9, added by hand
                for (int i = 1; i <= 9; i++)
                {
                    var key = new System.Windows.Forms.Button();
                    key.Text = i.ToString();
                    key.Location = new System.Drawing.Point(12 + (i - 1) % 3 * 60, 40 + (i - 1) / 3 * 30);
                    key.Size = new System.Drawing.Size(56, 26);
                    key.Click += new System.EventHandler(this.Key_Click);
                    this.Controls.Add(key);
                }
                ApplyTheme();
                //
                // Keypad
                //
                this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
                this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
                this.ClientSize = new System.Drawing.Size(204, 140);
                this.Controls.Add(this.display);
                this.Name = "Keypad";
                this.Text = "Keypad";
                this.ResumeLayout(false);
                this.PerformLayout();

            }

            private System.Windows.Forms.TextBox display;
        }
    }
    """;

  public const string HandEditedCode = """
    using System;
    using System.Drawing;
    using System.Windows.Forms;

    namespace Store
    {
        public partial class Keypad : Form
        {
            public Keypad()
            {
                InitializeComponent();
            }

            private void ApplyTheme()
            {
                this.BackColor = Color.WhiteSmoke;
            }

            private void Key_Click(object sender, EventArgs e)
            {
                this.display.Text += ((Button)sender).Text;
            }
        }
    }
    """;

  /// <summary>One shape: the files a project would hold, and whether it turns on the SDK's implicit usings.</summary>
  internal sealed record Shape(IReadOnlyDictionary<string, string> Files, bool ImplicitUsings = false);

  /// <summary>The shapes' names, for test cases.</summary>
  public static IEnumerable<string> Names => All.Keys;

  /// <summary>Every shape, by name.</summary>
  public static IReadOnlyDictionary<string, Shape> All { get; } = new Dictionary<string, Shape> {
    ["net11-single-file"] = new(new Dictionary<string, string> { ["Form1.cs"] = Net11 }),
    ["net20-partial"] = new(new Dictionary<string, string> { ["Orders.Designer.cs"] = Net20Designer, ["Orders.cs"] = Net20Code }),
    ["net4x-menu"] = new(new Dictionary<string, string> { ["Editor.Designer.cs"] = Net4xDesigner, ["Editor.cs"] = Net4xCode }),
    ["net8-unqualified"] = new(new Dictionary<string, string> { ["MainForm.Designer.cs"] = Net8Designer, ["MainForm.cs"] = Net8Code }, ImplicitUsings: true),
    ["sharpdevelop"] = new(new Dictionary<string, string> { ["MainForm.Designer.cs"] = SharpDevelopDesigner, ["MainForm.cs"] = SharpDevelopCode }),
    ["monodevelop"] = new(new Dictionary<string, string> { ["Viewer.Designer.cs"] = MonoDesigner, ["Viewer.cs"] = MonoCode }),
    ["hand-edited"] = new(new Dictionary<string, string> { ["Keypad.Designer.cs"] = HandEditedDesigner, ["Keypad.cs"] = HandEditedCode }),
  };
}
