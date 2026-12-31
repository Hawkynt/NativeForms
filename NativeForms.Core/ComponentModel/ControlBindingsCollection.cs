using System.Collections;
using CollectionChangeAction = System.ComponentModel.CollectionChangeAction;
using CollectionChangeEventArgs = System.ComponentModel.CollectionChangeEventArgs;
using CollectionChangeEventHandler = System.ComponentModel.CollectionChangeEventHandler;

namespace Hawkynt.NativeForms;

/// <summary>A list of <see cref="Binding"/>s: those of one control, or those following one currency.</summary>
/// <remarks>
/// As in Windows Forms, adding, removing and clearing go through the protected <see cref="AddCore"/>,
/// <see cref="RemoveCore"/> and <see cref="ClearCore"/> a derived collection overrides, between
/// <see cref="CollectionChanging"/> and <see cref="CollectionChanged"/>.
/// </remarks>
public partial class BindingsCollection : IReadOnlyList<Binding> {
  private List<Binding>? _list;

  internal BindingsCollection() { }

  /// <summary>The number of bindings.</summary>
  public int Count => _list?.Count ?? 0;

  /// <summary>The binding at <paramref name="index"/>.</summary>
  public Binding this[int index] => (_list ?? throw new ArgumentOutOfRangeException(nameof(index)))[index];

  /// <summary>Whether <paramref name="binding"/> is in the list.</summary>
  public bool Contains(Binding binding) => _list?.Contains(binding) == true;

  /// <inheritdoc/>
  public IEnumerator<Binding> GetEnumerator() => ((IEnumerable<Binding>?)_list ?? []).GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  /// <summary>Raised before a binding joins or leaves the list, or the list is cleared.</summary>
  public event CollectionChangeEventHandler? CollectionChanging;

  /// <summary>Raised after a binding joined or left the list, or the list was cleared.</summary>
  public event CollectionChangeEventHandler? CollectionChanged;

  /// <summary>Adds <paramref name="binding"/> through <see cref="AddCore"/>.</summary>
  protected internal void Add(Binding binding) {
    var e = new CollectionChangeEventArgs(CollectionChangeAction.Add, binding);
    this.OnCollectionChanging(e);
    this.AddCore(binding);
    this.OnCollectionChanged(e);
  }

  /// <summary>Removes <paramref name="binding"/> through <see cref="RemoveCore"/>.</summary>
  protected internal void Remove(Binding binding) {
    var e = new CollectionChangeEventArgs(CollectionChangeAction.Remove, binding);
    this.OnCollectionChanging(e);
    this.RemoveCore(binding);
    this.OnCollectionChanged(e);
  }

  /// <summary>Removes the binding at <paramref name="index"/>.</summary>
  protected internal void RemoveAt(int index) => this.Remove(this[index]);

  /// <summary>Removes every binding through <see cref="ClearCore"/>.</summary>
  protected internal void Clear() {
    var e = new CollectionChangeEventArgs(CollectionChangeAction.Refresh, null);
    this.OnCollectionChanging(e);
    this.ClearCore();
    this.OnCollectionChanged(e);
  }

  /// <summary>Whether the designer writes the bindings: whether there are any.</summary>
  protected internal bool ShouldSerializeMyAll() => this.Count > 0;

  /// <summary>Puts <paramref name="dataBinding"/> into the list.</summary>
  protected virtual void AddCore(Binding dataBinding) {
    ArgumentNullException.ThrowIfNull(dataBinding);
    (_list ??= []).Add(dataBinding);
  }

  /// <summary>Takes <paramref name="dataBinding"/> out of the list.</summary>
  protected virtual void RemoveCore(Binding dataBinding) => _list?.Remove(dataBinding);

  /// <summary>Empties the list.</summary>
  protected virtual void ClearCore() => _list?.Clear();

  /// <summary>Raises <see cref="CollectionChanging"/>.</summary>
  protected virtual void OnCollectionChanging(CollectionChangeEventArgs e) => this.CollectionChanging?.Invoke(this, e);

  /// <summary>Raises <see cref="CollectionChanged"/>.</summary>
  protected virtual void OnCollectionChanged(CollectionChangeEventArgs ccevent) => this.CollectionChanged?.Invoke(this, ccevent);

  /// <summary>Raised after a binding finished joining or leaving a currency's list (an <see cref="ErrorProvider"/> rereads its errors).</summary>
  internal event Action? Changed;

  /// <summary>Raises <see cref="Changed"/>, once the binding that joined is bound to its member.</summary>
  internal void NotifyChanged() => this.Changed?.Invoke();
}

/// <summary>
/// The <see cref="Binding"/>s of one control or strip item: <see cref="Control.DataBindings"/>,
/// <see cref="ToolStripItem.DataBindings"/>. Adding a binding binds it, and removing it lets the component and the
/// data source go.
/// </summary>
public partial class ControlBindingsCollection : BindingsCollection {
  /// <summary>Creates the bindings of <paramref name="component"/>; a control or strip item makes its own (<see cref="Control.DataBindings"/>).</summary>
  /// <exception cref="ArgumentNullException"><paramref name="component"/> is <see langword="null"/>.</exception>
  public ControlBindingsCollection(IBindableComponent component) {
    ArgumentNullException.ThrowIfNull(component);
    this.BindableComponent = component;
  }

  /// <summary>The control or strip item the bindings belong to.</summary>
  public IBindableComponent BindableComponent { get; }

  /// <summary>The control the bindings belong to; <see langword="null"/> for a strip item's.</summary>
  public Control? Control => this.BindableComponent as Control;

  /// <summary>When the bindings <see cref="Add(string, object?, string?, bool, DataSourceUpdateMode?, object?, string, IFormatProvider?, IReadOnlyList{BindableMember}?, BindableMember?)"/> makes write back, unless it is told.</summary>
  public DataSourceUpdateMode DefaultDataSourceUpdateMode { get; set; } = DataSourceUpdateMode.OnValidation;

  /// <summary>The binding of the control property <paramref name="propertyName"/> (matched ignoring case), or <see langword="null"/>.</summary>
  public Binding? this[string propertyName] {
    get {
      foreach (var binding in this)
        if (string.Equals(binding.PropertyName, propertyName, StringComparison.OrdinalIgnoreCase))
          return binding;

      return null;
    }
  }

  /// <summary>Adds and binds <paramref name="binding"/>.</summary>
  /// <exception cref="ArgumentException">The control property is bound already, the binding belongs to another control, or a name does not resolve.</exception>
  public new void Add(Binding binding) {
    ArgumentNullException.ThrowIfNull(binding);
    if (binding.BindableComponent is not null)
      throw new ArgumentException("This binding belongs to a control already; remove it there first.", nameof(binding));
    if (this[binding.PropertyName] is not null)
      throw new ArgumentException($"The property '{binding.PropertyName}' is bound already; remove that binding first.", nameof(binding));

    binding.Attach(this.BindableComponent);
    base.Add(binding);
  }

  /// <summary>
  /// Binds <paramref name="propertyName"/> of the control to <paramref name="dataMember"/> of
  /// <paramref name="dataSource"/> and returns the binding:
  /// <c>textBox.DataBindings.Add("Text", customers, "Name", true, DataSourceUpdateMode.OnPropertyChanged)</c>.
  /// </summary>
  /// <param name="propertyName">The control property.</param>
  /// <param name="dataSource">A plain object, a list or a <see cref="BindingSource"/>.</param>
  /// <param name="dataMember">The member, a dotted path, or empty for the current item itself.</param>
  /// <param name="formattingEnabled">Whether formatting applies and moves are reported.</param>
  /// <param name="updateMode">When edits are written back; <see cref="DefaultDataSourceUpdateMode"/> when not given.</param>
  /// <param name="nullValue">What the control shows for a null value.</param>
  /// <param name="formatString">The format string.</param>
  /// <param name="formatInfo">The culture or provider formatting uses.</param>
  /// <param name="memberPath">The compiled members of <paramref name="dataMember"/> (<see cref="Binding.MemberPath"/>); <see langword="null"/> to look the names up.</param>
  /// <param name="propertyMember">The compiled control property (<see cref="Binding.PropertyMember"/>); <see langword="null"/> to look it up.</param>
  /// <remarks>The compiled members are what the WinForms importer passes where the returned binding is used as a value.</remarks>
  /// <exception cref="ArgumentException">The property is bound already, or a name does not resolve.</exception>
  public Binding Add(
      string propertyName,
      object? dataSource,
      string? dataMember,
      bool formattingEnabled = false,
      DataSourceUpdateMode? updateMode = null,
      object? nullValue = null,
      string formatString = "",
      IFormatProvider? formatInfo = null,
      IReadOnlyList<BindableMember>? memberPath = null,
      BindableMember? propertyMember = null) {
    var binding = new Binding(propertyName, dataSource, dataMember, formattingEnabled, updateMode ?? this.DefaultDataSourceUpdateMode, nullValue, formatString, formatInfo) {
      MemberPath = memberPath,
      PropertyMember = propertyMember,
    };
    this.Add(binding);
    return binding;
  }

  /// <summary>Unbinds and removes <paramref name="binding"/>; a binding of another control is ignored.</summary>
  public new void Remove(Binding binding) {
    ArgumentNullException.ThrowIfNull(binding);
    if (!this.Contains(binding))
      return;

    base.Remove(binding);
    binding.Detach();
  }

  /// <summary>Unbinds and removes the binding at <paramref name="index"/>.</summary>
  public new void RemoveAt(int index) => this.Remove(this[index]);

  /// <summary>Unbinds and removes every binding.</summary>
  public new void Clear() => base.Clear();

  /// <inheritdoc/>
  protected override void AddCore(Binding dataBinding) {
    if (this.Count == 0)
      Control.RetainBindingContextListener();

    base.AddCore(dataBinding);
  }

  /// <inheritdoc/>
  protected override void RemoveCore(Binding dataBinding) {
    var count = this.Count;
    base.RemoveCore(dataBinding);
    if (count > 0 && this.Count == 0)
      Control.ReleaseBindingContextListener();
  }

  /// <summary>Unbinds every binding and empties the list.</summary>
  protected override void ClearCore() {
    if (this.Count == 0)
      return;

    var bindings = new Binding[this.Count];
    for (var i = 0; i < bindings.Length; ++i)
      bindings[i] = this[i];
    base.ClearCore();
    Control.ReleaseBindingContextListener();
    foreach (var binding in bindings)
      binding.Detach();
  }

  /// <summary>Binds again whatever bound through another <see cref="Control.BindingContext"/>.</summary>
  internal void UpdateContext() {
    for (var i = 0; i < this.Count; ++i)
      this[i].UpdateContext();
  }
}
