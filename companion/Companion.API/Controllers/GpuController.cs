using Companion.API;
using Companion.Hardware;
using Companion.Monitoring;
using Companion.Profiles;
using Companion.Security;
using Companion.Storage;
using Companion.Storage.Models;
using Companion.Storage.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Companion.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GpuController : ControllerBase
{
    private readonly GpuAdapterManager _adapterManager;
    private readonly GpuMonitoringService _monitoring;
    private readonly LocalAccessTokenService _tokens;

    public GpuController(GpuAdapterManager adapterManager, GpuMonitoringService monitoring, LocalAccessTokenService tokens)
    {
        _adapterManager = adapterManager;
        _monitoring = monitoring;
        _tokens = tokens;
    }

    [HttpGet("detect")]
    public IActionResult Detect()
    {
        var gpus = _adapterManager.DetectAll();
        return Ok(new { gpus, count = gpus.Count });
    }

    [HttpGet("capabilities/{gpuId}")]
    public IActionResult Capabilities(string gpuId)
    {
        var gpu = _adapterManager.DetectAll().FirstOrDefault(g => g.Id == gpuId);
        if (gpu == null) return NotFound(new { error = "GPU not found." });
        var adapter = _adapterManager.GetAdapterForGpu(gpu);
        if (adapter == null) return NotFound(new { error = "No adapter available for this GPU." });
        return Ok(adapter.GetCapabilities(gpu));
    }

    [HttpGet("telemetry/{gpuId}")]
    public IActionResult Telemetry(string gpuId)
    {
        try
        {
            var telemetry = _monitoring.ReadOnce(gpuId);
            return Ok(telemetry);
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { error = "GPU not found." });
        }
    }

    [HttpPost("apply")]
    public IActionResult Apply([FromBody] GpuSettings settings)
    {
        if (!RequestValidator.IsValidGpuId(settings.GpuId))
            return BadRequest(new { error = "Invalid GPU ID." });

        var gpu = _adapterManager.DetectAll().FirstOrDefault(g => g.Id == settings.GpuId);
        if (gpu == null) return NotFound(new { error = "GPU not found." });
        var adapter = _adapterManager.GetAdapterForGpu(gpu);
        if (adapter == null)
            return BadRequest(new { error = "No hardware adapter available for this GPU." });

        // Validate unsupported settings first so we never silently apply invalid ones.
        var report = adapter.GetCapabilities(gpu);
        var unsupported = new Dictionary<string, string>();
        foreach (var c in report.Controls)
        {
            if (c.State != CapabilityState.Supported)
            {
                var requested = GetRequestedValue(settings, c.Id);
                if (requested.HasValue)
                    unsupported[c.Id] = $"{c.DisplayName} is not supported on this GPU.";
            }
        }
        if (unsupported.Count > 0)
            return BadRequest(new { success = false, message = "Profile contains unsupported settings.", unsupported });

        var result = adapter.ApplySettings(gpu, settings);
        if (!result.Success)
            return BadRequest(new { success = false, message = result.Message, errors = result.Errors, unsupported = result.UnsupportedSettings });

        return Ok(new { success = true, message = result.Message });
    }

    [HttpPost("reset/{gpuId}")]
    public IActionResult Reset(string gpuId)
    {
        var gpu = _adapterManager.DetectAll().FirstOrDefault(g => g.Id == gpuId);
        if (gpu == null) return NotFound(new { error = "GPU not found." });
        var adapter = _adapterManager.GetAdapterForGpu(gpu);
        if (adapter == null) return NotFound(new { error = "No adapter available." });

        var result = adapter.ResetToDefaults(gpu);
        if (!result.Success)
            return BadRequest(new { success = false, message = result.Message, errors = result.Errors });
        return Ok(new { success = true, message = result.Message });
    }

    private static double? GetRequestedValue(GpuSettings s, string id) => id switch
    {
        "core_clock" => s.CoreClockOffsetMhz,
        "memory_clock" => s.MemoryClockOffsetMhz,
        "power_limit" => s.PowerLimitPercent,
        "temperature_limit" => s.TemperatureLimitC,
        "fan_speed" => s.FanSpeedPercent,
        "voltage" => s.VoltageMv,
        _ => null
    };
}
