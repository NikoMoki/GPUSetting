using Companion.Storage.Models;

namespace Companion.Hardware;

/// <summary>
/// Intel GPU hardware adapter. Detection via WMI. Capabilities reported honestly.
/// </summary>
public class IntelAdapter : IGpuAdapter
{
    public string ManufacturerName => "Intel";
    public GpuManufacturer Manufacturer => GpuManufacturer.Intel;

    public bool IsAvailable => DetectAll().Count > 0;
    public string? AvailabilityReason => IsAvailable ? null : "No Intel graphics controller detected via WMI.";

    public IntelAdapter() { }

    public GpuInfo Detect()
    {
        return DetectAll().FirstOrDefault()
               ?? throw new InvalidOperationException("No Intel GPU detected via WMI.");
    }

    public IReadOnlyList<GpuInfo> DetectAll()
    {
        var gpus = WmiHelper.Query("Win32_VideoController",
            "Name LIKE '%Intel%' OR Name LIKE '%UHD%' OR Name LIKE '%Iris%' OR Name LIKE '%Arc%'",
            "Name", "DriverVersion", "AdapterRAM", "VideoProcessor", "PNPDeviceID");
        var results = new List<GpuInfo>();
        foreach (var row in gpus)
        {
            var name = WmiHelper.GetString(row, "Name") ?? "Intel GPU";
            var driver = WmiHelper.GetString(row, "DriverVersion") ?? string.Empty;
            var ram = WmiHelper.GetUInt32(row, "AdapterRAM");
            var pnp = WmiHelper.GetString(row, "PNPDeviceID");
            results.Add(new GpuInfo
            {
                Id = StableGpuId.Create("intel", pnp, name),
                Manufacturer = GpuManufacturer.Intel,
                Model = name,
                DriverVersion = driver,
                PnpDeviceId = pnp,
                VideoMemoryMb = ram.HasValue ? ram.Value / 1024u / 1024u : null,
                BusType = null,
                Capabilities = new Dictionary<string, bool>
                {
                    ["core_clock"] = false,
                    ["memory_clock"] = false,
                    ["power_limit"] = false,
                    ["temperature_limit"] = false,
                    ["fan_speed"] = false,
                    ["voltage"] = false,
                    ["monitoring"] = false
                }
            });
        }
        return results;
    }

    public GpuCapabilityReport GetCapabilities(GpuInfo gpu)
    {
        var report = new GpuCapabilityReport { GpuId = gpu.Id };

        report.Controls.Add(new ControlCapability
        {
            Id = "core_clock",
            DisplayName = "Core Clock Offset",
            Unit = "MHz",
            State = CapabilityState.Unsupported,
            ReasonUnavailable = "No approved Intel GPU control interface is available.",
            IsReadOnly = true
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "memory_clock",
            DisplayName = "Memory Clock Offset",
            Unit = "MHz",
            State = CapabilityState.Unsupported,
            ReasonUnavailable = "No approved Intel GPU control interface is available.",
            IsReadOnly = true
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "power_limit",
            DisplayName = "Power Limit",
            Unit = "%",
            State = CapabilityState.Unsupported,
            ReasonUnavailable = "No approved Intel GPU control interface is available.",
            IsReadOnly = true
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "temperature_limit",
            DisplayName = "Temperature Limit",
            Unit = "°C",
            State = CapabilityState.Unsupported,
            ReasonUnavailable = "No approved Intel GPU control interface is available.",
            IsReadOnly = true
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "fan_speed",
            DisplayName = "Fan Speed",
            Unit = "%",
            State = CapabilityState.Unsupported,
            ReasonUnavailable = "No approved Intel GPU control interface is available.",
            IsReadOnly = true
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "voltage",
            DisplayName = "Voltage",
            Unit = "mV",
            State = CapabilityState.Unsupported,
            ReasonUnavailable = "No approved Intel GPU control interface is available.",
            IsReadOnly = true
        });

        report.Monitors.AddRange(new[]
        {
            new MonitorCapability { Id = "temperature", DisplayName = "GPU Temperature", Unit = "°C", State = CapabilityState.Unavailable },
            new MonitorCapability { Id = "gpu_usage", DisplayName = "GPU Usage", Unit = "%", State = CapabilityState.Unavailable },
            new MonitorCapability { Id = "vram_usage", DisplayName = "VRAM Usage", Unit = "MB", State = CapabilityState.Unavailable },
            new MonitorCapability { Id = "core_clock", DisplayName = "Core Clock", Unit = "MHz", State = CapabilityState.Unavailable },
            new MonitorCapability { Id = "memory_clock", DisplayName = "Memory Clock", Unit = "MHz", State = CapabilityState.Unavailable },
            new MonitorCapability { Id = "power", DisplayName = "Power Consumption", Unit = "W", State = CapabilityState.Unavailable },
            new MonitorCapability { Id = "fan_speed", DisplayName = "Fan Speed", Unit = "%", State = CapabilityState.Unsupported },
            new MonitorCapability { Id = "voltage", DisplayName = "Voltage", Unit = "V", State = CapabilityState.Unsupported }
        });

        return report;
    }

    public HardwareTelemetry ReadTelemetry(GpuInfo gpu)
    {
        var telemetry = new HardwareTelemetry { GpuId = gpu.Id, Timestamp = DateTime.UtcNow };
        foreach (var id in new[] { "temperature", "gpu_usage", "vram_usage", "core_clock", "memory_clock", "power", "fan_speed", "voltage" })
        {
            var state = id == "fan_speed" || id == "voltage" ? CapabilityState.Unsupported : CapabilityState.Unavailable;
            telemetry.Values[id] = null;
            telemetry.States[id] = state;
        }
        return telemetry;
    }

    public HardwareApplyResult ApplySettings(GpuInfo gpu, GpuSettings settings)
    {
        var result = new HardwareApplyResult { Success = false };
        result.Message = "No GPU settings are supported on this Intel graphics adapter.";
        foreach (var id in new[] { "core_clock", "memory_clock", "power_limit", "temperature_limit", "fan_speed", "voltage" })
        {
            result.UnsupportedSettings[id] = "No approved Intel GPU control interface is available.";
        }
        return result;
    }

    public HardwareApplyResult ResetToDefaults(GpuInfo gpu) => new()
    {
        Success = false,
        Message = "Intel GPU settings are unsupported."
    };
    public void Dispose() { }
}
