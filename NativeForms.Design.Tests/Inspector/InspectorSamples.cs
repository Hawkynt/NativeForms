namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Designer files and code-behinds for the inspector, outline and code-behind tests.</summary>
internal static partial class InspectorSamples {
  /// <summary>The hand-written half of <see cref="Editor"/>: one use of button1, one handler, a shadowing parameter.</summary>
  private const string EditorCodeRaw = """
    using System;

    namespace Sample;

    public partial class Editor : Form
    {
        public Editor()
        {
            InitializeComponent();
            this.button1.Enabled = false;
        }

        private void Existing_Click(object? sender, EventArgs e)
        {
            button1.Focus();
        }

        private void Shadow(Button button1) => button1.Focus();
    }
    """;

  /// <summary>A generic form: <c>Picker&lt;T&gt;</c> with a constraint, in a block namespace, nested in <c>Outer</c>.</summary>
  private const string GenericRaw = """
    namespace Sample
    {
        partial class Outer
        {
            partial class Picker<T> where T : class
            {
                private void InitializeComponent()
                {
                    this.ok = new Button();
                    this.SuspendLayout();
                    this.ok.Location = new Point(10, 10);
                    this.ok.Name = "ok";
                    this.Controls.Add(this.ok);
                    this.ResumeLayout(false);
                }

                private Button ok;
            }
        }
    }
    """;

  /// <summary>The code-behind of <see cref="Generic"/>: K&amp;R braces, two-space indentation.</summary>
  private const string GenericCodeRaw = """
    namespace Sample {
      partial class Outer {
        public partial class Picker<T> : Form where T : class {
          public Picker() {
            InitializeComponent();
          }
        }
      }
    }
    """;

  // The samples with LF line endings, whatever line endings the checkout gave this source file, so the
  // expectations can spell out "\n".

  /// <summary><see cref="SurfaceSamples.Editor"/>.</summary>
  public static readonly string Editor = SurfaceSamples.Editor.ReplaceLineEndings("\n");

  /// <summary><see cref="SurfaceSamples.Docked"/>.</summary>
  public static readonly string Docked = SurfaceSamples.Docked.ReplaceLineEndings("\n");

  public static readonly string EditorCode = EditorCodeRaw.ReplaceLineEndings("\n");

  public static readonly string Generic = GenericRaw.ReplaceLineEndings("\n");

  public static readonly string GenericCode = GenericCodeRaw.ReplaceLineEndings("\n");

  public static DesignSurface Surface(string designer, string? code = null)
    => new(new DesignHistory(DesignDocument.Parse(designer), codeBehind: code), ToolkitCatalog.Catalog);
}
