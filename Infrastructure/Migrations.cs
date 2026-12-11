using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;

namespace Drywall;

// One upgrade step from database version To-1 to To. Steps work on the stored
// JSON text directly, never on today's C# types, so each step keeps meaning
// exactly what it meant when it was written. Never edit a released step: add a
// new one and raise Current.
public sealed record Migration(int To, string Name, Action<SqliteConnection, SqliteTransaction> Apply);

public static class Migrations
{
    public const int Current = 2;
    public static readonly IReadOnlyList<Migration> Steps =
    [
        new(2, "Record format number; production per person per week", ToVersion2),
    ];

    // 0.2.0 (version 1) -> 0.2.1 (version 2)
    // • Adds projects.format, the record format number, and sets it to 2.
    // • Profile.Low and Profile.High were square feet per crew-week, so crew size
    //   had no effect. They become LowPerPerson and HighPerPerson: the old value
    //   divided by the saved crew size, rounded to 0.01 sq ft. The schedule shown
    //   for an upgraded project is unchanged apart from that rounding.
    internal static void ToVersion2(SqliteConnection db, SqliteTransaction tx)
    {
        using (var alter = Store.Command(db, tx, "ALTER TABLE projects ADD COLUMN format INTEGER NOT NULL DEFAULT 1"))
            alter.ExecuteNonQuery();
        var rows = new List<(string Id, string Data)>();
        using (var read = Store.Command(db, tx, "SELECT id,data FROM projects"))
        using (var rd = read.ExecuteReader())
            while (rd.Read()) rows.Add((rd.GetString(0), rd.GetString(1)));
        foreach (var (id, data) in rows)
        {
            var project = JsonNode.Parse(data) as JsonObject ?? throw new ArgumentException($"Project {id} is not readable.");
            if (project["Profile"] is JsonObject profile)
            {
                int crew = profile["Crew"]?.GetValue<int>() ?? 2;
                Rules.Require(crew > 0, $"Project {id} has an invalid crew size.");
                decimal? PerPerson(string key) =>
                    profile[key] is JsonNode n ? decimal.Round(n.GetValue<decimal>() / crew, 2, MidpointRounding.AwayFromZero) : null;
                var low = PerPerson("Low");
                var high = PerPerson("High");
                profile.Remove("Low"); profile.Remove("High");
                profile["LowPerPerson"] = low;
                profile["HighPerPerson"] = high;
            }
            using var write = Store.Command(db, tx, "UPDATE projects SET data=$p1, format=2 WHERE id=$p0", id, project.ToJsonString());
            write.ExecuteNonQuery();
        }
    }
}
