namespace Hawkynt.NativeForms;

/// <summary>How a <see cref="PropertyGrid"/> orders its rows.</summary>
public enum PropertySort {
  /// <summary>One flat list in the order the rows were added, without category headers.</summary>
  NoSort = 0,

  /// <summary>One flat list sorted by name, without category headers.</summary>
  Alphabetical = 1,

  /// <summary>Grouped under category headers, the categories in the order they first appear and the rows
  /// in the order they were added.</summary>
  Categorized = 2,

  /// <summary>Grouped under category headers, the categories and the rows in each sorted by name.</summary>
  CategorizedAlphabetical = Alphabetical | Categorized,
}
