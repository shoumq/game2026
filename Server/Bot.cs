namespace Four;

public static class Bot
{
    // Negamax: выигрыш сейчас важнее выигрыша через несколько ходов.
    private static readonly int[] Order = [3, 2, 4, 1, 5, 0, 6];

    public static int Choose(Board board)
    {
        if (board.Finished) return -1;
        int[] cells = (int[])board.Cells.Clone();
        Search(cells, board.Turn, 5, -10000, 10000, out var column);
        return column;
    }

    private static int Search(int[] cells, int side, int depth, int alpha, int beta, out int best)
    {
        best = -1;
        int value = -10000;
        foreach (var c in Order)
        {
            if (cells[c] != 0) continue;
            int i = c + Board.Width * (Board.Height - 1);
            while (cells[i] != 0) i -= Board.Width;
            cells[i] = side;
            int score = Board.FindLine(cells, i).Length > 0 ? 1000 + depth :
                depth == 1 ? 0 : -Search(cells, 3 - side, depth - 1, -beta, -alpha, out _);
            cells[i] = 0;
            if (score > value) (value, best) = (score, c);
            alpha = Math.Max(alpha, score);
            if (alpha >= beta) break;
        }
        return best == -1 ? 0 : value;
    }
}
