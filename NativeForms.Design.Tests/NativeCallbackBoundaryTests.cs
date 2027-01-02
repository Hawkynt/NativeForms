using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #578: an exception must never unwind through the native frames of GTK 3 or Cocoa. Every
/// <c>[UnmanagedCallersOnly]</c> callback of those backends runs its whole body inside a <c>try</c> that catches
/// every exception, unfiltered. The catch hands it to <c>Application.OnNativeCallbackException</c>, the boundary
/// Win32 shares. The exception is an accessibility query, which answers the screen reader a failure, as Win32's UI
/// Automation provider does.
/// </summary>
[TestFixture]
internal sealed class NativeCallbackBoundaryTests {
  /// <summary>The files whose callbacks answer an assistive technology's query and report nothing.</summary>
  private static readonly HashSet<string> _Accessibility = new(StringComparer.Ordinal) { "GtkAccessibility.cs" };

  private static IEnumerable<string> Sources(string project)
    => Directory.GetFiles(Path.Combine(WinFormsRuntimeApiTests.RepositoryRoot(), project), "*.cs", SearchOption.AllDirectories)
      .Where(static f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                         && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

  private static IEnumerable<(string File, MethodDeclarationSyntax Method)> Callbacks(string project) {
    foreach (var file in Sources(project)) {
      var root = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.Preview)).GetRoot();
      foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        if (method.AttributeLists.SelectMany(static l => l.Attributes).Any(static a => a.Name.ToString().Split('.')[^1] is "UnmanagedCallersOnly" or "UnmanagedCallersOnlyAttribute"))
          yield return (Path.GetFileName(file), method);
    }
  }

  /// <summary>What is wrong with a callback's shape, or <see langword="null"/> when nothing can escape it.</summary>
  internal static string? Problem(MethodDeclarationSyntax method, bool accessibility) {
    // A constant cannot throw.
    if (method.ExpressionBody is { Expression: LiteralExpressionSyntax })
      return null;

    if (method.Body is not { } body)
      return "has no block body to hold the try";

    var statements = body.Statements;
    var tail = statements.Count == 2 && statements[1] is ReturnStatementSyntax { Expression: null or LiteralExpressionSyntax or PrefixUnaryExpressionSyntax { Operand: LiteralExpressionSyntax } or IdentifierNameSyntax or MemberAccessExpressionSyntax or DefaultExpressionSyntax };
    if (statements.Count is not (1 or 2) || statements[0] is not TryStatementSyntax guarded || (statements.Count == 2 && !tail))
      return "runs code outside its try";

    var all = guarded.Catches.FirstOrDefault(static c => c.Filter is null
      && (c.Declaration is null || c.Declaration.Type.ToString() is "Exception" or "System.Exception"));
    if (all is null)
      return "catches not every exception, or filters it";

    if (!accessibility && !all.Block.DescendantNodes().OfType<InvocationExpressionSyntax>()
          .Any(static i => i.Expression.ToString() == "Application.OnNativeCallbackException"))
      return "does not hand the exception to Application.OnNativeCallbackException";

    return null;
  }

  [TestCase("NativeForms.Backends.Gtk")]
  [TestCase("NativeForms.Backends.MacOS")]
  public void Given_a_backend_Then_no_exception_can_unwind_out_of_any_of_its_native_callbacks(string project) {
    var callbacks = Callbacks(project).ToList();
    var problems = callbacks
      .Select(c => (c.File, c.Method, Problem: Problem(c.Method, _Accessibility.Contains(c.File))))
      .Where(static c => c.Problem is not null)
      .Select(static c => $"{c.File}: {c.Method.Identifier.ValueText} {c.Problem}")
      .ToList();

    Assert.That(callbacks, Is.Not.Empty, "the backend's callbacks were found");
    Assert.That(problems, Is.Empty, string.Join("\n", problems));
  }

  [TestCase("NativeForms.Backends.Gtk")]
  [TestCase("NativeForms.Backends.MacOS")]
  [TestCase("NativeForms.Backends.Windows")]
  public void Given_a_backend_Then_no_catch_lets_an_exception_through_by_the_old_thread_exception_filter(string project) {
    var filtered = Sources(project)
      .Where(static f => File.ReadAllText(f).Contains("when (Application.CatchesThreadExceptions)", StringComparison.Ordinal))
      .Select(Path.GetFileName)
      .ToList();

    Assert.That(filtered, Is.Empty, "a filtered catch lets a ThrowException exception unwind into the platform");
  }

  [TestCase("static void F() { try { G(); } catch (Exception exception) { Application.OnNativeCallbackException(exception); } }", false, null)]
  [TestCase("static int F() { try { return G(); } catch (Exception exception) { Application.OnNativeCallbackException(exception); } return 0; }", false, null)]
  [TestCase("static int F() { try { return G(); } catch { return 0; } }", true, null)]
  [TestCase("static int F() => G();", false, "has no block body to hold the try")]
  [TestCase("static void F() { H(); try { G(); } catch (Exception exception) { Application.OnNativeCallbackException(exception); } }", false, "runs code outside its try")]
  [TestCase("static void F() { try { G(); } catch (Exception exception) when (Application.CatchesThreadExceptions) { Application.OnThreadException(exception); } }", false, "catches not every exception, or filters it")]
  [TestCase("static void F() { try { G(); } catch (InvalidOperationException exception) { Application.OnNativeCallbackException(exception); } }", false, "catches not every exception, or filters it")]
  [TestCase("static void F() { try { G(); } catch { } }", false, "does not hand the exception to Application.OnNativeCallbackException")]
  public void Given_a_callback_shape_Then_the_rule_judges_it(string code, bool accessibility, string? expected) {
    var method = CSharpSyntaxTree.ParseText($"class C {{ [UnmanagedCallersOnly] {code} }}").GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().Single();

    Assert.That(Problem(method, accessibility), Is.EqualTo(expected));
  }
}
