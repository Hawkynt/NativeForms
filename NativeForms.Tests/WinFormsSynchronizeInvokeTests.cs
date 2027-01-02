using System.ComponentModel;
using System.Threading;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>The synchronizing object of timers, watchers and processes (#1168).</summary>
[TestFixture]
internal sealed class WinFormsSynchronizeInvokeTests {
  /// <summary>Runs a form whose loop hands out what was posted until the condition holds.</summary>
  private static void Loop(Action<Form> start, Func<bool> done) {
    var queue = new System.Collections.Concurrent.ConcurrentQueue<Action>();
    var backend = new HeadlessBackend { PostQueue = queue }; // without one, Post runs the call on the thread that posts it
    var form = new Form();
    backend.RunAction = () => {
      start(form);
      SpinWait.SpinUntil(() => {
        while (queue.TryDequeue(out var posted))
          posted();
        return done();
      }, TimeSpan.FromSeconds(20));
    };
    Application.Run(form, backend);
  }

  [Test]
  public void Given_ATimerWithAFormAsSynchronizingObject_When_ItElapses_Then_TheHandlerRunsOnTheUiThread() {
    using var timer = new System.Timers.Timer(5) { AutoReset = false };
    int ui = 0, handler = 0;
    timer.Elapsed += (_, _) => handler = Environment.CurrentManagedThreadId;
    Loop(form => {
      ui = Environment.CurrentManagedThreadId;
      timer.SynchronizingObject = new SynchronizeInvoke(form);
      timer.Start();
    }, () => handler != 0);
    Assert.That(handler, Is.Not.Zero.And.EqualTo(ui));
  }

  [Test]
  public void Given_AWatcherWithAFormAsSynchronizingObject_When_AFileIsCreated_Then_TheHandlerRunsOnTheUiThread() {
    var folder = Directory.CreateDirectory(Path.Combine(TestContext.CurrentContext.WorkDirectory, "watch-" + Guid.NewGuid().ToString("N")));
    try {
      using var watcher = new FileSystemWatcher(folder.FullName);
      int ui = 0, handler = 0;
      watcher.Created += (_, e) => handler = e.Name == "a.txt" ? Environment.CurrentManagedThreadId : -1;
      Loop(form => {
        ui = Environment.CurrentManagedThreadId;
        watcher.SynchronizingObject = new SynchronizeInvoke(form);
        watcher.EnableRaisingEvents = true;
        File.WriteAllText(Path.Combine(folder.FullName, "a.txt"), "a");
      }, () => handler != 0);
      Assert.That(handler, Is.Not.Zero.And.EqualTo(ui));
    } finally {
      folder.Delete(true);
    }
  }

  [Test]
  public void Given_NoLoop_When_Invoked_Then_ItCallsAtOnceWithTheArguments() {
    ISynchronizeInvoke invoke = new SynchronizeInvoke(new Form());
    object? seen = null;
    var none = invoke.Invoke(new EventHandler((s, _) => seen = s), ["sender", EventArgs.Empty]);
    Assert.That((invoke.InvokeRequired, seen, none), Is.EqualTo((false, (object)"sender", (object?)null)));
  }

  [Test]
  public void Given_AnUnknownDelegate_When_Invoked_Then_ItSaysSo()
    => Assert.That(() => new SynchronizeInvoke(new Form()).Invoke(new Func<int>(static () => 1), null), Throws.TypeOf<NotSupportedException>());
}
