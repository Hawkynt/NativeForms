using System.Runtime.CompilerServices;

namespace Hawkynt.NativeForms.ComponentModel;

/// <summary>
/// Tells commands without a change report of their own when to ask again whether they can run: each time the application has
/// handled what was waiting and is idle, as WPF's <c>CommandManager.RequerySuggested</c> does after input.
/// </summary>
/// <remarks>
/// The event keeps nobody alive: a listener lives as long as the object its handler belongs to. A view model's command hands its
/// buttons on to it with
/// <c>public event EventHandler CanExecuteChanged { add =&gt; CommandRequery.Suggested += value; remove =&gt; CommandRequery.Suggested -= value; }</c>.
/// </remarks>
public static class CommandRequery {
  private static readonly List<WeakReference<EventHandler>> _listeners = [];

  /// <summary>Ties each handler to the life of its object.</summary>
  private static readonly ConditionalWeakTable<object, List<EventHandler>> _alive = new();
  private static readonly List<EventHandler> _asking = [];
  private static bool _isAsking;

  /// <summary>Whether the listeners are being asked now, rather than told of a change.</summary>
  internal static bool IsAsking => _isAsking;

  /// <summary>Raised on the UI thread when a command may be able to run that could not before, or the other way round.</summary>
  public static event EventHandler? Suggested {
    add {
      if (value is null)
        return;

      bool isFirst;
      lock (_listeners) {
        isFirst = _listeners.Count == 0;
        _listeners.Add(new(value));
        _alive.GetOrCreateValue(value.Target ?? _listeners).Add(value);
      }

      if (isFirst)
        Application.Idle += OnIdle;
    }
    remove {
      if (value is null)
        return;

      lock (_listeners) {
        for (var i = _listeners.Count - 1; i >= 0; --i)
          if (_listeners[i].TryGetTarget(out var known) && known == value) {
            _listeners.RemoveAt(i);
            break;
          }

        if (_alive.TryGetValue(value.Target ?? _listeners, out var kept))
          kept.Remove(value);
      }

      StopWithoutListeners();
    }
  }

  /// <summary>Asks soon, for a change no input came before, such as work that ended on another thread. Any thread may call it.</summary>
  public static void Suggest() {
    if (Application.Current is { } backend)
      backend.Post(Ask);
    else
      Ask();
  }

  private static void Ask() {
    // A handler that suggests it again is part of this round.
    if (_isAsking)
      return;

    _isAsking = true;
    try {
      lock (_listeners)
        for (var i = _listeners.Count - 1; i >= 0; --i)
          if (_listeners[i].TryGetTarget(out var listener))
            _asking.Add(listener);
          else
            _listeners.RemoveAt(i);

      for (var i = _asking.Count - 1; i >= 0; --i)
        _asking[i](null, EventArgs.Empty);
    } finally {
      _asking.Clear();
      _isAsking = false;
    }

    StopWithoutListeners();
  }

  private static void OnIdle(object? sender, EventArgs e) => Ask();

  private static void StopWithoutListeners() {
    lock (_listeners)
      if (_listeners.Count > 0)
        return;

    Application.Idle -= OnIdle;
  }
}
