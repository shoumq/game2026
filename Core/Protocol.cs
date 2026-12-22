using System.Buffers.Binary;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Four;

public record Command(string Type, int Room = 0, int Column = -1, int Move = -1,
    string? Text = null, string? Name = null, string? Key = null, string? Signature = null);

public record Score(string Name, int Wins, int Losses, int Draws, int BotWins, int FastWins)
{
    public int Points => Wins * 3 + Draws;
    public static readonly string[] Badges = ["Первая победа", "Победа над ботом", "За 10 ходов", "Пять побед"];
    public bool[] Earned => [Wins > 0, BotWins > 0, FastWins > 0, Wins >= 5];
}

public record Listing(int Id, string Red, string? Yellow, int Viewers, string Status);
public record Match(Listing Info, int[] Cells, int Turn, int Last, int[] Line, int Moves,
    int Winner, string? Result, int Seat, string[] Ready, bool Closed);
public record Chat(string Name, string Text);
public record Packet(string Type, string? Text = null, Score? Me = null, Score[]? Top = null,
    Listing[]? Rooms = null, Match? Game = null, Chat[]? Messages = null, int Online = 0);

public static class Wire
{
    public const int Port = 4040;
    public const int MaxBytes = 256 * 1024;
    public const string Ping = "FOUR/1 STATUS ";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public static byte[] Proof(string nonce, string name) =>
        Encoding.UTF8.GetBytes($"Four/1\n{nonce}\n{name}");

    public static Command Login(ECDsa identity, string nonce, string name) =>
        new("login", Name: name, Key: Convert.ToBase64String(identity.ExportSubjectPublicKeyInfo()),
            Signature: Convert.ToBase64String(identity.SignData(Proof(nonce, name), HashAlgorithmName.SHA256)));

    public static byte[] Frame<T>(T message)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(message, Json);
        if (body.Length > MaxBytes) throw new InvalidDataException();
        byte[] frame = new byte[body.Length + 4];
        BinaryPrimitives.WriteInt32BigEndian(frame, body.Length);
        body.CopyTo(frame, 4);
        return frame;
    }

    public static async Task Send(Socket socket, ReadOnlyMemory<byte> frame, CancellationToken ct = default)
    {
        while (!frame.IsEmpty)
        {
            int n = await socket.SendAsync(frame, SocketFlags.None, ct);
            if (n == 0) throw new EndOfStreamException();
            frame = frame[n..];
        }
    }

    private static async Task Fill(Socket socket, Memory<byte> bytes, CancellationToken ct)
    {
        while (!bytes.IsEmpty)
        {
            int n = await socket.ReceiveAsync(bytes, SocketFlags.None, ct);
            if (n == 0) throw new EndOfStreamException();
            bytes = bytes[n..];
        }
    }

    public static async Task<T> Read<T>(Socket socket, CancellationToken ct = default) where T : class
    {
        byte[] header = new byte[4];
        await Fill(socket, header, ct);
        int length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length is <= 0 or > MaxBytes) throw new InvalidDataException();
        byte[] body = new byte[length];
        await Fill(socket, body, ct);
        return JsonSerializer.Deserialize<T>(body, Json) ?? throw new InvalidDataException();
    }
}
