namespace Hawkynt.NativeForms.Design;

public sealed partial class DesignDocument {
  /// <summary>
  /// The method a localizable form calls at the end of <c>InitializeComponent</c> (#231); the toolkit's
  /// source generator writes it from the form's <c>.resx</c> files.
  /// </summary>
  public const string CultureResourcesMethod = "ApplyCultureResources";

  /// <summary>Whether <c>InitializeComponent</c> calls <see cref="CultureResourcesMethod"/>.</summary>
  public bool AppliesCultureResources => this.LiveStatements.Any(s => s.Kind == DesignStatementKind.CultureResources);

  /// <summary>
  /// Adds or removes the call of <see cref="CultureResourcesMethod"/>. It goes after the form's own
  /// assignments, before the closing layout calls, so the culture values override the neutral ones.
  /// </summary>
  /// <returns>Whether anything changed.</returns>
  public bool SetAppliesCultureResources(bool applies) {
    this.ThrowIfErrors();
    if (applies == this.AppliesCultureResources)
      return false;

    if (!applies) {
      foreach (var s in this.LiveStatements.Where(s => s.Kind == DesignStatementKind.CultureResources).ToList())
        this.Remove(s);

      return true;
    }

    this.EnsureSeeded();
    var call = new DesignStatement(DesignStatementKind.CultureResources, RootName, CultureResourcesMethod) {
      Renderer = () => $"{this.Access(RootName, CultureResourcesMethod)}();",
    };
    var closing = _statements.FindIndex(s => !s.Removed && s.Kind == DesignStatementKind.Layout && s.Target == RootName && s.Member is "ResumeLayout" or "PerformLayout");
    var hook = _statements.FindIndex(s => !s.Removed && s.Kind == DesignStatementKind.ComponentsInitialized);
    var index = closing >= 0 ? closing : hook >= 0 ? hook : _statements.Count;
    _statements.Insert(index, call);
    return true;
  }
}
