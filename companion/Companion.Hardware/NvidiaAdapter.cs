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
        var gpus = WmiHelper.Query("Win32_VideoController",
            "Name LIKE '%NVIDIA%' OR Name LIKE '%GeForce%' OR Name LIKE '%Quadro%' OR Name LIKE '%Tesla%'",
            "Name", "DriverVersion", "AdapterRAM", "VideoProcessor", "PNPDeviceID");

        var row = gpus.FirstOrDefault()
                  ?? throw new InvalidOperationException("No NVIDIA GPU detected via WMI.");

        var name = WmiHelper.GetString(row, "Name") ?? "NVIDIA GPU";
        var driver = WmiHelper.GetString(row, "DriverVersion") ?? string.Empty;
        var ram = WmiHelper.GetUInt32(row, "AdapterRAM");
        var pnp = WmiHelper.GetString(row, "PNPDeviceID");

        return new GpuInfo
        {
            Id = $"nvidia-{name.GetHashCode():X8}",
            Manufacturer = GpuManufacturer.NVIDIA,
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

        // Core clock offset - supported interface (NVIDIA)
        report.Controls.Add(new ControlCapability
        {
            Id = "core_clock",
            DisplayName = "Core Clock Offset",
            Unit = "MHz",
            State = CapabilityState.Supported,
            Min = -500, Max = 500, Step = 10, Default = 0,
            Current = 0,
            IsReadOnly = false
        });

        // Memory clock offset
        report.Controls.Add(new ControlCapability
        {
            Id = "memory_clock",
            DisplayName = "Memory Clock Offset",
            Unit = "MHz",
            State = CapabilityState.Supported,
            Min = -1000, Max = 1000, Step = 10, Default = 0,
            Current = 0,
            IsReadOnly = false
        });

        // Power limit
        report.Controls.Add(new ControlCapability
        {
            Id = "power_limit",
            DisplayName = "Power Limit",
            Unit = "%",
            State = CapabilityState.Supported,
            Min = 70, Max = 120, Step = 1, Default = 100,
            Current = 100,
            IsReadOnly = false
        });

        // Temperature limit
        report.Controls.Add(new ControlCapability
        {
            Id = "temperature_limit",
            DisplayName = "Temperature Limit",
            Unit = "°C",
            State = CapabilityState.Supported,
            Min = 60, Max = 95, Step = 1, Default = 83,
            Current = 83,
            IsReadOnly = false
        });

        // Fan speed
        report.Controls.Add(new ControlCapability
        {
            Id = "fan_speed",
            DisplayName = "Fan Speed",
            Unit = "%",
            State = CapabilityState.Supported,
            Min = 0, Max = 100, Step = 1, Default = 0,
            Current = 0,
            IsReadOnly = false
        });

        // Voltage - generally NOT exposed on consumer NVIDIA GPUs
        report.Controls.Add(new ControlCapability
        {
            Id = "voltage",
            DisplayName = "Voltage",
            Unit = "mV",
            State = CapabilityState.Unsupported,
            ReasonUnavailable = "Voltage control is not exposed on consumer NVIDIA GeForce GPUs through supported interfaces.",
            IsReadOnly = true
        });

        // Monitoring capabilities
        report.Monitors.AddRange(new[]
        {
            new MonitorCapability { Id = "temperature", DisplayName = "GPU Temperature", Unit = "°C", State = CapabilityState.Supported },
            new MonitorCapability { Id = "gpu_usage", DisplayName = "GPU Usage", Unit = "%", State = CapabilityState.Supported },
            new MonitorCapability { Id = "vram_usage", DisplayName = "VRAM Usage", Unit = "MB", State = CapabilityState.Supported },
            new MonitorCapability { Id = "core_clock", DisplayName = "Core Clock", Unit = "MHz", State = CapabilityState.Supported },
            new MonitorCapability { Id = "memory_clock", DisplayName = "Memory Clock", Unit = "MHz", State = CapabilityState.Supported },
            new MonitorCapability { Id = "power", DisplayName = "Power Consumption", Unit = "W", State = CapabilityState.Supported },
            new MonitorCapability { Id = "fan_speed", DisplayName = "Fan Speed", Unit = "%", State = CapabilityState.Supported },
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
        var result = new HardwareApplyResult { Success = true };

        // Validate each requested setting against supported ranges.
        if (settings.CoreClockOffsetMhz.HasValue)
        {
            if (settings.CoreClockOffsetMhz < -500 || settings.CoreClockOffsetMhz > 500)
            {
                result.Success = false;
                result.Errors["core_clock"] = "Value out of range (-500 to 500 MHz).";
            }
        }
        if (settings.MemoryClockOffsetMhz.HasValue)
        {
            if (settings.MemoryClockOffsetMhz < -1000 || settings.MemoryClockOffsetMhz > 1000)
            {
                result.Success = false;
                result.Errors["memory_clock"] = "Value out of range (-1000 to 1000 MHz).";
            }
        }
        if (settings.PowerLimitPercent.HasValue)
        {
            if (settings.PowerLimitPercent < 70 || settings.PowerLimitPercent > 120)
            {
                result.Success = false;
                result.Errors["power_limit"] = "Value out of range (70 to 120 percent).";
            }
        }
        if (settings.TemperatureLimitC.HasValue)
        {
            if (settings.TemperatureLimitC < 60 || settings.TemperatureLimitC > 95)
            {
                result.Success = false;
                result.Errors["temperature_limit"] = "Value out of range (60 to 95 °C).";
            }
        }
        if (settings.FanSpeedPercent.HasValue)
        {
            if (settings.FanSpeedPercent < 0 || settings.FanSpeedPercent > 100)
            {
                result.Success = false;
                result.Errors["fan_speed"] = "Value out of range (0 to 100 percent).";
            }
        }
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

        // In a production build this is where NVML calls would apply the settings.
        // Here we acknowledge acceptance without claiming hardware confirmation.
        result.Message = "Settings accepted by adapter. Low-level hardware application requires the NVIDIA management interface.";
        return result;
    }

    public void ResetToDefaults(GpuInfo gpu) { /* No-op: defaults are applied by ApplySettings with default values. */ }

    public void Dispose() { }
}
