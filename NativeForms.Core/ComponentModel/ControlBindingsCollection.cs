using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>A list of <see cref="Binding"/>s: those of one control, or those following one currency.</summary>
public class BindingsCollection : IReadOnlyList<Binding> {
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

  /// <summary>Raised after a binding finished joining or leaving a currency's list (an <see cref="ErrorProvider"/> rereads its errors).</summary>
  internal event Action? Changed;

  /// <summary>Raises <see cref="Changed"/>, once the binding that joined is bound to its member.</summary>
  internal void NotifyChanged() => this.Changed?.Invoke();

  internal virtual void AddCore(Binding binding) => (_list ??= []).Add(binding);

  internal virtual void RemoveCore(Binding binding) => _list?.Remove(binding);

  internal void ClearCore() => _list?.Clear();
}

/// <summary>
/// The <see cref="Binding"/>s of one control or strip item: <see cref="Control.DataBindings"/>,
/// <see cref="ToolStripItem.DataBindings"/>. Adding a binding binds it, and removing it lets the component and the
/// data source go.
/// </summary>
public class ControlBindingsCollection : BindingsCollection {
  internal ControlBindingsCollection(IBindableComponent component) => this.BindableComponent = component;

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
  public void Add(Binding binding) {
    ArgumentNullException.ThrowIfNull(binding);
    if (binding.BindableComponent is not null)
      throw new ArgumentException("This binding belongs to a control already; remove it there first.", nameof(binding));
    if (this[binding.PropertyName] is not null)
      throw new ArgumentException($"The property '{binding.PropertyName}' is bound already; remove that binding first.", nameof(binding));

    binding.Attach(this.BindableComponent);
    this.AddCore(binding);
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
  public void Remove(Binding binding) {
    ArgumentNullException.ThrowIfNull(binding);
    if (!this.Contains(binding))
      return;

    this.RemoveCore(binding);
    binding.Detach();
  }

  /// <summary>Unbinds and removes the binding at <paramref name="index"/>.</summary>
  public void RemoveAt(int index) => this.Remove(this[index]);

  /// <summary>Unbinds and removes every binding.</summary>
  public void Clear() {
    while (this.Count > 0)
      this.RemoveAt(this.Count - 1);
  }

  internal override void AddCore(Binding binding) {
    if (this.Count == 0)
      Control.RetainBindingContextListener();

    base.AddCore(binding);
  }

  internal override void RemoveCore(Binding binding) {
    base.RemoveCore(binding);
    if (this.Count == 0)
      Control.ReleaseBindingContextListener();
  }

  /// <summary>Binds again whatever bound through another <see cref="Control.BindingContext"/>.</summary>
  internal void UpdateContext() {
    for (var i = 0; i < this.Count; ++i)
      this[i].UpdateContext();
  }
}
