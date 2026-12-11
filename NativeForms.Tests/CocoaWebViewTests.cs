using Hawkynt.NativeForms.Backends.MacOS;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The macOS <c>WKWebView</c> peer (#134) as far as it can be checked without AppKit's main thread: how
/// <c>NSError</c> domains and codes fold into <see cref="WebViewError"/>, and that the backend answers the
/// availability question without throwing anywhere. The engine itself is exercised by the macOS gallery probe.
/// </summary>
[TestFixture]
internal sealed class CocoaWebViewTests {
  [TestCase("NSURLErrorDomain", -999, WebViewError.Aborted)]
  [TestCase("NSURLErrorDomain", -1001, WebViewError.Timeout)]
  [TestCase("NSURLErrorDomain", -1003, WebViewError.HostNotFound)]
  [TestCase("NSURLErrorDomain", -1004, WebViewError.CannotConnect)]
  [TestCase("NSURLErrorDomain", -1009, WebViewError.CannotConnect)]
  [TestCase("NSURLErrorDomain", -1005, WebViewError.ConnectionLost)]
  [TestCase("NSURLErrorDomain", -1200, WebViewError.Certificate)]
  [TestCase("NSURLErrorDomain", -1206, WebViewError.Certificate)]
  [TestCase("NSURLErrorDomain", -1207, WebViewError.Unknown)]
  [TestCase("NSURLErrorDomain", -1, WebViewError.Unknown)]
  [TestCase("WebKitErrorDomain", -1003, WebViewError.Unknown)]
  [TestCase("", 0, WebViewError.Unknown)]
  public void NSError_domains_and_codes_fold_into_the_toolkit_kinds(string domain, int code, WebViewError expected)
      => Assert.That(CocoaWebViewPeer.MapError(domain, code), Is.EqualTo(expected));

  [Test]
  public void Availability_is_answered_without_throwing_and_only_on_macOS() {
    var available = new CocoaBackend().IsWebViewAvailable;

    if (!OperatingSystem.IsMacOS())
      Assert.That(available, Is.False);
  }
}
