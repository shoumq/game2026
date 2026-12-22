using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;

namespace Four;

public sealed class Peer(Socket socket)
{
    public string Name { get; set; } = "";
    public Room? Room { get; set; }
    private readonly Channel<byte[]> queue = Channel.CreateBounded<byte[]>(64);

    public void Post(Packet message)
    {
        if (!queue.Writer.TryWrite(Wire.Frame(message))) socket.Dispose();
    }

    private async Task WriteLoop(CancellationToken ct)
    {
        try
        {
            await foreach (var frame in queue.Reader.ReadAllAsync(ct))
                await Wire.Send(socket, frame, ct);
        }
        finally { socket.Dispose(); }
    }

    public async Task Run(Lobby lobby, CancellationToken stop)
    {
        socket.NoDelay = true;
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        await Wire.Send(socket, Wire.Frame(new Packet("challenge", nonce)), timeout.Token);
        var login = await Wire.Read<Command>(socket, timeout.Token);
        try { lobby.Login(this, login, nonce); }
        catch (RuleError ex)
        {
            await Wire.Send(socket, Wire.Frame(new Packet("error", ex.Message)), timeout.Token);
            return;
        }

        var writer = WriteLoop(stop);
        try
        {
            long start = Environment.TickCount64;
            int count = 0;
            while (!stop.IsCancellationRequested)
            {
                var cmd = await Wire.Read<Command>(socket, stop);
                if (Environment.TickCount64 - start >= 1000) (start, count) = (Environment.TickCount64, 0);
                if (++count > 30) break;
                try { lobby.Handle(this, cmd); }
                catch (RuleError ex) { Post(new("error", ex.Message)); }
            }
        }
        finally
        {
            lobby.Disconnect(this);
            queue.Writer.TryComplete();
            socket.Dispose();
            await writer;
        }
    }
}

public sealed class Host : IDisposable
{
    private readonly Socket tcp = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
    private readonly Socket udp = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly Lobby lobby;
    private readonly SemaphoreSlim slots = new(96);
    public bool Idle => slots.CurrentCount == 96;
    public IPEndPoint Address => (IPEndPoint)tcp.LocalEndPoint!;

    public Host(IPAddress ip, int port, string directory)
    {
        tcp.Bind(new IPEndPoint(ip, port));
        udp.Bind(Address);
        lobby = new(new Accounts(directory));
        tcp.Listen(100);
    }

    public async Task Run(CancellationToken stop)
    {
        using var registration = stop.Register(Dispose);
        try { await Task.WhenAll(AcceptLoop(stop), StatusLoop(stop)); }
        catch (Exception) when (stop.IsCancellationRequested) { }
    }

    private async Task AcceptLoop(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            var socket = await tcp.AcceptAsync(stop);
            if (!slots.Wait(0)) { socket.Dispose(); continue; }
            _ = Serve(socket, stop);
        }
    }

    private async Task Serve(Socket socket, CancellationToken stop)
    {
        try { await new Peer(socket).Run(lobby, stop); }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or SocketException or ObjectDisposedException) { }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); }
        finally { socket.Dispose(); slots.Release(); }
    }

    // UDP не меняет игру. Потеря пакета не мешает TCP-соединению.
    private async Task StatusLoop(CancellationToken stop)
    {
        byte[] buffer = new byte[128];
        EndPoint any = new IPEndPoint(IPAddress.Any, 0);
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var datagram = await udp.ReceiveFromAsync(buffer, SocketFlags.None, any, stop);
                string query = Encoding.ASCII.GetString(buffer, 0, datagram.ReceivedBytes);
                if (!query.StartsWith(Wire.Ping, StringComparison.Ordinal) ||
                    !long.TryParse(query[Wire.Ping.Length..], out long stamp)) continue;
                var (online, rooms) = lobby.Counts;
                byte[] status = Encoding.ASCII.GetBytes($"FOUR/1 OK {stamp} {online} {rooms}");
                await udp.SendToAsync(status, SocketFlags.None, datagram.RemoteEndPoint, stop);
            }
            catch (SocketException) when (!stop.IsCancellationRequested) { }
        }
    }

    public void Dispose() { tcp.Dispose(); udp.Dispose(); }
}
