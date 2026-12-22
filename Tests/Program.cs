using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Four;

static void Check(bool condition, string test)
{
    if (!condition) throw new Exception("FAILED: " + test);
    Console.WriteLine("OK  " + test);
}

static Board Position(string sequence)
{
    Board board = new();
    foreach (char c in sequence)
        if (!board.Drop(c-'0')) throw new Exception($"Invalid move in {sequence}");
    return board;
}

foreach (var game in new[] {"0011223", "0101010", "01123223343", "65543443323", "01012131"})
{
    var board = Position(game);
    Check(board.Finished && board.Winner == (game.Length%2 == 0 ? 2 : 1) &&
        board.Line.Length == 4 && !board.Drop(6), "win " + game);
}
var full = Position("000000");
Check(!full.Drop(0) && !full.Drop(7) && !full.Drop(-1) && full.Moves == 6, "full and invalid columns");
var draw = Position("261163321206661412004340200634313255544555");
Check(draw.Finished && draw.Winner == 0 && draw.Moves == 42, "draw");
Check(Bot.Choose(Position("010102")) == 0 && Bot.Choose(Position("01010")) == 0, "bot wins and blocks");

var folder = Directory.CreateTempSubdirectory("Four.Tests-");
using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
var ct = timeout.Token;
try
{
    using (var host = new Host(IPAddress.Loopback, 0, folder.FullName))
    using (var stop = CancellationTokenSource.CreateLinkedTokenSource(ct))
    {
        Task running = host.Run(stop.Token);
        var ep = host.Address;
        using var a = new Player(ep, ct);
        using var b = new Player(ep, ct);
        using var spectator = new Player(ep, ct);
        using var solo = new Player(ep, ct);
        Check((await a.Login("Алиса", key, true)).Type == "state", "fragmented TCP frame and login");
        Check((await b.Login("Борис", other)).Online == 2, "two players");
        await spectator.Login("Зритель", key);
        await solo.Login("Никита", other);
        using var bad = new Player(ep, ct);
        Check((await bad.Login("АЛИСА", other)).Type == "error", "wrong key rejected");

        await a.Send(new("chat", Text:"Привет"));
        Check((await b.Until(p => p.Type == "chat")).Messages![0].Text == "Привет", "lobby chat");
        await a.Send(new("create"));
        int id = (await a.Game(m=>m.Info.Status=="waiting")).Game!.Info.Id;
        await b.Send(new("join", id));
        await spectator.Send(new("watch", id));
        await solo.Send(new("bot"));
        int botRoom = (await solo.Game(m=>m.Info.Yellow=="Бот")).Game!.Info.Id;
        await solo.Send(new("drop", botRoom, 3, 0));
        Check((await spectator.Game(m=>m.Seat==0 && m.Info.Viewers==1)).Game!.Info.Id == id, "spectating");

        using var udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        udp.Connect(ep);
        await udp.SendAsync(Encoding.ASCII.GetBytes(Wire.Ping+"123"),SocketFlags.None,ct);
        var buffer = new byte[128];
        int n = await udp.ReceiveAsync(buffer,SocketFlags.None,ct);
        Check(Encoding.ASCII.GetString(buffer,0,n) == "FOUR/1 OK 123 4 2","UDP status during two TCP matches");

        await spectator.Send(new("drop",id,3,0));
        await spectator.Until(p=>p.Type=="error");
        await b.Send(new("drop",id,1,0));
        await b.Until(p=>p.Type=="error");
        await a.Send(new("drop",id,1,1));
        await a.Until(p=>p.Type=="error");
        Check(true,"spectator, out-of-turn and stale moves rejected");
        await spectator.Send(new("chat",id,Text:"Удачи!"));
        Check((await a.Until(p=>p.Type=="chat")).Messages![0].Name=="Зритель","room chat");
        for(int i=0; i<7; i++)
        {
            Player current = i%2==0 ? a : b;
            await current.Send(new("drop",id,i%2,i));
            await current.Game(m=>m.Moves==i+1);
        }
        var result = await spectator.Game(m=>m.Result=="win");
        Check(result.Game!.Winner==1 && result.Top![0].Name=="Алиса" &&
            result.Top[0].Points==3 && result.Top[0].Earned[2] && result.Top[1].Losses==1,"win, scores, achievement");
        var botState = await solo.Game(m=>m.Moves==2);
        Check(botState.Game!.Turn==1 && botState.Messages!.Length==0,"bot response and chat isolation");
        await a.Send(new("again",id));
        await b.Send(new("again",id));
        var next = await a.Game(m=>m.Info.Id!=id && m.Seat==2);
        int nextId = next.Game!.Info.Id;
        Check(next.Game.Moves==0 && next.Game.Info.Red=="Борис","rematch swaps colors");
        await a.Send(new("drop",id,0,0));
        await a.Until(p=>p.Type=="error");
        await b.Send(new("drop",nextId,0,0));
        await a.Game(m=>m.Moves==1 && m.Info.Id==nextId);
        await a.Send(new("drop",nextId,1,1));
        await b.Game(m=>m.Info.Id==nextId && m.Moves==2);
        b.Dispose();
        Check((await a.Game(m=>m.Result=="forfeit")).Me!.Wins==2,"disconnect and forfeit");
        await solo.Send(new("leave",botRoom));
        await solo.Until(p=>p.Type=="state" && p.Game==null);
        stop.Cancel();
        await running;
    }
    using (var host = new Host(IPAddress.Loopback,0,folder.FullName))
    using (var stop = CancellationTokenSource.CreateLinkedTokenSource(ct))
    {
        var running = host.Run(stop.Token);
        using var a = new Player(host.Address,ct);
        var login = await a.Login("Алиса",key);
        Check(login.Me!.Wins==2 && login.Top![0].Points==6,"persisted rating on new server");
        stop.Cancel();
        await running;
    }
    var file=Path.Combine(folder.FullName,"scores.bin");
    var bytes=File.ReadAllBytes(file);
    bytes[^1]^=1;
    File.WriteAllBytes(file,bytes);
    bool failed = false;
    try { _ = new Accounts(folder.FullName); }
    catch (CryptographicException) { failed = true; }
    Check(failed,"modified database rejected");
}
finally { folder.Delete(recursive:true); }

sealed class Player(IPEndPoint server, CancellationToken token) : IDisposable
{
    private readonly Socket socket = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
    public void Dispose() => socket.Dispose();
    public async Task<Packet> Login(string name, ECDsa key, bool fragment=false)
    {
        await socket.ConnectAsync(server,token);
        var challenge = await Wire.Read<Packet>(socket,token);
        var frame = Wire.Frame(Wire.Login(key,challenge.Text!,name));
        if (fragment)
        {
            await Wire.Send(socket,frame.AsMemory(0,2),token);
            await Task.Delay(10,token);
            await Wire.Send(socket,frame.AsMemory(2),token);
        }
        else await Wire.Send(socket,frame,token);
        return await Wire.Read<Packet>(socket,token);
    }

    public Task Send(Command cmd) => Wire.Send(socket,Wire.Frame(cmd),token);
    public Task<Packet> Game(Func<Match,bool> condition) => Until(p=>p.Game!=null && condition(p.Game));
    public async Task<Packet> Until(Func<Packet,bool> condition)
    {
        while(true)
        {
            var p = await Wire.Read<Packet>(socket,token);
            if (condition(p)) return p;
            if (p.Type=="error") throw new Exception(p.Text);
        }
    }
}
