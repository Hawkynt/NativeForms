namespace Hawkynt.NativeForms;

/// <summary>
/// Resolves member names against the lookup a <see cref="BindableAttribute"/> model's generated code
/// provides, turning a miss into an immediate, legible failure.
/// </summary>
internal static class BindableMembers {
  /// <summary>
  /// The accessor for a named member of <typeparamref name="T"/>.
  /// </summary>
  /// <remarks>
  /// A missing member throws at the call that named it. The reflection-based libraries this shape is
  /// borrowed from bind blank and carry on, which turns a typo into a control that renders empty rows
  /// with nothing to say why; the whole point of resolving members at compile time is that the mistake
  /// is cheap to find.
  /// </remarks>
  /// <typeparam name="T">The model type carrying the generated lookup.</typeparam>
  /// <param name="memberName">The property name to resolve.</param>
  /// <param name="parameterName">The caller's parameter name, for the exception.</param>
  /// <exception cref="ArgumentException">No public readable property of that name exists.</exception>
  public static Func<object?, object?> Require<T>(string memberName, string parameterName)
      where T : IBindableMembers
      => T.GetMemberAccessor(memberName)
         ?? throw new ArgumentException(
             $"'{memberName}' is not a public readable property of {typeof(T).Name}.",
             parameterName);

  /// <summary>
  /// The accessor for a named member of <paramref name="item"/>'s type, through its
  /// <see cref="IBindableItem"/> lookup, or <see langword="null"/> when it has none (or is not bindable).
  /// </summary>
  public static Func<object?, object?>? Find(object? item, string memberName)
      => item is IBindableItem bindable ? bindable.FindMember(memberName) : null;

  /// <summary>
  /// A named member of <paramref name="item"/> as a <see cref="BindableMember"/>: through its
  /// <see cref="IBindableItem"/> lookup, else, for a control, one of the toolkit's common control properties;
  /// <see langword="null"/> when neither knows the name.
  /// </summary>
  public static BindableMember? FindBindable(object? item, string memberName)
      => item is Control control ? ControlBindingMembers.Find(control, memberName) : (item as IBindableItem)?.FindBindableMember(memberName);
}
