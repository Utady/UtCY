using System.Net.Sockets;
using System.Text;

namespace ServiceLib.Tests.Services;

[NotInParallel]
public class UpdateDownloadTests
{
    private static readonly byte[] _content = Enumerable.Range(0, 200_000).Select(i => (byte)(i % 251)).ToArray();

    [Test]
    public async Task CompleteFile_ShouldArriveUnchanged()
    {
        await using var server = new FileServer();
        var (error, bytes) = await Download(server, "/good");
        await (error ?? "").Should().BeEqualTo("");
        await bytes!.SequenceEqual(_content).Should().BeTrue();
    }

    [Test]
    [Arguments("/missing", "HTTP 404")]
    [Arguments("/broken", "HTTP 500")]
    [Arguments("/cut", "cut")]
    [Arguments("/empty", null)]
    public async Task BadAnswer_ShouldBeAnErrorAndLeaveNoFile(string path, string? expected)
    {
        await using var server = new FileServer();
        var (error, bytes) = await Download(server, path);
        await error.IsNullOrEmpty().Should().BeFalse();
        if (expected == "cut")
        {
            await error!.Should().NotContain("HTTP");
        }
        else if (expected != null)
        {
            await error!.Should().BeEqualTo(expected);
        }
        await (bytes == null).Should().BeTrue();
    }

    [Test]
    public async Task DeadProxy_ShouldFallBackToTheDirectWay()
    {
        await using var server = new FileServer();
        await using var proxy = new DeadSocksServer();
        var (error, bytes) = await Download(server, "/good", proxy.Port);
        await (error ?? "").Should().BeEqualTo("");
        await bytes!.SequenceEqual(_content).Should().BeTrue();
        await (proxy.Connections > 0).Should().BeTrue();
    }

    [Test]
    public async Task Redirect_ShouldReturnTheAddressOrTheReason()
    {
        await using var server = new FileServer();
        await Prepare(1);
        var (url, error) = await new DownloadService().TryGetRedirect(server.Url + "/latest", false);
        await url!.Should().BeEqualTo(server.Url + "/tag/v1.2.3");
        await (error == null).Should().BeTrue();

        (url, error) = await new DownloadService().TryGetRedirect(server.Url + "/missing", false);
        await (url == null).Should().BeTrue();
        await error!.Should().BeEqualTo("HTTP 404");
    }

    private static async Task Prepare(int proxyPort)
    {
        await CertPemManager.Instance.Init(new Config { GuiItem = new GUIItem() });
        var config = CoreConfig.CoreConfigTestFactory.CreateConfig();
        config.Inbound[0].LocalPort = proxyPort;
        CoreConfig.CoreConfigTestFactory.BindAppManagerConfig(config);
    }

    private static async Task<(string? Error, byte[]? Bytes)> Download(FileServer server, string path, int? proxyPort = null)
    {
        await Prepare(proxyPort ?? 1);
        var file = Path.Combine(Path.GetTempPath(), $"utcy-{Guid.NewGuid():N}.bin");
        try
        {
            var error = await new DownloadService()
                .TryDownloadFile(new() { FileUrl = server.Url + path, FilePath = file }, proxyPort != null)
                .WaitAsync(TimeSpan.FromSeconds(50));
            await File.Exists($"{file}.download").Should().BeFalse();
            return (error, File.Exists(file) ? await File.ReadAllBytesAsync(file) : null);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private abstract class LocalServer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _cts = new();

        protected LocalServer()
        {
            _listener.Start();
            _ = Task.Run(async () =>
            {
                while (!_cts.IsCancellationRequested)
                {
                    var client = await _listener.AcceptTcpClientAsync(_cts.Token);
                    _ = Task.Run(async () =>
                    {
                        using (client)
                        {
                            try
                            {
                                await Handle(client.GetStream());
                                // Closing right away can drop what is still on its way
                                client.Client.Shutdown(SocketShutdown.Send);
                                await client.GetStream().ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
                            }
                            catch
                            {
                                // The client has gone
                            }
                        }
                    });
                }
            });
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        protected abstract Task Handle(NetworkStream stream);

        public ValueTask DisposeAsync()
        {
            _cts.Cancel();
            _listener.Stop();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FileServer : LocalServer
    {
        public string Url => $"http://127.0.0.1:{Port}";

        protected override async Task Handle(NetworkStream stream)
        {
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            var request = await reader.ReadLineAsync() ?? "";
            while (await reader.ReadLineAsync() is { Length: > 0 })
            {
            }
            var (status, headers, body) = request.Split(' ')[1] switch
            {
                "/good" => ("200 OK", $"Content-Length: {_content.Length}", _content),
                "/cut" => ("200 OK", $"Content-Length: {_content.Length}", _content[..50_000]),
                "/empty" => ("200 OK", "Content-Length: 0", []),
                "/latest" => ("302 Found", $"Location: {Url}/tag/v1.2.3\r\nContent-Length: 0", []),
                "/broken" => ("500 Internal Server Error", "Content-Length: 0", []),
                _ => ("404 Not Found", "Content-Length: 0", Array.Empty<byte>()),
            };
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\n{headers}\r\nConnection: close\r\n\r\n"));
            if (!request.StartsWith("HEAD"))
            {
                await stream.WriteAsync(body);
            }
        }
    }

    /// <summary>
    /// Answers the greeting like a running core whose server is down, then closes every connection.
    /// </summary>
    private sealed class DeadSocksServer : LocalServer
    {
        private int _connections;
        public int Connections => _connections;

        protected override async Task Handle(NetworkStream stream)
        {
            var buffer = new byte[512];
            await stream.ReadAtLeastAsync(buffer, 3);
            await stream.WriteAsync(new byte[] { 5, 0 });
            if (await stream.ReadAsync(buffer) > 0)
            {
                Interlocked.Increment(ref _connections);
                await stream.WriteAsync(new byte[] { 5, 1, 0, 1, 0, 0, 0, 0, 0, 0 });
            }
        }
    }
}
