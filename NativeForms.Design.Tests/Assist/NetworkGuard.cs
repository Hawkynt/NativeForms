using System.Diagnostics.Tracing;
using System.Net;
using System.Net.Sockets;
using NUnit.Framework.Interfaces;

[assembly: Hawkynt.NativeForms.Design.Tests.Assist.NoNetwork]

namespace Hawkynt.NativeForms.Design.Tests.Assist;

/// <summary>
/// Fails the assistant tests when anything in the process went to the network: an EventListener on the
/// runtime's name-resolution and socket telemetry records every DNS lookup and every connect. Loopback stays
/// allowed, since nothing leaves the machine (the MCP transport tests listen on localhost). Provider tests that
/// replay recorded responses through an <see cref="HttpMessageHandler"/> resolve and connect nothing, so they
/// pass; a request that really went out resolves its host or opens a socket first.
/// </summary>
[SetUpFixture]
public sealed class NetworkGuard {
  private static Listener? _listener;

  /// <summary>Lookups and connections seen so far that left the machine.</summary>
  public static IReadOnlyList<string> Violations {
    get {
      if (_listener is not { } listener)
        return [];

      lock (listener.Violations)
        return [.. listener.Violations];
    }
  }

  /// <summary>Forgets what was seen and returns it.</summary>
  public static IReadOnlyList<string> Take() {
    if (_listener is not { } listener)
      return [];

    lock (listener.Violations) {
      List<string> taken = [.. listener.Violations];
      listener.Violations.Clear();
      return taken;
    }
  }

  [OneTimeSetUp]
  public void Start() => _listener = new Listener();

  [OneTimeTearDown]
  public void Stop() {
    var violations = Take();
    _listener?.Dispose();
    _listener = null;
    Assert.That(violations, Is.Empty, "assistant tests must not open network connections");
  }

  private sealed class Listener : EventListener {
    public List<string> Violations { get; } = [];

    protected override void OnEventSourceCreated(EventSource source) {
      if (source.Name is "System.Net.Sockets" or "System.Net.NameResolution")
        this.EnableEvents(source, EventLevel.Informational);
    }

    protected override void OnEventWritten(EventWrittenEventArgs e) {
      if (e.EventSource.Name == "System.Net.Sockets" && e.EventName == "ConnectStart" && e.Payload is [string address, ..] && !IsLoopback(address))
        lock (this.Violations)
          this.Violations.Add("connect " + address);
      else if (e.EventSource.Name == "System.Net.NameResolution" && e.EventName == "ResolutionStart" && e.Payload is [string host, ..] && !IsLoopbackHost(host))
        lock (this.Violations)
          this.Violations.Add("resolve " + host);
    }

    // A SocketAddress as the telemetry prints it: "InterNetwork:16:{0,80,127,0,0,1,…}".
    private static bool IsLoopback(string address) {
      if (address.StartsWith("Unix", StringComparison.Ordinal))
        return true;

      var open = address.IndexOf('{');
      var close = address.IndexOf('}');
      if (open < 0 || close < open)
        return false;

      var bytes = address[(open + 1)..close].Split(',').Select(b => byte.TryParse(b, out var v) ? v : (byte)0).ToArray();
      if (address.StartsWith("InterNetworkV6", StringComparison.Ordinal) && bytes.Length >= 22) {
        var ip = new IPAddress(bytes.AsSpan(6, 16));
        return IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip);
      }

      return address.StartsWith("InterNetwork:", StringComparison.Ordinal) && bytes.Length >= 3 && bytes[2] == 127;
    }

    private static bool IsLoopbackHost(string host)
      => host is "localhost" || host.Length == 0 || (IPAddress.TryParse(host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip));
  }
}

/// <summary>
/// Fails the assistant test during which a lookup or connection left the machine, so the culprit is named and a
/// violation cannot hide behind the setup fixture's teardown (which does not fail the run on its own).
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class NoNetworkAttribute : Attribute, ITestAction {
  private const string Scope = "Hawkynt.NativeForms.Design.Tests.Assist.";

  /// <inheritdoc/>
  public ActionTargets Targets => ActionTargets.Test;

  /// <inheritdoc/>
  public void BeforeTest(ITest test) {
    if (test.FullName.StartsWith(Scope, StringComparison.Ordinal))
      NetworkGuard.Take();
  }

  /// <inheritdoc/>
  public void AfterTest(ITest test) {
    if (test.FullName.StartsWith(Scope, StringComparison.Ordinal) && NetworkGuard.Take() is { Count: > 0 } violations)
      Assert.Fail("The test went to the network: " + string.Join(", ", violations));
  }
}

[TestFixture]
public sealed class NetworkGuardTests {
  [Test]
  public async Task Given_AConnectToAnotherHost_Then_TheGuardRecordsIt() {
    using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
    using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
    try {
      // TEST-NET-1 (RFC 5737): reserved for documentation, never routed to anyone.
      await socket.ConnectAsync(new IPEndPoint(IPAddress.Parse("192.0.2.1"), 9), cancel.Token);
    } catch (Exception e) when (e is OperationCanceledException or SocketException) {
      // Expected: nothing answers.
    }

    Assert.That(NetworkGuard.Take(), Has.Some.Contains("192,0,2,1"));
  }

  [Test]
  public async Task Given_AConnectToLoopback_Then_TheGuardAllowsIt() {
    using var server = new TcpListener(IPAddress.Loopback, 0);
    server.Start();
    using var client = new TcpClient();
    await client.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)server.LocalEndpoint).Port);
    Assert.That(NetworkGuard.Violations, Is.Empty);
  }

  [Test]
  public async Task Given_ALookupOfAnotherHost_Then_TheGuardRecordsIt() {
    try {
      // .invalid (RFC 6761) never resolves.
      await Dns.GetHostAddressesAsync("nativeforms-guard.invalid");
    } catch (SocketException) {
      // Expected.
    }

    Assert.That(NetworkGuard.Take(), Has.Some.EqualTo("resolve nativeforms-guard.invalid"));
  }

  [Test]
  public async Task Given_ARequestAnsweredByAReplayHandler_Then_TheGuardAllowsIt() {
    var http = new ReplayHttpHandler().Respond("{}", "application/json");
    using var client = http.Client();
    await client.GetStringAsync("https://api.example.test/v1/models");
    Assert.That(NetworkGuard.Violations, Is.Empty);
  }
}
