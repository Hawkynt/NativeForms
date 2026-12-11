using System.Text;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>Form files for the designer app's tests, and a scratch folder to put them in.</summary>
internal static class DesignerSamples {
  /// <summary>A form with a button and a panel, CRLF line endings and odd spacing a rewrite would lose.</summary>
  public static readonly string Designer = """
    namespace Sample;

    partial class MainForm
    {
        private void InitializeComponent()
        {
            this.okButton = new Button();
            this.panel1 = new Panel();
            this.SuspendLayout();
            //   okButton
            this.okButton.Location = new Point(12,  12);   // hand-spaced
            this.okButton.Name = "okButton";
            this.okButton.Text = "OK";
            // panel1
            this.panel1.Location = new Point(12, 60);
            this.panel1.Name = "panel1";
            this.panel1.Size = new Size(200, 120);
            // MainForm
            this.ClientSize = new Size(400, 300);
            this.Controls.Add(this.okButton);
            this.Controls.Add(this.panel1);
            this.ResumeLayout(false);
        }

        private Button okButton;
        private Panel panel1;
    }
    """.ReplaceLineEndings("\r\n");

  /// <summary>The hand-written half of <see cref="Designer"/>.</summary>
  public static readonly string Code = """
    namespace Sample;

    public partial class MainForm : Form
    {
        public MainForm()
        {
            InitializeComponent();
        }
    }
    """.ReplaceLineEndings("\r\n");

  /// <summary>A generic form whose only constructor is private (acceptance case of #114).</summary>
  public static readonly string GenericDesigner = """
    namespace Sample;

    partial class Picker<T>
    {
        private void InitializeComponent()
        {
            this.list = new ListBox();
            this.SuspendLayout();
            this.list.Location = new Point(8, 8);
            this.list.Name = "list";
            this.Controls.Add(this.list);
            this.ResumeLayout(false);
        }

        private ListBox list;
    }
    """.ReplaceLineEndings("\n");

  /// <summary>The hand-written half of <see cref="GenericDesigner"/>.</summary>
  public static readonly string GenericCode = """
    namespace Sample;

    public sealed partial class Picker<T> : Form where T : class, new()
    {
        private Picker(T seed)
        {
            InitializeComponent();
        }
    }
    """.ReplaceLineEndings("\n");

  /// <summary>A user control: the base is only in the code-behind.</summary>
  public static readonly string PaneDesigner = """
    partial class Pane
    {
        private void InitializeComponent()
        {
            this.SuspendLayout();
            this.ResumeLayout(false);
        }
    }
    """.ReplaceLineEndings("\n");

  /// <summary>The hand-written half of <see cref="PaneDesigner"/>.</summary>
  public static readonly string PaneCode = """
    public partial class Pane : UserControl
    {
    }
    """.ReplaceLineEndings("\n");

  /// <summary>UTF-8 with a byte-order mark.</summary>
  public static readonly Encoding Utf8Bom = new UTF8Encoding(true);

  /// <summary>UTF-8 without a byte-order mark.</summary>
  public static readonly Encoding Utf8 = new UTF8Encoding(false);

  /// <summary>Writes a text with an encoding's byte-order mark.</summary>
  public static void Write(string path, string text, Encoding encoding) {
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllBytes(path, [.. encoding.GetPreamble(), .. encoding.GetBytes(text)]);
  }

  /// <summary>Gives a file a last-write time other than now, so a rewrite within the same clock tick still shows.</summary>
  public static void Age(string path) => File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-5));
}

/// <summary>A folder of its own for a test, deleted afterwards.</summary>
internal sealed class ScratchFolder : IDisposable {
  public ScratchFolder() {
    this.Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "nf-designer-" + Guid.NewGuid().ToString("N")[..12]);
    Directory.CreateDirectory(this.Path);
  }

  public string Path { get; }

  public string File(string relative) => System.IO.Path.Combine(this.Path, relative.Replace('/', System.IO.Path.DirectorySeparatorChar));

  /// <summary>Writes <c>MainForm.Designer.cs</c> (UTF-8 with BOM) and <c>MainForm.cs</c> (UTF-8) and returns the designer path.</summary>
  public string MainForm(bool withCode = true) {
    var designer = this.File("MainForm.Designer.cs");
    DesignerSamples.Write(designer, DesignerSamples.Designer, DesignerSamples.Utf8Bom);
    DesignerSamples.Age(designer);
    if (withCode) {
      var code = this.File("MainForm.cs");
      DesignerSamples.Write(code, DesignerSamples.Code, DesignerSamples.Utf8);
      DesignerSamples.Age(code);
    }

    return designer;
  }

  public void Dispose() {
    try {
      Directory.Delete(this.Path, recursive: true);
    } catch (IOException) {
    } catch (UnauthorizedAccessException) {
    }
  }
}
