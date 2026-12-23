namespace ServiceLib.Tests.Common;

public class FreeLocalPortTests
{
    [Test]
    public async Task ReservedRange_ShouldBeLeft()
    {
        // Like Windows with a reserved range: what it offers never works, and neither does most of the rest
        var port = Utils.GetFreeLocalPort([], wanted => wanted is > 0 and < 30000 ? wanted : 0);

        await port.Should().BeGreaterThan(0);
        await port.Should().BeLessThan(30000);
    }

    [Test]
    public async Task TakenPort_ShouldNotBeGivenAgain()
    {
        await Utils.GetFreeLocalPort([4000], wanted => wanted == 0 ? 4000 : 25000).Should().BeEqualTo(25000);
        await Utils.GetFreeLocalPort([], _ => 0).Should().BeEqualTo(0);
    }

    [Test]
    public async Task Port_ShouldWorkForTcpAndUdp()
    {
        var port = Utils.GetFreeLocalPort([]);

        await port.Should().BeGreaterThan(0);
        using var tcp = new TcpListener(IPAddress.Loopback, port);
        tcp.Start();
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
        await ((IPEndPoint)udp.Client.LocalEndPoint!).Port.Should().BeEqualTo(port);
    }
}
