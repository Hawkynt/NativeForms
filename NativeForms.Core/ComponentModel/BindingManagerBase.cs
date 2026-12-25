using System.Collections;
using IEditableObject = System.ComponentModel.IEditableObject;

namespace Hawkynt.NativeForms;

/// <summary>
/// The currency the <see cref="Binding"/>s of one data source share: which item is current, and the edit of it.
/// A <see cref="BindingContext"/> hands out one per data source — a <see cref="CurrencyManager"/> for a list, a
/// <see cref="PropertyManager"/> for a single object.
/// </summary>
public abstract class BindingManagerBase {
  private BindingsCollection? _bindings;

  /// <summary>The bindings that follow this currency.</summary>
  public BindingsCollection Bindings => _bindings ??= new();

  /// <summary>The current item, or <see langword="null"/>.</summary>
  public abstract object? Current { get; }

  /// <summary>The index of <see cref="Current"/>.</summary>
  public abstract int Position { get; set; }

  /// <summary>The number of items.</summary>
  public abstract int Count { get; }

  /// <summary>Whether <see cref="SuspendBinding"/> stopped the bindings from moving values.</summary>
  public abstract bool IsBindingSuspended { get; }

  /// <summary>Adds a new item and makes it current.</summary>
  public abstract void AddNew();

  /// <summary>Removes the item at <paramref name="index"/>.</summary>
  public abstract void RemoveAt(int index);

  /// <summary>Stops the bindings from moving values until <see cref="ResumeBinding"/>.</summary>
  public abstract void SuspendBinding();

  /// <summary>Lets the bindings move values again and shows the current values.</summary>
  public abstract void ResumeBinding();

  /// <summary>
  /// Commits the current edit: every binding writes its control's value to the current item, and an
  /// <see cref="IEditableObject"/> current item ends its edit.
  /// </summary>
  public abstract void EndCurrentEdit();

  /// <summary>Cancels the current edit: an <see cref="IEditableObject"/> current item rolls back, and every binding shows its value again.</summary>
  public abstract void CancelCurrentEdit();

  /// <summary>Raised when another item became current.</summary>
  public event EventHandler? CurrentChanged;

  /// <summary>Raised when another item became current, or the current item changed.</summary>
  public event EventHandler? CurrentItemChanged;

  /// <summary>Raised when <see cref="Position"/> changed.</summary>
  public event EventHandler? PositionChanged;

  /// <summary>Raised after a binding of this currency moved a value, with <see cref="Binding.FormattingEnabled"/> set.</summary>
  public event EventHandler<BindingCompleteEventArgs>? BindingComplete;

  /// <summary>Raised when showing a value threw while the currency moved.</summary>
  public event EventHandler<BindingManagerDataErrorEventArgs>? DataError;

  /// <summary>Writes every binding's control value to the data source; <see langword="false"/> when one was cancelled.</summary>
  protected internal bool PullData() {
    var success = true;
    if (_bindings is { } bindings)
      for (var i = 0; i < bindings.Count; ++i)
        if (bindings[i].PullData())
          success = false;

    return success;
  }

  /// <summary>Shows the data source's values in every binding's control.</summary>
  protected internal void PushData() {
    if (_bindings is { } bindings)
      for (var i = 0; i < bindings.Count; ++i)
        bindings[i].PushData();
  }

  /// <summary>Raises <see cref="CurrentChanged"/>.</summary>
  protected virtual void OnCurrentChanged(EventArgs e) => this.CurrentChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="CurrentItemChanged"/>.</summary>
  protected virtual void OnCurrentItemChanged(EventArgs e) => this.CurrentItemChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="PositionChanged"/>.</summary>
  protected virtual void OnPositionChanged(EventArgs e) => this.PositionChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="BindingComplete"/>.</summary>
  protected internal virtual void OnBindingComplete(BindingCompleteEventArgs e) => this.BindingComplete?.Invoke(this, e);

  internal bool HasDataErrorHandlers => this.DataError is not null;

  /// <summary>Raises <see cref="DataError"/>.</summary>
  protected internal void OnDataError(Exception exception) => this.DataError?.Invoke(this, new(exception));

  internal void RaiseCurrentChanged() => this.OnCurrentChanged(EventArgs.Empty);

  internal void RaiseCurrentItemChanged() => this.OnCurrentItemChanged(EventArgs.Empty);

  internal void RaisePositionChanged() => this.OnPositionChanged(EventArgs.Empty);
}

/// <summary>
/// The currency of a list: a view over the <see cref="BindingSource"/> the list is bound through. A list bound
/// directly gets a binding source of its own from the <see cref="BindingContext"/>; a binding source's is
/// <see cref="BindingSource.CurrencyManager"/>.
/// </summary>
public class CurrencyManager : BindingManagerBase {
  internal CurrencyManager(BindingSource source) {
    this.Source = source;
    source.PositionChanged += (_, _) => this.RaisePositionChanged();
    source.CurrentChanged += (_, _) => this.RaiseCurrentChanged();
    source.CurrentItemChanged += (_, _) => this.RaiseCurrentItemChanged();
  }

  /// <summary>The binding source the currency is a view of.</summary>
  internal BindingSource Source { get; }

  /// <summary>The list the currency moves over.</summary>
  public IList List => this.Source.List;

  /// <inheritdoc/>
  public override object? Current => this.Source.Current;

  /// <inheritdoc/>
  public override int Position {
    get => this.Source.Position;
    set => this.Source.Position = value;
  }

  /// <inheritdoc/>
  public override int Count => this.Source.Count;

  /// <inheritdoc/>
  public override bool IsBindingSuspended => this.Source.IsBindingSuspended;

  /// <inheritdoc/>
  public override void AddNew() => this.Source.AddNew();

  /// <inheritdoc/>
  public override void RemoveAt(int index) => this.Source.RemoveAt(index);

  /// <inheritdoc/>
  public override void SuspendBinding() => this.Source.SuspendBinding();

  /// <inheritdoc/>
  public override void ResumeBinding() {
    this.Source.ResumeBinding();
    this.PushData();
  }

  /// <inheritdoc/>
  public override void EndCurrentEdit() => this.Source.EndEdit();

  /// <inheritdoc/>
  public override void CancelCurrentEdit() => this.Source.CancelEdit();

  /// <summary>Reads the list again and shows the current values.</summary>
  public void Refresh() {
    this.Source.ResetBindings(false);
    this.PushData();
  }

  /// <inheritdoc/>
  protected internal override void OnBindingComplete(BindingCompleteEventArgs e) {
    base.OnBindingComplete(e);
    this.Source.RaiseBindingComplete(e);
  }
}

/// <summary>The currency of a single object: it is always the current item.</summary>
public class PropertyManager : BindingManagerBase {
  private readonly object _dataSource;
  private bool _suspended;

  internal PropertyManager(object dataSource) => _dataSource = dataSource;

  /// <inheritdoc/>
  public override object? Current => _dataSource;

  /// <summary>Always 0; setting it does nothing.</summary>
  public override int Position {
    get => 0;
    set { }
  }

  /// <summary>Always 1.</summary>
  public override int Count => 1;

  /// <inheritdoc/>
  public override bool IsBindingSuspended => _suspended;

  /// <summary>A single object has no list to add to.</summary>
  /// <exception cref="NotSupportedException">Always.</exception>
  public override void AddNew() => throw new NotSupportedException("A single object has no list to add an item to.");

  /// <summary>A single object has no list to remove from.</summary>
  /// <exception cref="NotSupportedException">Always.</exception>
  public override void RemoveAt(int index) => throw new NotSupportedException("A single object has no list to remove an item from.");

  /// <inheritdoc/>
  public override void SuspendBinding() => _suspended = true;

  /// <inheritdoc/>
  public override void ResumeBinding() {
    if (!_suspended)
      return;

    _suspended = false;
    this.PushData();
  }

  /// <inheritdoc/>
  public override void EndCurrentEdit() {
    if (this.PullData())
      (_dataSource as IEditableObject)?.EndEdit();
  }

  /// <inheritdoc/>
  public override void CancelCurrentEdit() {
    (_dataSource as IEditableObject)?.CancelEdit();
    this.PushData();
  }
}
