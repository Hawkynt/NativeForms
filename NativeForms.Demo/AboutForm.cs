namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// Help &gt; About: a localizable form as the designer writes it (#231). The neutral values are literals in
/// <c>AboutForm.Designer.cs</c>, the German ones in <c>AboutForm.de.resx</c>, and the generated
/// <c>ApplyCultureResources</c> applies them, so the AOT publish covers that code too.
/// </summary>
internal sealed partial class AboutForm : Form {
  public AboutForm() => this.InitializeComponent();
}
