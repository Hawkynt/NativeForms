namespace Hawkynt.NativeForms.Tests.Localization;

/// <summary>A localizable form as the designer writes it (#231), for <see cref="LocalizedFormTests"/>.</summary>
internal sealed partial class LocalizedTestForm : Form {
  public LocalizedTestForm() => this.InitializeComponent();

  public Button SaveButton => this.saveButton;

  public Label Greeting => this.greeting;
}
