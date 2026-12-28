namespace FastColoredTextBoxNS;

partial class Ruler {
  /// <summary>
  /// Required designer variable.
  /// </summary>
  private IContainer components = null;

  /// <summary>
  /// Clean up any resources being used.
  /// </summary>
  /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
  private void DisposeImportedComponents(bool disposing) {
    if (disposing && (components != null)) {
      components.Dispose();
    }
  }


  /// <summary>
  /// Required method for Designer support - do not modify
  /// the contents of this method with the code editor.
  /// </summary>
  private void InitializeComponent() {
    components = new Container();

    this.HandleDestroyed += (_, _) => this.DisposeImportedComponents(true);
  }

}
