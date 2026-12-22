namespace Four;

public class RuleError(string message) : Exception(message);

public sealed class Room(int id, string creator, bool bot)
{
    public const string BotName = "Бот";
    public int Id { get; private set; } = id;
    public string Red { get; private set; } = creator;
    public string? Yellow { get; set; } = bot ? BotName : null;
    public bool HasBot => Red == BotName || Yellow == BotName;
    public Board Board { get; private set; } = new();
    public HashSet<string> Ready { get; } = [];
    public HashSet<string> Viewers { get; } = [];
    public List<Chat> Chat { get; } = [];
    public int Winner { get; set; }
    public string? Result { get; set; }
    public bool Closed { get; set; }
    public bool Playing => Yellow != null && Result == null;
    public string Current => Board.Turn == 1 ? Red : Yellow!;
    public int Seat(string name) => name == Red ? 1 : name == Yellow ? 2 : 0;

    public Listing Info => new(Id, Red, Yellow, Viewers.Count,
        Result != null ? "finished" : Yellow == null ? "waiting" : "playing");

    public Match View(string name) => new(Info, Board.Cells, Playing ? Board.Turn : 0,
        Board.Last, Board.Line, Board.Moves, Winner, Result, Seat(name), Ready.ToArray(), Closed);

    public void Restart(int nextId)
    {
        Id = nextId;
        (Red, Yellow) = (Yellow!, Red);
        Board = new();
        Winner = 0;
        Result = null;
        Ready.Clear();
    }
}
