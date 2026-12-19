using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#200: the icon set (Fluent UI System Icons, Fluent Emoji), its tinting, the toolbox icons and the notices.</summary>
[TestFixture]
internal sealed class DesignerIconsTests {
  /// <summary>The project folder of the designer, found upwards from the test binaries.</summary>
  private static string DesignerFolder {
    get {
      for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent) {
        var candidate = Path.Combine(dir.FullName, "NativeForms.Designer");
        if (File.Exists(Path.Combine(candidate, "NativeForms.Designer.csproj")))
          return candidate;
      }

      throw new DirectoryNotFoundException("NativeForms.Designer not found above the test binaries.");
    }
  }

  private static IEnumerable<(string Key, string Source)> Listed()
    => File.ReadAllLines(Path.Combine(DesignerFolder, "Icons", "icons.txt"))
      .Where(l => l.Length > 0 && l[0] != '#' && l.Contains('|'))
      .Select(l => l.Split('|'))
      .Select(p => (p[0].Trim(), p[1].Trim()));

  private static double Luminance(Color c) {
    static double Channel(int v) {
      var s = v / 255.0;
      return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }

    return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
  }

  private static double Contrast(Color a, Color b) {
    var (l1, l2) = (Luminance(a), Luminance(b));
    return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
  }

  private static double Distance(Color a, Color b)
    => Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));

  [Test]
  public void Given_TheList_Then_EveryIconIsEmbeddedAtEverySize() {
    var listed = Listed().ToList();
    Assert.Multiple(() => {
      Assert.That(DesignerIcons.Keys, Is.EquivalentTo(listed.Select(l => l.Key)));
      foreach (var (key, source) in listed) {
        Assert.That(DesignerIcons.IsColour(key), Is.EqualTo(source == "emoji"), key);
        foreach (var size in DesignerIcons.Sizes) {
          var (width, height, _) = ImageDecoder.DecodePng(DesignerIcons.Png(key, size));
          Assert.That((width, height), Is.EqualTo((size, size)), $"{key} at {size}");
        }
      }
    });
  }

  [Test]
  public void Given_TheIconSet_Then_ItStaysUnderTheSizeBudget() {
    var total = DesignerIcons.Keys.Sum(k => DesignerIcons.Sizes.Sum(s => (long)DesignerIcons.Png(k, s).Length));
    Assert.That(total, Is.LessThan(400 * 1024));
  }

  [Test]
  public void Given_TheSemanticNamesOfTheSpec_Then_TheyAreInTheSet()
    => Assert.That(DesignerIcons.Keys, Is.SupersetOf(new[] { "Save", "Undo", "AlignLeft", "Event", "Binding", "Method", DesignerIcons.Fallback }));

  [Test]
  public void Given_AMonochromeIcon_Then_OnlyItsAlphaCarriesTheShape() {
    var (_, _, argb) = ImageDecoder.DecodePng(DesignerIcons.Png("Save", 24));
    Assert.Multiple(() => {
      Assert.That(argb.Any(p => (p >>> 24) == 0xFF), Is.True, "the glyph is drawn");
      Assert.That(argb.Any(p => (p >>> 24) == 0), Is.True, "the rest is transparent");
      Assert.That(argb.All(p => (p & 0xFFFFFF) == 0), Is.True, "no colour of its own: the tint supplies it");
    });
  }

  [Test]
  public void Given_AnImageList_Then_CommandIconsAreTemplatesWithDpiVariantsAndAccentsKeepTheirColours() {
    using var list = DesignerIcons.CreateImageList(16, ["Save", "Welcome"]);
    var save = list.IndexOfKey("Save");
    var welcome = list.IndexOfKey("Welcome");
    Assert.Multiple(() => {
      Assert.That(list.IsTemplate(save), Is.True);
      Assert.That(list.IsTemplate(welcome), Is.False);
      Assert.That(list.GetScales(save), Is.EqualTo(new[] { 1, 1.25, 1.5, 2, 3 }), "16 px plus 20, 24, 32 and 48 px for 125-300 % displays");
      Assert.That(list.Tint, Is.Null, "the theme's text colour tints it, so it follows a theme switch");
    });
  }

  [TestCase(17)]
  [TestCase(64)]
  public void Given_ASizeTheSetHasNot_Then_TheListIsRefused(int size)
    => Assert.Throws<ArgumentOutOfRangeException>(() => DesignerIcons.CreateImageList(size));

  [Test]
  public void Given_AnUnknownIcon_Then_ItIsReported()
    => Assert.Throws<KeyNotFoundException>(() => DesignerIcons.Png("NoSuchIcon", 16));

  [Test]
  public void Given_EveryTheme_Then_TintedIconsContrastWithTheBackground() {
    ITheme[] themes = [DefaultTheme.Instance, DarkTheme.Instance, HighContrastTheme.Instance];
    Assert.Multiple(() => {
      foreach (var theme in themes) {
        Assert.That(Contrast(theme.ControlText, theme.WindowBackground), Is.GreaterThanOrEqualTo(4.5), theme.GetType().Name + " text on window");
        Assert.That(Contrast(theme.ControlText, theme.ControlBackground), Is.GreaterThanOrEqualTo(4.5), theme.GetType().Name + " text on control");
      }
    });
  }

  [Test]
  public void Given_ColourAccents_Then_NoneIsInvisibleOnALightOrADarkBackground() {
    Color[] backgrounds = [DefaultTheme.Instance.WindowBackground, DarkTheme.Instance.WindowBackground];
    Assert.Multiple(() => {
      foreach (var key in DesignerIcons.Keys.Where(DesignerIcons.IsColour))
        foreach (var background in backgrounds) {
          var (_, _, argb) = ImageDecoder.DecodePng(DesignerIcons.Png(key, 32));
          var opaque = argb.Where(p => (p >>> 24) > 128).Select(p => Color.FromArgb(p | unchecked((int)0xFF000000))).ToList();
          var distinct = opaque.Count(c => Contrast(c, background) >= 1.25 || Distance(c, background) >= 96);
          Assert.That(distinct, Is.GreaterThan(opaque.Count / 4), $"{key} on {background}: its outline and detail stand out by lightness or hue");
        }
    });
  }

  [Test]
  public void Given_ACatalogTypeWithADesignerIconKey_Then_TheToolboxShowsThatIcon() {
    var table = new DesignerTypeInfo("Acme.InvoiceGrid", typeof(Panel), "Acme", "Table", true, static () => new Panel(), [], []);
    var toolbox = new ToolboxView(new DesignerCatalog([table], []));
    var node = toolbox.Nodes[0].Nodes[0];
    Assert.Multiple(() => {
      Assert.That(node.ImageKey, Is.EqualTo("Table"));
      Assert.That(toolbox.ImageList!.IndexOfKey("Table"), Is.GreaterThanOrEqualTo(0));
    });
  }

  [Test]
  public void Given_TheToolkitsToolbox_Then_EveryTypeHasAnIconAndTheCommonOnesTheirOwn() {
    var toolbox = new ToolboxView(ToolkitCatalog.Catalog);
    var nodes = toolbox.Nodes.Cast<TreeNode>().SelectMany(c => c.Nodes.Cast<TreeNode>()).ToDictionary(n => n.Text, n => n.ImageKey);
    Assert.Multiple(() => {
      Assert.That(nodes.Values, Has.All.Matches<string?>(k => k is not null && DesignerIcons.Contains(k)));
      Assert.That(nodes["Button"], Is.EqualTo("Button"));
      Assert.That(nodes["DataGridView"], Is.EqualTo("Table"));
      Assert.That(nodes["CheckBox"], Is.EqualTo("CheckBox"));
      Assert.That(nodes["HelpProvider"], Is.EqualTo("Help"));
      Assert.That(nodes["ErrorProvider"], Is.EqualTo("Error"));
      Assert.That(nodes.Values.Count(k => k == DesignerIcons.Fallback), Is.LessThanOrEqualTo(nodes.Count / 10), "the fallback stays the exception");
    });
  }

  [Test]
  public void Given_AnUnknownType_Then_TheFallbackOrItsBasesIconIsUsed() {
    var gadget = new DesignerTypeInfo("Acme.Gadget", typeof(Gadget), "Acme", null!, true, static () => new Gadget(), [], []);
    var grid = new DesignerTypeInfo("Acme.InvoiceGrid", typeof(InvoiceGrid), "Acme", null!, true, static () => new InvoiceGrid(), [], []);
    Assert.Multiple(() => {
      Assert.That(DesignerIcons.ToolboxKey(gadget), Is.EqualTo(DesignerIcons.Fallback));
      Assert.That(DesignerIcons.ToolboxKey(grid), Is.EqualTo("Table"), "the nearest toolkit base decides");
    });
  }

  [TestCase("THIRD-PARTY-NOTICE.FluentUI.txt", "fluentui-system-icons")]
  [TestCase("THIRD-PARTY-NOTICE.FluentEmoji.txt", "fluentui-emoji")]
  public void Given_TheToolPackage_Then_TheIconLicencesShipInIt(string notice, string repository) {
    var text = File.ReadAllText(Path.Combine(DesignerFolder, notice));
    var project = File.ReadAllText(Path.Combine(DesignerFolder, "NativeForms.Designer.csproj"));
    Assert.Multiple(() => {
      Assert.That(text, Does.Contain("MIT License").And.Contain("Microsoft Corporation").And.Contain(repository));
      Assert.That(project, Does.Contain("<None Include=\"THIRD-PARTY-NOTICE.*.txt\" Pack=\"true\""));
    });
  }

  private sealed class InvoiceGrid : DataGridView;

  private sealed class Gadget : Component;
}
