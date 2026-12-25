namespace Hawkynt.NativeForms;

/// <summary>An event that asks its handlers a yes-or-no question (<see cref="DataGridView.CancelRowEdit"/>).</summary>
public class QuestionEventArgs : EventArgs {
  /// <summary>Creates the arguments with the answer <see langword="false"/>.</summary>
  public QuestionEventArgs() { }

  /// <summary>Creates the arguments with an initial answer.</summary>
  /// <param name="response">The initial answer.</param>
  public QuestionEventArgs(bool response) => this.Response = response;

  /// <summary>The answer.</summary>
  public bool Response { get; set; }
}
