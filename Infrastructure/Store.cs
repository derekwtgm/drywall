using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Drywall;

public record Entry(Guid Id, string Name, string Customer, DateTime Updated)
{
    public override string ToString() => $"{Name}    /    {Customer}    /    {Updated.ToLocalTime():yyyy-MM-dd HH:mm}";
}

// Connections are short-lived. PDF payloads use incremental blob I/O.
//
// Versions. PRAGMA user_version is the database schema version. Each project row
// also carries a record format number (projects.format). Opening an older
// database first copies it beside itself, then runs every pending migration in
// one transaction, then reloads every project before committing. Any failure
// rolls the whole upgrade back and leaves the database as it was.
public sealed class Store
{
    public const int Version = Migrations.Current;
    public const int Format = Migrations.Current;
    public const long MaxBytes = 512L * 1024 * 1024;
    public string FileName { get; }
    // Path of the copy made before the last upgrade, if this open upgraded the database.
    public string? UpgradeCopy { get; }
    public int UpgradedFrom { get; }

    internal static SqliteConnection Open(string path, bool readOnly = false)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Pooling = false,
            Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate
        }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "PRAGMA trusted_schema=OFF; PRAGMA foreign_keys=ON; PRAGMA synchronous=FULL;";
        cmd.ExecuteNonQuery();
        return db;
    }
    internal static SqliteCommand Command(SqliteConnection db, SqliteTransaction? tx, string sql, params object[] values)
    {
        var cmd = db.CreateCommand();
        cmd.CommandText = sql; cmd.Transaction = tx;
        for (int i = 0; i < values.Length; i++) cmd.Parameters.AddWithValue("$p" + i, values[i]);
        return cmd;
    }
    static SqliteCommand Command(SqliteConnection db, string sql, params object[] values) => Command(db, null, sql, values);
    internal static int SchemaVersion(SqliteConnection db, SqliteTransaction? tx = null)
    {
        using var version = Command(db, tx, "PRAGMA user_version");
        return (int)(long)version.ExecuteScalar()!;
    }
    static void Newer(int version) => Rules.Require(version <= Version,
        $"These projects were saved by a newer version of Drywall Estimator Pro (database version {version}; this copy reads up to {Version}). Install that version or newer. Nothing was changed.");
    static void Integrity(SqliteConnection db, SqliteTransaction? tx = null)
    {
        using var check = Command(db, tx, "PRAGMA quick_check");
        Rules.Require(check.ExecuteScalar()?.ToString() == "ok", "Database failed integrity check.");
    }
    static void Check(SqliteConnection db, SqliteTransaction? tx = null)
    {
        int version = SchemaVersion(db, tx);
        Newer(version);
        Rules.Require(version == Version, "Unsupported project database version.");
        Integrity(db, tx);
        using var columns = Command(db, tx, "SELECT p.id,p.name,p.customer,p.modified,p.data,p.format,d.id,d.sha,d.bytes FROM projects p LEFT JOIN drawings d ON d.project=p.id LIMIT 0");
        columns.ExecuteNonQuery();
        using var formats = Command(db, tx, "SELECT count(*) FROM projects WHERE format<>$p0", Format);
        Rules.Require((long)formats.ExecuteScalar()! == 0, "Some projects have an unsupported record format.");
    }
    public Store(string path) : this(path, Migrations.Steps, true) { }
    // Tests pass their own steps to prove a failed upgrade rolls back.
    internal Store(string path, IReadOnlyList<Migration> steps, bool safetyCopy)
    {
        FileName = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
        bool create = !File.Exists(FileName);
        using var db = Open(FileName);
        if (create)
        {
            using var cmd = Command(db, """
                BEGIN;
                CREATE TABLE projects(id TEXT PRIMARY KEY,name TEXT NOT NULL,customer TEXT NOT NULL,modified TEXT NOT NULL,data TEXT NOT NULL);
                CREATE TABLE drawing(project TEXT UNIQUE NOT NULL REFERENCES projects(id),sha TEXT NOT NULL,bytes BLOB NOT NULL);
                PRAGMA user_version=1;
                COMMIT;
                """);
            cmd.ExecuteNonQuery();
        }
        int from = SchemaVersion(db);
        Newer(from);
        Rules.Require(from >= 1, "This file is not a Drywall Estimator Pro project database.");
        if (from < Version)
        {
            Integrity(db);
            if (safetyCopy && !create)
            {
                UpgradeCopy = FileName + $".before-v{Version}-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.depbackup";
                using var copy = Open(UpgradeCopy);
                db.BackupDatabase(copy);
                Rules.Require(SchemaVersion(copy) == from, "Could not copy the database before upgrading. Nothing was changed.");
            }
            Upgrade(db, from, steps);
            UpgradedFrom = from;
        }
        Check(db);
    }
    static void Upgrade(SqliteConnection db, int from, IReadOnlyList<Migration> steps)
    {
        using var tx = db.BeginTransaction();
        try
        {
            int version = from;
            foreach (var step in steps.Where(s => s.To > from).OrderBy(s => s.To))
            {
                Rules.Require(step.To == version + 1, "Database migrations are out of order.");
                step.Apply(db, tx);
                using var set = Command(db, tx, $"PRAGMA user_version={step.To}");
                set.ExecuteNonQuery();
                version = step.To;
            }
            Rules.Require(version == Version, "No upgrade is available for this project database.");
            Check(db, tx);
            // Every project must still open and calculate before the upgrade is kept.
            var rows = new List<(Guid, string)>();
            using (var all = Command(db, tx, "SELECT id,data FROM projects"))
            using (var rd = all.ExecuteReader())
                while (rd.Read()) rows.Add((Guid.Parse(rd.GetString(0)), rd.GetString(1)));
            foreach (var (id, data) in rows) Parse(id, data, Stored(db, tx, id));
            tx.Commit();
        }
        catch (Exception ex)
        {
            tx.Rollback();
            throw new ArgumentException("The project database could not be upgraded, so it was left exactly as it was. " + ex.Message, ex);
        }
    }
    static HashSet<Guid> Stored(SqliteConnection db, SqliteTransaction? tx, Guid project)
    {
        using var cmd = Command(db, tx, "SELECT id FROM drawings WHERE project=$p0", project.ToString());
        using var rd = cmd.ExecuteReader();
        HashSet<Guid> ids = [];
        while (rd.Read()) ids.Add(Guid.Parse(rd.GetString(0)));
        return ids;
    }
    // Every drawing the project lists must be stored, and nothing else.
    static Project Parse(Guid id, string json, HashSet<Guid> stored)
    {
        var p = JsonSerializer.Deserialize<Project>(json) ?? throw new ArgumentException("Project record is empty.");
        Rules.Require(p.Id == id && stored.SetEquals(p.Drawings.Select(d => d.Id)), "Project and drawings do not match.");
        p.Calculate();
        return p;
    }
    public List<Entry> List()
    {
        using var db = Open(FileName, true);
        using var cmd = Command(db, "SELECT id,name,customer,modified FROM projects ORDER BY modified DESC");
        using var rd = cmd.ExecuteReader();
        List<Entry> rows = [];
        while (rd.Read()) rows.Add(new(Guid.Parse(rd.GetString(0)), rd.GetString(1), rd.GetString(2), DateTime.Parse(rd.GetString(3)).ToUniversalTime()));
        return rows;
    }
    public Project Load(Guid id)
    {
        using var db = Open(FileName, true);
        using var cmd = Command(db, "SELECT data,format FROM projects WHERE id=$p0", id.ToString());
        using var r = cmd.ExecuteReader();
        Rules.Require(r.Read(), "Project missing.");
        Rules.Require(r.GetInt32(1) == Format, "This project uses an unsupported record format.");
        return Parse(id, r.GetString(0), Stored(db, null, id));
    }
    // Saves the project. New drawings are passed with their streams. Stored drawings
    // the project no longer lists are deleted in the same transaction.
    public void Save(Project p, params (Guid Id, Stream Pdf)[] added)
    {
        p.Calculate();
        using var db = Open(FileName);
        using var tx = db.BeginTransaction();
        string key = p.Id.ToString();
        using var cmd = Command(db, tx, """
            INSERT INTO projects(id,name,customer,modified,data,format) VALUES($p0,$p1,$p2,$p3,$p4,$p5)
            ON CONFLICT(id) DO UPDATE SET name=$p1,customer=$p2,modified=$p3,data=$p4,format=$p5
            """, key, p.Name, p.Customer, DateTime.UtcNow.ToString("O"), JsonSerializer.Serialize(p), Format);
        cmd.ExecuteNonQuery();
        foreach (var (drawingId, pdf) in added)
        {
            Rules.Require(p.FindDrawing(drawingId) != null, "Add the drawing to the project before saving it.");
            Rules.Require(pdf.Length is > 4 and <= MaxBytes, "PDF must be 512 MiB or smaller.");
            pdf.Position = 0;
            var sha = Convert.ToHexString(SHA256.HashData(pdf));
            pdf.Position = 0;
            using var insert = Command(db, tx, "INSERT INTO drawings(id,project,sha,bytes) VALUES($p0,$p1,$p2,zeroblob($p3)); SELECT last_insert_rowid();",
                drawingId.ToString(), key, sha, pdf.Length);
            var row = (long)insert.ExecuteScalar()!;
            using var dest = new SqliteBlob(db, "drawings", "bytes", row, false);
            pdf.CopyTo(dest);
            Rules.Require(dest.Position == dest.Length, "PDF copy incomplete.");
        }
        var stored = Stored(db, tx, p.Id);
        foreach (var gone in stored.Where(g => p.FindDrawing(g) == null))
        {
            using var delete = Command(db, tx, "DELETE FROM drawings WHERE id=$p0 AND project=$p1", gone.ToString(), key);
            delete.ExecuteNonQuery();
        }
        Rules.Require(Stored(db, tx, p.Id).SetEquals(p.Drawings.Select(d => d.Id)), "Drawing missing or already linked.");
        tx.Commit();
    }
    public void Extract(Guid project, Guid drawing, Stream output)
    {
        using var db = Open(FileName, true);
        using var cmd = Command(db, "SELECT rowid,sha FROM drawings WHERE project=$p0 AND id=$p1", project.ToString(), drawing.ToString());
        using var rd = cmd.ExecuteReader();
        Rules.Require(rd.Read(), "Drawing missing.");
        using var blob = new SqliteBlob(db, "drawings", "bytes", rd.GetInt64(0), true);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[81920];
        int n;
        while ((n = blob.Read(buffer)) > 0) { hash.AppendData(buffer, 0, n); output.Write(buffer, 0, n); }
        Rules.Require(Convert.ToHexString(hash.GetHashAndReset()) == rd.GetString(1), "Drawing checksum mismatch.");
    }
    // Replaces an existing file at path only after the new backup is complete and checked.
    public void Backup(string path) => SafeFile.Write(path, temp =>
    {
        using var source = Open(FileName, true);
        using var dest = Open(temp);
        source.BackupDatabase(dest); Check(dest);
    }, FileName);
    // Accepts backups from this version or any older version. Older backups are
    // upgraded and fully checked before they replace the current database.
    public static string Restore(string source, string target)
    {
        Rules.Require(File.Exists(source) && !Path.GetFullPath(source).Equals(Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase), "Select a separate backup.");
        var temp = target + "." + Guid.NewGuid() + ".new";
        string rollback = target + "." + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + ".depbackup";
        try
        {
            using (var src = Open(source, true))
            using (var dst = Open(temp))
            {
                int version = SchemaVersion(src);
                Newer(version);
                Rules.Require(version >= 1, "This file is not a Drywall Estimator Pro backup.");
                Integrity(src);
                src.BackupDatabase(dst);
            }
            var candidate = new Store(temp, Migrations.Steps, false);
            foreach (var row in candidate.List())
            {
                foreach (var d in candidate.Load(row.Id).Drawings) candidate.Extract(row.Id, d.Id, Stream.Null);
            }
            foreach (var suffix in new[] { "-wal", "-shm", "-journal" })
                Rules.Require(!File.Exists(target + suffix), "Close all copies and recover the SQLite journal before replacing this database.");
            if (File.Exists(target)) File.Replace(temp, target, rollback);
            else File.Move(temp, target);
            return rollback;
        }
        finally { File.Delete(temp); }
    }
}
