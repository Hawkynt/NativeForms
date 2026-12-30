using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <c>OnCreateControl</c> and <c>Created</c>, the once-per-control creation hook of Windows Forms.</summary>
[TestFixture]
internal sealed class OnCreateControlTests {
  private sealed class Probe : Panel {
    public List<string> Log { get; } = [];

    protected override void OnHandleCreated(EventArgs e) {
      this.Log.Add("handle");
      base.OnHandleCreated(e);
    }

    protected override void OnCreateControl() {
      this.Log.Add($"create {this.Created} {this.Controls.All(c => c.IsHandleCreated)}");
      base.OnCreateControl();
    }
  }

  [Test]
  public void Given_A_control_When_its_form_is_shown_Then_OnCreateControl_runs_after_the_handle_with_its_children_created() {
    var form = new Form();
    var probe = new Probe();
    probe.Controls.Add(new Button());
    form.Controls.Add(probe);
    Assert.That(probe.Created, Is.False);

    Application.Run(form, new HeadlessBackend());

    Assert.Multiple(() => {
      Assert.That(probe.Log, Is.EqualTo(new[] { "handle", "create True True" }));
      Assert.That(probe.Created, Is.True);
    });
  }

  [Test]
  public void Given_A_created_control_When_it_is_removed_and_added_again_Then_OnCreateControl_does_not_run_again() {
    var form = new Form();
    var probe = new Probe();
    form.Controls.Add(probe);
    Application.Run(form, new HeadlessBackend());

    form.Controls.Remove(probe);
    form.Controls.Add(probe);

    Assert.That(probe.Log.Count(l => l.StartsWith("create", StringComparison.Ordinal)), Is.EqualTo(1));
  }

  private sealed class Loader : UserControl {
    public List<string> Log { get; } = [];

    protected override void OnCreateControl() {
      this.Log.Add("before");
      base.OnCreateControl();
      this.Log.Add("after");
    }

    protected override void OnLoad(EventArgs e) {
      this.Log.Add("load");
      base.OnLoad(e);
    }
  }

  [Test]
  public void Given_A_user_control_Then_its_Load_is_raised_from_its_OnCreateControl() {
    var form = new Form();
    var loader = new Loader();
    form.Controls.Add(loader);

    Application.Run(form, new HeadlessBackend());

    Assert.That(loader.Log, Is.EqualTo(new[] { "before", "load", "after" }));
  }
}
