namespace Hawkynt.NativeForms;

/// <summary>Which direction a <see cref="Viewbox"/> is allowed to scale its content.</summary>
public enum StretchDirection {
  /// <summary>Scale up only when the content is smaller than the container; never shrink below natural size.</summary>
  UpOnly,

  /// <summary>Scale down only when the content is larger than the container; never enlarge above natural size.</summary>
  DownOnly,

  /// <summary>Scale both up and down to fit the container.</summary>
  Both,
}
