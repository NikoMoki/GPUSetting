using Microsoft.Data.Sqlite;

namespace Companion.Storage;

/// <summary>
/// Manages the local SQLite database schema and connections.
/// </summary>
public class DatabaseContext : IDisposable
{
    private readonly string _connectionString;
    private bool _disposed;

    public DatabaseContext(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
            throw new ArgumentException("Database path must not be empty.", nameof(databasePath));

        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

        InitializeSchema();
    }

    public SqliteConnection CreateConnection() => new SqliteConnection(_connectionString);

    private void InitializeSchema()
    {
        using var connection = CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
PRAGMA journal_mode=WAL;

CREATE TABLE IF NOT EXISTS gpu_profiles (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    description TEXT,
    gpu_id TEXT NOT NULL,
    settings TEXT NOT NULL,
    created_at TEXT NOT NULL,
    modified_at TEXT NOT NULL,
    is_default INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS graphics_profiles (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    description TEXT,
    scene_id TEXT NOT NULL,
    quality_preset TEXT NOT NULL DEFAULT 'Medium',
    resolution_width INTEGER NOT NULL DEFAULT 1920,
    resolution_height INTEGER NOT NULL DEFAULT 1080,
    rendering_config TEXT NOT NULL DEFAULT '{}',
    created_at TEXT NOT NULL,
    modified_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS benchmark_results (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    mode TEXT NOT NULL DEFAULT 'Standard',
    gpu_id TEXT NOT NULL,
    scene_id TEXT NOT NULL,
    quality_preset TEXT NOT NULL,
    resolution_width INTEGER NOT NULL,
    resolution_height INTEGER NOT NULL,
    duration_seconds REAL NOT NULL,
    average_fps REAL,
    min_fps REAL,
    max_fps REAL,
    average_frame_time_ms REAL,
    avg_gpu_usage_percent REAL,
    avg_vram_usage_mb REAL,
    avg_temperature_c REAL,
    avg_core_clock_mhz REAL,
    avg_memory_clock_mhz REAL,
    avg_power_watt REAL,
    avg_fan_speed_percent REAL,
    started_at TEXT NOT NULL,
    completed_at TEXT,
    completed INTEGER NOT NULL DEFAULT 0,
    error_message TEXT,
    gpu_info TEXT,
    configuration_snapshot TEXT NOT NULL DEFAULT '{}'
);

CREATE TABLE IF NOT EXISTS benchmark_telemetry_samples (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    benchmark_id TEXT NOT NULL,
    timestamp TEXT NOT NULL,
    fps REAL,
    frame_time_ms REAL,
    gpu_usage_percent REAL,
    vram_usage_mb REAL,
    temperature_c REAL,
    core_clock_mhz REAL,
    power_watt REAL,
    FOREIGN KEY(benchmark_id) REFERENCES benchmark_results(id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS models (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    file_path TEXT NOT NULL,
    storage_id TEXT NOT NULL DEFAULT '',
    main_file_name TEXT NOT NULL DEFAULT '',
    format TEXT NOT NULL,
    file_size_bytes INTEGER NOT NULL,
    has_textures INTEGER NOT NULL DEFAULT 0,
    imported_at TEXT NOT NULL,
    preview_image_path TEXT
);

CREATE TABLE IF NOT EXISTS app_settings (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_benchmark_results_gpu ON benchmark_results(gpu_id);
CREATE INDEX IF NOT EXISTS idx_benchmark_results_started ON benchmark_results(started_at);
CREATE INDEX IF NOT EXISTS idx_telemetry_benchmark ON benchmark_telemetry_samples(benchmark_id, timestamp);
";
        cmd.ExecuteNonQuery();
        EnsureModelColumn(connection, "storage_id", "TEXT NOT NULL DEFAULT ''");
        EnsureModelColumn(connection, "main_file_name", "TEXT NOT NULL DEFAULT ''");
    }

    private static void EnsureModelColumn(SqliteConnection connection, string columnName, string definition)
    {
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "PRAGMA table_info(models)";
            using var reader = check.ExecuteReader();
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                    return;
            }
        }

        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE models ADD COLUMN {columnName} {definition}";
        alter.ExecuteNonQuery();
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
