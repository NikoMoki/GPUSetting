using Microsoft.Data.Sqlite;
using System.Text.Json;
using Companion.Storage.Models;

namespace Companion.Storage.Repositories;

public class GpuProfileRepository
{
    private readonly DatabaseContext _db;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public GpuProfileRepository(DatabaseContext db) => _db = db;

    public List<GpuProfile> GetAll()
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id, name, description, gpu_id, settings, created_at, modified_at, is_default FROM gpu_profiles ORDER BY name";
        using var reader = cmd.ExecuteReader();
        var list = new List<GpuProfile>();
        while (reader.Read())
        {
            list.Add(ReadProfile(reader));
        }
        return list;
    }

    public GpuProfile? GetById(string id)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id, name, description, gpu_id, settings, created_at, modified_at, is_default FROM gpu_profiles WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadProfile(reader) : null;
    }

    public void Add(GpuProfile profile)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO gpu_profiles (id, name, description, gpu_id, settings, created_at, modified_at, is_default)
VALUES (@id, @name, @description, @gpu_id, @settings, @created_at, @modified_at, @is_default)";
        AddParameters(cmd, profile);
        cmd.ExecuteNonQuery();
    }

    public void Update(GpuProfile profile)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
UPDATE gpu_profiles SET name = @name, description = @description, gpu_id = @gpu_id,
    settings = @settings, modified_at = @modified_at, is_default = @is_default
WHERE id = @id";
        AddParameters(cmd, profile);
        cmd.ExecuteNonQuery();
    }

    public void Delete(string id)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM gpu_profiles WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    private static GpuProfile ReadProfile(SqliteDataReader reader)
    {
        var settingsJson = reader.GetString(reader.GetOrdinal("settings"));
        var settings = JsonSerializer.Deserialize<GpuSettings>(settingsJson, JsonOpts) ?? new GpuSettings();
        return new GpuProfile
        {
            Id = reader.GetString(reader.GetOrdinal("id")),
            Name = reader.GetString(reader.GetOrdinal("name")),
            Description = reader.IsDBNull(reader.GetOrdinal("description")) ? null : reader.GetString(reader.GetOrdinal("description")),
            GpuId = reader.GetString(reader.GetOrdinal("gpu_id")),
            Settings = settings,
            CreatedAt = DateTime.Parse(reader.GetString(reader.GetOrdinal("created_at")), null, System.Globalization.DateTimeStyles.RoundtripKind),
            ModifiedAt = DateTime.Parse(reader.GetString(reader.GetOrdinal("modified_at")), null, System.Globalization.DateTimeStyles.RoundtripKind),
            IsDefault = reader.GetBoolean(reader.GetOrdinal("is_default"))
        };
    }

    private static void AddParameters(SqliteCommand cmd, GpuProfile p)
    {
        cmd.Parameters.AddWithValue("@id", p.Id);
        cmd.Parameters.AddWithValue("@name", p.Name);
        cmd.Parameters.AddWithValue("@description", (object?)p.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@gpu_id", p.GpuId);
        cmd.Parameters.AddWithValue("@settings", JsonSerializer.Serialize(p.Settings, JsonOpts));
        cmd.Parameters.AddWithValue("@created_at", p.CreatedAt.ToString("o"));
        cmd.Parameters.AddWithValue("@modified_at", p.ModifiedAt.ToString("o"));
        cmd.Parameters.AddWithValue("@is_default", p.IsDefault ? 1 : 0);
    }
}

public class GraphicsProfileRepository
{
    private readonly DatabaseContext _db;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public GraphicsProfileRepository(DatabaseContext db) => _db = db;

    public List<GraphicsProfile> GetAll()
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id, name, description, scene_id, quality_preset, resolution_width, resolution_height, rendering_config, created_at, modified_at FROM graphics_profiles ORDER BY name";
        using var reader = cmd.ExecuteReader();
        var list = new List<GraphicsProfile>();
        while (reader.Read())
        {
            list.Add(ReadProfile(reader));
        }
        return list;
    }

    public GraphicsProfile? GetById(string id)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id, name, description, scene_id, quality_preset, resolution_width, resolution_height, rendering_config, created_at, modified_at FROM graphics_profiles WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadProfile(reader) : null;
    }

    public void Add(GraphicsProfile profile)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO graphics_profiles (id, name, description, scene_id, quality_preset, resolution_width, resolution_height, rendering_config, created_at, modified_at)
VALUES (@id, @name, @description, @scene_id, @quality_preset, @resolution_width, @resolution_height, @rendering_config, @created_at, @modified_at)";
        AddParameters(cmd, profile);
        cmd.ExecuteNonQuery();
    }

    public void Update(GraphicsProfile profile)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
UPDATE graphics_profiles SET name = @name, description = @description, scene_id = @scene_id,
    quality_preset = @quality_preset, resolution_width = @resolution_width,
    resolution_height = @resolution_height, rendering_config = @rendering_config,
    modified_at = @modified_at WHERE id = @id";
        AddParameters(cmd, profile);
        cmd.ExecuteNonQuery();
    }

    public void Delete(string id)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM graphics_profiles WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    private static GraphicsProfile ReadProfile(SqliteDataReader reader)
    {
        var configJson = reader.GetString(reader.GetOrdinal("rendering_config"));
        var config = JsonSerializer.Deserialize<Dictionary<string, object>>(configJson, JsonOpts) ?? new Dictionary<string, object>();
        return new GraphicsProfile
        {
            Id = reader.GetString(reader.GetOrdinal("id")),
            Name = reader.GetString(reader.GetOrdinal("name")),
            Description = reader.IsDBNull(reader.GetOrdinal("description")) ? null : reader.GetString(reader.GetOrdinal("description")),
            SceneId = reader.GetString(reader.GetOrdinal("scene_id")),
            QualityPreset = reader.GetString(reader.GetOrdinal("quality_preset")),
            ResolutionWidth = reader.GetInt32(reader.GetOrdinal("resolution_width")),
            ResolutionHeight = reader.GetInt32(reader.GetOrdinal("resolution_height")),
            RenderingConfig = config,
            CreatedAt = DateTime.Parse(reader.GetString(reader.GetOrdinal("created_at")), null, System.Globalization.DateTimeStyles.RoundtripKind),
            ModifiedAt = DateTime.Parse(reader.GetString(reader.GetOrdinal("modified_at")), null, System.Globalization.DateTimeStyles.RoundtripKind)
        };
    }

    private static void AddParameters(SqliteCommand cmd, GraphicsProfile p)
    {
        cmd.Parameters.AddWithValue("@id", p.Id);
        cmd.Parameters.AddWithValue("@name", p.Name);
        cmd.Parameters.AddWithValue("@description", (object?)p.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@scene_id", p.SceneId);
        cmd.Parameters.AddWithValue("@quality_preset", p.QualityPreset);
        cmd.Parameters.AddWithValue("@resolution_width", p.ResolutionWidth);
        cmd.Parameters.AddWithValue("@resolution_height", p.ResolutionHeight);
        cmd.Parameters.AddWithValue("@rendering_config", JsonSerializer.Serialize(p.RenderingConfig, JsonOpts));
        cmd.Parameters.AddWithValue("@created_at", p.CreatedAt.ToString("o"));
        cmd.Parameters.AddWithValue("@modified_at", p.ModifiedAt.ToString("o"));
    }
}

public class BenchmarkRepository
{
    private readonly DatabaseContext _db;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public BenchmarkRepository(DatabaseContext db) => _db = db;

    public List<BenchmarkResult> GetAll()
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
SELECT id, name, mode, gpu_id, scene_id, quality_preset, resolution_width, resolution_height,
       duration_seconds, average_fps, min_fps, max_fps, average_frame_time_ms,
       avg_gpu_usage_percent, avg_vram_usage_mb, avg_temperature_c, avg_core_clock_mhz,
       avg_memory_clock_mhz, avg_power_watt, avg_fan_speed_percent, started_at,
       completed_at, completed, error_message, gpu_info, configuration_snapshot
FROM benchmark_results ORDER BY started_at DESC";
        using var reader = cmd.ExecuteReader();
        var list = new List<BenchmarkResult>();
        while (reader.Read())
        {
            list.Add(ReadResult(reader));
        }
        return list;
    }

    public BenchmarkResult? GetById(string id)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
SELECT id, name, mode, gpu_id, scene_id, quality_preset, resolution_width, resolution_height,
       duration_seconds, average_fps, min_fps, max_fps, average_frame_time_ms,
       avg_gpu_usage_percent, avg_vram_usage_mb, avg_temperature_c, avg_core_clock_mhz,
       avg_memory_clock_mhz, avg_power_watt, avg_fan_speed_percent, started_at,
       completed_at, completed, error_message, gpu_info, configuration_snapshot
FROM benchmark_results WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadResult(reader) : null;
    }

    public void Add(BenchmarkResult result)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO benchmark_results (id, name, mode, gpu_id, scene_id, quality_preset,
    resolution_width, resolution_height, duration_seconds, average_fps, min_fps,
    max_fps, average_frame_time_ms, avg_gpu_usage_percent, avg_vram_usage_mb,
    avg_temperature_c, avg_core_clock_mhz, avg_memory_clock_mhz, avg_power_watt,
    avg_fan_speed_percent, started_at, completed_at, completed, error_message,
    gpu_info, configuration_snapshot)
VALUES (@id, @name, @mode, @gpu_id, @scene_id, @quality_preset, @resolution_width,
    @resolution_height, @duration_seconds, @average_fps, @min_fps, @max_fps,
    @average_frame_time_ms, @avg_gpu_usage_percent, @avg_vram_usage_mb,
    @avg_temperature_c, @avg_core_clock_mhz, @avg_memory_clock_mhz, @avg_power_watt,
    @avg_fan_speed_percent, @started_at, @completed_at, @completed, @error_message,
    @gpu_info, @configuration_snapshot)";
        AddParameters(cmd, result);
        cmd.ExecuteNonQuery();
    }

    public void Update(BenchmarkResult result)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
UPDATE benchmark_results SET name = @name, mode = @mode, gpu_id = @gpu_id, scene_id = @scene_id,
    quality_preset = @quality_preset, resolution_width = @resolution_width,
    resolution_height = @resolution_height, duration_seconds = @duration_seconds,
    average_fps = @average_fps, min_fps = @min_fps, max_fps = @max_fps,
    average_frame_time_ms = @average_frame_time_ms, avg_gpu_usage_percent = @avg_gpu_usage_percent,
    avg_vram_usage_mb = @avg_vram_usage_mb, avg_temperature_c = @avg_temperature_c,
    avg_core_clock_mhz = @avg_core_clock_mhz, avg_memory_clock_mhz = @avg_memory_clock_mhz,
    avg_power_watt = @avg_power_watt, avg_fan_speed_percent = @avg_fan_speed_percent,
    completed_at = @completed_at, completed = @completed, error_message = @error_message,
    configuration_snapshot = @configuration_snapshot WHERE id = @id";
        AddParameters(cmd, result);
        cmd.ExecuteNonQuery();
    }

    public void Delete(string id)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM benchmark_results WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    public List<BenchmarkTelemetrySample> GetTelemetrySamples(string benchmarkId)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
SELECT benchmark_id, timestamp, fps, frame_time_ms, gpu_usage_percent, vram_usage_mb,
       temperature_c, core_clock_mhz, power_watt
FROM benchmark_telemetry_samples
WHERE benchmark_id = @benchmarkId ORDER BY timestamp";
        cmd.Parameters.AddWithValue("@benchmarkId", benchmarkId);
        using var reader = cmd.ExecuteReader();
        var list = new List<BenchmarkTelemetrySample>();
        while (reader.Read())
        {
            list.Add(new BenchmarkTelemetrySample
            {
                BenchmarkId = reader.GetString(reader.GetOrdinal("benchmark_id")),
                Timestamp = DateTime.Parse(reader.GetString(reader.GetOrdinal("timestamp")), null, System.Globalization.DateTimeStyles.RoundtripKind),
                Fps = reader.IsDBNull(reader.GetOrdinal("fps")) ? null : reader.GetDouble(reader.GetOrdinal("fps")),
                FrameTimeMs = reader.IsDBNull(reader.GetOrdinal("frame_time_ms")) ? null : reader.GetDouble(reader.GetOrdinal("frame_time_ms")),
                GpuUsagePercent = reader.IsDBNull(reader.GetOrdinal("gpu_usage_percent")) ? null : reader.GetDouble(reader.GetOrdinal("gpu_usage_percent")),
                VramUsageMb = reader.IsDBNull(reader.GetOrdinal("vram_usage_mb")) ? null : reader.GetDouble(reader.GetOrdinal("vram_usage_mb")),
                TemperatureC = reader.IsDBNull(reader.GetOrdinal("temperature_c")) ? null : reader.GetDouble(reader.GetOrdinal("temperature_c")),
                CoreClockMhz = reader.IsDBNull(reader.GetOrdinal("core_clock_mhz")) ? null : reader.GetDouble(reader.GetOrdinal("core_clock_mhz")),
                PowerWatt = reader.IsDBNull(reader.GetOrdinal("power_watt")) ? null : reader.GetDouble(reader.GetOrdinal("power_watt"))
            });
        }
        return list;
    }

    public void AddTelemetrySample(BenchmarkTelemetrySample sample)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO benchmark_telemetry_samples (benchmark_id, timestamp, fps, frame_time_ms,
    gpu_usage_percent, vram_usage_mb, temperature_c, core_clock_mhz, power_watt)
VALUES (@benchmark_id, @timestamp, @fps, @frame_time_ms, @gpu_usage_percent,
    @vram_usage_mb, @temperature_c, @core_clock_mhz, @power_watt)";
        cmd.Parameters.AddWithValue("@benchmark_id", sample.BenchmarkId);
        cmd.Parameters.AddWithValue("@timestamp", sample.Timestamp.ToString("o"));
        cmd.Parameters.AddWithValue("@fps", (object?)sample.Fps ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@frame_time_ms", (object?)sample.FrameTimeMs ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@gpu_usage_percent", (object?)sample.GpuUsagePercent ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@vram_usage_mb", (object?)sample.VramUsageMb ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@temperature_c", (object?)sample.TemperatureC ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@core_clock_mhz", (object?)sample.CoreClockMhz ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@power_watt", (object?)sample.PowerWatt ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    private static BenchmarkResult ReadResult(SqliteDataReader reader)
    {
        var configJson = reader.IsDBNull(reader.GetOrdinal("configuration_snapshot"))
            ? "{}"
            : reader.GetString(reader.GetOrdinal("configuration_snapshot"));
        var gpuInfoJson = reader.IsDBNull(reader.GetOrdinal("gpu_info"))
            ? "{}"
            : reader.GetString(reader.GetOrdinal("gpu_info"));
        var configurationSnapshot =
            JsonSerializer.Deserialize<Dictionary<string, string>>(configJson, JsonOpts) ?? new();

        return new BenchmarkResult
        {
            Id = reader.GetString(reader.GetOrdinal("id")),
            Name = reader.GetString(reader.GetOrdinal("name")),
            Mode = reader.GetString(reader.GetOrdinal("mode")),
            GpuId = reader.GetString(reader.GetOrdinal("gpu_id")),
            ModelId = configurationSnapshot.TryGetValue("model_id", out var modelId) && modelId.Length > 0
                ? modelId
                : null,
            SceneId = reader.GetString(reader.GetOrdinal("scene_id")),
            QualityPreset = reader.GetString(reader.GetOrdinal("quality_preset")),
            ResolutionWidth = reader.GetInt32(reader.GetOrdinal("resolution_width")),
            ResolutionHeight = reader.GetInt32(reader.GetOrdinal("resolution_height")),
            DurationSeconds = reader.GetDouble(reader.GetOrdinal("duration_seconds")),
            AverageFps = reader.IsDBNull(reader.GetOrdinal("average_fps")) ? null : reader.GetDouble(reader.GetOrdinal("average_fps")),
            MinFps = reader.IsDBNull(reader.GetOrdinal("min_fps")) ? null : reader.GetDouble(reader.GetOrdinal("min_fps")),
            MaxFps = reader.IsDBNull(reader.GetOrdinal("max_fps")) ? null : reader.GetDouble(reader.GetOrdinal("max_fps")),
            AverageFrameTimeMs = reader.IsDBNull(reader.GetOrdinal("average_frame_time_ms")) ? null : reader.GetDouble(reader.GetOrdinal("average_frame_time_ms")),
            AvgGpuUsagePercent = reader.IsDBNull(reader.GetOrdinal("avg_gpu_usage_percent")) ? null : reader.GetDouble(reader.GetOrdinal("avg_gpu_usage_percent")),
            AvgVramUsageMb = reader.IsDBNull(reader.GetOrdinal("avg_vram_usage_mb")) ? null : reader.GetDouble(reader.GetOrdinal("avg_vram_usage_mb")),
            AvgTemperatureC = reader.IsDBNull(reader.GetOrdinal("avg_temperature_c")) ? null : reader.GetDouble(reader.GetOrdinal("avg_temperature_c")),
            AvgCoreClockMhz = reader.IsDBNull(reader.GetOrdinal("avg_core_clock_mhz")) ? null : reader.GetDouble(reader.GetOrdinal("avg_core_clock_mhz")),
            AvgMemoryClockMhz = reader.IsDBNull(reader.GetOrdinal("avg_memory_clock_mhz")) ? null : reader.GetDouble(reader.GetOrdinal("avg_memory_clock_mhz")),
            AvgPowerWatt = reader.IsDBNull(reader.GetOrdinal("avg_power_watt")) ? null : reader.GetDouble(reader.GetOrdinal("avg_power_watt")),
            AvgFanSpeedPercent = reader.IsDBNull(reader.GetOrdinal("avg_fan_speed_percent")) ? null : reader.GetDouble(reader.GetOrdinal("avg_fan_speed_percent")),
            StartedAt = DateTime.Parse(reader.GetString(reader.GetOrdinal("started_at")), null, System.Globalization.DateTimeStyles.RoundtripKind),
            CompletedAt = reader.IsDBNull(reader.GetOrdinal("completed_at")) ? null : DateTime.Parse(reader.GetString(reader.GetOrdinal("completed_at")), null, System.Globalization.DateTimeStyles.RoundtripKind),
            Completed = reader.GetBoolean(reader.GetOrdinal("completed")),
            ErrorMessage = reader.IsDBNull(reader.GetOrdinal("error_message")) ? null : reader.GetString(reader.GetOrdinal("error_message")),
            ConfigurationSnapshot = configurationSnapshot,
            GpuInfo = string.IsNullOrWhiteSpace(gpuInfoJson) || gpuInfoJson == "{}"
                ? null
                : JsonSerializer.Deserialize<GpuInfo>(gpuInfoJson, JsonOpts)
        };
    }

    private static void AddParameters(SqliteCommand cmd, BenchmarkResult r)
    {
        cmd.Parameters.AddWithValue("@id", r.Id);
        cmd.Parameters.AddWithValue("@name", r.Name);
        cmd.Parameters.AddWithValue("@mode", r.Mode);
        cmd.Parameters.AddWithValue("@gpu_id", r.GpuId);
        cmd.Parameters.AddWithValue("@scene_id", r.SceneId);
        cmd.Parameters.AddWithValue("@quality_preset", r.QualityPreset);
        cmd.Parameters.AddWithValue("@resolution_width", r.ResolutionWidth);
        cmd.Parameters.AddWithValue("@resolution_height", r.ResolutionHeight);
        cmd.Parameters.AddWithValue("@duration_seconds", r.DurationSeconds);
        cmd.Parameters.AddWithValue("@average_fps", (object?)r.AverageFps ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@min_fps", (object?)r.MinFps ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@max_fps", (object?)r.MaxFps ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@average_frame_time_ms", (object?)r.AverageFrameTimeMs ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@avg_gpu_usage_percent", (object?)r.AvgGpuUsagePercent ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@avg_vram_usage_mb", (object?)r.AvgVramUsageMb ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@avg_temperature_c", (object?)r.AvgTemperatureC ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@avg_core_clock_mhz", (object?)r.AvgCoreClockMhz ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@avg_memory_clock_mhz", (object?)r.AvgMemoryClockMhz ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@avg_power_watt", (object?)r.AvgPowerWatt ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@avg_fan_speed_percent", (object?)r.AvgFanSpeedPercent ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@started_at", r.StartedAt.ToString("o"));
        cmd.Parameters.AddWithValue("@completed_at", (object?)r.CompletedAt?.ToString("o") ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@completed", r.Completed ? 1 : 0);
        cmd.Parameters.AddWithValue("@error_message", (object?)r.ErrorMessage ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@gpu_info", r.GpuInfo == null ? "{}" : JsonSerializer.Serialize(r.GpuInfo, JsonOpts));
        cmd.Parameters.AddWithValue("@configuration_snapshot", JsonSerializer.Serialize(r.ConfigurationSnapshot, JsonOpts));
    }
}

public class ModelRepository
{
    private readonly DatabaseContext _db;

    public ModelRepository(DatabaseContext db) => _db = db;

    public List<ModelInfo> GetAll()
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id, name, file_path, storage_id, main_file_name, format, file_size_bytes, has_textures, imported_at, preview_image_path FROM models ORDER BY name";
        using var reader = cmd.ExecuteReader();
        var list = new List<ModelInfo>();
        while (reader.Read())
        {
            list.Add(new ModelInfo
            {
                Id = reader.GetString(reader.GetOrdinal("id")),
                Name = reader.GetString(reader.GetOrdinal("name")),
                LegacyFilePath = reader.GetString(reader.GetOrdinal("file_path")),
                StorageId = reader.GetString(reader.GetOrdinal("storage_id")),
                MainFileName = reader.GetString(reader.GetOrdinal("main_file_name")),
                Format = reader.GetString(reader.GetOrdinal("format")),
                FileSizeBytes = reader.GetInt64(reader.GetOrdinal("file_size_bytes")),
                HasTextures = reader.GetBoolean(reader.GetOrdinal("has_textures")),
                ImportedAt = DateTime.Parse(reader.GetString(reader.GetOrdinal("imported_at")), null, System.Globalization.DateTimeStyles.RoundtripKind),
                PreviewImagePath = reader.IsDBNull(reader.GetOrdinal("preview_image_path")) ? null : reader.GetString(reader.GetOrdinal("preview_image_path"))
            });
        }
        return list;
    }

    public ModelInfo? GetById(string id)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id, name, file_path, storage_id, main_file_name, format, file_size_bytes, has_textures, imported_at, preview_image_path FROM models WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadModel(reader) : null;
    }

    public void Add(ModelInfo model)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO models (id, name, file_path, storage_id, main_file_name, format, file_size_bytes, has_textures, imported_at, preview_image_path)
VALUES (@id, @name, @file_path, @storage_id, @main_file_name, @format, @file_size_bytes, @has_textures, @imported_at, @preview_image_path)";
        cmd.Parameters.AddWithValue("@id", model.Id);
        cmd.Parameters.AddWithValue("@name", model.Name);
        cmd.Parameters.AddWithValue("@file_path", model.MainFileName);
        cmd.Parameters.AddWithValue("@storage_id", model.StorageId);
        cmd.Parameters.AddWithValue("@main_file_name", model.MainFileName);
        cmd.Parameters.AddWithValue("@format", model.Format);
        cmd.Parameters.AddWithValue("@file_size_bytes", model.FileSizeBytes);
        cmd.Parameters.AddWithValue("@has_textures", model.HasTextures ? 1 : 0);
        cmd.Parameters.AddWithValue("@imported_at", model.ImportedAt.ToString("o"));
        cmd.Parameters.AddWithValue("@preview_image_path", (object?)model.PreviewImagePath ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public void Update(ModelInfo model)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
UPDATE models SET name = @name, file_path = @file_path, storage_id = @storage_id,
    main_file_name = @main_file_name, format = @format,
    file_size_bytes = @file_size_bytes, has_textures = @has_textures,
    preview_image_path = @preview_image_path WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", model.Id);
        cmd.Parameters.AddWithValue("@name", model.Name);
        cmd.Parameters.AddWithValue("@file_path", model.MainFileName);
        cmd.Parameters.AddWithValue("@storage_id", model.StorageId);
        cmd.Parameters.AddWithValue("@main_file_name", model.MainFileName);
        cmd.Parameters.AddWithValue("@format", model.Format);
        cmd.Parameters.AddWithValue("@file_size_bytes", model.FileSizeBytes);
        cmd.Parameters.AddWithValue("@has_textures", model.HasTextures ? 1 : 0);
        cmd.Parameters.AddWithValue("@preview_image_path", (object?)model.PreviewImagePath ?? DBNull.Value);
        if (cmd.ExecuteNonQuery() == 0)
            throw new KeyNotFoundException($"Model '{model.Id}' was not found.");
    }

    public void Delete(string id)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM models WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    private static ModelInfo ReadModel(SqliteDataReader reader) => new()
    {
        Id = reader.GetString(reader.GetOrdinal("id")),
        Name = reader.GetString(reader.GetOrdinal("name")),
        LegacyFilePath = reader.GetString(reader.GetOrdinal("file_path")),
        StorageId = reader.GetString(reader.GetOrdinal("storage_id")),
        MainFileName = reader.GetString(reader.GetOrdinal("main_file_name")),
        Format = reader.GetString(reader.GetOrdinal("format")),
        FileSizeBytes = reader.GetInt64(reader.GetOrdinal("file_size_bytes")),
        HasTextures = reader.GetBoolean(reader.GetOrdinal("has_textures")),
        ImportedAt = DateTime.Parse(reader.GetString(reader.GetOrdinal("imported_at")), null, System.Globalization.DateTimeStyles.RoundtripKind),
        PreviewImagePath = reader.IsDBNull(reader.GetOrdinal("preview_image_path")) ? null : reader.GetString(reader.GetOrdinal("preview_image_path"))
    };
}

public class AppSettingRepository
{
    private readonly DatabaseContext _db;

    public AppSettingRepository(DatabaseContext db) => _db = db;

    public string Get(string key, string defaultValue = "")
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT value FROM app_settings WHERE key = @key";
        cmd.Parameters.AddWithValue("@key", key);
        var result = cmd.ExecuteScalar();
        return result == null ? defaultValue : Convert.ToString(result) ?? defaultValue;
    }

    public void Set(string key, string value)
    {
        using var connection = _db.CreateConnection();
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO app_settings (key, value) VALUES (@key, @value)
ON CONFLICT(key) DO UPDATE SET value = @value";
        cmd.Parameters.AddWithValue("@key", key);
        cmd.Parameters.AddWithValue("@value", value);
        cmd.ExecuteNonQuery();
    }
}
