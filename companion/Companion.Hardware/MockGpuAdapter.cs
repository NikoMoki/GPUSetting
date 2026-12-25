using Companion.Storage.Models;

namespace Companion.Hardware;

/// <summary>
/// MOCK GPU adapter — DEVELOPMENT AND TESTING ONLY.
///
/// This adapter simulates a GPU so the application can be developed and tested
/// without real graphics hardware. It is CLEARLY LABELLED as mock and must never
/// be presented to the user as real hardware. All values are simulated.
///
/// Production hardware detection uses NvidiaAdapter, AmdAdapter and IntelAdapter.
/// </summary>
public class MockGpuAdapter : IGpuAdapter
{
    public string ManufacturerName => "MOCK (Development Only)";
    public GpuManufacturer Manufacturer => GpuManufacturer.NVIDIA;

    public bool IsAvailable => true;
    public string? AvailabilityReason => null;

    private readonly Random _random = new();
    private double _simulatedTemperature = 45.0;

    public GpuInfo Detect() => new()
    {
        Id = "mock-nvidia-rtx-4080",
        Manufacturer = GpuManufacturer.NVIDIA,
        Model = "MOCK - NVIDIA GeForce RTX 4080",
        DriverVersion = "MOCK - 555.99",
        PnpDeviceId = "MOCK\\PCI\\VEN_10DE&DEV_2780",
        VideoMemoryMb = 16384,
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

    public IReadOnlyList<GpuInfo> DetectAll() => new[] { Detect() };

    public GpuCapabilityReport GetCapabilities(GpuInfo gpu)
    {
        var report = new GpuCapabilityReport { GpuId = gpu.Id };
        report.Controls.Add(new ControlCapability
        {
            Id = "core_clock", DisplayName = "Core Clock Offset", Unit = "MHz",
            State = CapabilityState.Supported, Min = -300, Max = 300, Step = 10, Default = 0, Current = 0, IsReadOnly = false
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "memory_clock", DisplayName = "Memory Clock Offset", Unit = "MHz",
            State = CapabilityState.Supported, Min = -500, Max = 500, Step = 10, Default = 0, Current = 0, IsReadOnly = false
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "power_limit", DisplayName = "Power Limit", Unit = "%",
            State = CapabilityState.Supported, Min = 70, Max = 120, Step = 1, Default = 100, Current = 100, IsReadOnly = false
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "temperature_limit", DisplayName = "Temperature Limit", Unit = "°C",
            State = CapabilityState.Supported, Min = 60, Max = 95, Step = 1, Default = 83, Current = 83, IsReadOnly = false
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "fan_speed", DisplayName = "Fan Speed", Unit = "%",
            State = CapabilityState.Supported, Min = 0, Max = 100, Step = 1, Default = 0, Current = 0, IsReadOnly = false
        });
        report.Controls.Add(new ControlCapability
        {
            Id = "voltage", DisplayName = "Voltage", Unit = "mV",
            State = CapabilityState.Unsupported,
            ReasonUnavailable = "Voltage control is not supported (mock).",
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
        // Simulated telemetry - clearly not real hardware readings.
        _simulatedTemperature += (_random.NextDouble() - 0.5) * 2;
        if (_simulatedTemperature < 40) _simulatedTemperature = 40;
        if (_simulatedTemperature > 75) _simulatedTemperature = 75;

        var telemetry = new HardwareTelemetry { GpuId = gpu.Id, Timestamp = DateTime.UtcNow };
        telemetry.Values["temperature"] = Math.Round(_simulatedTemperature, 1);
        telemetry.States["temperature"] = CapabilityState.Supported;
        telemetry.Values["gpu_usage"] = Math.Round(_random.NextDouble() * 30 + 10, 1);
        telemetry.States["gpu_usage"] = CapabilityState.Supported;
        telemetry.Values["vram_usage"] = Math.Round(_random.NextDouble() * 4096 + 2048, 1);
        telemetry.States["vram_usage"] = CapabilityState.Supported;
        telemetry.Values["core_clock"] = Math.Round(2100 + _random.NextDouble() * 200, 1);
        telemetry.States["core_clock"] = CapabilityState.Supported;
        telemetry.Values["memory_clock"] = Math.Round(7000 + _random.NextDouble() * 500, 1);
        telemetry.States["memory_clock"] = CapabilityState.Supported;
        telemetry.Values["power"] = Math.Round(_random.NextDouble() * 100 + 100, 1);
        telemetry.States["power"] = CapabilityState.Supported;
        telemetry.Values["fan_speed"] = Math.Round(_random.NextDouble() * 40 + 40, 1);
        telemetry.States["fan_speed"] = CapabilityState.Supported;
        telemetry.Values["voltage"] = null;
        telemetry.States["voltage"] = CapabilityState.Unsupported;
        return telemetry;
    }

    public HardwareApplyResult ApplySettings(GpuInfo gpu, GpuSettings settings)
    {
        var result = new HardwareApplyResult { Success = false };
        if (settings.VoltageMv.HasValue)
        {
            result.UnsupportedSettings["voltage"] = "Voltage control is not supported (mock).";
            result.Success = false;
        }
        if (result.Errors.Count > 0)
        {
            result.Message = "One or more settings are invalid and were not applied.";
            return result;
        }
        result.Message = "MOCK: No settings were applied to real hardware.";
        return result;
    }

    public HardwareApplyResult ResetToDefaults(GpuInfo gpu) => new()
    {
        Success = false,
        Message = "Mock reset is unavailable in production."
    };
    public void Dispose() { }
}
