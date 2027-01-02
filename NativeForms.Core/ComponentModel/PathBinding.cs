using System.ComponentModel;

namespace Hawkynt.NativeForms.ComponentModel;

/// <summary>
/// A binding along a path of any length, <c>Customer.Address.City</c>, from the data context or a given source
/// (<see cref="BindingExtensions.BindPath"/>). It follows every object on the path that reports its changes
/// (<see cref="INotifyPropertyChanged"/>), and it is there before the data context is.
/// </summary>
/// <remarks>
/// <para>The names of the path only filter change notifications; the members are read and written by compiled delegates.</para>
/// <para>Only an edit is written back: a value that is still the one the binding put there is not. What the source makes of a
/// written value is shown, except while the user types a text. An exception of the conversion or the setter keeps the source as it
/// is and is in <see cref="Error"/>, as in WPF.</para>
/// <para>A notification from another thread reaches the control on its own. The binding ends with the control.</para>
/// </remarks>
/// <typeparam name="TControl">The control's type.</typeparam>
/// <typeparam name="TSource">The source's type. A data context of another type counts as none.</typeparam>
/// <typeparam name="TValue">The type of the control's value.</typeparam>
public sealed partial class PathBinding<TControl, TSource, TValue> : IDisposable
    where TControl : Control
    where TSource : class {
  private readonly TControl _target;
  private readonly Link[] _links;
  private readonly Func<TSource, object?>[] _owners;
  private readonly Func<TSource, TValue> _get;
  private readonly Action<TControl, TValue> _set;
  private readonly Action<TSource, TValue>? _setSource;
  private readonly Func<TControl, TValue>? _getTarget;
  private readonly Action<TControl, EventHandler>? _unsubscribeTarget;
  private readonly Action<TSource, EventHandler>? _subscribeSource;
  private readonly Action<TSource, EventHandler>? _unsubscribeSource;
  private readonly DataSourceUpdateMode _update;
  private readonly BindingFallback<TValue> _fallback;
  private readonly Control? _context;
  private TSource? _source;
  private TValue? _last;
  private bool _isComplete;
  private bool _isSyncing;
  private bool _isDisposed;

  internal PathBinding(TControl target, string path, Func<TSource, object?>[] owners, Func<TSource, TValue> get, Action<TControl, TValue> set, BindingMode mode,
      Action<TSource, TValue>? setSource, Func<TControl, TValue>? getTarget, Action<TControl, EventHandler>? subscribe, Action<TControl, EventHandler>? unsubscribe,
      DataSourceUpdateMode update, BindingFallback<TValue> fallback, TSource? source, Control? context,
      Action<TSource, EventHandler>? subscribeSource, Action<TSource, EventHandler>? unsubscribeSource) {
    ArgumentNullException.ThrowIfNull(target);
    ArgumentException.ThrowIfNullOrEmpty(path);
    ArgumentNullException.ThrowIfNull(owners);
    ArgumentNullException.ThrowIfNull(get);
    ArgumentNullException.ThrowIfNull(set);
    var names = path == "." ? [string.Empty] : path.Split('.');
    if (names.Length != owners.Length + 1)
      throw new ArgumentException($"'{path}' needs {names.Length - 1} owners, one for each part before the last.", nameof(owners));
    if (mode is BindingMode.TwoWay or BindingMode.OneWayToSource && (setSource is null || getTarget is null))
      throw new ArgumentException("Two-way and to-source bindings require setSource and getTarget.", nameof(setSource));

    (_target, _owners, _get, _set, _setSource, _getTarget, _update, _fallback) = (target, owners, get, set, setSource, getTarget, update, fallback);
    (_unsubscribeTarget, _subscribeSource, _unsubscribeSource) = (unsubscribe, subscribeSource, unsubscribeSource);
    this.Mode = mode;
    _links = new Link[names.Length];
    for (var i = 0; i < names.Length; ++i)
      _links[i] = new(this, i, names[i]);

    target.Disposed += this.OnTargetDisposed;
    if (mode is BindingMode.TwoWay or BindingMode.OneWayToSource)
      if (update == DataSourceUpdateMode.OnPropertyChanged) {
        subscribe?.Invoke(target, this.OnTargetChanged);
        target.SilentlyChanged += this.OnTargetChanged;
      } else if (update == DataSourceUpdateMode.OnValidation)
        target.Validated += this.OnTargetChanged;

    if (source is null) {
      _context = context ?? target;
      _context.DataContextChanged += this.OnDataContextChanged;
      source = _context.DataContext as TSource;
    }

    this.Follow(source);
  }

  /// <summary>The flow direction.</summary>
  public BindingMode Mode { get; }

  /// <summary>Why the last edit could not be written to the source; <see langword="null"/> when it could.</summary>
  public Exception? Error { get; private set; }

  private bool Listens => this.Mode is BindingMode.OneWay or BindingMode.TwoWay;

  private void OnTargetDisposed(object? sender, EventArgs e) => this.Dispose();

  private void OnDataContextChanged(object? sender, EventArgs e) => this.Follow(_context!.DataContext as TSource);

  private void OnSourceEvent(object? sender, EventArgs e) => this.OnChanged(0);

  private void OnTargetChanged(object? sender, EventArgs e) => this.UpdateSource();

  private void Follow(TSource? source) {
    if (!ReferenceEquals(source, _source)) {
      this.IgnoreSource();
      _source = source;
      if (source is not null && this.Listens) {
        _subscribeSource?.Invoke(source, this.OnSourceEvent);
        if (_subscribeSource is not null && source is Control control)
          control.SilentlyChanged += this.OnSourceEvent;
      }
    }

    this.Attach(0);
    if (this.Mode == BindingMode.OneWayToSource)
      this.Write();
    else
      this.Push();
  }

  /// <summary>Stops hearing of the source's event and of what a control changes without one.</summary>
  private void IgnoreSource() {
    if (_source is null || !this.Listens)
      return;

    _unsubscribeSource?.Invoke(_source, this.OnSourceEvent);
    if (_subscribeSource is not null && _source is Control control)
      control.SilentlyChanged -= this.OnSourceEvent;
  }

  /// <summary>Follows the objects on the path from <paramref name="first"/> on.</summary>
  private void Attach(int first) {
    for (var i = first; i < _links.Length; ++i) {
      object? owner = i == 0 ? _source : _links[i - 1].Owner is null ? null : _owners[i - 1](_source!);
      _links[i].Follow(owner, this.Listens);
    }

    _isComplete = _links[^1].Owner is not null;
  }

  private void OnChanged(int index) {
    if (_target.InvokeRequired) {
      _target.BeginInvoke(() => this.OnChanged(index));
      return;
    }

    if (_isDisposed)
      return;

    this.Attach(index + 1);
    this.Push();
  }

  private void Push() {
    if (_isSyncing)
      return;

    _isSyncing = true;
    try {
      _set(_target, _isComplete ? _get(_source!) : _fallback.IsSet ? _fallback.Value : default!);
      // What the control made of it, so that only an edit counts as one.
      if (_getTarget is not null)
        _last = _getTarget(_target);
      this.Error = null;
    } finally {
      _isSyncing = false;
    }
  }

  /// <summary>Writes an edit to the source now, whatever the update mode says.</summary>
  public void UpdateSource() {
    if (_isSyncing || _isDisposed || _getTarget is null || this.Mode is BindingMode.OneWay or BindingMode.OneTime || EqualityComparer<TValue>.Default.Equals(_getTarget(_target), _last!))
      return;

    this.Write();
    if (this.Error is null && _isComplete && this.Mode == BindingMode.TwoWay && !(_update == DataSourceUpdateMode.OnPropertyChanged && typeof(TValue) == typeof(string)))
      this.Push();
  }

  private void Write() {
    if (!_isComplete)
      return;

    var value = _getTarget!(_target);
    _isSyncing = true;
    try {
      _setSource!(_source!, value);
      _last = value;
      this.Error = null;
    } catch (Exception e) when (e is not (OutOfMemoryException or InsufficientExecutionStackException)) {
      this.Error = e;
    } finally {
      _isSyncing = false;
    }
  }

  /// <summary>Ends the binding; the control keeps its value.</summary>
  public void Dispose() {
    if (_isDisposed)
      return;

    _isDisposed = true;
    _target.Disposed -= this.OnTargetDisposed;
    _target.Validated -= this.OnTargetChanged;
    _target.SilentlyChanged -= this.OnTargetChanged;
    _context?.DataContextChanged -= this.OnDataContextChanged;
    if (_update == DataSourceUpdateMode.OnPropertyChanged && this.Mode is BindingMode.TwoWay or BindingMode.OneWayToSource)
      _unsubscribeTarget?.Invoke(_target, this.OnTargetChanged);
    this.IgnoreSource();
    foreach (var link in _links)
      link.Follow(null, false);
    _source = null;
  }

  /// <summary>One name of the path and the object that has the member.</summary>
  private sealed class Link(PathBinding<TControl, TSource, TValue> binding, int index, string name) {
    internal object? Owner { get; private set; }

    internal void Follow(object? owner, bool listens) {
      if (ReferenceEquals(owner, this.Owner))
        return;
      if (this.Owner is INotifyPropertyChanged old)
        old.PropertyChanged -= this.OnPropertyChanged;
      this.Owner = owner;
      if (listens && owner is INotifyPropertyChanged now)
        now.PropertyChanged += this.OnPropertyChanged;
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e) {
      if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == name)
        binding.OnChanged(index);
    }
  }
}

public static partial class BindingExtensions {
  /// <summary>
  /// Binds a property of a control along a path from its data context, which may come later and change:
  /// <c>box.BindPath&lt;TextBox, Shop, string&gt;("Customer.Name", [s =&gt; s.Customer], s =&gt; s.Customer.Name, (c, v) =&gt; c.Text = v)</c>.
  /// </summary>
  /// <param name="target">The control.</param>
  /// <param name="path">The names of the members on the path; they filter change notifications. <c>.</c> for the source itself.</param>
  /// <param name="owners">The objects on the path after the source, one for each name before the last. Each is read only where the one before it is there.</param>
  /// <param name="get">Reads the value, where all of them are there.</param>
  /// <param name="set">Sets it on the control.</param>
  /// <param name="mode">The direction.</param>
  /// <param name="setSource">Writes an edit; the modes that write back need it.</param>
  /// <param name="getTarget">Reads the control's value; the modes that write back need it.</param>
  /// <param name="subscribe">Hears of an edit, for <see cref="DataSourceUpdateMode.OnPropertyChanged"/>.</param>
  /// <param name="unsubscribe">The reverse.</param>
  /// <param name="update">When an edit is written: with each change, when the control is validated, or by <see cref="PathBinding{TControl, TSource, TValue}.UpdateSource"/> only.</param>
  /// <param name="fallback">The value while the path leads nowhere; the type's default without one.</param>
  /// <param name="source">The source instead of the data context.</param>
  /// <param name="context">The control whose data context is the source, instead of the target.</param>
  /// <param name="subscribeSource">Hears of changes of a source that reports them by an event, such as another control.</param>
  /// <param name="unsubscribeSource">The reverse.</param>
  public static PathBinding<TControl, TSource, TValue> BindPath<TControl, TSource, TValue>(
      this TControl target,
      string path,
      Func<TSource, object?>[] owners,
      Func<TSource, TValue> get,
      Action<TControl, TValue> set,
      BindingMode mode = BindingMode.OneWay,
      Action<TSource, TValue>? setSource = null,
      Func<TControl, TValue>? getTarget = null,
      Action<TControl, EventHandler>? subscribe = null,
      Action<TControl, EventHandler>? unsubscribe = null,
      DataSourceUpdateMode update = DataSourceUpdateMode.OnPropertyChanged,
      BindingFallback<TValue> fallback = default,
      TSource? source = null,
      Control? context = null,
      Action<TSource, EventHandler>? subscribeSource = null,
      Action<TSource, EventHandler>? unsubscribeSource = null)
      where TControl : Control
      where TSource : class
      => new(target, path, owners, get, set, mode, setSource, getTarget, subscribe, unsubscribe, update, fallback, source, context, subscribeSource, unsubscribeSource);
}
