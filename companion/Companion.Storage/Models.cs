namespace Companion.Storage.Models;

/// <summary>
/// GPU manufacturer enumeration.
/// </summary>
public enum GpuManufacturer
{
    Unknown = 0,
    NVIDIA = 1,
    AMD = 2,
    Intel = 3
}

/// <summary>
/// Capability availability state for a GPU control or monitor.
/// </summary>
public enum CapabilityState
{
    /// <summary>Capability is supported and available.</summary>
    Supported = 0,
    /// <summary>Capability is not supported by hardware/driver.</summary>
    Unsupported = 1,
    /// <summary>Capability is supported but unavailable (driver/permissions).</summary>
    Unavailable = 2,
    /// <summary>Capability is temporarily unavailable.</summary>
    TemporarilyUnavailable = 3
}

/// <summary>
/// Detected graphics adapter information.
/// </summary>
public class GpuInfo
{
    public string Id { get; set; } = string.Empty;
    public GpuManufacturer Manufacturer { get; set; } = GpuManufacturer.Unknown;
    public string Model { get; set; } = string.Empty;
    public string DriverVersion { get; set; } = string.Empty;
    public string? PnpDeviceId { get; set; }
    public uint? VideoMemoryMb { get; set; }
    public string? BusType { get; set; }
    public DateTime DetectedAt { get; set; } = DateTime.UtcNow;
    public IDictionary<string, bool> Capabilities { get; set; } = new Dictionary<string, bool>();
}

/// <summary>
/// Real-time GPU telemetry reading.
/// </summary>
public class GpuTelemetry
{
    public string GpuId { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public bool IsAvailable { get; set; }

    // Temperature
    public double? TemperatureC { get; set; }
    public CapabilityState TemperatureState { get; set; } = CapabilityState.Unsupported;

    // Usage
    public double? GpuUsagePercent { get; set; }
    public CapabilityState GpuUsageState { get; set; } = CapabilityState.Unsupported;

    // VRAM
    public double? VramUsageMb { get; set; }
    public double? VramTotalMb { get; set; }
    public CapabilityState VramUsageState { get; set; } = CapabilityState.Unsupported;

    // Clocks
    public double? CoreClockMhz { get; set; }
    public double? MemoryClockMhz { get; set; }
    public CapabilityState CoreClockState { get; set; } = CapabilityState.Unsupported;
    public CapabilityState MemoryClockState { get; set; } = CapabilityState.Unsupported;

    // Power
    public double? PowerWatt { get; set; }
    public CapabilityState PowerState { get; set; } = CapabilityState.Unsupported;

    // Fan
    public double? FanSpeedPercent { get; set; }
    public double? FanSpeedRpm { get; set; }
    public CapabilityState FanSpeedState { get; set; } = CapabilityState.Unsupported;

    // Voltage
    public double? VoltageVolt { get; set; }
    public CapabilityState VoltageState { get; set; } = CapabilityState.Unsupported;
}

/// <summary>
/// GPU configuration settings that can be applied.
/// </summary>
public class GpuSettings
{
    public string GpuId { get; set; } = string.Empty;

    // Core Clock offset (MHz)
    public int? CoreClockOffsetMhz { get; set; }
    public CapabilityState CoreClockState { get; set; } = CapabilityState.Unsupported;

    // Memory Clock offset (MHz)
    public int? MemoryClockOffsetMhz { get; set; }
    public CapabilityState MemoryClockState { get; set; } = CapabilityState.Unsupported;

    // Power limit (%)
    public int? PowerLimitPercent { get; set; }
    public CapabilityState PowerLimitState { get; set; } = CapabilityState.Unsupported;

    // Temperature limit (C)
    public int? TemperatureLimitC { get; set; }
    public CapabilityState TemperatureLimitState { get; set; } = CapabilityState.Unsupported;

    // Fan speed (%)
    public int? FanSpeedPercent { get; set; }
    public CapabilityState FanSpeedState { get; set; } = CapabilityState.Unsupported;

    // Voltage (mV) - only when supported
    public int? VoltageMv { get; set; }
    public CapabilityState VoltageState { get; set; } = CapabilityState.Unsupported;

    // Manufacturer-specific extras
    public IDictionary<string, object?> Extras { get; set; } = new Dictionary<string, object?>();
}

/// <summary>
/// Result of applying GPU settings.
/// </summary>
public class ApplyResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public IDictionary<string, string> UnsupportedSettings { get; set; } = new Dictionary<string, string>();
    public IDictionary<string, string> Errors { get; set; } = new Dictionary<string, string>();
}

/// <summary>
/// GPU profile - a saved set of GPU configuration parameters.
/// </summary>
public class GpuProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string GpuId { get; set; } = string.Empty;
    public GpuSettings Settings { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedAt { get; set; } = DateTime.UtcNow;
    public bool IsDefault { get; set; }
}

/// <summary>
/// Graphics profile - saved 3D testing rendering configuration.
/// </summary>
public class GraphicsProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string SceneId { get; set; } = string.Empty;
    public string QualityPreset { get; set; } = "Medium";
    public int ResolutionWidth { get; set; } = 1920;
    public int ResolutionHeight { get; set; } = 1080;
    public IDictionary<string, object> RenderingConfig { get; set; } = new Dictionary<string, object>();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Benchmark result record.
/// </summary>
public class BenchmarkResult
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Mode { get; set; } = "Standard"; // Standard or Custom
    public string GpuId { get; set; } = string.Empty;
    public GpuInfo? GpuInfo { get; set; }
    public string? ModelId { get; set; }
    public string SceneId { get; set; } = string.Empty;
    public string QualityPreset { get; set; } = string.Empty;
    public int ResolutionWidth { get; set; }
    public int ResolutionHeight { get; set; }
    public double DurationSeconds { get; set; }

    // FPS statistics
    public double? AverageFps { get; set; }
    public double? MinFps { get; set; }
    public double? MaxFps { get; set; }
    public double? AverageFrameTimeMs { get; set; }

    // Telemetry (averages during test)
    public double? AvgGpuUsagePercent { get; set; }
    public double? AvgVramUsageMb { get; set; }
    public double? AvgTemperatureC { get; set; }
    public double? AvgCoreClockMhz { get; set; }
    public double? AvgMemoryClockMhz { get; set; }
    public double? AvgPowerWatt { get; set; }
    public double? AvgFanSpeedPercent { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public bool Completed { get; set; }
    public string? ErrorMessage { get; set; }

    // Associated hardware/test configuration snapshot
    public IDictionary<string, string> ConfigurationSnapshot { get; set; } = new Dictionary<string, string>();
}

/// <summary>
/// Imported 3D model metadata.
/// </summary>
public class ModelInfo
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    // Public API route only. Physical paths and storage identifiers are never serialized.
    public string FilePath { get; set; } = string.Empty;
    public string Format { get; set; } = string.Empty; // glb, gltf, obj
    public long FileSizeBytes { get; set; }
    public bool HasTextures { get; set; }
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
    public string? PreviewImagePath { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public string StorageId { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonIgnore]
    public string MainFileName { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonIgnore]
    public string LegacyFilePath { get; set; } = string.Empty;
}

/// <summary>
/// Application setting (key-value).
/// </summary>
public class AppSetting
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

/// <summary>
/// Telemetry sample recorded during a benchmark for charting.
/// </summary>
public class BenchmarkTelemetrySample
{
    public string BenchmarkId { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public double? Fps { get; set; }
    public double? FrameTimeMs { get; set; }
    public double? GpuUsagePercent { get; set; }
    public double? VramUsageMb { get; set; }
    public double? TemperatureC { get; set; }
    public double? CoreClockMhz { get; set; }
    public double? MemoryClockMhz { get; set; }
    public double? PowerWatt { get; set; }
    public double? FanSpeedPercent { get; set; }
}
