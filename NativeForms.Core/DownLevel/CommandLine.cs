#if !(NETCOREAPP || NETSTANDARD2_1_OR_GREATER)
using System.Text;

namespace Hawkynt.NativeForms;

/// <summary>Arguments as one command line, for frameworks whose <c>ProcessStartInfo</c> has no <c>ArgumentList</c>.</summary>
/// <remarks>Quoted the way <c>CommandLineToArgvW</c> and the C runtime take them apart again.</remarks>
internal static class CommandLine {
  /// <summary>The command line that splits into exactly <paramref name="arguments"/>.</summary>
  public static string Join(IEnumerable<string> arguments) {
    var line = new StringBuilder();
    foreach (var argument in arguments) {
      if (line.Length > 0)
        line.Append(' ');

      if (argument.Length > 0 && argument.IndexOfAny([' ', '\t', '\n', '\v', '"']) < 0) {
        line.Append(argument);
        continue;
      }

      line.Append('"');
      var backslashes = 0;
      foreach (var c in argument) {
        if (c == '\\') {
          ++backslashes;
          continue;
        }

        // Backslashes count double before a quote and as themselves anywhere else.
        line.Append('\\', c == '"' ? backslashes * 2 + 1 : backslashes).Append(c);
        backslashes = 0;
      }

      line.Append('\\', backslashes * 2).Append('"');
    }

    return line.ToString();
  }
}
#endif
