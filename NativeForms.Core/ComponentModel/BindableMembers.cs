using System.ComponentModel;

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
#if SUPPORTS_STATIC_ABSTRACT_INTERFACE_MEMBERS
      => T.GetMemberAccessor(memberName)
#else
      => BindableMemberLookup<T>.GetMemberAccessor?.Invoke(memberName)
#endif
         ?? throw new ArgumentException(
             $"'{memberName}' is not a public readable property of {typeof(T).Name}.",
             parameterName);
}

#if !SUPPORTS_STATIC_ABSTRACT_INTERFACE_MEMBERS
/// <summary>
/// Where a <see cref="BindableAttribute"/> model's generated lookup is found on frameworks without
/// static abstract interface members.
/// </summary>
/// <remarks>
/// The generated code registers the type's lookup here from a module initializer, so it is in place
/// before any code of the model's assembly runs. Not meant to be called directly.
/// </remarks>
/// <typeparam name="T">The model type.</typeparam>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class BindableMemberLookup<T> where T : IBindableMembers {
  /// <summary>The model's member lookup, set by its generated code.</summary>
  public static Func<string, Func<object?, object?>?>? GetMemberAccessor { get; set; }
}
#endif
