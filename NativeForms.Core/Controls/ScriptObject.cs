namespace Hawkynt.NativeForms;

/// <summary>
/// An object whose methods a page may call through a <see cref="WebView"/>'s <c>window.external</c> (see
/// <see cref="WebView.ObjectForScripting"/>). Mark a partial class with <see cref="ScriptObjectAttribute"/> and the
/// source generator implements it: a switch over the class's public methods, without reflection.
/// </summary>
public interface IScriptObject {
  /// <summary>
  /// Calls the public method <paramref name="name"/> that takes <paramref name="arguments"/>' count of parameters,
  /// with each argument given as JSON, and returns its result as JSON (<c>null</c> for <see langword="void"/>).
  /// </summary>
  /// <exception cref="MissingMethodException">There is no such method taking that many arguments.</exception>
  /// <exception cref="FormatException">An argument does not convert to its parameter's type.</exception>
  string InvokeScriptMember(string name, IReadOnlyList<string> arguments);
}

/// <summary>
/// Makes a partial class an <see cref="IScriptObject"/>: the source generator lets a page call its public instance
/// methods through <c>window.external</c>. Arguments and results of type <see cref="string"/>, <see cref="bool"/>,
/// <see cref="char"/>, the numeric types, enums (as numbers), their nullable forms and <see cref="object"/> (a
/// string, number, Boolean or <see langword="null"/>) cross over; a method with any other parameter type is left out.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ScriptObjectAttribute : Attribute;
