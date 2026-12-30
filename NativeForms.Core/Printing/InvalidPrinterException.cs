namespace Hawkynt.NativeForms.Printing;

/// <summary>
/// Thrown when a document is printed on a printer that cannot be used: none is installed, the name does
/// not exist, or the platform has no printing. As <c>System.Drawing.Printing.InvalidPrinterException</c>.
/// </summary>
public sealed class InvalidPrinterException : SystemException {
  /// <summary>For the given printer.</summary>
  public InvalidPrinterException(PrinterSettings settings)
      : base(Describe(settings)) { }

  /// <summary>With a message of its own.</summary>
  public InvalidPrinterException(string message) : base(message) { }

  /// <summary>With a message and the error that caused it.</summary>
  public InvalidPrinterException(string message, Exception innerException) : base(message, innerException) { }

  /// <summary>With no message.</summary>
  public InvalidPrinterException() : base("No printer is available.") { }

  private static string Describe(PrinterSettings settings) {
    ArgumentNullException.ThrowIfNull(settings);
    var name = settings.PrinterName;
    return name.Length == 0 ? "No printer is installed." : $"The printer '{name}' is not available.";
  }
}
