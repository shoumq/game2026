using System.Net;
using Four;

try
{
    int port = args.Length > 0 ? int.Parse(args[0]) : Wire.Port;
    var ip = args.Length > 1 ? IPAddress.Parse(args[1]) : IPAddress.Loopback;
    string folder = args.Length > 2 ? args[2] : Path.Combine(AppContext.BaseDirectory, "data");
    using var host = new Host(ip, port, folder);
    using var exit = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; exit.Cancel(); };
    Console.WriteLine($"Четыре в ряд  •  TCP + UDP  {host.Address}\nДанные: {Path.GetFullPath(folder)}\nОстановка: Ctrl+C");
    await host.Run(exit.Token);
}
catch (Exception e)
{
    Console.Error.WriteLine("Ошибка запуска сервера: " + e.Message);
    return 1;
}
return 0;
