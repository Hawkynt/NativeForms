using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using FastColoredTextBoxNS;

namespace Snippets {
  public partial class SnippetForm : Form {
    private readonly TextStyle _word = new TextStyle(Brushes.Blue, null, FontStyle.Bold);
    private readonly BoxStyle _box = new BoxStyle();
    private readonly AutocompleteMenu _menu;

    public SnippetForm() {
      InitializeComponent();
      _menu = new AutocompleteMenu(fctb) { MinFragmentLength = 2, SearchPattern = @"[\w\.]" };
      _menu.Items.SetAutocompleteItems(new List<AutocompleteItem> {
        new AutocompleteItem("Console"), new MethodAutocompleteItem("WriteLine"), new SnippetAutocompleteItem("if(^)\n{\n;\n}"),
      });
      _menu.Selected += (s, e) => Text = e.Item.Text;
      fctb.AddStyle(_box);
      fctb.HotkeysMapping.Remove(Keys.Control | Keys.H);
      fctb.OnTextChanged();
    }

    private void fctb_TextChanged(object sender, TextChangedEventArgs e) {
      e.ChangedRange.ClearStyle(_word, _box);
      e.ChangedRange.SetStyle(_word, @"\b(class|int|return)\b", RegexOptions.None);
      e.ChangedRange.SetStyle(_box, @"\bTODO\b");
      e.ChangedRange.ClearFoldingMarkers();
      e.ChangedRange.SetFoldingMarkers("{", "}");
    }

    private void fctb_ToolTipNeeded(object sender, ToolTipNeededEventArgs e) {
      if (string.IsNullOrEmpty(e.HoveredWord))
        return;
      e.ToolTipTitle = e.HoveredWord;
      e.ToolTipText = "line " + (e.Place.iLine + 1);
    }

    private void fctb_KeyDown(object sender, KeyEventArgs e) {
      if (e.KeyData == (Keys.Control | Keys.B))
        fctb.BookmarkLine(fctb.Selection.Start.iLine);
    }

    private void findToolStripMenuItem_Click(object sender, EventArgs e) => fctb.ShowFindDialog("class");

    private void hintToolStripMenuItem_Click(object sender, EventArgs e) {
      fctb.Hints.Clear();
      foreach (var found in fctb.GetRanges("TODO"))
        fctb.Hints.Add(new Hint(found, "still open", true, true));
    }

    private void exportToolStripMenuItem_Click(object sender, EventArgs e) => Clipboard.SetText(new ExportToHTML { UseNbsp = false }.GetHtml(fctb));
  }
}
