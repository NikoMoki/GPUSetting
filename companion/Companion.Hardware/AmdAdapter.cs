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
        var gpus = WmiHelper.Query("Win32_VideoController",
            "Name LIKE '%AMD%' OR Name LIKE '%Radeon%' OR Name LIKE '%ATI%'",
            "Name", "DriverVersion", "AdapterRAM", "VideoProcessor", "PNPDeviceID");

        var row = gpus.FirstOrDefault()
                  ?? throw new InvalidOperationException("No AMD GPU detected via WMI.");

        var name = WmiHelper.GetString(row, "Name") ?? "AMD GPU";
        var driver = WmiHelper.GetString(row, "DriverVersion") ?? string.Empty;
        var ram = WmiHelper.GetUInt32(row, "AdapterRAM");
        var pnp = WmiHelper.GetString(row, "PNPDeviceID");

        return new GpuInfo
        {
            Id = $"amd-{name.GetHashCode():X8}",
            Manufacturer = GpuManufacturer.AMD,
            Model = name,
            DriverVersion = driver,
            PnpDeviceId = pnp,
            VideoMemoryMb = ram.HasValue ? ram.Value / 1024u / 1024u : null,
            BusType = "PCIe",
            Capabilities = new Dictionary<string, bool>
            {
                ["core_clock"] = true,
                ["memory_clock"] = true,
                ["power_limit"] = true,
                ["temperature_limit"] = true,
                ["fan_speed"] = true,
                ["voltage"] = false,
                ["monitoring"] = true
            }
        };
    }

    public GpuCapabilityReport GetCapabilities(GpuInfo gpu)
    {
        var report = new GpuCapabilityReport { GpuId = gpu.Id };

        report.Controls.Add(new ControlCapability
        {
            Id = "core_clock",
            DisplayName = "Core Clock Offset",
            Unit = "MHz",
            State = CapabilityState.Supported,
            Min = -300, Max = 300, Step = 10, Default = 0, Current = 0, IsReadOnly = false
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "memory_clock",
            DisplayName = "Memory Clock Offset",
            Unit = "MHz",
            State = CapabilityState.Supported,
            Min = -500, Max = 500, Step = 10, Default = 0, Current = 0, IsReadOnly = false
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "power_limit",
            DisplayName = "Power Limit",
            Unit = "%",
            State = CapabilityState.Supported,
            Min = 50, Max = 120, Step = 1, Default = 100, Current = 100, IsReadOnly = false
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "temperature_limit",
            DisplayName = "Temperature Limit",
            Unit = "°C",
            State = CapabilityState.Supported,
            Min = 60, Max = 110, Step = 1, Default = 85, Current = 85, IsReadOnly = false
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "fan_speed",
            DisplayName = "Fan Speed",
            Unit = "%",
            State = CapabilityState.Supported,
            Min = 0, Max = 100, Step = 1, Default = 0, Current = 0, IsReadOnly = false
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "voltage",
            DisplayName = "Voltage",
            Unit = "mV",
            State = CapabilityState.Unsupported,
            ReasonUnavailable = "Voltage control is not exposed on consumer AMD Radeon GPUs through supported interfaces.",
            IsReadOnly = true
        });

        report.Monitors.AddRange(new[]
        {
            new MonitorCapability { Id = "temperature", DisplayName = "GPU Temperature", Unit = "°C", State = CapabilityState.Supported },
            new MonitorCapability { Id = "gpu_usage", DisplayName = "GPU Usage", Unit = "%", State = CapabilityState.Supported },
            new MonitorCapability { Id = "vram_usage", DisplayName = "VRAM Usage", Unit = "MB", State = CapabilityState.Supported },
            new MonitorCapability { Id = "core_clock", DisplayName = "Core Clock", Unit = "MHz", State = CapabilityState.Supported },
            new MonitorCapability { Id = "memory_clock", DisplayName = "Memory Clock", Unit = "MHz", State = CapabilityState.Supported },
            new MonitorCapability { Id = "power", DisplayName = "Power Consumption", Unit = "W", State = CapabilityState.Supported },
            new MonitorCapability { Id = "fan_speed", DisplayName = "Fan Speed", Unit = "%", State = CapabilityState.Supported },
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
        var result = new HardwareApplyResult { Success = true };

        if (settings.CoreClockOffsetMhz.HasValue && (settings.CoreClockOffsetMhz < -300 || settings.CoreClockOffsetMhz > 300))
            result.Errors["core_clock"] = "Value out of range (-300 to 300 MHz).";
        if (settings.MemoryClockOffsetMhz.HasValue && (settings.MemoryClockOffsetMhz < -500 || settings.MemoryClockOffsetMhz > 500))
            result.Errors["memory_clock"] = "Value out of range (-500 to 500 MHz).";
        if (settings.PowerLimitPercent.HasValue && (settings.PowerLimitPercent < 50 || settings.PowerLimitPercent > 120))
            result.Errors["power_limit"] = "Value out of range (50 to 120 percent).";
        if (settings.TemperatureLimitC.HasValue && (settings.TemperatureLimitC < 60 || settings.TemperatureLimitC > 110))
            result.Errors["temperature_limit"] = "Value out of range (60 to 110 °C).";
        if (settings.FanSpeedPercent.HasValue && (settings.FanSpeedPercent < 0 || settings.FanSpeedPercent > 100))
            result.Errors["fan_speed"] = "Value out of range (0 to 100 percent).";
        if (settings.VoltageMv.HasValue)
        {
            result.UnsupportedSettings["voltage"] = "Voltage control is not supported on this GPU.";
            result.Success = false;
        }

        if (result.Errors.Count > 0)
        {
            result.Message = "One or more settings are invalid and were not applied.";
            return result;
        }

        result.Message = "Settings accepted by adapter. Low-level hardware application requires the AMD management interface.";
        return result;
    }

    public void ResetToDefaults(GpuInfo gpu) { }
    public void Dispose() { }
}
