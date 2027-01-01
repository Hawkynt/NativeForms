namespace Hawkynt.NativeForms;

/// <summary>
/// Marks a class the <c>NativeForms.Generators</c> source generator gives a compile-time member lookup,
/// so a list control can resolve a <c>DisplayMember</c>/<c>ValueMember</c> <em>name</em> without
/// reflection. The class must be declared <see langword="partial"/> and must not be nested.
/// </summary>
/// <remarks>
/// <para>
/// Delegates remain the primary binding surface here — <c>DisplaySelector</c> and <c>ValueSelector</c>
/// take a lambda and always have. This exists for the other case: code ported from Windows Forms, where
/// the member is a string, and configuration that legitimately arrives as one (a column chosen at run
/// time, a member named in a settings file). The generator turns those strings into a
/// <see langword="switch"/> over generated accessors, so the convenience costs a dictionary lookup
/// rather than a reflection call and survives trimming and NativeAOT.
/// </para>
/// <para>
/// The attribute is inert metadata without the generator: the class still compiles, and the delegate
/// surfaces still work. Only the generated lookup is absent.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class)]
public sealed class BindableAttribute : Attribute;

/// <summary>
/// The compile-time member lookup a <see cref="BindableAttribute"/> model gains.
/// </summary>
/// <remarks>
/// A static abstract member, so a control constrained to it calls <c>T.GetMemberAccessor(name)</c>
/// directly on the type argument — the lookup is resolved by the JIT or the AOT compiler from the
/// concrete type, with no instance, no dictionary of types, and nothing for a trimmer to fail to see.
/// </remarks>
public interface IBindableMembers {
#if SUPPORTS_STATIC_ABSTRACT_INTERFACE_MEMBERS
  /// <summary>
  /// The accessor for the named public readable property, or <see langword="null"/> when the type has
  /// no such member.
  /// </summary>
  /// <param name="memberName">The property name, matched exactly and case-sensitively.</param>
  static abstract Func<object?, object?>? GetMemberAccessor(string memberName);

  /// <summary>
  /// Every public readable property of the type, in declaration order (the class's own first, then its bases'): what
  /// a grid generates its columns from. The generator lists them; implemented by hand, the default lists none.
  /// </summary>
  static virtual IReadOnlyList<BindableMember> GetBindableMembers() => [];
#endif
}

/// <summary>
/// The same lookup as <see cref="IBindableMembers"/>, reachable from an instance: what an untyped consumer
/// uses — a list control resolving its <c>DisplayMember</c> against whatever items it was handed, a
/// <see cref="BindingSource"/> resolving <c>DataMember</c> or <c>Sort</c>. The generator implements it
/// for every <see cref="BindableAttribute"/> class; implement it by hand for anything else.
/// </summary>
public interface IBindableItem {
  /// <summary>
  /// The accessor for the named public readable property of this object's type, or
  /// <see langword="null"/> when it has no such member.
  /// </summary>
  /// <param name="memberName">The property name, matched exactly and case-sensitively.</param>
  Func<object?, object?>? FindMember(string memberName);

  /// <summary>
  /// The named public property of this object's type as a <see cref="BindableMember"/> — readable, and
  /// writable and observable where the property is — or <see langword="null"/> when it has no such member.
  /// What a <see cref="Binding"/> resolves a member name into.
  /// </summary>
  /// <remarks>
  /// The generator implements it with a cached member per property that writes through the setter and hears
  /// the property's <c>NameChanged</c> event. Implemented by hand, the default offers a read-only member over
  /// <see cref="FindMember"/>.
  /// </remarks>
  /// <param name="memberName">The property name, matched exactly and case-sensitively.</param>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  BindableMember? FindBindableMember(string memberName)
      => this.FindMember(memberName) is { } get ? BindableMember.ReadOnly(memberName, get) : null;
#else
  BindableMember? FindBindableMember(string memberName);
#endif

  /// <summary>
  /// Every public readable property of this object's type, in declaration order: what a
  /// <see cref="DataGridView"/> generates its columns from (<see cref="DataGridView.AutoGenerateColumns"/>). The
  /// generator lists them; implemented by hand, the default lists none.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IReadOnlyList<BindableMember> GetBindableMembers() => [];
#else
  IReadOnlyList<BindableMember> GetBindableMembers();
#endif
}
