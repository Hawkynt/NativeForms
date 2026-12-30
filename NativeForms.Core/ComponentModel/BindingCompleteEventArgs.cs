using System.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>When a <see cref="Binding"/> writes the control's value back to the data source.</summary>
public enum DataSourceUpdateMode {
  /// <summary>When the control validates (it loses the focus, or the form validates): the Windows Forms default.</summary>
  OnValidation,

  /// <summary>Whenever the control's property changes, and again when it validates.</summary>
  OnPropertyChanged,

  /// <summary>Never; the binding only shows the data source's value, unless <see cref="Binding.WriteValue"/> is called.</summary>
  Never,
}

/// <summary>When a <see cref="Binding"/> shows the data source's value in the control.</summary>
public enum ControlUpdateMode {
  /// <summary>Whenever the data source's value or current item changes.</summary>
  OnPropertyChanged,

  /// <summary>Never, unless <see cref="Binding.ReadValue"/> is called.</summary>
  Never,
}

/// <summary>Which way the value moved in the operation a <see cref="BindingCompleteEventArgs"/> reports.</summary>
public enum BindingCompleteContext {
  /// <summary>From the data source to the control.</summary>
  ControlUpdate,

  /// <summary>From the control to the data source.</summary>
  DataSourceUpdate,
}

/// <summary>How the operation a <see cref="BindingCompleteEventArgs"/> reports ended.</summary>
public enum BindingCompleteState {
  /// <summary>The value moved.</summary>
  Success,

  /// <summary>The value moved, and the data source reports an error for the member (<see cref="IDataErrorInfo"/>).</summary>
  DataError,

  /// <summary>Formatting, parsing or writing the value threw; see <see cref="BindingCompleteEventArgs.Exception"/>.</summary>
  Exception,
}

/// <summary>
/// Reports one move of a value through a <see cref="Binding"/> with <see cref="Binding.FormattingEnabled"/> set.
/// Setting <see cref="CancelEventArgs.Cancel"/> on a data source update keeps the control dirty, and during
/// validation keeps the focus on it.
/// </summary>
public class BindingCompleteEventArgs : CancelEventArgs {
  /// <summary>Describes a completed binding operation.</summary>
  /// <param name="binding">The binding that moved the value.</param>
  /// <param name="state">How it ended.</param>
  /// <param name="context">Which way the value moved.</param>
  /// <param name="errorText">The error, or <see langword="null"/>.</param>
  /// <param name="exception">The exception, or <see langword="null"/>.</param>
  /// <param name="cancel">Whether the operation starts out cancelled.</param>
  public BindingCompleteEventArgs(Binding? binding, BindingCompleteState state, BindingCompleteContext context, string? errorText = null, Exception? exception = null, bool cancel = false)
      : base(cancel) {
    this.Binding = binding;
    this.BindingCompleteState = state;
    this.BindingCompleteContext = context;
    this.ErrorText = errorText ?? string.Empty;
    this.Exception = exception;
  }

  /// <summary>The binding that moved the value.</summary>
  public Binding? Binding { get; }

  /// <summary>How the operation ended.</summary>
  public BindingCompleteState BindingCompleteState { get; }

  /// <summary>Which way the value moved.</summary>
  public BindingCompleteContext BindingCompleteContext { get; }

  /// <summary>The error message, or empty.</summary>
  public string ErrorText { get; }

  /// <summary>What formatting, parsing or writing threw, or <see langword="null"/>.</summary>
  public Exception? Exception { get; }
}

/// <summary>
/// The parts of a <see cref="Binding"/>'s member path: <c>Customer.Address.City</c> navigates
/// <see cref="BindingPath"/> <c>Customer.Address</c> and binds <see cref="BindingField"/> <c>City</c>.
/// </summary>
public readonly struct BindingMemberInfo : IEquatable<BindingMemberInfo> {
  private readonly string? _member;

  /// <summary>Splits a member path.</summary>
  /// <param name="dataMember">The whole path, or <see langword="null"/> to bind the current item itself.</param>
  public BindingMemberInfo(string? dataMember) => _member = dataMember ?? string.Empty;

  /// <summary>The whole member path.</summary>
  public string BindingMember => _member ?? string.Empty;

  /// <summary>Everything before the last dot: the objects navigated to reach the field.</summary>
  public string BindingPath => this.BindingMember.LastIndexOf('.') is var dot and >= 0 ? this.BindingMember[..dot] : string.Empty;

  /// <summary>The last part: the property bound.</summary>
  public string BindingField => this.BindingMember[(this.BindingMember.LastIndexOf('.') + 1)..];

  /// <inheritdoc/>
  public bool Equals(BindingMemberInfo other) => string.Equals(this.BindingMember, other.BindingMember, StringComparison.OrdinalIgnoreCase);

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is BindingMemberInfo other && this.Equals(other);

  /// <inheritdoc/>
  public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(this.BindingMember);

  /// <summary>Whether two member paths are the same, ignoring case.</summary>
  public static bool operator ==(BindingMemberInfo left, BindingMemberInfo right) => left.Equals(right);

  /// <summary>Whether two member paths differ, ignoring case.</summary>
  public static bool operator !=(BindingMemberInfo left, BindingMemberInfo right) => !left.Equals(right);
}
