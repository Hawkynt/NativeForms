using Hawkynt.NativeForms;

namespace PrintQuote;

internal sealed partial class QuoteForm : Form {
  public QuoteForm() {
    this.InitializeComponent();
    this.UpdateQuote();
  }

  private void OptionsChanged(object? sender, EventArgs e) => this.UpdateQuote();

  private void UpdateQuote() {
    var sheet = this.paper.SelectedIndex switch { 1 => 0.12m, 2 => 0.26m, _ => 0.06m };
    var ink = this.color.Checked ? 0.18m : 0.04m;
    var sides = this.duplex.Checked ? 2 : 1;
    var cost = (sheet + ink * sides) * this.quantity.Value + (this.rush.Checked ? 15m : 0m);
    this.total.Text = $"USD {cost:N2}";
    this.summary.Text = $"{this.quantity.Value:0} copies   /   {this.paper.SelectedItem}   /   {(sides == 2 ? "Two-sided" : "One-sided")}";
    this.copyQuote.Text = "Copy quote";
  }

  private void CopyQuoteClick(object? sender, EventArgs e) {
    var options = this.color.Checked ? "Full color" : "Black and white";
    var delivery = this.rush.Checked ? "Priority" : "Standard";
    Clipboard.SetText($"{this.job.Text}\n{this.summary.Text}\n{options}   /   {delivery}\nTotal  {this.total.Text}");
    this.copyQuote.Text = "Copied";
  }

  private void ResetClick(object? sender, EventArgs e) {
    this.job.Text = "";
    this.quantity.Value = 100;
    this.paper.SelectedIndex = 0;
    this.color.Checked = true;
    this.duplex.Checked = this.rush.Checked = false;
    this.UpdateQuote();
    this.job.Focus();
  }
}
