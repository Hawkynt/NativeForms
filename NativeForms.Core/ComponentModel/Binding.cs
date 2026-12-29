using System.Collections;
using System.ComponentModel;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A Windows Forms simple binding: one property of a control shows a member of a data source and, as the
/// <see cref="DataSourceUpdateMode"/> says, writes edits back. Added to <see cref="Control.DataBindings"/> or a strip
/// item's <see cref="ToolStripItem.DataBindings"/>.
/// </summary>
/// <remarks>
/// <para>
/// The data source is a plain object, a list or a <see cref="BindingSource"/>; for a list the member is read
/// off its current item, which the control's <see cref="Control.BindingContext"/> keeps one per list, so every
/// control bound to the same list follows the same position. <see cref="BindingMemberInfo"/> may be a path
/// (<c>Customer.Address.City</c>): each step is followed, and re-followed when an object along it changes.
/// </para>
/// <para>
/// No reflection: a member name resolves through the item's <see cref="IBindableItem.FindBindableMember"/>
/// lookup, which the <c>[Bindable]</c> generator writes, else through the descriptors its list writes itself (a
/// <c>DataSet</c>'s tables, a <c>DataTable</c>'s columns and relations), and a control property through the control's own
/// lookup (the common properties of the toolkit's controls, plus a <c>[Bindable]</c> user control's).
/// <see cref="MemberPath"/> and <see cref="PropertyMember"/> take compiled members instead, which is what the
/// WinForms importer writes when it knows the types.
/// </para>
/// <para>
/// The value moves through <see cref="Format"/> and <see cref="Parse"/>. With <see cref="FormattingEnabled"/>
/// the binding also applies <see cref="FormatString"/>, <see cref="FormatInfo"/> and <see cref="NullValue"/>,
/// keeps a value that does not parse out of the data source, and reports every move through
/// <see cref="BindingComplete"/> instead of throwing.
/// </para>
/// </remarks>
public class Binding {
  [Flags]
  private enum States : byte {
    FormattingEnabled = 1 << 0,
    Modified = 1 << 1,
    InPushOrPull = 1 << 2,
    InSetPropValue = 1 << 3,
    InOnBindingComplete = 1 << 4,
    DataSourceNullValueSet = 1 << 5,
  }

  private States _state;
  private string _formatString;
  private IFormatProvider? _formatInfo;
  private object? _nullValue;
  private object? _dsNullValue;
  private ControlUpdateMode _controlUpdateMode;
  private readonly string[] _segments;

  private BindingContext? _context;
  private BindingManagerBase? _manager;
  private BindableMember? _property;

  /// <summary>The objects the path is read off, one per segment: <c>_owners[i]</c> carries segment <c>i</c>.</summary>
  private object?[] _owners;

  /// <summary>The member each segment resolved to on its owner.</summary>
  private BindableMember?[] _resolved;

  /// <summary>The currency of each list met along the path, so its position moves the binding.</summary>
  private BindingManagerBase?[] _lists;

  // One instance of each handler, so what an event with arguments of its own was given can be taken off again.
  private EventHandler? _pathChanged;
  private EventHandler? _fieldChanged;
  private EventHandler? _targetChanged;

  /// <summary>
  /// Binds <paramref name="propertyName"/> of the control the binding is added to to
  /// <paramref name="dataMember"/> of <paramref name="dataSource"/>.
  /// </summary>
  /// <param name="propertyName">The control property, such as <c>Text</c> (matched ignoring case).</param>
  /// <param name="dataSource">A plain object, a list, an <see cref="IListSource"/> or a <see cref="BindingSource"/>.</param>
  /// <param name="dataMember">The member of the data source (of its current item, for a list), a dotted path, or empty for the item itself.</param>
  /// <param name="formattingEnabled">Whether <see cref="FormatString"/>, <see cref="NullValue"/> and <see cref="BindingComplete"/> apply.</param>
  /// <param name="dataSourceUpdateMode">When edits are written back.</param>
  /// <param name="nullValue">What the control shows for a null data source value.</param>
  /// <param name="formatString">The format the value is shown in, such as <c>C2</c>.</param>
  /// <param name="formatInfo">The culture or provider formatting and parsing use.</param>
  public Binding(
      string propertyName,
      object? dataSource,
      string? dataMember,
      bool formattingEnabled = false,
      DataSourceUpdateMode dataSourceUpdateMode = DataSourceUpdateMode.OnValidation,
      object? nullValue = null,
      string formatString = "",
      IFormatProvider? formatInfo = null) {
    this.PropertyName = propertyName ?? string.Empty;
    this.DataSource = dataSource;
    this.BindingMemberInfo = new(dataMember);
    _segments = string.IsNullOrEmpty(dataMember) ? [] : dataMember.Split('.');
    _owners = new object?[_segments.Length];
    _resolved = new BindableMember?[_segments.Length];
    _lists = new BindingManagerBase?[_segments.Length];
    if (formattingEnabled)
      _state |= States.FormattingEnabled;

    this.DataSourceUpdateMode = dataSourceUpdateMode;
    _nullValue = nullValue;
    _formatString = formatString ?? string.Empty;
    _formatInfo = formatInfo;
  }

  // --- What is bound ------------------------------------------------------------------------------

  /// <summary>The control property bound.</summary>
  public string PropertyName { get; }

  /// <summary>The data source: an object, a list or a <see cref="BindingSource"/>.</summary>
  public object? DataSource { get; }

  /// <summary>The data member, split into its path and its field.</summary>
  public BindingMemberInfo BindingMemberInfo { get; }

  /// <summary>
  /// The compiled members of <see cref="BindingMemberInfo"/>, one per dotted segment, used instead of looking
  /// the names up at run time. The importer writes them when it knows the types; without them each name
  /// resolves through the object's <c>[Bindable]</c> lookup.
  /// </summary>
  /// <exception cref="ArgumentException">The number of members is not the number of segments.</exception>
  public IReadOnlyList<BindableMember>? MemberPath {
    get;
    init {
      if (value is not null && value.Count != _segments.Length)
        throw new ArgumentException($"'{this.BindingMemberInfo.BindingMember}' has {_segments.Length} member(s), but {value.Count} were given.", nameof(value));

      field = value;
    }
  }

  /// <summary>The compiled control property, used instead of looking <see cref="PropertyName"/> up on the control.</summary>
  public BindableMember? PropertyMember { get; init; }

  /// <summary>The control or strip item the binding belongs to, once it was added to its <see cref="IBindableComponent.DataBindings"/>.</summary>
  public IBindableComponent? BindableComponent { get; private set; }

  /// <summary>The control the binding belongs to; <see langword="null"/> while it belongs to none, or to a strip item.</summary>
  public Control? Control => this.BindableComponent as Control;

  /// <summary>The currency the binding follows: its data source's, from the component's <see cref="IBindableComponent.BindingContext"/>.</summary>
  public BindingManagerBase? BindingManagerBase => _manager;

  /// <summary>Whether the binding is live: added to a component, and its currency is not suspended.</summary>
  public bool IsBinding => this.BindableComponent is not null && _manager is { IsBindingSuspended: false } && _property is not null;

  // --- How it is bound ----------------------------------------------------------------------------

  /// <summary>Whether formatting applies (<see cref="FormatString"/>, <see cref="FormatInfo"/>, <see cref="NullValue"/>) and moves report through <see cref="BindingComplete"/>.</summary>
  public bool FormattingEnabled {
    get => (_state & States.FormattingEnabled) != 0;
    set {
      if (value == this.FormattingEnabled)
        return;

      _state ^= States.FormattingEnabled;
      this.Refresh();
    }
  }

  /// <summary>The culture or provider formatting and parsing use; the current culture when <see langword="null"/>.</summary>
  public IFormatProvider? FormatInfo {
    get => _formatInfo;
    set {
      if (ReferenceEquals(_formatInfo, value))
        return;

      _formatInfo = value;
      this.Refresh();
    }
  }

  /// <summary>The format string a formattable value is shown with, such as <c>C2</c> or <c>d</c>.</summary>
  public string FormatString {
    get => _formatString;
    set {
      value ??= string.Empty;
      if (value == _formatString)
        return;

      _formatString = value;
      this.Refresh();
    }
  }

  /// <summary>What the control shows when the data source value is null (and, read back, what writes null).</summary>
  public object? NullValue {
    get => _nullValue;
    set {
      if (Equals(_nullValue, value))
        return;

      _nullValue = value;
      this.Refresh();
    }
  }

  /// <summary>What is written to the data source for <see cref="NullValue"/>: <see langword="null"/> for a reference-type member, <see cref="DBNull"/> otherwise, unless set.</summary>
  public object? DataSourceNullValue {
    get => (_state & States.DataSourceNullValueSet) != 0 ? _dsNullValue : BindingFormatter.DefaultDataSourceNullValue(this.FieldType);
    set {
      _dsNullValue = value;
      _state |= States.DataSourceNullValueSet;
      this.Refresh();
    }
  }

  /// <summary>When the data source's value is shown in the control.</summary>
  public ControlUpdateMode ControlUpdateMode {
    get => _controlUpdateMode;
    set {
      if (_controlUpdateMode == value)
        return;

      _controlUpdateMode = value;
      if (this.IsBinding && value == ControlUpdateMode.OnPropertyChanged)
        this.PushData();
    }
  }

  /// <summary>When the control's value is written back to the data source.</summary>
  public DataSourceUpdateMode DataSourceUpdateMode { get; set; }

  // --- Events -------------------------------------------------------------------------------------

  /// <summary>Raised as a data source value is about to be shown: a handler sets <see cref="ConvertEventArgs.Value"/> to what the control shows.</summary>
  public event EventHandler<ConvertEventArgs>? Format;

  /// <summary>Raised as a control value is about to be written: a handler sets <see cref="ConvertEventArgs.Value"/> to what the data source gets.</summary>
  public event EventHandler<ConvertEventArgs>? Parse;

  /// <summary>Raised after each move of the value while <see cref="FormattingEnabled"/> is set, with how it ended.</summary>
  public event EventHandler<BindingCompleteEventArgs>? BindingComplete;

  // --- Moving the value ---------------------------------------------------------------------------

  /// <summary>Shows the data source's current value in the control, whatever <see cref="ControlUpdateMode"/> says.</summary>
  public void ReadValue() => this.PushData(force: true);

  /// <summary>Writes the control's value to the data source, whatever <see cref="DataSourceUpdateMode"/> says.</summary>
  public void WriteValue() => this.PullData(reformat: true, force: true);

  /// <summary>Raises <see cref="Format"/>.</summary>
  protected virtual void OnFormat(ConvertEventArgs e) {
    this.Format?.Invoke(this, e);
    if (!this.FormattingEnabled && e.Value is not (null or DBNull) && e.DesiredType is { } type && !type.IsInstanceOfType(e.Value) && e.Value is IConvertible)
      e.Value = Convert.ChangeType(e.Value, Nullable.GetUnderlyingType(type) ?? type, System.Globalization.CultureInfo.CurrentCulture);
  }

  /// <summary>Raises <see cref="Parse"/>.</summary>
  protected virtual void OnParse(ConvertEventArgs e) {
    this.Parse?.Invoke(this, e);
    if (!this.FormattingEnabled && e.Value is not (null or DBNull) && e.DesiredType is { } type && type != typeof(object) && !type.IsInstanceOfType(e.Value) && e.Value is IConvertible)
      e.Value = Convert.ChangeType(e.Value, Nullable.GetUnderlyingType(type) ?? type, System.Globalization.CultureInfo.CurrentCulture);
  }

  /// <summary>Raises <see cref="BindingComplete"/>, then the currency's own <see cref="NativeForms.BindingManagerBase.BindingComplete"/>.</summary>
  /// <remarks>A handler that throws cancels the operation rather than breaking the currency, as in Windows Forms.</remarks>
  protected virtual void OnBindingComplete(BindingCompleteEventArgs e) {
    if ((_state & States.InOnBindingComplete) != 0)
      return;

    _state |= States.InOnBindingComplete;
    try {
      this.BindingComplete?.Invoke(this, e);
      _manager?.OnBindingComplete(e);
    } catch (Exception) {
      e.Cancel = true;
    } finally {
      _state &= ~States.InOnBindingComplete;
    }
  }

  /// <summary>
  /// Writes the control's value to the data source when it changed since it was shown (or always, with
  /// <paramref name="force"/>). Returns whether the operation was cancelled, which keeps a validating control
  /// focused.
  /// </summary>
  internal bool PullData(bool reformat = true, bool force = false) {
    if (_controlUpdateMode == ControlUpdateMode.Never)
      reformat = false;
    if (!this.IsBinding)
      return false;
    if (!force && (_property!.SupportsChangeEvents && (_state & States.Modified) == 0 || this.DataSourceUpdateMode == DataSourceUpdateMode.Never))
      return false;
    if ((_state & States.InPushOrPull) != 0)
      return false;

    _state |= States.InPushOrPull;
    var parseFailed = false;
    object? parsed = null;
    Exception? error = null;
    var value = _property!.GetValue(this.BindableComponent!);
    try {
      parsed = this.ParseObject(value);
    } catch (Exception ex) {
      error = ex;
    }

    try {
      if (error is not null || !this.FormattingEnabled && parsed is null) {
        parseFailed = true;
        parsed = this.GetSourceValue();
      }

      if (reformat && !(this.FormattingEnabled && parseFailed)) {
        var formatted = this.FormatObject(parsed);
        if (force || !this.FormattingEnabled || !Equals(formatted, value))
          this.SetPropValue(formatted);
      }

      if (!parseFailed)
        this.SetSourceValue(parsed);
    } catch (Exception ex) when (this.FormattingEnabled) {
      error = ex;
    } finally {
      _state &= ~States.InPushOrPull;
    }

    if (!this.FormattingEnabled) {
      // Without formatting a value that does not parse is put back and forgotten, as in Windows Forms.
      _state &= ~States.Modified;
      return false;
    }

    var args = this.CompleteArgs(BindingCompleteContext.DataSourceUpdate, error);
    this.OnBindingComplete(args);
    if (args.BindingCompleteState == BindingCompleteState.Success && !args.Cancel)
      _state &= ~States.Modified;

    return args.Cancel;
  }

  /// <summary>Shows the data source's value in the control. Returns whether the operation was cancelled.</summary>
  internal bool PushData(bool force = false) {
    if (!force && _controlUpdateMode == ControlUpdateMode.Never)
      return false;
    if ((_state & States.InPushOrPull) != 0 || this.BindableComponent is null || _property is null)
      return false;

    _state |= States.InPushOrPull;
    Exception? error = null;
    try {
      this.SetPropValue(this.IsBinding ? this.FormatObject(this.GetSourceValue()) : null);
      _state &= ~States.Modified;
    } catch (Exception ex) when (this.FormattingEnabled) {
      error = ex;
    } finally {
      _state &= ~States.InPushOrPull;
    }

    if (!this.FormattingEnabled)
      return false;

    var args = this.CompleteArgs(BindingCompleteContext.ControlUpdate, error);
    this.OnBindingComplete(args);
    return args.Cancel;
  }

  private BindingCompleteEventArgs CompleteArgs(BindingCompleteContext context, Exception? error) {
    if (error is not null)
      return new(this, BindingCompleteState.Exception, context, error.Message, error, cancel: true);

    var text = this.DataErrorText();
    return new(this, string.IsNullOrEmpty(text) ? BindingCompleteState.Success : BindingCompleteState.DataError, context, text);
  }

  /// <summary>The error the data source reports for the bound member: <see cref="IDataErrorInfo"/>, or the toolkit's own <see cref="ObservableObject"/> validation.</summary>
  internal string? DataErrorText() {
    var owner = this.FieldOwner;
    var field = this.BindingMemberInfo.BindingField;
    return owner switch {
      IDataErrorInfo info when field.Length > 0 => info[field],
      ObservableObject observable when field.Length > 0 => observable.GetError(field),
      _ => null,
    };
  }

  private object? ParseObject(object? value) {
    var type = this.FieldType;
    var e = new ConvertEventArgs(value, type);
    this.OnParse(e);
    if (this.FormattingEnabled)
      return !Equals(value, e.Value)
        ? e.Value
        : BindingFormatter.ParseObject(value, type, _formatInfo, _nullValue, this.DataSourceNullValue);

    if (e.Value is DBNull || e.Value is not null && type.IsInstanceOfType(e.Value) || type == typeof(object))
      return e.Value;

    return e.Value is IConvertible ? BindingFormatter.ParseObject(e.Value, type, _formatInfo, null, this.DataSourceNullValue) : null;
  }

  private object? FormatObject(object? value) {
    var type = _property!.MemberType;
    var e = new ConvertEventArgs(value, type);
    this.OnFormat(e);
    if (this.FormattingEnabled)
      return !Equals(e.Value, value)
        ? e.Value
        : BindingFormatter.FormatObject(value, type, _formatString, _formatInfo, _nullValue, this.DataSourceNullValue);

    if (type == typeof(object))
      return value;
    if (e.Value is not null && type.IsInstanceOfType(e.Value))
      return e.Value;

    return BindingFormatter.FormatObject(e.Value, type, null, null, null, this.DataSourceNullValue);
  }

  private void SetPropValue(object? value) {
    var control = this.BindableComponent!;
    _state |= States.InSetPropValue;
    try {
      if (value is null || BindingFormatter.IsNullData(value, this.DataSourceNullValue))
        value = _property!.MemberType == typeof(object) ? this.DataSourceNullValue : null;

      // A value the control already shows is not written again: a text box keeps its caret.
      if (!Equals(_property!.GetValue(control), value))
        _property.SetValue(control, value);
    } finally {
      _state &= ~States.InSetPropValue;
    }
  }

  // --- The data source side -----------------------------------------------------------------------

  /// <summary>The object the field is read off: the end of the path, or the current item itself.</summary>
  private object? FieldOwner => _segments.Length == 0 ? null : _owners[^1];

  private BindableMember? Field => _segments.Length == 0 ? null : _resolved[^1];

  /// <summary>The type a control value is parsed into.</summary>
  private Type FieldType => this.Field?.MemberType ?? typeof(object);

  private object? GetSourceValue() {
    if (_segments.Length == 0)
      return _manager?.Current;

    return this.FieldOwner is { } owner && this.Field is { } field ? field.GetValue(owner) : null;
  }

  private void SetSourceValue(object? value) {
    if (this.FieldOwner is not { } owner || this.Field is not { IsReadOnly: false } field)
      return;

    field.SetValue(owner, value);
  }

  /// <summary>
  /// Follows the path from the currency's current item, subscribing to each object along it: its
  /// <see cref="INotifyPropertyChanged"/> and the member's own change event, and the currency of any list
  /// on the way. <paramref name="strict"/> throws for a member that does not exist, as adding the binding does.
  /// </summary>
  /// <remarks>
  /// A name the item does not resolve itself comes from the descriptors its list writes (a <c>DataSet</c>'s tables, a
  /// table's columns and relations). A table or relation leads to the currency of its path in the context, which
  /// <c>context[set, "Menu"]</c> returns too, rather than to a view of its own for every binding.
  /// </remarks>
  private void Walk(bool strict) {
    this.Unwalk();
    var current = _manager?.Current;
    var items = (_manager as CurrencyManager)?.List;
    var described = false; // whether the step before was a list its owner's descriptors name
    var fromSource = true; // whether every step before was one, so the context knows the path
    for (var i = 0; i < _segments.Length; ++i) {
      if (i > 0) {
        items = null;
        var manager = _context is not { } context ? null
          : described ? context[this.DataSource!, this.PathTo(i)]
          : ListOf(current) is not { } list ? null
          : i == 1 && this.DataSource is IListSource { ContainsListCollection: true } ? context.TableOf(this.DataSource, _segments[0], list)
          : context[list];
        if (manager is not null) {
          _lists[i] = manager;
          manager.CurrentItemChanged += this.OnPathCurrencyChanged;
          current = manager.Current;
          items = (manager as CurrencyManager)?.List;
        }
      }

      var owner = current;
      var member = this.MemberPath?[i] ?? (current is null ? null : BindableMembers.FindBindable(current, _segments[i]));
      described = false;
      if (member is null && BindableMembers.FindDescribed(items, ref current, _segments[i]) is { } descriptor) {
        member = descriptor;
        described = fromSource && descriptor.IsList && i < _segments.Length - 1;
      }

      fromSource = described;
      _owners[i] = current;
      if (member is null && strict && (current is not null || items is ITypedList))
        throw new ArgumentException($"Cannot bind to the property or column {_segments[i]} on the data source: {(owner ?? items!).GetType().Name} has no such member that can be found without reflection. Mark the class [Bindable] (and partial), or bind with compiled members (MemberPath).", "dataMember");

      if (current is null) {
        _resolved[i] = member;
        continue;
      }

      _resolved[i] = member;
      if (current is INotifyPropertyChanged notifying)
        notifying.PropertyChanged += this.OnOwnerPropertyChanged;
      if (member is not null && i < _segments.Length - 1)
        member.AddValueChanged(current, _pathChanged ??= this.OnPathValueChanged);
      else
        member?.AddValueChanged(current, _fieldChanged ??= this.OnFieldValueChanged);

      current = member is null || described ? null : member.GetValue(current);
    }
  }

  /// <summary>The first <paramref name="count"/> segments of the path.</summary>
  private string PathTo(int count) => count == 1 ? _segments[0] : string.Join('.', _segments, 0, count);

  private void Unwalk() {
    for (var i = 0; i < _segments.Length; ++i) {
      if (_lists[i] is { } list) {
        list.CurrentItemChanged -= this.OnPathCurrencyChanged;
        _lists[i] = null;
      }

      if (_owners[i] is not { } owner) {
        _resolved[i] = null;
        continue;
      }

      if (owner is INotifyPropertyChanged notifying)
        notifying.PropertyChanged -= this.OnOwnerPropertyChanged;
      if (_resolved[i] is { } member) {
        if (_pathChanged is not null)
          member.RemoveValueChanged(owner, _pathChanged);
        if (_fieldChanged is not null)
          member.RemoveValueChanged(owner, _fieldChanged);
      }

      _owners[i] = null;
      _resolved[i] = null;
    }
  }

  /// <summary>A list met along a path: one itself, or a list source such as a <c>DataTable</c>.</summary>
  private static object? ListOf(object? value) => value is not string and (IList or IListSource { ContainsListCollection: false }) ? value : null;

  private void OnOwnerPropertyChanged(object? sender, PropertyChangedEventArgs e) {
    for (var i = 0; i < _segments.Length; ++i) {
      if (!ReferenceEquals(_owners[i], sender) || !string.IsNullOrEmpty(e.PropertyName) && !string.Equals(e.PropertyName, _segments[i], StringComparison.OrdinalIgnoreCase))
        continue;

      if (i < _segments.Length - 1)
        this.OnPathValueChanged(sender, e);
      else
        this.OnFieldValueChanged(sender, e);
      return;
    }
  }

  /// <summary>An object along the path was replaced: follow the path again.</summary>
  private void OnPathValueChanged(object? sender, EventArgs e) {
    if ((_state & States.InPushOrPull) != 0)
      return;

    this.Walk(strict: false);
    this.OnSourceChanged();
  }

  private void OnPathCurrencyChanged(object? sender, EventArgs e) => this.OnPathValueChanged(sender, e);

  /// <summary>The bound value changed in the data source.</summary>
  private void OnFieldValueChanged(object? sender, EventArgs e) {
    if ((_state & States.InPushOrPull) == 0)
      this.OnSourceChanged();
  }

  /// <summary>The currency moved or its current item changed.</summary>
  private void OnCurrencyChanged(object? sender, EventArgs e) {
    if ((_state & States.InPushOrPull) != 0)
      return;

    this.Walk(strict: false);
    this.OnSourceChanged();
  }

  private void OnSourceChanged() {
    if (!this.IsBinding || _controlUpdateMode == ControlUpdateMode.Never)
      return;

    try {
      this.PushData();
    } catch (Exception ex) when (_manager?.HasDataErrorHandlers == true) {
      _manager.OnDataError(ex);
    }
  }

  // --- The control side ---------------------------------------------------------------------------

  private void OnTargetChanged(object? sender, EventArgs e) {
    if ((_state & States.InSetPropValue) != 0 || !this.IsBinding)
      return;

    _state |= States.Modified;
    if (this.DataSourceUpdateMode != DataSourceUpdateMode.OnPropertyChanged)
      return;

    this.PullData(reformat: false);
    _state |= States.Modified; // still validated, and so reformatted, when the control is left
  }

  /// <summary>The bound property changed without its change event.</summary>
  internal void OnSilentChange() => this.OnTargetChanged(this.BindableComponent, EventArgs.Empty);

  private void OnTargetValidating(object? sender, CancelEventArgs e) {
    try {
      if (this.PullData())
        e.Cancel = true;
    } catch (Exception) {
      e.Cancel = true;
    }
  }

  // --- Life cycle ---------------------------------------------------------------------------------

  /// <summary>Attaches the binding to <paramref name="component"/> and shows the data source's value.</summary>
  /// <exception cref="ArgumentException">The component or the data source has no such property.</exception>
  internal void Attach(IBindableComponent component) {
    var property = this.PropertyMember ?? ControlBindingMembers.Find(component, this.PropertyName)
      ?? throw new ArgumentException($"Cannot bind to the property '{this.PropertyName}' on the target control: {component.GetType().Name} has no such property that can be found without reflection. Bind with a compiled PropertyMember, or mark the control class [Bindable] (and partial).", "propertyName");
    if (this.DataSource is null)
      throw new ArgumentNullException("dataSource", "A binding needs a data source.");

    this.BindableComponent = component;
    _property = property;
    try {
      this.Connect(strict: true);
    } catch {
      this.Detach();
      throw;
    }
  }

  /// <summary>Detaches the binding from its control and its data source.</summary>
  internal void Detach() {
    this.Disconnect();
    this.BindableComponent = null;
    _property = null;
  }

  /// <summary>Binds again when the control's <see cref="Control.BindingContext"/> is another one now.</summary>
  internal void UpdateContext() {
    if (this.BindableComponent is not { } control || ReferenceEquals(control.BindingContext, _context))
      return;

    // A binding source is its own currency in every context: nothing to bind again, and a pending edit stays.
    var context = control.BindingContext!;
    if (ReferenceEquals(context[this.DataSource!], _manager)) {
      _context = context;
      return;
    }

    this.Disconnect();
    this.Connect(strict: false);
  }

  /// <summary>
  /// Binds again through <paramref name="context"/> rather than the component's own (<see cref="BindingContext.UpdateBinding"/>),
  /// or only leaves the currency for <see langword="null"/>; a binding that belongs to no component has nothing to bind.
  /// </summary>
  internal void UpdateContext(BindingContext? context) {
    if (this.BindableComponent is null)
      return;

    this.Disconnect();
    if (context is not null)
      this.Connect(strict: false, context);
  }

  private void Connect(bool strict, BindingContext? context = null) {
    var component = this.BindableComponent!;
    _context = context ?? component.BindingContext!;
    _manager = _context[this.DataSource!];
    _manager.Bindings.Add(this);
    _manager.CurrentItemChanged += this.OnCurrencyChanged;
    _property!.AddValueChanged(component, _targetChanged ??= this.OnTargetChanged);
    // A strip item is never validated: as in Windows Forms, OnValidation writes back only through WriteValue.
    if (component is Control control)
      control.Validating += this.OnTargetValidating;
    this.Walk(strict);
    if (_controlUpdateMode == ControlUpdateMode.Never)
      this.PullData(reformat: false, force: true);
    else
      this.PushData();
    _manager.Bindings.NotifyChanged();
  }

  private void Disconnect() {
    this.Unwalk();
    if (_manager is { } manager) {
      manager.CurrentItemChanged -= this.OnCurrencyChanged;
      manager.Bindings.Remove(this);
      manager.Bindings.NotifyChanged();
    }

    if (this.BindableComponent is { } component) {
      if (_targetChanged is not null)
        _property?.RemoveValueChanged(component, _targetChanged);
      if (component is Control control)
        control.Validating -= this.OnTargetValidating;
    }

    _manager = null;
    _context = null;
  }

  /// <summary>Shows the value again after a formatting setting changed.</summary>
  private void Refresh() {
    if (this.IsBinding)
      this.PushData();
  }
}
