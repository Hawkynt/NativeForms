namespace Hawkynt.NativeForms;

/// <summary>
/// The handlers of an object's rarely used events, keyed by a static per-event object — the shape of
/// Windows Forms' <c>EventHandlerList</c>. The owner holds one reference to it, allocated on the first
/// subscription, so an event nobody subscribes to costs no field and no memory at all; a subscribed
/// event costs one key/handler slot. Lookups are linear: an object rarely carries more than a few
/// subscribed events, and a scan of a handful of references beats any hashed structure on that size.
/// </summary>
internal sealed class SparseEventList {
  private object[] _keys = new object[2];
  private Delegate[] _handlers = new Delegate[2];
  private int _count;

  /// <summary>The handler chain for <paramref name="key"/>, or <see langword="null"/> when nobody subscribed.</summary>
  public Delegate? this[object key] {
    get {
      var index = this.IndexOf(key);
      return index < 0 ? null : _handlers[index];
    }
  }

  /// <summary>Whether any handler is subscribed to <paramref name="key"/>.</summary>
  public bool Contains(object key) => this.IndexOf(key) >= 0;

  /// <summary>Appends <paramref name="handler"/> to the chain of <paramref name="key"/>.</summary>
  public void Add(object key, Delegate? handler) {
    if (handler is null)
      return;

    var index = this.IndexOf(key);
    if (index >= 0) {
      _handlers[index] = Delegate.Combine(_handlers[index], handler)!;
      return;
    }

    if (_count == _keys.Length) {
      Array.Resize(ref _keys, _count * 2);
      Array.Resize(ref _handlers, _count * 2);
    }

    _keys[_count] = key;
    _handlers[_count] = handler;
    ++_count;
  }

  /// <summary>Removes the last occurrence of <paramref name="handler"/> from the chain of <paramref name="key"/>; the slot goes once the chain is empty.</summary>
  public void Remove(object key, Delegate? handler) {
    if (handler is null)
      return;

    var index = this.IndexOf(key);
    if (index < 0)
      return;

    if (Delegate.Remove(_handlers[index], handler) is { } rest) {
      _handlers[index] = rest;
      return;
    }

    --_count;
    _keys[index] = _keys[_count];
    _handlers[index] = _handlers[_count];
    _keys[_count] = null!;
    _handlers[_count] = null!;
  }

  private int IndexOf(object key) {
    for (var i = 0; i < _count; ++i)
      if (ReferenceEquals(_keys[i], key))
        return i;

    return -1;
  }
}
