using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Headless behaviour of the later <see cref="WebView"/> members (#134): <see cref="WebView.Print"/>,
/// <see cref="WebView.ExecuteScriptAsync(string, CancellationToken)"/> and <see cref="WebView.ZoomFactor"/> —
/// buffering before realization, the placeholder, failures, cancellation and disposal.
/// </summary>
[TestFixture]
internal sealed class WebViewPrintScriptZoomTests {
  private const string _Example = "https://example.org/";

  private static (HeadlessBackend Backend, Form Form) Realize(WebView view, bool engine = true) {
    var backend = new HeadlessBackend { OfferWebView = engine };
    var form = new Form();
    form.Controls.Add(view);
    Application.Run(form, backend);
    return (backend, form);
  }

  // --- Print ---

  [Test]
  public void Given_a_loaded_document_when_Print_is_called_then_the_engine_opens_its_print_UI_once() {
    var view = new WebView { Url = _Example };
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    peer.SimulateNavigation(_Example);

    view.Print();

    Assert.That(peer.PrintCalls, Is.EqualTo(1));
  }

  [Test]
  public void Given_Print_before_realization_then_it_waits_for_the_first_loaded_document() {
    var view = new WebView { Url = _Example };

    view.Print();
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;

    Assert.That(peer.PrintCalls, Is.Zero, "nothing has loaded yet");

    peer.SimulateNavigation(_Example);
    peer.SimulateNavigation("https://next.example/");

    Assert.Multiple(() => {
      Assert.That(peer.PrintCalls, Is.EqualTo(1), "printed once, after the first document");
      Assert.That(backend.PostedActions, Is.Not.Empty, "issued through the queue, not from the load callback");
    });
  }

  [Test]
  public void Given_Print_while_the_first_document_is_still_loading_then_it_waits_for_it() {
    var view = new WebView { Url = _Example };
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;

    view.Print();
    Assert.That(peer.PrintCalls, Is.Zero);

    peer.SimulateNavigation(_Example);
    Assert.That(peer.PrintCalls, Is.EqualTo(1));
  }

  [Test]
  public void Given_a_cancelled_navigation_then_a_waiting_Print_keeps_waiting() {
    var view = new WebView();
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    view.Navigating += (_, e) => e.Cancel = true;

    view.Print();
    peer.SimulateNavigation(_Example);

    Assert.That(peer.PrintCalls, Is.Zero);
  }

  [Test]
  public void Given_the_placeholder_then_Print_does_nothing_and_never_reaches_a_later_engine() {
    var view = new WebView { Url = _Example };
    view.Print();
    var (backend, _) = Realize(view, engine: false);

    Assert.DoesNotThrow(view.Print);
    Assert.That(backend.Created.OfType<HeadlessWebViewPeer>(), Is.Empty);
  }

  [Test]
  public void Given_Print_waiting_when_the_view_is_disposed_then_nothing_is_printed() {
    var view = new WebView { Url = _Example };
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    view.Print();

    view.Dispose();

    Assert.Multiple(() => {
      Assert.That(peer.PrintCalls, Is.Zero);
      Assert.That(view.Print, Throws.TypeOf<ObjectDisposedException>());
    });
  }

  // --- ExecuteScriptAsync ---

  [Test]
  public void Given_an_engine_when_a_script_runs_then_the_task_carries_the_engine_JSON() {
    var view = new WebView();
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;

    var task = view.ExecuteScriptAsync("1 + 1");
    Assert.That(task.IsCompleted, Is.False, "waits for the engine");

    peer.CompleteScript(0, "2");

    Assert.Multiple(() => {
      Assert.That(peer.Scripts.Select(s => s.Script), Is.EqualTo(new[] { "1 + 1" }));
      Assert.That(task.Status, Is.EqualTo(TaskStatus.RanToCompletion));
      Assert.That(task.Result, Is.EqualTo("2"));
    });
  }

  [TestCase(null)]
  [TestCase("")]
  public void Given_no_value_from_the_engine_then_the_result_is_JSON_null(string? json) {
    var view = new WebView();
    var (backend, _) = Realize(view);

    var task = view.ExecuteScriptAsync("undefined");
    backend.LastWebView!.CompleteScript(0, json);

    Assert.That(task.Result, Is.EqualTo("null"));
  }

  [Test]
  public void The_result_is_delivered_through_the_backend_queue() {
    var view = new WebView();
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    var task = view.ExecuteScriptAsync("document.title");
    var posted = backend.PostedActions.Count;

    peer.CompleteScript(0, "\"t\"");

    Assert.Multiple(() => {
      Assert.That(backend.PostedActions, Has.Count.EqualTo(posted + 1), "marshalled to the UI thread");
      Assert.That(task.Result, Is.EqualTo("\"t\""));
    });
  }

  [Test]
  public void Given_scripts_before_realization_then_they_run_in_order_after_the_buffered_navigation() {
    var view = new WebView { Url = _Example };
    var first = view.ExecuteScriptAsync("a");
    var second = view.ExecuteScriptAsync("b");

    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    peer.CompleteScript(1, "\"B\"");
    peer.CompleteScript(0, "\"A\"");

    Assert.Multiple(() => {
      Assert.That(peer.Requested, Is.EqualTo(new[] { _Example }), "the navigation went first");
      Assert.That(peer.Scripts.Select(s => s.Script), Is.EqualTo(new[] { "a", "b" }));
      Assert.That(first.Result, Is.EqualTo("\"A\""));
      Assert.That(second.Result, Is.EqualTo("\"B\""), "answers may arrive in any order");
    });
  }

  [Test]
  public void Given_an_engine_that_answers_at_once_then_the_task_is_complete_on_return() {
    var view = new WebView();
    var (backend, _) = Realize(view);
    backend.LastWebView!.ImmediateScriptResult = "[1,2]";

    var task = view.ExecuteScriptAsync("[1,2]");

    Assert.That(task.Result, Is.EqualTo("[1,2]"));
  }

  [Test]
  public void Given_a_script_that_throws_then_the_task_faults_with_the_engine_exception() {
    var view = new WebView();
    var (backend, _) = Realize(view);
    var task = view.ExecuteScriptAsync("nope()");

    backend.LastWebView!.FailScript(0, new WebViewScriptException("ReferenceError: nope is not defined", 7));

    Assert.Multiple(() => {
      Assert.That(task.IsFaulted, Is.True);
      var error = task.Exception!.InnerException as WebViewScriptException;
      Assert.That(error?.Message, Is.EqualTo("ReferenceError: nope is not defined"));
      Assert.That(error?.NativeStatus, Is.EqualTo(7));
    });
  }

  [Test]
  public void Given_the_placeholder_then_a_script_faults_with_InvalidOperationException() {
    var view = new WebView();
    Realize(view, engine: false);

    var task = view.ExecuteScriptAsync("1");

    Assert.That(task.Exception?.InnerException, Is.TypeOf<InvalidOperationException>());
  }

  [Test]
  public void Given_a_script_queued_before_a_placeholder_realizes_then_it_faults() {
    var view = new WebView();
    var task = view.ExecuteScriptAsync("1");

    Realize(view, engine: false);

    Assert.That(task.Exception?.InnerException, Is.TypeOf<InvalidOperationException>());
  }

  [Test]
  public void Given_a_cancelled_token_then_the_task_is_cancelled_and_a_late_answer_is_ignored() {
    var view = new WebView();
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    using var source = new CancellationTokenSource();
    var task = view.ExecuteScriptAsync("slow()", source.Token);

    source.Cancel();
    Assert.That(task.IsCanceled, Is.True);

    Assert.DoesNotThrow(() => peer.CompleteScript(0, "1"));
    Assert.That(task.IsCanceled, Is.True);
  }

  [Test]
  public void Given_an_already_cancelled_token_then_nothing_reaches_the_engine() {
    var view = new WebView();
    var (backend, _) = Realize(view);

    var task = view.ExecuteScriptAsync("1", new CancellationToken(canceled: true));

    Assert.Multiple(() => {
      Assert.That(task.IsCanceled, Is.True);
      Assert.That(backend.LastWebView!.Scripts, Is.Empty);
    });
  }

  [Test]
  public void Given_a_script_cancelled_before_realization_then_it_never_reaches_the_engine() {
    var view = new WebView();
    using var source = new CancellationTokenSource();
    var task = view.ExecuteScriptAsync("1", source.Token);
    source.Cancel();

    var (backend, _) = Realize(view);

    Assert.Multiple(() => {
      Assert.That(task.IsCanceled, Is.True);
      Assert.That(backend.LastWebView!.Scripts, Is.Empty);
    });
  }

  [Test]
  public void Given_pending_scripts_when_the_view_is_disposed_then_they_are_cancelled() {
    var view = new WebView();
    var queued = view.ExecuteScriptAsync("queued");
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    var sent = view.ExecuteScriptAsync("sent");

    view.Dispose();

    Assert.Multiple(() => {
      Assert.That(queued.IsCanceled, Is.True);
      Assert.That(sent.IsCanceled, Is.True);
      Assert.DoesNotThrow(() => peer.CompleteScript(1, "1"), "a late answer is harmless");
      Assert.That(() => view.ExecuteScriptAsync("1"), Throws.TypeOf<ObjectDisposedException>());
    });
  }

  [Test]
  public void Given_a_view_disposed_before_realization_then_its_queued_script_is_cancelled() {
    var view = new WebView();
    var task = view.ExecuteScriptAsync("1");

    view.Dispose();

    Assert.That(task.IsCanceled, Is.True);
  }

  [Test]
  public void Given_the_engine_lost_then_its_scripts_are_cancelled_and_the_placeholder_faults_new_ones() {
    var view = new WebView();
    var (backend, _) = Realize(view);
    var peer = backend.LastWebView!;
    var sent = view.ExecuteScriptAsync("sent");

    peer.SimulateFailure(string.Empty, WebViewError.EngineUnavailable);

    Assert.Multiple(() => {
      Assert.That(sent.IsCanceled, Is.True);
      Assert.That(view.ExecuteScriptAsync("1").Exception?.InnerException, Is.TypeOf<InvalidOperationException>());
    });
  }

  [Test]
  public void Given_a_view_removed_and_readded_then_a_sent_script_is_cancelled_and_new_ones_reach_the_new_engine() {
    var view = new WebView();
    var (backend, form) = Realize(view);
    var sent = view.ExecuteScriptAsync("old");

    form.Controls.Remove(view);
    var queued = view.ExecuteScriptAsync("queued");
    form.Controls.Add(view);

    Assert.Multiple(() => {
      Assert.That(sent.IsCanceled, Is.True);
      Assert.That(queued.IsCompleted, Is.False);
      Assert.That(backend.LastWebView!.Scripts.Select(s => s.Script), Is.EqualTo(new[] { "queued" }));
    });
  }

  [Test]
  public void A_null_script_is_rejected() {
    var view = new WebView();

    Assert.That(() => view.ExecuteScriptAsync(null!), Throws.ArgumentNullException);
  }

  // --- ZoomFactor ---

  [Test]
  public void ZoomFactor_defaults_to_one_and_an_unchanged_default_never_reaches_the_engine() {
    var view = new WebView();
    var (backend, _) = Realize(view);

    Assert.Multiple(() => {
      Assert.That(view.ZoomFactor, Is.EqualTo(1.0));
      Assert.That(backend.LastWebView!.ZoomFactors, Is.Empty);
    });
  }

  [Test]
  public void Given_a_zoom_before_realization_then_the_engine_receives_it_before_the_navigation() {
    var view = new WebView { ZoomFactor = 1.5, Url = _Example };

    var (backend, _) = Realize(view);

    Assert.Multiple(() => {
      Assert.That(view.ZoomFactor, Is.EqualTo(1.5));
      Assert.That(backend.LastWebView!.ZoomFactors, Is.EqualTo(new[] { 1.5 }));
    });
  }

  [Test]
  public void Given_a_realized_view_then_a_changed_zoom_is_forwarded_once() {
    var view = new WebView();
    var (backend, _) = Realize(view);

    view.ZoomFactor = 2;
    view.ZoomFactor = 2;

    Assert.That(backend.LastWebView!.ZoomFactors, Is.EqualTo(new[] { 2.0 }));
  }

  [TestCase(0.0)]
  [TestCase(-1.0)]
  [TestCase(double.NaN)]
  [TestCase(double.PositiveInfinity)]
  public void A_zoom_that_is_not_positive_and_finite_is_rejected(double zoom) {
    var view = new WebView();

    Assert.Multiple(() => {
      Assert.That(() => view.ZoomFactor = zoom, Throws.TypeOf<ArgumentOutOfRangeException>());
      Assert.That(view.ZoomFactor, Is.EqualTo(1.0));
    });
  }

  [TestCase(0.25)]
  [TestCase(5.0)]
  [TestCase(10.0)]
  public void Positive_zooms_are_accepted_and_left_to_the_engine_to_clamp(double zoom) {
    var view = new WebView { ZoomFactor = zoom };

    Assert.That(view.ZoomFactor, Is.EqualTo(zoom));
  }

  [Test]
  public void Given_the_placeholder_then_the_zoom_is_kept_and_harmless() {
    var view = new WebView();
    Realize(view, engine: false);

    Assert.DoesNotThrow(() => view.ZoomFactor = 3);
    Assert.That(view.ZoomFactor, Is.EqualTo(3.0));
  }

  [Test]
  public void Given_a_Font_scaled_form_then_the_zoom_follows_the_scale() {
    // The headless backend measures 7 px per character and 16 px per line: designed at 3.5×8, it doubles.
    var view = new WebView { Bounds = new(0, 0, 100, 100), ZoomFactor = 1.25 };
    var form = new Form { AutoScaleDimensions = new SizeF(3.5f, 8f), AutoScaleMode = AutoScaleMode.Font, Size = new(400, 300) };
    form.Controls.Add(view);
    var backend = new HeadlessBackend { OfferWebView = true };

    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(view.Bounds, Is.EqualTo(new Rectangle(0, 0, 200, 200)));
      Assert.That(view.ZoomFactor, Is.EqualTo(2.5));
      Assert.That(backend.LastWebView!.ZoomFactors, Is.EqualTo(new[] { 2.5 }));
    });
  }

  [Test]
  public void Given_a_Dpi_scaled_form_then_the_zoom_stays_because_the_engine_follows_the_DPI_itself() {
    var view = new WebView { Bounds = new(0, 0, 100, 100) };
    var form = new Form { AutoScaleDimensions = new SizeF(96f, 96f), AutoScaleMode = AutoScaleMode.Dpi, Size = new(400, 300) };
    form.Controls.Add(view);
    var backend = new HeadlessBackend { OfferWebView = true, DpiScale = 2.0 };

    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(view.Bounds, Is.EqualTo(new Rectangle(0, 0, 200, 200)), "the layout scaled");
      Assert.That(view.ZoomFactor, Is.EqualTo(1.0));
      Assert.That(backend.LastWebView!.ZoomFactors, Is.Empty);
    });
  }

  [Test]
  public void Given_a_realized_view_scaled_by_hand_then_the_engine_gets_the_new_zoom() {
    var view = new WebView();
    var (backend, _) = Realize(view);

    view.Scale(new SizeF(1.5f, 1.5f));

    Assert.Multiple(() => {
      Assert.That(view.ZoomFactor, Is.EqualTo(1.5));
      Assert.That(backend.LastWebView!.ZoomFactors, Is.EqualTo(new[] { 1.5 }));
    });
  }

  [Test]
  public void Given_a_view_readded_then_the_new_engine_gets_the_zoom_again() {
    var view = new WebView { ZoomFactor = 0.5 };
    var (backend, form) = Realize(view);
    var first = backend.LastWebView!;

    form.Controls.Remove(view);
    form.Controls.Add(view);

    Assert.Multiple(() => {
      Assert.That(backend.LastWebView, Is.Not.SameAs(first));
      Assert.That(backend.LastWebView!.ZoomFactors, Is.EqualTo(new[] { 0.5 }));
    });
  }
}
