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
    public const int Current = 3;
    public static readonly IReadOnlyList<Migration> Steps =
    [
        new(2, "Record format number; production per person per week", ToVersion2),
        new(3, "Several drawings per project; scales and traces keyed by drawing; units", ToVersion3),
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

    // 0.2.1 (version 2) -> 0.3.0 (version 3)
    // • The single drawing table (one PDF per project) becomes drawings, keyed by
    //   its own id. Bytes and checksums are copied unchanged.
    // • Project JSON: "Drawing" (file name) and "Pages" become one entry in
    //   "Drawings"; "Scales" (page -> calibration) becomes a list of whole-page
    //   scales for that drawing; every trace gets "Drawing" and "Review": false;
    //   "Units" is set to imperial (0), which is how 0.2.x displayed everything.
    // Measurements, calibrations, prices and terms are not changed.
    internal static void ToVersion3(SqliteConnection db, SqliteTransaction tx)
    {
        void Run(string sql, params object[] values)
        {
            using var c = Store.Command(db, tx, sql, values);
            c.ExecuteNonQuery();
        }
        Run("CREATE TABLE drawings(id TEXT PRIMARY KEY,project TEXT NOT NULL REFERENCES projects(id),sha TEXT NOT NULL,bytes BLOB NOT NULL)");
        Run("CREATE INDEX drawings_project ON drawings(project)");
        var rows = new List<(string Id, string Data)>();
        using (var read = Store.Command(db, tx, "SELECT id,data FROM projects"))
        using (var rd = read.ExecuteReader())
            while (rd.Read()) rows.Add((rd.GetString(0), rd.GetString(1)));
        foreach (var (id, data) in rows)
        {
            var project = JsonNode.Parse(data) as JsonObject ?? throw new ArgumentException($"Project {id} is not readable.");
            int pages = project["Pages"]?.GetValue<int>() ?? 0;
            string? name = project["Drawing"]?.GetValue<string>();
            long stored;
            using (var count = Store.Command(db, tx, "SELECT count(*) FROM drawing WHERE project=$p0", id))
                stored = (long)count.ExecuteScalar()!;
            Rules.Require(stored == (pages > 0 ? 1 : 0), $"Project {id} and its drawing do not match.");
            var drawings = new JsonArray();
            var scales = new JsonArray();
            string drawingId = Guid.NewGuid().ToString();
            if (pages > 0)
            {
                drawings.Add(new JsonObject
                {
                    ["Id"] = drawingId, ["Name"] = name ?? "Drawing.pdf", ["Pages"] = pages,
                    ["Revision"] = 1, ["Replaces"] = null, ["Superseded"] = false
                });
                Run("INSERT INTO drawings(id,project,sha,bytes) SELECT $p0,project,sha,bytes FROM drawing WHERE project=$p1", drawingId, id);
                if (project["Scales"] is JsonObject old)
                    foreach (var (page, calibration) in old.OrderBy(kv => int.Parse(kv.Key)))
                    {
                        var cal = (JsonObject)calibration!.DeepClone();
                        cal.Remove("Factor");
                        cal["Ratio"] = null;
                        scales.Add(new JsonObject
                        {
                            ["Id"] = Guid.NewGuid().ToString(), ["Drawing"] = drawingId, ["Page"] = int.Parse(page), ["Name"] = "Page",
                            ["Calibration"] = cal, ["From"] = null, ["To"] = null, ["Review"] = false
                        });
                    }
            }
            else Rules.Require(project["Scales"] is not JsonObject o || o.Count == 0, $"Project {id} has a scale but no drawing.");
            if (project["Traces"] is JsonArray traces)
                foreach (var t in traces.OfType<JsonObject>())
                {
                    Rules.Require(pages > 0, $"Project {id} has measurements but no drawing.");
                    t["Drawing"] = drawingId;
                    t["Review"] = false;
                }
            project.Remove("Drawing"); project.Remove("Pages"); project.Remove("Scales");
            project["Units"] = 0;
            project["Drawings"] = drawings;
            project["Scales"] = scales;
            Run("UPDATE projects SET data=$p1, format=3 WHERE id=$p0", id, project.ToJsonString());
        }
        Run("DROP TABLE drawing");
    }
}
