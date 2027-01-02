using Hawkynt.NativeForms.Backends.MacOS;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1009: which quit Apple events mean the session ends. The delegate itself runs in the macOS probe
/// (<c>NativeForms.Demo --shoot</c>), which needs AppKit on the main thread.
/// </summary>
[TestFixture]
internal sealed class CocoaSessionEndTests {
  [TestCase("logo", true)]
  [TestCase("rlgo", true)]
  [TestCase("rrst", true)]
  [TestCase("rest", true)]
  [TestCase("rsdn", true)]
  [TestCase("shut", true)]
  [TestCase("quia", false, TestName = "kAEQuitAll closes the applications, not the session")]
  [TestCase("\0\0\0\0", false, TestName = "an ordinary Quit gives no reason")]
  public void Given_a_quit_reason_Then_only_a_log_out_restart_or_shut_down_ends_the_session(string code, bool ends) {
    var reason = code.Aggregate(0u, static (value, letter) => (value << 8) | letter);

    Assert.That(CocoaApplicationDelegate.IsSessionEnd(reason), Is.EqualTo(ends));
  }
}
