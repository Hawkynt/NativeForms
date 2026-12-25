using System.Collections.ObjectModel;

namespace Hawkynt.NativeForms;

/// <summary>The buttons of a <see cref="TaskDialogPage"/>, in order. Fixed while the page is shown.</summary>
public class TaskDialogButtonCollection : Collection<TaskDialogButton> {
  /// <summary>An empty collection.</summary>
  public TaskDialogButtonCollection() { }

  internal TaskDialogPage? BoundPage { get; set; }

  /// <summary>Adds a custom button and returns it.</summary>
  /// <param name="text">The caption; an <c>&amp;</c> marks the access key.</param>
  /// <param name="enabled">Whether it can be clicked.</param>
  /// <param name="allowCloseDialog">Whether clicking it closes the dialog.</param>
  public TaskDialogButton Add(string? text, bool enabled = true, bool allowCloseDialog = true) {
    var button = new TaskDialogButton(text, enabled, allowCloseDialog);
    this.Add(button);
    return button;
  }

  /// <inheritdoc/>
  /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
  /// <exception cref="InvalidOperationException">The page is shown, or the button is already in a collection.</exception>
  protected override void InsertItem(int index, TaskDialogButton item) {
    this.Accept(item);
    base.InsertItem(index, item);
    item.Collection = this;
  }

  /// <inheritdoc/>
  protected override void SetItem(int index, TaskDialogButton item) {
    var old = this[index];
    if (ReferenceEquals(old, item))
      return;

    this.Accept(item);
    old.Collection = null;
    base.SetItem(index, item);
    item.Collection = this;
  }

  /// <inheritdoc/>
  protected override void RemoveItem(int index) {
    this.DenyIfBound();
    this[index].Collection = null;
    base.RemoveItem(index);
  }

  /// <inheritdoc/>
  protected override void ClearItems() {
    this.DenyIfBound();
    foreach (var button in this)
      button.Collection = null;

    base.ClearItems();
  }

  private void Accept(TaskDialogButton item) {
    ArgumentNullException.ThrowIfNull(item);
    this.DenyIfBound();

    // A standard button equals every other one of its kind, so a second Yes is a duplicate as well.
    if (item.Collection is not null || this.Contains(item))
      throw new InvalidOperationException("The button is already part of a task dialog button collection.");
  }

  private void DenyIfBound() {
    if (this.BoundPage is not null)
      throw new InvalidOperationException("The buttons of a shown task dialog page cannot be changed.");
  }
}

/// <summary>The radio buttons of a <see cref="TaskDialogPage"/>, in order. Fixed while the page is shown.</summary>
public class TaskDialogRadioButtonCollection : Collection<TaskDialogRadioButton> {
  /// <summary>An empty collection.</summary>
  public TaskDialogRadioButtonCollection() { }

  internal TaskDialogPage? BoundPage { get; set; }

  /// <summary>Adds a radio button and returns it.</summary>
  public TaskDialogRadioButton Add(string? text) {
    var radio = new TaskDialogRadioButton(text);
    this.Add(radio);
    return radio;
  }

  /// <inheritdoc/>
  /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
  /// <exception cref="InvalidOperationException">The page is shown, or the radio button is already in a collection.</exception>
  protected override void InsertItem(int index, TaskDialogRadioButton item) {
    this.Accept(item);
    base.InsertItem(index, item);
    item.Collection = this;
  }

  /// <inheritdoc/>
  protected override void SetItem(int index, TaskDialogRadioButton item) {
    var old = this[index];
    if (ReferenceEquals(old, item))
      return;

    this.Accept(item);
    old.Collection = null;
    base.SetItem(index, item);
    item.Collection = this;
  }

  /// <inheritdoc/>
  protected override void RemoveItem(int index) {
    this.DenyIfBound();
    this[index].Collection = null;
    base.RemoveItem(index);
  }

  /// <inheritdoc/>
  protected override void ClearItems() {
    this.DenyIfBound();
    foreach (var radio in this)
      radio.Collection = null;

    base.ClearItems();
  }

  private void Accept(TaskDialogRadioButton item) {
    ArgumentNullException.ThrowIfNull(item);
    this.DenyIfBound();
    if (item.Collection is not null)
      throw new InvalidOperationException("The radio button is already part of a task dialog radio button collection.");
  }

  private void DenyIfBound() {
    if (this.BoundPage is not null)
      throw new InvalidOperationException("The radio buttons of a shown task dialog page cannot be changed.");
  }
}
