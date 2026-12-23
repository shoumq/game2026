using System.Net;
using Four;

try
{
    bool automatic = args is ["--local"];
    int port = args.Length > 0 && !automatic ? int.Parse(args[0]) : Wire.Port;
    var ip = args.Length > 1 ? IPAddress.Parse(args[1]) : IPAddress.Loopback;
    string folder = args.Length > 2 ? args[2] : Path.Combine(AppContext.BaseDirectory, "data");
    // A macOS application bundle can be read-only and must stay unchanged.
    if (automatic && OperatingSystem.IsMacOS())
        folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FourGame", "data");
    Directory.CreateDirectory(folder);
    using var instance = new FileStream(Path.Combine(folder, "server.lock"), FileMode.OpenOrCreate,
        FileAccess.ReadWrite, FileShare.None);
    using var host = new Host(ip, port, folder);
    using var exit = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; exit.Cancel(); };
    Console.WriteLine($"Четыре в ряд  •  TCP + UDP  {host.Address}\nДанные: {Path.GetFullPath(folder)}\nОстановка: Ctrl+C");
    var service = host.Run(exit.Token);
    if (automatic)
    {
        int idle = 0;
        while (!service.IsCompleted && !exit.IsCancellationRequested)
        {
            await Task.WhenAny(service, Task.Delay(1000));
            idle = host.Idle ? idle + 1 : 0;
            if (idle >= 60) exit.Cancel();
        }
    }
    await service;
}
catch (Exception e)
{
    Console.Error.WriteLine("Ошибка запуска сервера: " + e.Message);
    return 1;
}
return 0;
