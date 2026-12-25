using Companion.Storage.Models;

namespace Companion.Hardware;

/// <summary>
/// AMD GPU hardware adapter. Detection via WMI. Capabilities reported honestly.
/// </summary>
public class AmdAdapter : IGpuAdapter
{
    public string ManufacturerName => "AMD";
    public GpuManufacturer Manufacturer => GpuManufacturer.AMD;

    public bool IsAvailable { get; }
    public string? AvailabilityReason { get; }

    public AmdAdapter()
    {
        var amdGpus = WmiHelper.Query("Win32_VideoController", "Name LIKE '%AMD%' OR Name LIKE '%Radeon%' OR Name LIKE '%ATI%'",
            "Name", "DriverVersion", "AdapterRAM", "VideoProcessor", "PNPDeviceID");
        IsAvailable = amdGpus.Count > 0;
        AvailabilityReason = IsAvailable ? null : "No AMD graphics controller detected via WMI.";
    }

    public GpuInfo Detect()
    {
        return DetectAll().FirstOrDefault()
               ?? throw new InvalidOperationException("No AMD GPU detected via WMI.");
    }

    public IReadOnlyList<GpuInfo> DetectAll()
    {
        var gpus = WmiHelper.Query("Win32_VideoController",
            "Name LIKE '%AMD%' OR Name LIKE '%Radeon%' OR Name LIKE '%ATI%'",
            "Name", "DriverVersion", "AdapterRAM", "VideoProcessor", "PNPDeviceID");
        var results = new List<GpuInfo>();
        foreach (var row in gpus)
        {
            var name = WmiHelper.GetString(row, "Name") ?? "AMD GPU";
            var driver = WmiHelper.GetString(row, "DriverVersion") ?? string.Empty;
            var ram = WmiHelper.GetUInt32(row, "AdapterRAM");
            var pnp = WmiHelper.GetString(row, "PNPDeviceID");
            results.Add(new GpuInfo
            {
                Id = StableGpuId.Create("amd", pnp, name),
                Manufacturer = GpuManufacturer.AMD,
                Model = name,
                DriverVersion = driver,
                PnpDeviceId = pnp,
                VideoMemoryMb = ram.HasValue ? ram.Value / 1024u / 1024u : null,
                BusType = "PCIe",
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
        foreach (var control in new[]
        {
            ("core_clock", "Core Clock Offset", "MHz"),
            ("memory_clock", "Memory Clock Offset", "MHz"),
            ("power_limit", "Power Limit", "%"),
            ("temperature_limit", "Temperature Limit", "°C"),
            ("fan_speed", "Fan Speed", "%"),
            ("voltage", "Voltage", "mV")
        })
        {
            report.Controls.Add(new ControlCapability
            {
                Id = control.Item1,
                DisplayName = control.Item2,
                Unit = control.Item3,
                State = CapabilityState.Unsupported,
                ReasonUnavailable = "No approved AMD control interface is available.",
                IsReadOnly = true
            });
        }

        report.Monitors.AddRange(new[]
        {
            new MonitorCapability { Id = "temperature", DisplayName = "GPU Temperature", Unit = "°C", State = CapabilityState.Unavailable, ReasonUnavailable = "AMD vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "gpu_usage", DisplayName = "GPU Usage", Unit = "%", State = CapabilityState.Unavailable, ReasonUnavailable = "AMD vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "vram_usage", DisplayName = "VRAM Usage", Unit = "MB", State = CapabilityState.Unavailable, ReasonUnavailable = "AMD vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "core_clock", DisplayName = "Core Clock", Unit = "MHz", State = CapabilityState.Unavailable, ReasonUnavailable = "AMD vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "memory_clock", DisplayName = "Memory Clock", Unit = "MHz", State = CapabilityState.Unavailable, ReasonUnavailable = "AMD vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "power", DisplayName = "Power Consumption", Unit = "W", State = CapabilityState.Unavailable, ReasonUnavailable = "AMD vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "fan_speed", DisplayName = "Fan Speed", Unit = "%", State = CapabilityState.Unavailable, ReasonUnavailable = "AMD vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "voltage", DisplayName = "Voltage", Unit = "V", State = CapabilityState.Unsupported }
        });

        return report;
    }

    public HardwareTelemetry ReadTelemetry(GpuInfo gpu)
    {
        var telemetry = new HardwareTelemetry { GpuId = gpu.Id, Timestamp = DateTime.UtcNow };
        foreach (var id in new[] { "temperature", "gpu_usage", "vram_usage", "core_clock", "memory_clock", "power", "fan_speed", "voltage" })
        {
            var state = id == "voltage" ? CapabilityState.Unsupported : CapabilityState.Unavailable;
            telemetry.Values[id] = null;
            telemetry.States[id] = state;
        }
        return telemetry;
    }

    public HardwareApplyResult ApplySettings(GpuInfo gpu, GpuSettings settings)
    {
        var result = new HardwareApplyResult { Success = false };
        foreach (var id in new[] { "core_clock", "memory_clock", "power_limit", "temperature_limit", "fan_speed", "voltage" })
        {
            if (GetRequestedValue(settings, id).HasValue)
                result.UnsupportedSettings[id] = "AMD hardware control is unavailable.";
        }
        result.Message = "No AMD settings were applied because no real control interface is available.";
        return result;
    }
    
    private static double? GetRequestedValue(GpuSettings settings, string id) => id switch
    {
        "core_clock" => settings.CoreClockOffsetMhz,
        "memory_clock" => settings.MemoryClockOffsetMhz,
        "power_limit" => settings.PowerLimitPercent,
        "temperature_limit" => settings.TemperatureLimitC,
        "fan_speed" => settings.FanSpeedPercent,
        "voltage" => settings.VoltageMv,
        _ => null
    };

    public HardwareApplyResult ResetToDefaults(GpuInfo gpu) => new()
    {
        Success = false,
        Message = "AMD reset is unavailable because no real control interface is available."
    };
    public void Dispose() { }
}
