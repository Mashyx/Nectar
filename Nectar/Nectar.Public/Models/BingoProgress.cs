namespace Nectar.Public.Models;

/// <summary>Counts finished bingo lines and words the progress on a board the same way everywhere.</summary>
public static class BingoProgress
{
    /// <summary>Rows, columns and both diagonals whose cells are all done. <paramref name="done"/> is row by row.</summary>
    public static int CountCompletedLines(int size, IReadOnlyList<bool> done)
    {
        if (size == 0 || done.Count != size * size)
            return 0;

        bool IsDone(int row, int column) => done[row * size + column];

        int lines = 0;
        for (int index = 0; index < size; index++)
        {
            if (Enumerable.Range(0, size).All(column => IsDone(index, column)))
                lines++;
            if (Enumerable.Range(0, size).All(row => IsDone(row, index)))
                lines++;
        }

        if (Enumerable.Range(0, size).All(index => IsDone(index, index)))
            lines++;
        if (Enumerable.Range(0, size).All(index => IsDone(index, size - 1 - index)))
            lines++;

        return lines;
    }

    /// <summary>The finished rows, columns and diagonals, so the board can highlight them.</summary>
    public static List<BingoLine> FindCompletedLines(int size, IReadOnlyList<bool> done)
    {
        List<BingoLine> lines = [];
        if (size == 0 || done.Count != size * size)
            return lines;

        bool IsDone(int row, int column) => done[row * size + column];

        for (int index = 0; index < size; index++)
        {
            if (Enumerable.Range(0, size).All(column => IsDone(index, column)))
                lines.Add(new BingoLine(BingoLineKind.Row, index));
            if (Enumerable.Range(0, size).All(row => IsDone(row, index)))
                lines.Add(new BingoLine(BingoLineKind.Column, index));
        }

        if (Enumerable.Range(0, size).All(index => IsDone(index, index)))
            lines.Add(new BingoLine(BingoLineKind.Diagonal, 0));
        if (Enumerable.Range(0, size).All(index => IsDone(index, size - 1 - index)))
            lines.Add(new BingoLine(BingoLineKind.AntiDiagonal, 0));

        return lines;
    }

    /// <summary>The indexes of the cells that sit in a finished row, column or diagonal.</summary>
    public static HashSet<int> CellsInCompletedLines(int size, IReadOnlyList<bool> done)
    {
        var cells = new HashSet<int>();
        if (size == 0 || done.Count != size * size)
            return cells;

        void AddIfDone(IEnumerable<int> line)
        {
            int[] indexes = line.ToArray();
            if (indexes.All(index => done[index]))
                cells.UnionWith(indexes);
        }

        for (int index = 0; index < size; index++)
        {
            AddIfDone(Enumerable.Range(0, size).Select(column => index * size + column));
            AddIfDone(Enumerable.Range(0, size).Select(row => row * size + index));
        }

        AddIfDone(Enumerable.Range(0, size).Select(index => index * size + index));
        AddIfDone(Enumerable.Range(0, size).Select(index => index * size + size - 1 - index));
        return cells;
    }

    public static string DescribeLines(int lines) => lines switch
    {
        0 => string.Empty,
        1 => "1 bingo",
        _ => $"{lines} bingos"
    };
}
