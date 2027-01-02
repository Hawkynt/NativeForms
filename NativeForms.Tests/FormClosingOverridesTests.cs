using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <c>OnClosing</c> and <c>OnClosed</c>, the override points of the obsolete <c>Closing</c> and <c>Closed</c> events.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class FormClosingOverridesTests {
  private sealed class Recording : Form {
    public readonly List<string> Calls = [];
    public bool Veto;

    public Recording() {
      this.FormClosing += (_, _) => this.Calls.Add("FormClosing");
      this.FormClosed += (_, _) => this.Calls.Add("FormClosed");
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e) {
      this.Calls.Add("OnClosing");
      e.Cancel = this.Veto;
      base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e) {
      this.Calls.Add("OnClosed");
      base.OnClosed(e);
    }
  }

  [Test]
  public void OnClosing_runs_before_FormClosing_and_OnClosed_before_FormClosed() {
    var backend = new HeadlessBackend();
    var form = new Recording();
    backend.RunAction = form.Close;

    Application.Run(form, backend);

    Assert.That(form.Calls, Is.EqualTo(new[] { "OnClosing", "FormClosing", "OnClosed", "FormClosed" }));
  }

  [Test]
  public void Cancelling_in_OnClosing_keeps_the_form_open() {
    var backend = new HeadlessBackend();
    var form = new Recording { Veto = true };
    var stayedOpen = false;
    backend.RunAction = () => {
      form.Close();
      stayedOpen = form.Calls[^1] == "FormClosing" && !form.Calls.Contains("OnClosed");
      form.Veto = false;
      form.Close();
    };

    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(stayedOpen, Is.True);
      Assert.That(form.Calls[^1], Is.EqualTo("FormClosed"));
    });
  }

  [Test]
  public void FormClosingEventArgs_can_start_cancelled() {
    var args = new FormClosingEventArgs(CloseReason.UserClosing, true);

    Assert.That((args.CloseReason, args.Cancel), Is.EqualTo((CloseReason.UserClosing, true)));
  }
}
