using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Four;

public sealed record Account(string Key, Score Record);

// Вызывается только под блокировкой лобби.
public sealed class Accounts
{
    private readonly string file;
    private readonly byte[] key;
    private readonly Dictionary<string, Account> users = new(StringComparer.OrdinalIgnoreCase);

    public Accounts(string directory)
    {
        Directory.CreateDirectory(directory);
        file = Path.Combine(directory, "scores.bin");
        var keyFile = Path.Combine(directory, "server.key");
        if (!File.Exists(keyFile) && !File.Exists(file))
        {
            using var stream = new FileStream(keyFile, FileMode.CreateNew, FileAccess.Write);
            stream.Write(RandomNumberGenerator.GetBytes(32));
        }
        key = File.ReadAllBytes(keyFile);
        if (!File.Exists(file)) return;
        var data = File.ReadAllBytes(file);
        if (data.Length < 28) throw new InvalidDataException("Повреждена база.");
        using var aes = new AesGcm(key, 16);
        byte[] plain = new byte[data.Length - 28];
        aes.Decrypt(data.AsSpan(0, 12), data.AsSpan(28), data.AsSpan(12, 16), plain);
        foreach (var account in JsonSerializer.Deserialize<Account[]>(plain)!)
            users.Add(account.Record.Name, account);
    }

    private void Save()
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(users.Values);
        var buffer = new byte[plain.Length + 28];
        RandomNumberGenerator.Fill(buffer.AsSpan(0, 12));
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(buffer.AsSpan(0, 12), plain, buffer.AsSpan(28), buffer.AsSpan(12, 16));
        File.WriteAllBytes(file + ".tmp", buffer);
        File.Move(file + ".tmp", file, true);
    }

    public string Login(Command cmd, string nonce)
    {
        var name = cmd.Name ?? "";
        if (!Regex.IsMatch(name, @"\A[а-яА-ЯёЁa-zA-Z0-9_-]{2,16}\z") || name.Equals(Room.BotName, StringComparison.OrdinalIgnoreCase))
            throw new RuleError("Ник должен содержать 2–16 букв, цифр, знаков _ или -. Имя Бот занято.");
        try
        {
            using var publicKey = ECDsa.Create();
            var bytes = Convert.FromBase64String(cmd.Key ?? "");
            publicKey.ImportSubjectPublicKeyInfo(bytes, out int read);
            if (read != bytes.Length || publicKey.KeySize != 256 ||
                !publicKey.VerifyData(Wire.Proof(nonce, name), Convert.FromBase64String(cmd.Signature ?? ""), HashAlgorithmName.SHA256))
                throw new RuleError("Не удалось проверить подпись.");
            string id = Convert.ToBase64String(publicKey.ExportSubjectPublicKeyInfo());
            if (users.TryGetValue(name, out var found))
            {
                if (found.Key != id) throw new RuleError("Ник принадлежит другому профилю. Выберите другой.");
                return found.Record.Name;
            }
            users.Add(name, new(id, new(name, 0, 0, 0, 0, 0)));
            try { Save(); }
            catch { users.Remove(name); throw; }
            return name;
        }
        catch (Exception e) when (e is FormatException or CryptographicException or ArgumentException)
        {
            throw new RuleError("Некорректный ключ или подпись.");
        }
    }

    public Score Get(string name) => users[name].Record;
    public Score[] Leaders() => users.Values.Select(a => a.Record)
        .Where(s => s.Wins + s.Losses + s.Draws > 0)
        .OrderByDescending(s => s.Points).ThenByDescending(s => s.Wins)
        .ThenBy(s => s.Losses).ThenBy(s => s.Name, StringComparer.Ordinal).Take(10).ToArray();

    public void Result(Room room, bool forfeit)
    {
        var before = new Dictionary<string, Account>();
        for (int seat = 1; seat <= 2; seat++)
        {
            string name = seat == 1 ? room.Red : room.Yellow!;
            if (name == Room.BotName) continue;
            var account = before[name] = users[name];
            Score old = account.Record;
            var score = room.Winner == 0 ? old with { Draws = old.Draws + 1 } :
                room.Winner != seat ? old with { Losses = old.Losses + 1 } :
                old with
                {
                    Wins = old.Wins + 1,
                    BotWins = old.BotWins + (room.HasBot ? 1 : 0),
                    FastWins = old.FastWins + (!forfeit && room.Board.Moves <= 10 ? 1 : 0)
                };
            users[name] = account with { Record = score };
        }
        try { Save(); }
        catch
        {
            foreach (var pair in before) users[pair.Key] = pair.Value;
            throw;
        }
    }
}
