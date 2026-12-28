namespace FastColoredTextBoxNS;

partial class FastColoredTextBox {
  /// <summary>
  /// Prints range of text
  /// </summary>
  public virtual void Print(Range range, PrintDialogSettings settings) {
    if (range == null)
      range = Range;

    if (range.Text == string.Empty)
      return;

    //change visible range
    visibleRange = range;
    try {
      //call handlers for VisibleRange
      if (VisibleRangeChanged != null)
        VisibleRangeChanged(this, new EventArgs());
      if (VisibleRangeChangedDelayed != null)
        VisibleRangeChangedDelayed(this, new EventArgs());
    } finally {
      //restore visible range
      visibleRange = null;
    }

    using var document = new TextPrintDocument(this, range, settings);
    var owner = this.FindForm();
    if (settings.ShowPrintPreviewDialog) {
      using var preview = new PrintPreviewDialog { Document = document };
      preview.ShowDialog(owner);
      return;
    }

    if (settings.ShowPageSetupDialog)
      new PageSetupDialog { Document = document }.ShowDialog(owner);

    if (settings.ShowPrintDialog && new PrintDialog { Document = document }.ShowDialog(owner) != DialogResult.OK)
      return;

    document.Print();
  }

  protected virtual string PrepareHtmlText(string s) {
    return s.Replace("<", "&lt;").Replace(">", "&gt;").Replace("&", "&amp;");
  }

  /// <summary>
  /// Prints all text
  /// </summary>
  public void Print(PrintDialogSettings settings) {
    Print(Range, settings);
  }

  /// <summary>
  /// Prints all text, without any dialog windows
  /// </summary>
  public void Print() {
    Print(Range,
          new PrintDialogSettings { ShowPageSetupDialog = false, ShowPrintDialog = false, ShowPrintPreviewDialog = false });
  }
}
