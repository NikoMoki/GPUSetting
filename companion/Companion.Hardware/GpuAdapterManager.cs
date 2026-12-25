namespace Companion.Hardware;

/// <summary>
/// Describes a single GPU control capability and its availability.
/// </summary>
public class ControlCapability
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public CapabilityState State { get; set; } = CapabilityState.Unsupported;
    public double? Min { get; set; }
    public double? Max { get; set; }
    public double? Step { get; set; }
    public double? Default { get; set; }
    public double? Current { get; set; }
    public string? ReasonUnavailable { get; set; }
    public bool IsReadOnly { get; set; }
}

/// <summary>
/// Describes a single GPU monitoring capability.
/// </summary>
public class MonitorCapability
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public CapabilityState State { get; set; } = CapabilityState.Unsupported;
    public double? Current { get; set; }
    public string? ReasonUnavailable { get; set; }
}

/// <summary>
/// Full hardware capability report for a detected GPU.
/// </summary>
public class GpuCapabilityReport
{
    public string GpuId { get; set; } = string.Empty;
    public List<ControlCapability> Controls { get; set; } = new();
    public List<MonitorCapability> Monitors { get; set; } = new();
}

/// <summary>
/// Result of applying settings through a hardware adapter.
/// </summary>
public class HardwareApplyResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public IDictionary<string, string> UnsupportedSettings { get; set; } = new Dictionary<string, string>();
    public IDictionary<string, string> Errors { get; set; } = new Dictionary<string, string>();
}

/// <summary>
/// Telemetry reading from a hardware adapter.
/// </summary>
public class HardwareTelemetry
{
    public string GpuId { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public IDictionary<string, double?> Values { get; set; } = new Dictionary<string, double?>();
    public IDictionary<string, CapabilityState> States { get; set; } = new Dictionary<string, CapabilityState>();
}

/// <summary>
/// Interface for GPU hardware adapters (NVIDIA, AMD, Intel, Mock).
/// </summary>
public interface IGpuAdapter
{
    string ManufacturerName { get; }
    GpuManufacturer Manufacturer { get; }
    bool IsAvailable { get; }
    string? AvailabilityReason { get; }

    GpuInfo Detect();
    IReadOnlyList<GpuInfo> DetectAll();
    GpuCapabilityReport GetCapabilities(GpuInfo gpu);
    HardwareTelemetry ReadTelemetry(GpuInfo gpu);
    HardwareApplyResult ApplySettings(GpuInfo gpu, GpuSettings settings);
    HardwareApplyResult ResetToDefaults(GpuInfo gpu);
    void Dispose();
}

/// <summary>
/// Manages discovery and selection of GPU hardware adapters.
/// </summary>
public class GpuAdapterManager : IDisposable
{
    private readonly List<IGpuAdapter> _adapters = new();
    private bool _disposed;

    public GpuAdapterManager(bool includeMock = false)
    {
        _adapters.Add(new NvidiaAdapter());
        _adapters.Add(new AmdAdapter());
        _adapters.Add(new IntelAdapter());
        if (includeMock)
            _adapters.Add(new MockGpuAdapter());
    }

    public IEnumerable<IGpuAdapter> Adapters => _adapters;

    /// <summary>
    /// Detect all installed graphics adapters and return info for those supported by an available adapter.
    /// </summary>
    public List<GpuInfo> DetectAll()
    {
        var results = new List<GpuInfo>();
        foreach (var adapter in _adapters)
        {
            if (!adapter.IsAvailable) continue;
            try
            {
                foreach (var info in adapter.DetectAll())
                {
                    if (!string.IsNullOrEmpty(info.Model))
                    {
                        info.Manufacturer = adapter.Manufacturer;
                        if (!results.Any(g => g.Id == info.Id))
                            results.Add(info);
                    }
                }
            }
            catch (Exception ex)
            {
                // Log and continue - one adapter failure must not break detection of others.
                System.Diagnostics.Debug.WriteLine($"Adapter {adapter.ManufacturerName} detection failed: {ex.Message}");
            }
        }
        return results;
    }

    public IGpuAdapter? GetAdapterForGpu(GpuInfo gpu)
    {
        return _adapters.FirstOrDefault(a => a.Manufacturer == gpu.Manufacturer && a.IsAvailable);
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            foreach (var a in _adapters) a.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
