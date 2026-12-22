namespace Four;

public sealed class Board
{
    public const int Width = 7, Height = 6;
    public int[] Cells { get; } = new int[Width * Height];
    public int Moves { get; private set; }
    public int Turn => 1 + Moves % 2;
    public int Last { get; private set; } = -1;
    public int[] Line { get; private set; } = [];
    public int Winner => Line.Length == 0 ? 0 : Cells[Last];
    public bool Finished => Winner != 0 || Moves == Cells.Length;

    public bool Drop(int column)
    {
        if (Finished || (uint)column >= Width || Cells[column] != 0) return false;
        var i = column + (Height - 1) * Width;
        while (Cells[i] != 0) i -= Width;
        Cells[i] = Turn;
        Last = i;
        Moves++;
        Line = FindLine(Cells, i);
        return true;
    }

    public static int[] FindLine(int[] cells, int at)
    {
        int x = at % Width, y = at / Width;
        foreach (var (dx, dy) in new[] { (1, 0), (0, 1), (1, 1), (1, -1) })
        {
            var line = new List<int> { at };
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int a = x + dx * sign, b = y + dy * sign;
                while ((uint)a < Width && (uint)b < Height && cells[b * Width + a] == cells[at])
                {
                    line.Add(b * Width + a);
                    a += dx * sign;
                    b += dy * sign;
                }
            }
            if (line.Count >= 4) return line.ToArray();
        }
        return [];
    }
}
