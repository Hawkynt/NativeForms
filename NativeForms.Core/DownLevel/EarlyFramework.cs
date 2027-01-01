#if NETFRAMEWORK && !NET45_OR_GREATER
namespace Hawkynt.NativeForms {
  /// <summary>
  /// <see cref="System.EventHandler{TEventArgs}"/> without its constraint, which .NET Framework dropped
  /// only in 4.5: the toolkit's events carry plain values such as <see cref="int"/> as well.
  /// </summary>
  /// <typeparam name="TEventArgs">What the event carries.</typeparam>
  /// <param name="sender">What raised the event.</param>
  /// <param name="e">What the event carries.</param>
  public delegate void EventHandler<TEventArgs>(object? sender, TEventArgs e);

  /// <summary>The typed weak reference of .NET Framework 4.5, over the untyped one.</summary>
  internal sealed class WeakReference<T>(T target) where T : class? {
    private readonly System.WeakReference _reference = new(target);

    public bool TryGetTarget([System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out T target) {
      target = (T)this._reference.Target!;
      return target is not null;
    }

    public void SetTarget(T target) => this._reference.Target = target;
  }
}

#if !NET35_OR_GREATER
namespace System.Collections.Specialized {
  /// <summary>What happened to a collection; .NET Framework has it from 3.0.</summary>
  public enum NotifyCollectionChangedAction { Add, Remove, Replace, Move, Reset }

  /// <summary>Describes a change of a collection; .NET Framework has it from 3.0.</summary>
  public class NotifyCollectionChangedEventArgs : EventArgs {
    /// <summary>Describes a change that touched the whole collection.</summary>
    public NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction action) : this(action, null, -1, null, -1) { }

    /// <summary>Describes a change of some items.</summary>
    public NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction action, IList? newItems, int newStartingIndex, IList? oldItems, int oldStartingIndex) {
      this.Action = action;
      this.NewItems = newItems;
      this.NewStartingIndex = newStartingIndex;
      this.OldItems = oldItems;
      this.OldStartingIndex = oldStartingIndex;
    }

    /// <summary>What happened.</summary>
    public NotifyCollectionChangedAction Action { get; }

    /// <summary>The items that came in, if any.</summary>
    public IList? NewItems { get; }

    /// <summary>Where the new items start, or -1.</summary>
    public int NewStartingIndex { get; }

    /// <summary>The items that went out, if any.</summary>
    public IList? OldItems { get; }

    /// <summary>Where the old items started, or -1.</summary>
    public int OldStartingIndex { get; }
  }

  /// <summary>Handles a change of a collection.</summary>
  public delegate void NotifyCollectionChangedEventHandler(object? sender, NotifyCollectionChangedEventArgs e);

  /// <summary>A collection that reports its changes; .NET Framework has it from 3.0.</summary>
  public interface INotifyCollectionChanged {
    /// <summary>Raised after every change.</summary>
    event NotifyCollectionChangedEventHandler? CollectionChanged;
  }
}
#endif
#endif
