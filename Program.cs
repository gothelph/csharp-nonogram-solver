using System.Text;
using System.Text.Json;

Console.OutputEncoding = Encoding.UTF8;
if (args.Length != 1 || args[0] is "--help" or "-h")
{
    Console.WriteLine("dotnet run -- puzzle.json");
    return args.Length == 1 ? 0 : 2;
}

try
{
    var puzzle = JsonSerializer.Deserialize<Puzzle>(File.ReadAllText(args[0]),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    if (puzzle is null)
        throw new FormatException("Ожидается JSON-объект с полями rows и columns.");
    puzzle.Validate();
    var result = new Solver(puzzle).FindSolutions();
    if (result.Grid is null)
    {
        Console.WriteLine("Решений нет.");
        return 1;
    }

    foreach (var row in result.Grid)
    {
        for (var column = 0; column < puzzle.Columns.Length; column++)
            Console.Write((row & (1 << column)) != 0 ? '#' : '.');
        Console.WriteLine();
    }
    Console.WriteLine(result.Multiple ? "Есть несколько решений." : "Решение единственное.");
    return 0;
}
catch (Exception error) when (error is ArgumentException or FormatException or IOException
                              or UnauthorizedAccessException or InvalidOperationException or JsonException)
{
    Console.Error.WriteLine($"Ошибка: {error.Message}");
    return 2;
}

sealed record Puzzle(int[][] Rows, int[][] Columns)
{
    public void Validate()
    {
        if (Rows is null || Rows.Length is < 1 or > 12 ||
            Columns is null || Columns.Length is < 1 or > 12)
            throw new FormatException("Размер поля должен быть от 1 × 1 до 12 × 12.");
        ValidateLines(Rows, Columns.Length, "строки");
        ValidateLines(Columns, Rows.Length, "столбцы");
    }

    private static void ValidateLines(int[][] lines, int width, string label)
    {
        if (lines.Any(line => line is null || line.Any(value => value <= 0 || value > width) ||
                             line.Sum(value => (long)value) + Math.Max(0, line.Length - 1) > width))
            throw new FormatException($"Некорректные подсказки: {label}.");
    }
}

sealed record SolveResult(int[]? Grid, bool Multiple);

sealed class Solver
{
    private const int CandidateLimit = 1_000_000;
    private readonly int[][] rows;
    private readonly HashSet<int>[][] prefixes;
    private readonly int[] grid;
    private readonly int[] columnMasks;
    private int[]? first;
    private int solutions;
    private int attempts;

    public Solver(Puzzle puzzle)
    {
        var height = puzzle.Rows.Length;
        var width = puzzle.Columns.Length;
        rows = puzzle.Rows.Select(clues => LineMasks(width, clues).ToArray()).ToArray();
        prefixes = puzzle.Columns.Select(clues => ColumnPrefixes(height, clues)).ToArray();
        grid = new int[height];
        columnMasks = new int[width];
    }

    public SolveResult FindSolutions()
    {
        Search(0);
        return new SolveResult(first, solutions > 1);
    }

    private void Search(int row)
    {
        if (row == grid.Length)
        {
            first ??= (int[])grid.Clone();
            solutions++;
            return;
        }

        foreach (var candidate in rows[row])
        {
            if (++attempts > CandidateLimit)
                throw new InvalidOperationException("Лимит перебора исчерпан до проверки всех вариантов.");
            if (!Fits(row, candidate))
                continue;

            grid[row] = candidate;
            for (var column = 0; column < columnMasks.Length; column++)
                columnMasks[column] |= ((candidate >> column) & 1) << row;
            Search(row + 1);
            for (var column = 0; column < columnMasks.Length; column++)
                columnMasks[column] &= (1 << row) - 1;

            if (solutions >= 2)
                return;
        }
    }

    private bool Fits(int row, int candidate)
    {
        for (var column = 0; column < columnMasks.Length; column++)
        {
            var next = columnMasks[column] | (((candidate >> column) & 1) << row);
            if (!prefixes[column][row + 1].Contains(next))
                return false;
        }
        return true;
    }

    private static HashSet<int>[] ColumnPrefixes(int height, int[] clues)
    {
        var prefixes = Enumerable.Range(0, height + 1).Select(_ => new HashSet<int>()).ToArray();
        foreach (var mask in LineMasks(height, clues))
        for (var length = 1; length <= height; length++)
            prefixes[length].Add(mask & ((1 << length) - 1));
        return prefixes;
    }

    private static IEnumerable<int> LineMasks(int length, int[] clues)
    {
        for (var mask = 0; mask < (1 << length); mask++)
        {
            if (Matches(mask, length, clues))
                yield return mask;
        }
    }

    private static bool Matches(int mask, int length, int[] clues)
    {
        var run = 0;
        var group = 0;
        for (var position = 0; position <= length; position++)
        {
            if ((mask & (1 << position)) != 0)
            {
                run++;
                continue;
            }
            if (run == 0)
                continue;
            if (group >= clues.Length || clues[group++] != run)
                return false;
            run = 0;
        }
        return group == clues.Length;
    }
}
