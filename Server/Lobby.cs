namespace Four;

public sealed class Lobby(Accounts accounts)
{
    private readonly object gate = new();
    private readonly List<Peer> players = [];
    private readonly List<Room> rooms = [];
    private readonly List<Chat> general = [];
    private int nextId;
    public (int Users, int Rooms) Counts { get { lock (gate) return (players.Count, rooms.Count); } }

    public void Login(Peer p, Command cmd, string nonce)
    {
        lock (gate)
        {
            if (cmd.Type != "login") throw new RuleError("Сначала выполните вход.");
            string name = accounts.Login(cmd, nonce);
            if (players.Any(x => x.Name == name)) throw new RuleError("Этот игрок уже в сети. Выберите другой ник.");
            p.Name = name;
            players.Add(p);
            Broadcast();
        }
    }

    public void Disconnect(Peer p)
    {
        lock (gate)
        {
            if (!players.Remove(p)) return;
            Leave(p);
            Broadcast();
        }
    }

    public void Handle(Peer p, Command cmd)
    {
        lock (gate)
        {
            var room = p.Room;
            if (cmd.Type is not ("join" or "watch") && (room?.Id ?? 0) != cmd.Room)
                throw new RuleError("Партия уже сменилась.");
            switch (cmd.Type)
            {
                case "create" or "bot" when room == null:
                    if (rooms.Count >= 64) throw new RuleError("Все комнаты заняты.");
                    p.Room = new Room(++nextId, p.Name, cmd.Type == "bot");
                    rooms.Add(p.Room);
                    break;
                case "join" or "watch" when room == null:
                    var target = rooms.Find(r => r.Id == cmd.Room);
                    if (target == null || target.Result != null) throw new RuleError("Эта партия уже недоступна.");
                    if (cmd.Type == "watch") target.Viewers.Add(p.Name);
                    else if (target.Yellow == null) target.Yellow = p.Name;
                    else throw new RuleError("Мест больше нет.");
                    p.Room = target;
                    break;
                case "leave" when room != null:
                    Leave(p);
                    break;
                case "drop" when room != null:
                    if (!room.Playing || room.Current != p.Name || room.Board.Moves != cmd.Move)
                        throw new RuleError("Сейчас нельзя сделать ход.");
                    Move(room, cmd.Column);
                    if (room.Playing) { Broadcast(room); return; }
                    break;
                case "again" when room != null && room.Result != null && !room.Closed && room.Seat(p.Name) != 0:
                    room.Ready.Add(p.Name);
                    if (room.HasBot || room.Ready.Count == 2)
                    {
                        room.Restart(++nextId);
                        ScheduleBot(room);
                    }
                    break;
                case "chat":
                    var text = cmd.Text?.Trim() ?? "";
                    if (text.Length is < 1 or > 160 || text.Any(char.IsControl))
                        throw new RuleError("Введите сообщение до 160 символов.");
                    var history = room?.Chat ?? general;
                    history.Add(new(p.Name, text));
                    if (history.Count > 30) history.RemoveAt(0);
                    foreach (var peer in players.Where(x => x.Room == room))
                        peer.Post(new("chat", Messages: [history[^1]]));
                    return;
                default: throw new RuleError("Команда сейчас недоступна.");
            }
            Broadcast();
        }
    }

    private void Move(Room room, int column)
    {
        if (!room.Board.Drop(column)) throw new RuleError("Выберите свободный столбец.");
        if (room.Board.Finished)
            Finish(room, room.Board.Winner, room.Board.Winner == 0 ? "draw" : "win");
        else ScheduleBot(room);
    }

    private void ScheduleBot(Room room)
    {
        if (!room.Playing || room.Current != Room.BotName) return;
        var board = room.Board;
        _ = Task.Run(async () =>
        {
            await Task.Delay(450);
            int column = Bot.Choose(board);
            lock (gate)
            {
                if (room.Board != board || !room.Playing || room.Closed) return;
                Move(room, column);
                Broadcast(room.Playing ? room : null);
            }
        });
    }

    private void Finish(Room room, int winner, string reason)
    {
        room.Winner = winner;
        room.Result = reason;
        if (reason == "cancelled") return;
        try { accounts.Result(room, reason == "forfeit"); }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            foreach (var p in players.Where(p => p.Room == room))
                p.Post(new("error", "Не удалось записать результат на диск."));
        }
    }

    private void Leave(Peer p)
    {
        var room = p.Room;
        p.Room = null;
        if (room == null || room.Viewers.Remove(p.Name) || room.Closed) return;
        if (room.Playing && room.Board.Moves >= 2) Finish(room, 3 - room.Seat(p.Name), "forfeit");
        else if (room.Result == null) Finish(room, 0, "cancelled");
        room.Closed = true;
        room.Ready.Clear();
        rooms.Remove(room);
    }

    private void Broadcast(Room? only = null)
    {
        var top = accounts.Leaders();
        var list = rooms.Where(r => r.Result == null).Select(r => r.Info).ToArray();
        foreach (var p in players.Where(p => only == null || p.Room == only))
            p.Post(new("state", Me: accounts.Get(p.Name), Top: top, Rooms: list,
                Game: p.Room?.View(p.Name), Messages: (p.Room?.Chat ?? general).ToArray(), Online: players.Count));
    }
}
