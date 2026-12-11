using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Hawkynt.NativeForms.Design.Tests;

// Outside the Assist namespace on purpose: it connects to one of this machine's own non-loopback addresses, which the
// assistant tests' network guard would count as leaving the machine. Nothing leaves it: the address is local.
[TestFixture]
public sealed class DesignerMcpReachabilityTests {
  [Test]
  public async Task Given_TheHttpServer_Then_ItIsNotReachableThroughTheMachinesOtherAddresses() {
    var addresses = NetworkInterface.GetAllNetworkInterfaces()
      .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
      .SelectMany(n => n.GetIPProperties().UnicastAddresses)
      .Select(a => a.Address)
      .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
      .ToList();
    if (addresses.Count == 0)
      Assert.Ignore("This machine has no non-loopback IPv4 address.");

    int port;
    using (var probe = new TcpListener(IPAddress.Loopback, 0)) {
      probe.Start();
      port = ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    var session = DesignSession.Open(InspectorSamples.Editor, designerFileName: "Editor.Designer.cs");
    await using var http = new DesignerMcpHttpServer(new DesignerMcpServer(session.Commands), port);
    http.Start();

    using (var local = new TcpClient())
      await local.ConnectAsync(IPAddress.Loopback, port);

    foreach (var address in addresses) {
      using var other = new TcpClient();
      Assert.ThrowsAsync(Is.InstanceOf<SocketException>(), async () => await other.ConnectAsync(address, port), $"{address}:{port} must refuse");
    }
  }
}
