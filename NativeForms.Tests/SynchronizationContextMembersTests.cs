using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// WinForms' <c>WindowsFormsSynchronizationContext</c> members on <see cref="NativeFormsSynchronizationContext"/>
/// (#769): a public constructor, <c>AutoInstall</c>, <c>Uninstall</c> and <c>Dispose</c>.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class SynchronizationContextMembersTests {
  [TearDown]
  public void Reset() => NativeFormsSynchronizationContext.AutoInstall = true;

  [Test]
  public void AutoInstall_is_on_until_turned_off() => Assert.That(NativeFormsSynchronizationContext.AutoInstall, Is.True);

  [Test]
  public void Run_installs_the_context_while_AutoInstall_is_on() {
    var backend = new HeadlessBackend();
    SynchronizationContext? during = null;
    backend.RunAction = () => during = SynchronizationContext.Current;
    Application.Run(new Form(), backend);

    Assert.That(during, Is.TypeOf<NativeFormsSynchronizationContext>());
  }

  [Test]
  public void Run_leaves_the_threads_context_alone_while_AutoInstall_is_off() {
    var backend = new HeadlessBackend();
    var own = new SynchronizationContext();
    var before = SynchronizationContext.Current;
    SynchronizationContext.SetSynchronizationContext(own);
    try {
      NativeFormsSynchronizationContext.AutoInstall = false;
      SynchronizationContext? during = null;
      backend.RunAction = () => during = SynchronizationContext.Current;
      Application.Run(new Form(), backend);

      Assert.That(during, Is.SameAs(own));
    } finally {
      SynchronizationContext.SetSynchronizationContext(before);
    }
  }

  [Test]
  public void Uninstall_restores_the_previous_context_and_turns_AutoInstall_off() {
    var backend = new HeadlessBackend();
    var own = new SynchronizationContext();
    var before = SynchronizationContext.Current;
    SynchronizationContext.SetSynchronizationContext(own);
    try {
      SynchronizationContext? after = null;
      backend.RunAction = () => {
        NativeFormsSynchronizationContext.Uninstall();
        after = SynchronizationContext.Current;
      };
      Application.Run(new Form(), backend);

      Assert.Multiple(() => {
        Assert.That(after, Is.SameAs(own));
        Assert.That(NativeFormsSynchronizationContext.AutoInstall, Is.False);
      });
    } finally {
      SynchronizationContext.SetSynchronizationContext(before);
    }
  }

  [Test]
  public void A_context_made_on_the_loop_posts_onto_it() {
    var backend = new HeadlessBackend();
    var ran = false;
    backend.RunAction = () => {
      using var context = new NativeFormsSynchronizationContext();
      context.Post(_ => ran = true, null);
    };
    Application.Run(new Form(), backend);

    Assert.Multiple(() => {
      Assert.That(ran, Is.True);
      Assert.That(backend.PostedActions, Is.Not.Empty, "through the loop's queue");
    });
  }

  [Test]
  public void Send_on_the_loop_thread_runs_inline() {
    var backend = new HeadlessBackend();
    var ran = false;
    backend.RunAction = () => new NativeFormsSynchronizationContext().Send(_ => ran = true, null);
    Application.Run(new Form(), backend);

    Assert.That(ran, Is.True);
  }
}
