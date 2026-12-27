using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// Windows Forms' synchronous view of a page on top of <see cref="WebView.ExecuteScriptAsync(string, CancellationToken)"/>:
/// a script runs and its answer is waited for while the UI thread keeps pumping, as the Internet Explorer control
/// answered its DOM calls on the spot.
/// </summary>
/// <remarks>
/// The wait runs <see cref="Application.DoEvents"/>, so other events may be handled while a page is asked
/// something, as with any nested loop. It gives up after <see cref="Timeout"/>.
/// </remarks>
internal static class PageScript {
  /// <summary>How long a script may take before the wait gives up.</summary>
  internal static TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

  /// <summary>Runs <paramref name="script"/> in <paramref name="view"/>'s document and returns its completion value as JSON.</summary>
  /// <exception cref="WebViewScriptException">The script threw, or the engine refused it.</exception>
  /// <exception cref="InvalidOperationException">There is no engine, or it was lost while waiting.</exception>
  /// <exception cref="TimeoutException">No answer came within <see cref="Timeout"/>.</exception>
  internal static string Run(WebView view, string script) {
    var task = view.ExecuteScriptAsync(script);
    if (!task.IsCompleted) {
      var deadline = Environment.TickCount64 + (long)Timeout.TotalMilliseconds;
      while (!task.IsCompleted) {
        Application.DoEvents();
        if (task.IsCompleted)
          break;
        if (Environment.TickCount64 > deadline)
          throw new TimeoutException("The page did not answer a script within " + Timeout.TotalSeconds.ToString(CultureInfo.InvariantCulture) + " seconds.");
        Thread.Sleep(1);
      }
    }

    if (task.IsCanceled)
      throw new InvalidOperationException("The browser engine went away before the page answered.");

    return task.GetAwaiter().GetResult();
  }

  /// <summary>Runs <paramref name="script"/> and reads its answer as a string; <see langword="null"/> for anything else.</summary>
  internal static string? RunString(WebView view, string script) {
    using var answer = JsonDocument.Parse(Run(view, script));
    return answer.RootElement.ValueKind == JsonValueKind.String ? answer.RootElement.GetString() : null;
  }

  /// <summary>Runs <paramref name="script"/> and reads its answer as a Boolean; <see langword="false"/> for anything else.</summary>
  internal static bool RunBoolean(WebView view, string script) {
    using var answer = JsonDocument.Parse(Run(view, script));
    return answer.RootElement.ValueKind == JsonValueKind.True;
  }

  /// <summary><paramref name="text"/> as a JavaScript string literal, in double quotes.</summary>
  internal static string Literal(string? text) {
    if (text is null)
      return "null";

    var literal = new StringBuilder(text.Length + 2).Append('"');
    foreach (var c in text)
      switch (c) {
        case '"': literal.Append("\\\""); break;
        case '\\': literal.Append("\\\\"); break;
        case '\n': literal.Append("\\n"); break;
        case '\r': literal.Append("\\r"); break;
        case '\t': literal.Append("\\t"); break;
        // Below the space, the line separators JavaScript does not allow in a literal, and "<" so that "</script>" never closes a tag.
        case < ' ' or '\u2028' or '\u2029' or '<':
          literal.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
          break;
        default: literal.Append(c); break;
      }

    return literal.Append('"').ToString();
  }
}
