namespace Hawkynt.NativeForms;

/// <summary>Which renderer paints a strip.</summary>
public enum ToolStripRenderMode {
  /// <summary>A renderer assigned to <see cref="ToolStripBase.Renderer"/>; it cannot be chosen by name.</summary>
  Custom = 0,

  /// <summary>The <see cref="ToolStripSystemRenderer"/>: flat, with bevelled hot and pressed items.</summary>
  System = 1,

  /// <summary>The <see cref="ToolStripProfessionalRenderer"/>: filled hot and pressed items in the theme's accent.</summary>
  Professional = 2,

  /// <summary>Whatever <see cref="ToolStripManager.Renderer"/> is.</summary>
  ManagerRenderMode = 3,
}
