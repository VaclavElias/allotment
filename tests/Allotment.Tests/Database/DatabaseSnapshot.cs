using System.Globalization;
using Microsoft.Data.SqlClient;

namespace Allotment.Tests.Database;

/// <summary>
/// What every table of a database holds, row by row, taken before a script and again after it:
/// <see cref="DifferencesFrom"/> then says what the script lost or changed. It reads the tables as they are,
/// with no model, so it also reads a database of an older version.
/// </summary>
public sealed class DatabaseSnapshot
{
    // Left out: a row's version (a rowversion, which the database calls timestamp), which changes by itself with every write.
    private const string ColumnsSql = """
        SELECT c.TABLE_NAME, c.COLUMN_NAME
        FROM INFORMATION_SCHEMA.COLUMNS AS c
        JOIN INFORMATION_SCHEMA.TABLES AS t ON t.TABLE_SCHEMA = c.TABLE_SCHEMA AND t.TABLE_NAME = c.TABLE_NAME
        WHERE c.TABLE_SCHEMA = N'dbo' AND t.TABLE_TYPE = N'BASE TABLE' AND c.DATA_TYPE <> N'timestamp'
        ORDER BY c.TABLE_NAME, c.COLUMN_NAME
        """;

    private readonly Dictionary<string, Table> _tables;

    private DatabaseSnapshot(Dictionary<string, Table> tables) => _tables = tables;

    public static async Task<DatabaseSnapshot> TakeAsync(DatabaseFixture database, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(database);

        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(token);

        var tables = new Dictionary<string, Table>();

        await using (var command = new SqlCommand(ColumnsSql, connection))
        await using (var reader = await command.ExecuteReaderAsync(token))
        {
            while (await reader.ReadAsync(token))
            {
                var name = reader.GetString(0);

                if (!tables.TryGetValue(name, out var table)) tables[name] = table = new Table([], []);

                table.Columns.Add(reader.GetString(1));
            }
        }

        foreach (var (name, table) in tables)
        {
            await ReadRowsAsync(connection, name, table, token);
        }

        return new DatabaseSnapshot(tables);
    }

    /// <summary>
    /// Says, a line each, what of an earlier snapshot is not here as it was: a table or a column that is gone,
    /// a row that is gone or reads differently, and a row that has come to a table that was there. A new table
    /// and a new column are what scripts are for, and are passed over. What a script converted on purpose is
    /// named in <paramref name="converted"/>, a table by its name and a column as <c>Table.Column</c>, and is not
    /// compared here: the script's own test says what became of it.
    /// </summary>
    public IReadOnlyList<string> DifferencesFrom(DatabaseSnapshot before, params string[] converted)
    {
        ArgumentNullException.ThrowIfNull(before);

        var differences = new List<string>();

        foreach (var (name, tableBefore) in before._tables.Where(table => !converted.Contains(table.Key)))
        {
            if (!_tables.TryGetValue(name, out var tableNow))
            {
                differences.Add($"The table {name} is gone.");
                continue;
            }

            var compared = tableBefore.Columns.FindAll(column => !converted.Contains($"{name}.{column}"));
            var kept = compared.FindAll(tableNow.Columns.Contains);
            var linesBefore = tableBefore.Rows.ConvertAll(row => Line(row, kept));
            var linesNow = tableNow.Rows.ConvertAll(row => Line(row, kept));

            differences.AddRange(compared.Except(kept).Select(column => $"The column {name}.{column} is gone."));
            differences.AddRange(OnlyIn(linesBefore, linesNow).Select(line => $"{name}: was there and is not: {line}"));
            differences.AddRange(OnlyIn(linesNow, linesBefore).Select(line => $"{name}: is there and was not: {line}"));
        }

        return differences;
    }

    private static async Task ReadRowsAsync(SqlConnection connection, string name, Table table, CancellationToken token)
    {
        // The names come from the database's own catalogue, and are bracketed as names.
        var sql = $"SELECT {string.Join(", ", table.Columns.Select(column => $"[{column}]"))} FROM dbo.[{name}]";

        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(token);

        while (await reader.ReadAsync(token))
        {
            var row = new Dictionary<string, string>();

            for (var index = 0; index < table.Columns.Count; index++)
            {
                row[table.Columns[index]] = Format(reader.GetValue(index));
            }

            table.Rows.Add(row);
        }
    }

    private static string Line(Dictionary<string, string> row, List<string> columns) =>
        string.Join(", ", columns.Select(column => $"{column}={row[column]}"));

    // The lines of one list that the other has not, a line that is there twice counting twice.
    private static List<string> OnlyIn(List<string> lines, List<string> others)
    {
        var left = others.ToList();

        return lines.FindAll(line => !left.Remove(line));
    }

    private static string Format(object value) => value switch
    {
        DBNull => "NULL",
        byte[] bytes => Convert.ToHexString(bytes),
        DateTime time => time.ToString("O", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? ""
    };

    private sealed record Table(List<string> Columns, List<Dictionary<string, string>> Rows);
}