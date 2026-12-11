using System.Text;
using System.Text.RegularExpressions;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Masks secrets in text before it is logged: every secret registered with <see cref="Add"/> (the vault adds
/// each key it saves or reads), and anything shaped like an API key or credential header even when it was never
/// registered: <c>sk-…</c> and <c>sk-ant-…</c> keys, <c>Authorization: Bearer …</c>, <c>x-api-key: …</c>,
/// <c>api_key=…</c>.
/// </summary>
/// <example>
/// <code>
/// SecretRedactor.Shared.Add(key);
/// Console.SetError(new RedactingTextWriter(Console.Error, SecretRedactor.Shared));
/// Console.Error.WriteLine($"request failed with key {key}");   // request failed with key [redacted]
/// </code>
/// </example>
public sealed partial class SecretRedactor {
  /// <summary>What a secret is replaced with.</summary>
  public const string Mask = "[redacted]";

  /// <summary>Registered secrets shorter than this are not matched literally, so a stray short value cannot mangle a log.</summary>
  public const int MinimumLength = 6;

  private readonly Lock _gate = new();
  private string[] _secrets = [];

  /// <summary>The process-wide redactor the designer's logs go through.</summary>
  public static SecretRedactor Shared { get; } = new();

  /// <summary>How many secrets are registered.</summary>
  public int Count => Volatile.Read(ref _secrets).Length;

  /// <summary>Registers a secret to mask from now on; one shorter than <see cref="MinimumLength"/> is ignored.</summary>
  public void Add(string? secret) {
    if (secret is null || secret.Length < MinimumLength)
      return;

    lock (_gate) {
      if (Array.IndexOf(_secrets, secret) >= 0)
        return;

      // Longest first, so a secret that contains another is masked whole.
      var secrets = new string[_secrets.Length + 1];
      _secrets.CopyTo(secrets, 0);
      secrets[^1] = secret;
      Array.Sort(secrets, static (a, b) => b.Length.CompareTo(a.Length));
      Volatile.Write(ref _secrets, secrets);
    }
  }

  /// <summary>Forgets a secret, after it was deleted.</summary>
  public void Remove(string? secret) {
    if (secret is null)
      return;

    lock (_gate) {
      var index = Array.IndexOf(_secrets, secret);
      if (index < 0)
        return;

      var secrets = new List<string>(_secrets);
      secrets.RemoveAt(index);
      Volatile.Write(ref _secrets, secrets.ToArray());
    }
  }

  /// <summary>Returns <paramref name="text"/> with every registered secret and every key-shaped token masked.</summary>
  public string Redact(string? text) {
    if (string.IsNullOrEmpty(text))
      return text ?? string.Empty;

    var result = text;
    foreach (var secret in Volatile.Read(ref _secrets))
      if (result.Contains(secret, StringComparison.Ordinal))
        result = result.Replace(secret, Mask, StringComparison.Ordinal);

    result = KeyToken().Replace(result, Mask);
    result = CredentialField().Replace(result, static m => m.Groups["lead"].Value + Mask);
    return result;
  }

  // sk-ant-api03-…, sk-proj-…, sk-… with enough characters to be a key rather than a word.
  [GeneratedRegex(@"\bsk-[A-Za-z0-9_\-]{16,}", RegexOptions.CultureInvariant)]
  private static partial Regex KeyToken();

  // Authorization: Bearer x / Basic x, x-api-key: x, api_key=x, "apiKey": "x", access_token=x.
  [GeneratedRegex(@"(?<lead>\b(?:authorization\s*[:=]\s*[""']?\s*(?:bearer|basic)\s+|(?:x-api-key|api[-_]?key|access[-_]?token)[""']?\s*[:=]\s*[""']?\s*))(?!\[redacted\])[^\s""',;&}]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
  private static partial Regex CredentialField();
}

/// <summary>
/// A <see cref="TextWriter"/> that passes each line through a <see cref="SecretRedactor"/> before it reaches the
/// writer underneath. Text is held until a line ends (or <see cref="Flush"/>), so a secret written in pieces is
/// still masked whole.
/// </summary>
public sealed class RedactingTextWriter : TextWriter {
  private readonly TextWriter _inner;
  private readonly SecretRedactor _redactor;
  private readonly StringBuilder _line = new();
  private readonly Lock _gate = new();

  /// <summary>Wraps <paramref name="inner"/>.</summary>
  public RedactingTextWriter(TextWriter inner, SecretRedactor redactor) : base(inner?.FormatProvider) {
    ArgumentNullException.ThrowIfNull(inner);
    ArgumentNullException.ThrowIfNull(redactor);
    _inner = inner;
    _redactor = redactor;
  }

  /// <inheritdoc/>
  public override Encoding Encoding => _inner.Encoding;

  /// <inheritdoc/>
  public override void Write(char value) {
    lock (_gate) {
      _line.Append(value);
      if (value == '\n')
        this.FlushLine();
    }
  }

  /// <inheritdoc/>
  public override void Write(string? value) {
    if (string.IsNullOrEmpty(value))
      return;

    lock (_gate) {
      var start = 0;
      int newline;
      while ((newline = value.IndexOf('\n', start)) >= 0) {
        _line.Append(value, start, newline - start + 1);
        this.FlushLine();
        start = newline + 1;
      }

      _line.Append(value, start, value.Length - start);
    }
  }

  /// <inheritdoc/>
  public override void Write(char[] buffer, int index, int count) => this.Write(new string(buffer, index, count));

  /// <inheritdoc/>
  public override void WriteLine(string? value) => this.Write((value ?? string.Empty) + this.NewLine);

  /// <inheritdoc/>
  public override void Flush() {
    lock (_gate) {
      this.FlushLine();
      _inner.Flush();
    }
  }

  /// <inheritdoc/>
  protected override void Dispose(bool disposing) {
    if (disposing)
      this.Flush();

    base.Dispose(disposing);
  }

  private void FlushLine() {
    if (_line.Length == 0)
      return;

    _inner.Write(_redactor.Redact(_line.ToString()));
    _line.Clear();
  }
}
