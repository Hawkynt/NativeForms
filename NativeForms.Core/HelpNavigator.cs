namespace Hawkynt.NativeForms;

/// <summary>
/// Which part of a help file <see cref="Help.ShowHelp(Control, string, HelpNavigator, object?)"/>
/// opens, matching <c>System.Windows.Forms.HelpNavigator</c> member for member and value for value, so
/// imported code and stored settings carry over unchanged.
/// </summary>
/// <remarks>
/// A help target is opened by the desktop's own handler for it — a browser for a web page or HTML
/// file, the help viewer for a compiled help file — so only <see cref="Topic"/> changes what opens:
/// its parameter names a page relative to the help target. Every other value opens the help target
/// itself, which is what such a handler shows first anyway.
/// </remarks>
public enum HelpNavigator {
  /// <summary>The page the parameter names, relative to the help target (or a <c>#fragment</c> in it).</summary>
  Topic = unchecked((int)0x80000001),

  /// <summary>The help's contents.</summary>
  TableOfContents = unchecked((int)0x80000002),

  /// <summary>The help's index.</summary>
  Index = unchecked((int)0x80000003),

  /// <summary>The help's search page.</summary>
  Find = unchecked((int)0x80000004),

  /// <summary>The index entry the parameter names; the default for a <see cref="HelpProvider"/>.</summary>
  AssociateIndex = unchecked((int)0x80000005),

  /// <summary>The index entry matching the parameter as a keyword.</summary>
  KeywordIndex = unchecked((int)0x80000006),

  /// <summary>The topic with the numeric id the parameter carries.</summary>
  TopicId = unchecked((int)0x80000007),
}
