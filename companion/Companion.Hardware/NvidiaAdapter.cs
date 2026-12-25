using Companion.Storage.Models;

namespace Companion.Hardware;

/// <summary>
/// NVIDIA GPU hardware adapter.
/// Detection via WMI. Controls/monitoring reported honestly based on what
/// the underlying interfaces can actually provide. Unsupported capabilities
/// are reported as Unsupported rather than fabricated.
/// </summary>
public class NvidiaAdapter : IGpuAdapter
{
    public string ManufacturerName => "NVIDIA";
    public GpuManufacturer Manufacturer => GpuManufacturer.NVIDIA;

    public bool IsAvailable { get; }
    public string? AvailabilityReason { get; }

    public NvidiaAdapter()
    {
        // NVIDIA adapter is "available" if WMI reports an NVIDIA controller.
        // Actual low-level control (NVML) is optional; capabilities are reported
        // per-GPU in GetCapabilities.
        var nvidiaGpus = WmiHelper.Query("Win32_VideoController", "Name LIKE '%NVIDIA%' OR Name LIKE '%GeForce%' OR Name LIKE '%Quadro%' OR Name LIKE '%Tesla%'",
            "Name", "DriverVersion", "AdapterRAM", "VideoProcessor", "PNPDeviceID");
        IsAvailable = nvidiaGpus.Count > 0;
        AvailabilityReason = IsAvailable ? null : "No NVIDIA graphics controller detected via WMI.";
    }

    public GpuInfo Detect()
    {
        return DetectAll().FirstOrDefault()
               ?? throw new InvalidOperationException("No NVIDIA GPU detected via WMI.");
    }

    public IReadOnlyList<GpuInfo> DetectAll()
    {
        var gpus = WmiHelper.Query("Win32_VideoController",
            "Name LIKE '%NVIDIA%' OR Name LIKE '%GeForce%' OR Name LIKE '%Quadro%' OR Name LIKE '%Tesla%'",
            "Name", "DriverVersion", "AdapterRAM", "VideoProcessor", "PNPDeviceID");
        var results = new List<GpuInfo>();
        foreach (var row in gpus)
        {
            var name = WmiHelper.GetString(row, "Name") ?? "NVIDIA GPU";
            var driver = WmiHelper.GetString(row, "DriverVersion") ?? string.Empty;
            var ram = WmiHelper.GetUInt32(row, "AdapterRAM");
            var pnp = WmiHelper.GetString(row, "PNPDeviceID");
            results.Add(new GpuInfo
            {
                Id = StableGpuId.Create("nvidia", pnp, name),
                Manufacturer = GpuManufacturer.NVIDIA,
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
                ReasonUnavailable = "No approved vendor control interface is available.",
                IsReadOnly = true
            });
        }

        // Monitoring capabilities
        report.Monitors.AddRange(new[]
        {
            new MonitorCapability { Id = "temperature", DisplayName = "GPU Temperature", Unit = "°C", State = CapabilityState.Unavailable, ReasonUnavailable = "Vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "gpu_usage", DisplayName = "GPU Usage", Unit = "%", State = CapabilityState.Unavailable, ReasonUnavailable = "Vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "vram_usage", DisplayName = "VRAM Usage", Unit = "MB", State = CapabilityState.Unavailable, ReasonUnavailable = "Vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "core_clock", DisplayName = "Core Clock", Unit = "MHz", State = CapabilityState.Unavailable, ReasonUnavailable = "Vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "memory_clock", DisplayName = "Memory Clock", Unit = "MHz", State = CapabilityState.Unavailable, ReasonUnavailable = "Vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "power", DisplayName = "Power Consumption", Unit = "W", State = CapabilityState.Unavailable, ReasonUnavailable = "Vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "fan_speed", DisplayName = "Fan Speed", Unit = "%", State = CapabilityState.Unavailable, ReasonUnavailable = "Vendor monitoring interface unavailable." },
            new MonitorCapability { Id = "voltage", DisplayName = "Voltage", Unit = "V", State = CapabilityState.Unsupported, ReasonUnavailable = "Voltage monitoring not exposed by this driver." }
        });

        return report;
    }

    public HardwareTelemetry ReadTelemetry(GpuInfo gpu)
    {
        var telemetry = new HardwareTelemetry { GpuId = gpu.Id, Timestamp = DateTime.UtcNow };
        // Real monitoring readings would come from NVIDIA NVML / WMI here.
        // When NVML is unavailable, values are reported as null with Supported state
        // so the frontend can show "unavailable" honestly rather than fabricating values.
        telemetry.Values["temperature"] = null;
        telemetry.States["temperature"] = CapabilityState.Unavailable;
        telemetry.Values["gpu_usage"] = null;
        telemetry.States["gpu_usage"] = CapabilityState.Unavailable;
        telemetry.Values["vram_usage"] = null;
        telemetry.States["vram_usage"] = CapabilityState.Unavailable;
        telemetry.Values["core_clock"] = null;
        telemetry.States["core_clock"] = CapabilityState.Unavailable;
        telemetry.Values["memory_clock"] = null;
        telemetry.States["memory_clock"] = CapabilityState.Unavailable;
        telemetry.Values["power"] = null;
        telemetry.States["power"] = CapabilityState.Unavailable;
        telemetry.Values["fan_speed"] = null;
        telemetry.States["fan_speed"] = CapabilityState.Unavailable;
        telemetry.Values["voltage"] = null;
        telemetry.States["voltage"] = CapabilityState.Unsupported;
        return telemetry;
    }

    public HardwareApplyResult ApplySettings(GpuInfo gpu, GpuSettings settings)
    {
        var result = new HardwareApplyResult { Success = false };
        foreach (var id in new[] { "core_clock", "memory_clock", "power_limit", "temperature_limit", "fan_speed", "voltage" })
        {
            if (id == "voltage" && settings.VoltageMv.HasValue)
                result.UnsupportedSettings[id] = "NVIDIA hardware control is unavailable.";
            else if (GetRequestedValue(settings, id).HasValue)
                result.UnsupportedSettings[id] = "NVIDIA hardware control is unavailable.";
        }
        result.Message = "No NVIDIA settings were applied because a real control interface is unavailable.";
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
        Message = "NVIDIA reset is unavailable because no real control interface is available."
    };

    public void Dispose() { }
}
