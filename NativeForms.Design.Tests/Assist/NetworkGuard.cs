using System.Diagnostics.Tracing;
using System.Net;
using System.Net.Sockets;

namespace Hawkynt.NativeForms.Design.Tests.Assist;

/// <summary>
/// Fails the assistant tests when anything in the process opened a network connection: an EventListener on
/// the runtime's socket and HTTP telemetry records every connect and every request. Loopback stays allowed,
/// since nothing leaves the machine (the MCP transport tests listen on localhost).
/// </summary>
[SetUpFixture]
public sealed class NetworkGuard {
  private static Listener? _listener;

  /// <summary>Connections and requests seen so far that left the machine.</summary>
  public static IReadOnlyList<string> Violations => _listener?.Violations ?? [];

  /// <summary>Forgets what was seen (the guard's own test).</summary>
  public static void Clear() => _listener?.Violations.Clear();

  [OneTimeSetUp]
  public void Start() => _listener = new Listener();

  [OneTimeTearDown]
  public void Stop() {
    var violations = Violations.ToList();
    _listener?.Dispose();
    _listener = null;
    Assert.That(violations, Is.Empty, "assistant tests must not open network connections");
  }

  private sealed class Listener : EventListener {
    public List<string> Violations { get; } = [];

    protected override void OnEventSourceCreated(EventSource source) {
      if (source.Name is "System.Net.Sockets" or "System.Net.Http")
        this.EnableEvents(source, EventLevel.Informational);
    }

    protected override void OnEventWritten(EventWrittenEventArgs e) {
      if (e.EventSource.Name == "System.Net.Sockets" && e.EventName == "ConnectStart" && e.Payload is [string address, ..] && !IsLoopback(address))
        lock (this.Violations)
          this.Violations.Add("connect " + address);
      else if (e.EventSource.Name == "System.Net.Http" && e.EventName == "RequestStart" && e.Payload is [_, string host, ..] && !IsLoopbackHost(host))
        lock (this.Violations)
          this.Violations.Add("request " + host);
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
      => host is "localhost" || (IPAddress.TryParse(host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip));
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

    try {
      Assert.That(NetworkGuard.Violations, Has.Some.Contains("192,0,2,1"));
    } finally {
      NetworkGuard.Clear();
    }
  }

  [Test]
  public async Task Given_AConnectToLoopback_Then_TheGuardAllowsIt() {
    using var server = new TcpListener(IPAddress.Loopback, 0);
    server.Start();
    using var client = new TcpClient();
    await client.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)server.LocalEndpoint).Port);
    Assert.That(NetworkGuard.Violations, Is.Empty);
  }
}
