using System.Drawing;

namespace Hawkynt.NativeForms.Demo;

internal sealed partial class MainForm {
  private int _mdiDocuments;

  /// <summary>
  /// The MDI page: an <see cref="MdiClient"/> workspace right on the page with a few documents — tiled side
  /// by side, one minimized along the bottom edge — and buttons that cascade, tile and line them up, plus
  /// a full MDI application window with a merged menu and a window list.
  /// </summary>
  private TabPage BuildMdiPage() {
    var page = new TabPage("MDI") { ImageIndex = _IconFile };

    var workspace = new MdiClient {
      Bounds = new(16, 68, 952, 440),
      Dock = DockStyle.None,
      Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
    };

    Button Command(string text, int x, int width, Action run) {
      var button = new Button { Bounds = new(x, 34, width, 26), Text = text };
      button.Click += (_, _) => run();
      return button;
    }

    page.Controls.AddRange(
        Caption("MDI child forms in an owner-drawn workspace — drag captions, resize by the edges, use the caption buttons.", 16, 10, 760),
        Command("Cascade", 16, 90, () => workspace.LayoutMdi(MdiLayout.Cascade)),
        Command("Tile side by side", 112, 140, () => workspace.LayoutMdi(MdiLayout.TileVertical)),
        Command("Tile stacked", 258, 110, () => workspace.LayoutMdi(MdiLayout.TileHorizontal)),
        Command("Arrange icons", 374, 110, () => workspace.LayoutMdi(MdiLayout.ArrangeIcons)),
        Command("New document", 490, 120, () => workspace.Controls.Add(this.MdiDocument())),
        Command("Open MDI window", 616, 140, this.OpenMdiWindow),
        workspace);

    var notes = this.MdiDocument("Notes.txt", "Owner-drawn caption and frame,\nthemed through IGraphics.");
    var report = this.MdiDocument("Report.txt", "The active child has the accent caption.");
    var draft = this.MdiDocument("Draft.txt", "Minimized children line up along the bottom.");
    workspace.Controls.Add(draft);
    workspace.Controls.Add(notes);
    workspace.Controls.Add(report);
    workspace.LayoutMdi(MdiLayout.TileVertical);
    draft.WindowState = FormWindowState.Minimized;
    workspace.LayoutMdi(MdiLayout.TileVertical);
    this.Publish("mdi.workspace", workspace);
    return page;
  }

  /// <summary>A small document form: a caption and a text box filling it.</summary>
  private Form MdiDocument(string? title = null, string? text = null) {
    var number = ++_mdiDocuments;
    var document = new Form { Text = title ?? $"Document {number}", ClientSize = new(280, 160) };
    document.Controls.Add(new TextBox {
      Multiline = true,
      Dock = DockStyle.Fill,
      Text = text ?? $"Document {number}",
    });
    return document;
  }

  /// <summary>Opens a classic MDI application: a container form whose menu bar lists its windows and merges
  /// the active document's own Format menu.</summary>
  private void OpenMdiWindow() {
    var window = new Form { Text = "MDI application", Size = new(720, 480), QuitsOnClose = false, StartPosition = FormStartPosition.CenterScreen };
    var menu = new MenuStrip { Dock = DockStyle.Top };
    var file = new ToolStripMenuItem("&File");
    var newDocument = new ToolStripMenuItem("&New") { ShortcutKeys = Keys.Control | Keys.N };
    var close = new ToolStripMenuItem("&Close window");
    file.DropDownItems.AddRange(newDocument, new ToolStripSeparator(), close);
    var windows = new ToolStripMenuItem("&Window");
    var cascade = new ToolStripMenuItem("&Cascade");
    var tile = new ToolStripMenuItem("&Tile");
    windows.DropDownItems.AddRange(cascade, tile);
    menu.Items.AddRange(file, windows);
    menu.MdiWindowListItem = windows;
    window.Controls.Add(menu);
    window.IsMdiContainer = true;

    void Open() {
      var document = this.MdiDocument();
      var format = new MenuStrip();
      var formatMenu = new ToolStripMenuItem("F&ormat");
      formatMenu.DropDownItems.Add(new ToolStripMenuItem("&Bold") { CheckOnClick = true });
      format.Items.Add(formatMenu);
      document.Controls.Add(format);
      document.MdiParent = window;
      document.Show();
    }

    newDocument.Click += (_, _) => Open();
    close.Click += (_, _) => window.Close();
    cascade.Click += (_, _) => window.LayoutMdi(MdiLayout.Cascade);
    tile.Click += (_, _) => window.LayoutMdi(MdiLayout.TileVertical);
    window.Load += (_, _) => {
      Open();
      Open();
      window.LayoutMdi(MdiLayout.Cascade);
    };
    window.Show();
  }
}
