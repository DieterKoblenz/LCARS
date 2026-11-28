using Microsoft.Data.Sqlite;

namespace LcarsHome.Core.Data;

/// <summary>
/// A single local SQLite file replaces the MySQL server the original software needed.
/// </summary>
public sealed class LcarsDatabase
{
    private const int SchemaVersion = 2;

    public string ConnectionString { get; }

    public LcarsDatabase(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            // Pooling keeps a handle open after use; disable it so the file can be copied or deleted freely.
            Pooling = false,
        }.ToString();

        Migrate();
    }

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LcarsHome", "lcars.db");

    public SqliteConnection Open()
    {
        var c = new SqliteConnection(ConnectionString);
        c.Open();
        return c;
    }

    private void Migrate()
    {
        using var c = Open();
        using var get = c.CreateCommand();
        get.CommandText = "PRAGMA user_version;";
        var version = Convert.ToInt32(get.ExecuteScalar());
        if (version >= SchemaVersion)
            return;

        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        if (version < 1)
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS agenda (
                    id            INTEGER PRIMARY KEY AUTOINCREMENT,
                    description   TEXT    NOT NULL,
                    start_ticks   INTEGER NOT NULL,
                    duration_ticks INTEGER NOT NULL,
                    recurrence    INTEGER NOT NULL DEFAULT 0,
                    alarm_minutes INTEGER NULL,
                    color         INTEGER NOT NULL DEFAULT 0
                );
                CREATE INDEX IF NOT EXISTS ix_agenda_start ON agenda(start_ticks);

                CREATE TABLE IF NOT EXISTS notes (
                    id            INTEGER PRIMARY KEY AUTOINCREMENT,
                    text          TEXT    NOT NULL,
                    updated_ticks INTEGER NOT NULL
                );

                CREATE TABLE IF NOT EXISTS groceries (
                    name  TEXT    NOT NULL COLLATE NOCASE PRIMARY KEY,
                    count INTEGER NOT NULL
                );

                CREATE TABLE IF NOT EXISTS groceries_history (
                    name            TEXT    NOT NULL COLLATE NOCASE PRIMARY KEY,
                    times_used      INTEGER NOT NULL,
                    last_used_ticks INTEGER NOT NULL
                );
                """;
            cmd.ExecuteNonQuery();
        }
        if (version < 2)
        {
            // Version 2 brings back the original's three shopping lists (the `list` column of Gluon).
            cmd.CommandText = """
                CREATE TABLE groceries_v2 (
                    name  TEXT    NOT NULL COLLATE NOCASE,
                    list  INTEGER NOT NULL DEFAULT 0,
                    count INTEGER NOT NULL,
                    PRIMARY KEY (name, list)
                );
                INSERT INTO groceries_v2 (name, list, count) SELECT name, 0, count FROM groceries;
                DROP TABLE groceries;
                ALTER TABLE groceries_v2 RENAME TO groceries;
                """;
            cmd.ExecuteNonQuery();
        }
        cmd.CommandText = $"PRAGMA user_version = {SchemaVersion};";
        cmd.ExecuteNonQuery();
        tx.Commit();
    }
}
