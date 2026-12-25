using Companion.Hardware;
using Companion.Monitoring;
using Companion.Storage;
using Companion.Storage.Models;
using Companion.Storage.Repositories;

namespace Companion.Benchmark;

public enum BenchmarkMode { Standard, Custom }

public class BenchmarkConfiguration
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Benchmark";
    public BenchmarkMode Mode { get; set; } = BenchmarkMode.Standard;
    public string SceneId { get; set; } = string.Empty;
    public string? ModelId { get; set; }
    public string QualityPreset { get; set; } = "Medium";
    public int ResolutionWidth { get; set; } = 1920;
    public int ResolutionHeight { get; set; } = 1080;
    public double DurationSeconds { get; set; } = 60;
    public double WarmupSeconds { get; set; } = 5;
    public IDictionary<string, object> RenderingOptions { get; set; } = new Dictionary<string, object>();
    public string GpuId { get; set; } = string.Empty;
}

/// <summary>
/// Result of a single benchmark run.
/// </summary>
public class BenchmarkRunResult
{
    public BenchmarkResult Result { get; set; } = new();
    public List<BenchmarkTelemetrySample> Samples { get; set; } = new();
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
}

public class BenchmarkFrameSample
{
    public double? FrameTimeMs { get; set; }
    public bool IsWarmup { get; set; }
}

public sealed class BenchmarkRendererMetadata
{
    public int RenderWidth { get; set; }
    public int RenderHeight { get; set; }
    public double DevicePixelRatio { get; set; }
    public double DurationSeconds { get; set; }
    public int DrawCalls { get; set; }
    public int TriangleCount { get; set; }
    public string? ModelId { get; set; }
    public string? WebGlVersion { get; set; }
    public string? WebGlVendor { get; set; }
    public string? WebGlRenderer { get; set; }
    public string? UnmaskedVendor { get; set; }
    public string? UnmaskedRenderer { get; set; }
    public string RendererIdentityStatus { get; set; } = "Unknown";
    public string ContextAttributesJson { get; set; } = "{}";
}

/// <summary>
/// Measures renderer frame intervals and keeps selected-GPU telemetry separate.
/// </summary>
public class BenchmarkEngine : IDisposable
{
    private readonly GpuMonitoringService _monitoring;
    private readonly BenchmarkRepository _repository;
    private readonly GpuAdapterManager _adapterManager;
    private readonly object _lock = new();
    private BenchmarkRunDescriptor? _current;
    private readonly List<BenchmarkTelemetrySample> _samples = new();
    private readonly List<double> _fpsSamples = new();
    private readonly List<double> _frameTimeSamples = new();
    private bool _rendererMetadataReceived;
    private bool _disposed;
    private Action<HardwareTelemetry>? _telemetryHandler;
    private double? _rendererDurationSeconds;

    public event Action<BenchmarkTelemetrySample>? SampleCollected;
    public event Action<BenchmarkRunResult>? Completed;

    public BenchmarkRunDescriptor? CurrentRun
    {
        get { lock (_lock) return _current; }
    }

    public BenchmarkEngine(GpuMonitoringService monitoring, BenchmarkRepository repository, GpuAdapterManager adapterManager)
    {
        _monitoring = monitoring;
        _repository = repository;
        _adapterManager = adapterManager;
    }

    public bool IsRunning
    {
        get { lock (_lock) return _current != null; }
    }

    /// <summary>
    /// Starts a renderer benchmark. Frame intervals are not GPU execution times.
    /// </summary>
    public BenchmarkRunResult Start(BenchmarkConfiguration config)
    {
        if (!Enum.IsDefined(config.Mode))
            throw new ArgumentException("Benchmark mode is invalid.");
        if (config.Mode == BenchmarkMode.Standard)
        {
            config.SceneId = "builtin-standard";
            config.ModelId = null;
            config.QualityPreset = "High";
            config.ResolutionWidth = 1920;
            config.ResolutionHeight = 1080;
            config.DurationSeconds = 60;
            config.WarmupSeconds = 5;
            config.RenderingOptions = new Dictionary<string, object>
            {
                ["textures"] = true,
                ["shadows"] = true,
                ["aa"] = true
            };
        }
        else
        {
            if (string.IsNullOrWhiteSpace(config.ModelId) ||
                config.ModelId.Length != 32 ||
                config.ModelId.Any(character => !Uri.IsHexDigit(character)))
                throw new ArgumentException("A valid model is required for a custom renderer benchmark.");
            if (!double.IsFinite(config.DurationSeconds) ||
                config.DurationSeconds < 1 ||
                config.DurationSeconds > 3600)
                throw new ArgumentException("Benchmark duration must be between 1 and 3600 seconds.");
            if (!double.IsFinite(config.WarmupSeconds) || config.WarmupSeconds < 0 || config.WarmupSeconds > 120)
                throw new ArgumentException("Benchmark warm-up must be between 0 and 120 seconds.");
            if (config.ResolutionWidth < 640 || config.ResolutionHeight < 480)
                throw new ArgumentException("Benchmark resolution is too small.");
            if (config.ResolutionWidth > 7680 || config.ResolutionHeight > 4320)
                throw new ArgumentException("Benchmark resolution is too large.");
            config.SceneId = $"model:{config.ModelId}";
            config.RenderingOptions = NormalizeRenderingOptions(config.RenderingOptions);
        }
        if (string.IsNullOrWhiteSpace(config.SceneId))
            throw new ArgumentException("A benchmark scene is required.");

        BenchmarkResult startedResult;
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_current != null)
                throw new InvalidOperationException("A benchmark is already running.");

            var gpu = _adapterManager.DetectAll().FirstOrDefault(g => g.Id == config.GpuId)
                      ?? throw new InvalidOperationException($"GPU {config.GpuId} not found.");

            var result = new BenchmarkResult
            {
                Name = config.Name,
                Mode = config.Mode.ToString(),
                GpuId = config.GpuId,
                ModelId = config.ModelId,
                SceneId = config.SceneId,
                QualityPreset = config.QualityPreset,
                ResolutionWidth = 0,
                ResolutionHeight = 0,
                DurationSeconds = config.DurationSeconds,
                StartedAt = DateTime.UtcNow,
                ConfigurationSnapshot = new Dictionary<string, string>
                {
                    ["scene"] = config.SceneId,
                    ["quality"] = config.QualityPreset,
                    ["requested_resolution"] = $"{config.ResolutionWidth}x{config.ResolutionHeight}",
                    ["warmup_seconds"] = config.WarmupSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                    ["mode"] = config.Mode.ToString(),
                    ["measurement_category"] = "Renderer",
                    ["model_id"] = config.ModelId ?? string.Empty,
                    ["gpu_model"] = gpu.Model,
                    ["gpu_driver"] = gpu.DriverVersion,
                    ["gpu_manufacturer"] = gpu.Manufacturer.ToString(),
                    ["rendering_options"] = System.Text.Json.JsonSerializer.Serialize(config.RenderingOptions)
                }
            };
            startedResult = result;

            _current = new BenchmarkRunDescriptor(config, result, gpu);
            _samples.Clear();
            _fpsSamples.Clear();
            _frameTimeSamples.Clear();
            _rendererMetadataReceived = false;
            _rendererDurationSeconds = null;
            var runId = result.Id;
            _telemetryHandler = telemetry => OnTelemetry(runId, telemetry);
            _monitoring.TelemetryReceived += _telemetryHandler;
        }

        return new BenchmarkRunResult { Result = startedResult, Samples = new(), Success = true };
    }

    public void SubmitRendererMeasurement(
        IEnumerable<BenchmarkFrameSample?>? frameSamples,
        BenchmarkRendererMetadata? metadata)
    {
        if (metadata == null)
            throw new ArgumentException("Actual renderer metadata is required.", nameof(metadata));
        if (frameSamples == null)
            throw new ArgumentException("Renderer frame samples are required.", nameof(frameSamples));

        var suppliedSamples = frameSamples.ToArray();
        if (suppliedSamples.Length == 0 || suppliedSamples.Length > 500_000)
            throw new ArgumentException("The renderer frame sample count is invalid.", nameof(frameSamples));

        var measuredFrameTimes = new List<double>(suppliedSamples.Length);
        foreach (var frame in suppliedSamples)
        {
            if (frame?.FrameTimeMs is not double frameTime ||
                !double.IsFinite(frameTime) ||
                frameTime < 0.1 ||
                frameTime > 1000)
                throw new ArgumentException("Every frame sample must contain a finite frame time between 0.1 and 1000 ms.", nameof(frameSamples));
            if (!frame.IsWarmup)
                measuredFrameTimes.Add(frameTime);
        }

        if (measuredFrameTimes.Count == 0)
            throw new ArgumentException("At least one non-warm-up frame sample is required.", nameof(frameSamples));
        ValidateRendererMetadata(metadata);

        lock (_lock)
        {
            if (_current == null)
                throw new InvalidOperationException("No benchmark is running.");
            if (_rendererMetadataReceived)
                throw new InvalidOperationException("Renderer metadata was already submitted.");

            var config = _current.Config;
            if (metadata.RenderWidth != config.ResolutionWidth ||
                metadata.RenderHeight != config.ResolutionHeight ||
                metadata.DevicePixelRatio != 1)
                throw new ArgumentException("The actual drawing buffer must match the requested resolution at a 1:1 pixel ratio.");
            if (!string.Equals(metadata.ModelId, config.ModelId, StringComparison.Ordinal))
                throw new ArgumentException("The rendered model does not match the benchmark configuration.");
            if (metadata.DurationSeconds < config.DurationSeconds ||
                metadata.DurationSeconds >= config.DurationSeconds + 1.1)
                throw new ArgumentException("The measured renderer duration does not match the requested duration.");

            var result = _current.Result;
            result.ResolutionWidth = metadata.RenderWidth;
            result.ResolutionHeight = metadata.RenderHeight;
            result.ConfigurationSnapshot["resolution_actual"] = $"{metadata.RenderWidth}x{metadata.RenderHeight}";
            result.ConfigurationSnapshot["device_pixel_ratio"] = metadata.DevicePixelRatio.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            result.ConfigurationSnapshot["measurement_duration_seconds"] = metadata.DurationSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            result.ConfigurationSnapshot["draw_calls"] = metadata.DrawCalls.ToString(System.Globalization.CultureInfo.InvariantCulture);
            result.ConfigurationSnapshot["triangle_count"] = metadata.TriangleCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
            result.ConfigurationSnapshot["model_id"] = metadata.ModelId ?? string.Empty;
            result.ConfigurationSnapshot["webgl_version"] = metadata.WebGlVersion ?? string.Empty;
            result.ConfigurationSnapshot["webgl_vendor"] = metadata.WebGlVendor ?? string.Empty;
            result.ConfigurationSnapshot["webgl_renderer"] = metadata.WebGlRenderer ?? string.Empty;
            result.ConfigurationSnapshot["webgl_unmasked_vendor"] = metadata.UnmaskedVendor ?? string.Empty;
            result.ConfigurationSnapshot["webgl_unmasked_renderer"] = metadata.UnmaskedRenderer ?? string.Empty;
            result.ConfigurationSnapshot["webgl_renderer_identity"] =
                metadata.UnmaskedRenderer ?? metadata.WebGlRenderer ?? string.Empty;
            result.ConfigurationSnapshot["renderer_identity_status"] = metadata.RendererIdentityStatus ?? "Unknown";
            result.ConfigurationSnapshot["webgl_context_attributes"] = metadata.ContextAttributesJson;
            _rendererDurationSeconds = metadata.DurationSeconds;
            _frameTimeSamples.AddRange(measuredFrameTimes);
            _fpsSamples.AddRange(measuredFrameTimes.Select(frameTime => 1000.0 / frameTime));
            _rendererMetadataReceived = true;
        }
    }

    public BenchmarkRunResult Complete(bool cancelled = false)
    {
        BenchmarkRunResult runResult;
        lock (_lock)
        {
            if (_current == null)
                throw new InvalidOperationException("No benchmark is running.");

            if (_telemetryHandler != null)
            {
                _monitoring.TelemetryReceived -= _telemetryHandler;
                _telemetryHandler = null;
            }

            var result = _current.Result;
            result.CompletedAt = DateTime.UtcNow;
            result.Completed = !cancelled;
            result.DurationSeconds = _rendererDurationSeconds ?? (result.CompletedAt.Value - result.StartedAt).TotalSeconds;

            if (_fpsSamples.Count > 0)
            {
                result.AverageFps = _fpsSamples.Average();
                result.MinFps = _fpsSamples.Min();
                result.MaxFps = _fpsSamples.Max();
            }
            if (_frameTimeSamples.Count > 0)
            {
                result.AverageFrameTimeMs = _frameTimeSamples.Average();
                var orderedFrameTimes = _frameTimeSamples.OrderBy(value => value).ToArray();
                result.ConfigurationSnapshot["frame_time_p50_ms"] = Percentile(orderedFrameTimes, 0.50)
                    .ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                result.ConfigurationSnapshot["frame_time_p95_ms"] = Percentile(orderedFrameTimes, 0.95)
                    .ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                result.ConfigurationSnapshot["frame_time_p99_ms"] = Percentile(orderedFrameTimes, 0.99)
                    .ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }

            if (_samples.Count > 0)
            {
                result.AvgGpuUsagePercent = Average(_samples, s => s.GpuUsagePercent);
                result.AvgVramUsageMb = Average(_samples, s => s.VramUsageMb);
                result.AvgTemperatureC = Average(_samples, s => s.TemperatureC);
                result.AvgCoreClockMhz = Average(_samples, s => s.CoreClockMhz);
                result.AvgMemoryClockMhz = Average(_samples, s => s.MemoryClockMhz);
                result.AvgPowerWatt = Average(_samples, s => s.PowerWatt);
                result.AvgFanSpeedPercent = Average(_samples, s => s.FanSpeedPercent);
            }

            if (cancelled)
            {
                result.ErrorMessage = "Benchmark cancelled.";
                result.Completed = false;
            }
            else if (!_rendererMetadataReceived)
            {
                result.Completed = false;
                result.ErrorMessage = "Actual renderer metadata was not received.";
            }
            else if (_fpsSamples.Count == 0)
            {
                result.Completed = false;
                result.ErrorMessage = "No measured frame samples were received.";
            }
            
            if (result.Completed)
            {
                _repository.Add(result);
                foreach (var sample in _samples)
                    _repository.AddTelemetrySample(sample);
            }

            runResult = new BenchmarkRunResult
            {
                Result = result,
                Samples = new List<BenchmarkTelemetrySample>(_samples),
                Success = result.Completed,
                ErrorMessage = result.ErrorMessage
            };
            _current = null;
        }

        Completed?.Invoke(runResult);
        return runResult;
    }

    private void OnTelemetry(string runId, HardwareTelemetry telemetry)
    {
        BenchmarkTelemetrySample sample;
        lock (_lock)
        {
            if (_current == null ||
                _current.Result.Id != runId ||
                telemetry.GpuId != _current.Gpu.Id)
                return;
            sample = new BenchmarkTelemetrySample
            {
                BenchmarkId = _current.Result.Id,
                Timestamp = telemetry.Timestamp,
                Fps = null,
                FrameTimeMs = null,
                GpuUsagePercent = telemetry.Values.TryGetValue("gpu_usage", out var gu) ? gu : null,
                VramUsageMb = telemetry.Values.TryGetValue("vram_usage", out var vu) ? vu : null,
                TemperatureC = telemetry.Values.TryGetValue("temperature", out var temp) ? temp : null,
                CoreClockMhz = telemetry.Values.TryGetValue("core_clock", out var cc) ? cc : null,
                MemoryClockMhz = telemetry.Values.TryGetValue("memory_clock", out var mc) ? mc : null,
                PowerWatt = telemetry.Values.TryGetValue("power", out var pw) ? pw : null,
                FanSpeedPercent = telemetry.Values.TryGetValue("fan_speed", out var fs) ? fs : null
            };
            _samples.Add(sample);
        }
        SampleCollected?.Invoke(sample);
    }

    private static void ValidateRendererMetadata(BenchmarkRendererMetadata metadata)
    {
        if (metadata.RenderWidth < 1 || metadata.RenderWidth > 7680 ||
            metadata.RenderHeight < 1 || metadata.RenderHeight > 4320)
            throw new ArgumentException("Actual renderer dimensions are invalid.");
        if (!double.IsFinite(metadata.DevicePixelRatio) || metadata.DevicePixelRatio <= 0 || metadata.DevicePixelRatio > 4)
            throw new ArgumentException("Actual device pixel ratio is invalid.");
        if (!double.IsFinite(metadata.DurationSeconds) || metadata.DurationSeconds <= 0)
            throw new ArgumentException("Actual renderer duration is invalid.");
        if (metadata.DrawCalls < 0 || metadata.TriangleCount < 0)
            throw new ArgumentException("Renderer statistics cannot be negative.");
        if (metadata.RendererIdentityStatus is not ("Unknown" or "PossibleMatch" or "Mismatch"))
            throw new ArgumentException("Renderer identity status must not claim an unverified physical adapter match.");
        if (metadata.WebGlVersion?.Length > 512 ||
            metadata.WebGlVendor?.Length > 512 ||
            metadata.WebGlRenderer?.Length > 512 ||
            metadata.UnmaskedVendor?.Length > 512 ||
            metadata.UnmaskedRenderer?.Length > 512)
            throw new ArgumentException("WebGL renderer metadata is too long.");
        if (string.IsNullOrEmpty(metadata.ContextAttributesJson) || metadata.ContextAttributesJson.Length > 2048)
            throw new ArgumentException("WebGL context metadata is too long.");
        try
        {
            using var attributes = System.Text.Json.JsonDocument.Parse(metadata.ContextAttributesJson);
            if (attributes.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object)
                throw new ArgumentException("WebGL context attributes must be a JSON object.");
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new ArgumentException("WebGL context attributes are invalid JSON.", ex);
        }
    }

    private static double Percentile(double[] orderedValues, double percentile)
    {
        var index = (orderedValues.Length - 1) * percentile;
        var lowerIndex = (int)Math.Floor(index);
        var upperIndex = (int)Math.Ceiling(index);
        if (lowerIndex == upperIndex) return orderedValues[lowerIndex];
        var fraction = index - lowerIndex;
        return orderedValues[lowerIndex] * (1 - fraction) + orderedValues[upperIndex] * fraction;
    }

    private static IDictionary<string, object> NormalizeRenderingOptions(IDictionary<string, object> options)
    {
        if (options == null)
            throw new ArgumentException("Rendering options are required.", nameof(options));
        var normalized = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["textures"] = true,
            ["shadows"] = false,
            ["aa"] = false
        };
        foreach (var (name, value) in options)
        {
            if (!normalized.ContainsKey(name) || !TryGetBoolean(value, out var enabled))
                throw new ArgumentException($"Rendering option '{name}' is unsupported or invalid.");
            normalized[name] = enabled;
        }
        return normalized;
    }

    private static bool TryGetBoolean(object value, out bool result)
    {
        if (value is bool boolean)
        {
            result = boolean;
            return true;
        }

        if (value is System.Text.Json.JsonElement json && json.ValueKind is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False)
        {
            result = json.GetBoolean();
            return true;
        }

        result = false;
        return false;
    }

    private static double? Average(List<BenchmarkTelemetrySample> samples, Func<BenchmarkTelemetrySample, double?> selector)
    {
        var values = samples.Select(selector).Where(v => v.HasValue).Select(v => v!.Value).ToList();
        return values.Count > 0 ? values.Average() : (double?)null;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            if (_telemetryHandler != null)
            {
                _monitoring.TelemetryReceived -= _telemetryHandler;
                _telemetryHandler = null;
            }
            _current = null;
        }
    }

    public sealed class BenchmarkRunDescriptor
    {
        public BenchmarkConfiguration Config { get; }
        public BenchmarkResult Result { get; }
        public GpuInfo Gpu { get; }
        public BenchmarkRunDescriptor(BenchmarkConfiguration config, BenchmarkResult result, GpuInfo gpu)
        {
            Config = config; Result = result; Gpu = gpu;
        }
    }
}

/// <summary>
/// Comparison helper for benchmark results.
/// </summary>
public static class BenchmarkComparison
{
    public class ComparisonDelta
    {
        public string? Label { get; set; }
        public double? A { get; set; }
        public double? B { get; set; }
        public double? AbsoluteDifference => A.HasValue && B.HasValue ? A - B : null;
        public double? PercentDifference =>
            A.HasValue && B.HasValue && B.Value != 0 ? (A - B) / Math.Abs(B.Value) * 100.0 : null;
        public string? Units { get; set; }
    }

    public static List<ComparisonDelta> Compare(BenchmarkResult a, BenchmarkResult b)
    {
        var deltas = new List<ComparisonDelta>
        {
            new() { Label = "Average FPS", A = a.AverageFps, B = b.AverageFps, Units = "FPS" },
            new() { Label = "Minimum FPS", A = a.MinFps, B = b.MinFps, Units = "FPS" },
            new() { Label = "Maximum FPS", A = a.MaxFps, B = b.MaxFps, Units = "FPS" },
            new() { Label = "Average Frame Time", A = a.AverageFrameTimeMs, B = b.AverageFrameTimeMs, Units = "ms" },
            new() { Label = "GPU Usage", A = a.AvgGpuUsagePercent, B = b.AvgGpuUsagePercent, Units = "%" },
            new() { Label = "VRAM Usage", A = a.AvgVramUsageMb, B = b.AvgVramUsageMb, Units = "MB" },
            new() { Label = "Temperature", A = a.AvgTemperatureC, B = b.AvgTemperatureC, Units = "°C" },
            new() { Label = "Core Clock", A = a.AvgCoreClockMhz, B = b.AvgCoreClockMhz, Units = "MHz" },
            new() { Label = "Power Consumption", A = a.AvgPowerWatt, B = b.AvgPowerWatt, Units = "W" }
        };
        return deltas;
    }

    public static List<string> GetCompatibilityWarnings(BenchmarkResult a, BenchmarkResult b)
    {
        var warnings = new List<string>();
        CompareValue("measurement_category", "Measurement category differs or is unknown.");
        CompareValue("scene", "Scenes differ.");
        CompareValue("resolution_actual", "Actual render resolutions differ or are missing.");
        CompareValue("device_pixel_ratio", "Device pixel ratios differ or are missing.");
        CompareValue("quality", "Quality presets differ.");
        CompareValue("rendering_options", "Rendering options differ.");
        CompareValue("warmup_seconds", "Warm-up durations differ or are missing.");
        CompareValue("gpu_driver", "GPU driver versions differ or are missing.");
        CompareValue("webgl_renderer_identity", "WebGL renderer strings differ or are missing.");
        CompareValue("renderer_identity_status", "Renderer-to-GPU match statuses differ or are missing.");
        CompareValue("webgl_context_attributes", "WebGL context attributes differ or are missing.");
        if (!string.Equals(a.GpuId, b.GpuId, StringComparison.Ordinal))
            warnings.Add("Runs used different GPUs; this is a cross-GPU comparison.");
        return warnings;

        void CompareValue(string key, string warning)
        {
            if (!a.ConfigurationSnapshot.TryGetValue(key, out var first) ||
                !b.ConfigurationSnapshot.TryGetValue(key, out var second) ||
                !string.Equals(first, second, StringComparison.Ordinal))
                warnings.Add(warning);
        }
    }
}
