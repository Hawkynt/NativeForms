using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;

namespace PrintQuote;

partial class QuoteForm {
  private Panel header = null!;
  private Label title = null!;
  private Label subtitle = null!;
  private Label jobLabel = null!;
  private TextBox job = null!;
  private Label copiesLabel = null!;
  private NumericUpDown quantity = null!;
  private Label paperLabel = null!;
  private ComboBox paper = null!;
  private Label optionsLabel = null!;
  private CheckBox color = null!;
  private CheckBox duplex = null!;
  private CheckBox rush = null!;
  private Panel estimate = null!;
  private Label totalLabel = null!;
  private Label summary = null!;
  private Label total = null!;
  private Button reset = null!;
  private Button copyQuote = null!;

  private void InitializeComponent() {
    this.header = new Panel();
    this.title = new Label();
    this.subtitle = new Label();
    this.jobLabel = new Label();
    this.job = new TextBox();
    this.copiesLabel = new Label();
    this.quantity = new NumericUpDown();
    this.paperLabel = new Label();
    this.paper = new ComboBox();
    this.optionsLabel = new Label();
    this.color = new CheckBox();
    this.duplex = new CheckBox();
    this.rush = new CheckBox();
    this.estimate = new Panel();
    this.totalLabel = new Label();
    this.summary = new Label();
    this.total = new Label();
    this.reset = new Button();
    this.copyQuote = new Button();
    this.SuspendLayout();

    // header
    this.header.Location = new Point(0, 0);
    this.header.Size = new Size(644, 74);
    this.header.TabIndex = 0;
    this.header.BackColor = Color.FromArgb(25, 53, 89);

    // title
    this.title.Location = new Point(24, 10);
    this.title.Size = new Size(400, 34);
    this.title.Text = "Print estimate";
    this.title.BackColor = Color.FromArgb(25, 53, 89);
    this.title.ForeColor = Color.White;
    this.title.Font = new Font("Arial", 17F, FontStyle.Bold);

    // subtitle
    this.subtitle.Location = new Point(26, 44);
    this.subtitle.Size = new Size(560, 22);
    this.subtitle.Text = "Choose a paper stock and finish for your print run.";
    this.subtitle.BackColor = Color.FromArgb(25, 53, 89);
    this.subtitle.ForeColor = Color.FromArgb(199, 222, 243);

    // jobLabel
    this.jobLabel.Location = new Point(24, 94);
    this.jobLabel.Size = new Size(312, 21);
    this.jobLabel.Text = "Job name";
    this.jobLabel.TabIndex = 1;
    this.jobLabel.ForeColor = Color.FromArgb(32, 63, 95);
    this.jobLabel.Font = new Font("Arial", 10F, FontStyle.Bold);

    // job
    this.job.Location = new Point(24, 119);
    this.job.Size = new Size(392, 30);
    this.job.Text = "Spring exhibition posters";
    this.job.TabIndex = 2;
    this.job.AccessibleName = "Job name";

    // copiesLabel
    this.copiesLabel.Location = new Point(440, 94);
    this.copiesLabel.Size = new Size(180, 21);
    this.copiesLabel.Text = "Copies";
    this.copiesLabel.TabIndex = 3;
    this.copiesLabel.ForeColor = Color.FromArgb(32, 63, 95);
    this.copiesLabel.Font = new Font("Arial", 10F, FontStyle.Bold);

    // quantity
    this.quantity.Location = new Point(440, 119);
    this.quantity.Size = new Size(180, 30);
    this.quantity.TabIndex = 4;
    this.quantity.Minimum = 1;
    this.quantity.Maximum = 10000;
    this.quantity.Value = 250;
    this.quantity.AccessibleName = "Copies";

    // paperLabel
    this.paperLabel.Location = new Point(24, 167);
    this.paperLabel.Size = new Size(325, 21);
    this.paperLabel.Text = "Paper stock";
    this.paperLabel.TabIndex = 5;
    this.paperLabel.ForeColor = Color.FromArgb(32, 63, 95);
    this.paperLabel.Font = new Font("Arial", 10F, FontStyle.Bold);

    // paper
    this.paper.Location = new Point(24, 192);
    this.paper.Size = new Size(292, 32);
    this.paper.TabIndex = 6;
    this.paper.DropDownStyle = ComboBoxStyle.DropDownList;
    this.paper.Items.Add("Standard 90 gsm");
    this.paper.Items.Add("Matte 170 gsm");
    this.paper.Items.Add("Card 300 gsm");
    this.paper.SelectedIndex = 1;
    this.paper.AccessibleName = "Paper stock";

    // optionsLabel
    this.optionsLabel.Location = new Point(344, 167);
    this.optionsLabel.Size = new Size(276, 21);
    this.optionsLabel.Text = "Print options";
    this.optionsLabel.TabIndex = 7;
    this.optionsLabel.ForeColor = Color.FromArgb(32, 63, 95);
    this.optionsLabel.Font = new Font("Arial", 10F, FontStyle.Bold);

    // color
    this.color.Location = new Point(344, 193);
    this.color.Size = new Size(118, 27);
    this.color.Text = "Full color";
    this.color.TabIndex = 8;
    this.color.Checked = true;

    // duplex
    this.duplex.Location = new Point(476, 193);
    this.duplex.Size = new Size(144, 27);
    this.duplex.Text = "Two-sided";
    this.duplex.TabIndex = 9;
    this.duplex.Checked = true;

    // rush
    this.rush.Location = new Point(344, 227);
    this.rush.Size = new Size(276, 27);
    this.rush.Text = "Priority service (+ USD 15)";
    this.rush.TabIndex = 10;

    // estimate
    this.estimate.Location = new Point(24, 273);
    this.estimate.Size = new Size(596, 79);
    this.estimate.TabIndex = 11;
    this.estimate.BackColor = Color.FromArgb(225, 242, 242);
    this.estimate.BorderStyle = BorderStyle.FixedSingle;
    this.estimate.Margin = new Padding(0, 8, 0, 8);
    this.estimate.Padding = new Padding(15, 9, 15, 9);

    // totalLabel
    this.totalLabel.Location = new Point(16, 10);
    this.totalLabel.Size = new Size(200, 25);
    this.totalLabel.Text = "Estimated total";
    this.totalLabel.BackColor = Color.FromArgb(225, 242, 242);
    this.totalLabel.ForeColor = Color.FromArgb(0, 100, 94);
    this.totalLabel.Font = new Font("Arial", 10F, FontStyle.Bold);

    // summary
    this.summary.Location = new Point(16, 40);
    this.summary.Size = new Size(377, 27);
    this.summary.Text = "250 copies   /   Matte 170 gsm   /   Two-sided";
    this.summary.BackColor = Color.FromArgb(225, 242, 242);
    this.summary.ForeColor = Color.FromArgb(32, 63, 95);

    // total
    this.total.Location = new Point(390, 20);
    this.total.Size = new Size(188, 39);
    this.total.Text = "USD 120.00";
    this.total.BackColor = Color.FromArgb(225, 242, 242);
    this.total.ForeColor = Color.FromArgb(0, 100, 94);
    this.total.Font = new Font("Arial", 17F, FontStyle.Bold);
    this.total.TextAlign = ContentAlignment.MiddleRight;

    // reset
    this.reset.Location = new Point(24, 373);
    this.reset.Size = new Size(108, 36);
    this.reset.Text = "Reset";
    this.reset.TabIndex = 12;
    this.reset.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

    // copyQuote
    this.copyQuote.Location = new Point(474, 373);
    this.copyQuote.Size = new Size(146, 36);
    this.copyQuote.Text = "Copy quote";
    this.copyQuote.TabIndex = 13;
    this.copyQuote.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;

    // QuoteForm
    this.ClientSize = new Size(644, 432);
    this.Text = "Print estimate";
    this.FormBorderStyle = FormBorderStyle.FixedDialog;
    this.MaximizeBox = false;
    this.StartPosition = FormStartPosition.CenterScreen;
    this.Controls.Add(this.header);
    this.header.Controls.Add(this.title);
    this.header.Controls.Add(this.subtitle);
    this.Controls.Add(this.jobLabel);
    this.Controls.Add(this.job);
    this.Controls.Add(this.copiesLabel);
    this.Controls.Add(this.quantity);
    this.Controls.Add(this.paperLabel);
    this.Controls.Add(this.paper);
    this.Controls.Add(this.optionsLabel);
    this.Controls.Add(this.color);
    this.Controls.Add(this.duplex);
    this.Controls.Add(this.rush);
    this.Controls.Add(this.estimate);
    this.estimate.Controls.Add(this.totalLabel);
    this.estimate.Controls.Add(this.summary);
    this.estimate.Controls.Add(this.total);
    this.Controls.Add(this.reset);
    this.Controls.Add(this.copyQuote);
    this.job.TextChanged += this.OptionsChanged;
    this.quantity.ValueChanged += this.OptionsChanged;
    this.paper.SelectedIndexChanged += this.OptionsChanged;
    this.color.CheckedChanged += this.OptionsChanged;
    this.duplex.CheckedChanged += this.OptionsChanged;
    this.rush.CheckedChanged += this.OptionsChanged;
    this.copyQuote.Click += this.CopyQuoteClick;
    this.reset.Click += this.ResetClick;
    this.ResumeLayout(false);
  }
}
