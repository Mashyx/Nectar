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

    public static string DescribeLines(int lines) => lines switch
    {
        0 => string.Empty,
        1 => "1 bingo",
        _ => $"{lines} bingos"
    };
}
