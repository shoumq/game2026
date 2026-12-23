using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Four;

public sealed class Connection : IDisposable
{
    private readonly CancellationTokenSource stop = new();
    private readonly SemaphoreSlim sendLock = new(1);
    private Socket? tcp;
    public event Action<Packet>? Received;
    public event Action<string>? Latency;

    public async Task Open(string address, string name)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(9));
        string[] parts = address.Split(':');
        if (parts.Length > 2 || string.IsNullOrWhiteSpace(parts[0])) throw new FormatException();
        int port = parts.Length == 2 ? int.Parse(parts[1]) : Wire.Port;
        var ip = (await Dns.GetHostAddressesAsync(parts[0], AddressFamily.InterNetwork, timeout.Token)).FirstOrDefault()
            ?? throw new FormatException();
        var endpoint = new IPEndPoint(ip, port);
        string executable = OperatingSystem.IsWindows() ? "Four.Server.exe" : "Four.Server";
        string serverPath = Path.Combine(AppContext.BaseDirectory, "Server", executable);
        if (!File.Exists(serverPath)) serverPath = Path.Combine(AppContext.BaseDirectory, executable);
        bool launch = ip.Equals(IPAddress.Loopback) && port == Wire.Port && File.Exists(serverPath);
        for (int attempt = 0; ; attempt++)
        {
            tcp = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try { await tcp.ConnectAsync(endpoint, timeout.Token); break; }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionRefused && launch && attempt < 16)
            {
                tcp.Dispose();
                if (attempt == 0)
                    Process.Start(new ProcessStartInfo(serverPath, "--local")
                    {
                        UseShellExecute = false, CreateNoWindow = true
                    })?.Dispose();
                await Task.Delay(250, timeout.Token);
            }
        }
        var hello = await Wire.Read<Packet>(tcp, timeout.Token);
        if (hello.Type != "challenge" || hello.Text?.Length != 44) throw new InvalidDataException();
        using var key = LoadIdentity();
        await Send(Wire.Login(key, hello.Text, name));
        var state = await Wire.Read<Packet>(tcp, timeout.Token);
        if (state.Type == "error") throw new InvalidOperationException(state.Text);
        if (state.Type != "state" || state.Me == null) throw new InvalidDataException();
        Received?.Invoke(state);
        _ = ReadLoop();
        _ = PingLoop(endpoint);
    }

    private static ECDsa LoadIdentity()
    {
        if (OperatingSystem.IsWindows())
        {
            const string name = "FourGame-1";
            using var key = CngKey.Exists(name) ? CngKey.Open(name) : CngKey.Create(CngAlgorithm.ECDsaP256, name);
            return new ECDsaCng(key);
        }

        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FourGame");
        Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        string path = Path.Combine(directory, "identity.pk8");
        if (!File.Exists(path))
        {
            // Publish a complete key atomically, even when two clients start together.
            using var identity = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            string temp = path + "." + Guid.NewGuid().ToString("N");
            byte[] data = identity.ExportPkcs8PrivateKey();
            try
            {
                using (var stream = new FileStream(temp, new FileStreamOptions
                {
                    Mode = FileMode.CreateNew, Access = FileAccess.Write,
                    UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
                }))
                    stream.Write(data);
                try { File.Move(temp, path); }
                catch (IOException) when (File.Exists(path)) { }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(data);
                File.Delete(temp);
            }
        }

        byte[] bytes = File.ReadAllBytes(path);
        var signer = ECDsa.Create();
        try
        {
            signer.ImportPkcs8PrivateKey(bytes, out _);
            return signer;
        }
        catch { signer.Dispose(); throw; }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    public async Task Send(Command cmd)
    {
        await sendLock.WaitAsync(stop.Token);
        try { await Wire.Send(tcp!, Wire.Frame(cmd), stop.Token); }
        finally { sendLock.Release(); }
    }

    private async Task ReadLoop()
    {
        try
        {
            while (!stop.IsCancellationRequested)
                Received?.Invoke(await Wire.Read<Packet>(tcp!, stop.Token));
        }
        catch (Exception) when (stop.IsCancellationRequested) { }
        catch (Exception) { Received?.Invoke(new("offline", "Связь с сервером потеряна. Войдите снова.")); }
    }

    private async Task PingLoop(IPEndPoint server)
    {
        using var udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            udp.Connect(server);
            byte[] buffer = new byte[128];
            while (!stop.IsCancellationRequested)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                timeout.CancelAfter(1500);
                long time = Environment.TickCount64;
                try
                {
                    await udp.SendAsync(Encoding.ASCII.GetBytes(Wire.Ping + time), SocketFlags.None, timeout.Token);
                    int length = await udp.ReceiveAsync(buffer, SocketFlags.None, timeout.Token);
                    string answer = Encoding.ASCII.GetString(buffer, 0, length);
                    if (answer.StartsWith($"FOUR/1 OK {time} ", StringComparison.Ordinal))
                        Latency?.Invoke($"{Math.Max(1, Environment.TickCount64 - time)} мс");
                }
                catch (Exception ex) when (ex is SocketException or OperationCanceledException) { Latency?.Invoke("Только TCP"); }
                await Task.Delay(4000, stop.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch (SocketException) { Latency?.Invoke("Только TCP"); }
    }

    public void Dispose() { stop.Cancel(); tcp?.Dispose(); }
}
