using Companion.Hardware;
using Companion.Storage;

namespace Companion.Monitoring;

/// <summary>
/// Polls GPU telemetry from hardware adapters at a fixed interval and notifies
/// subscribers. Real-time telemetry is broadcast to the frontend via WebSocket
/// in the API layer.
/// </summary>
public class GpuMonitoringService : IDisposable
{
    private readonly GpuAdapterManager _adapterManager;
    private readonly System.Threading.Timer? _timer;
    private readonly TimeSpan _pollInterval;
    private readonly object _lock = new();

    public event Action<HardwareTelemetry>? TelemetryReceived;

    public GpuMonitoringService(GpuAdapterManager adapterManager, TimeSpan? pollInterval = null)
    {
        _adapterManager = adapterManager;
        _pollInterval = pollInterval ?? TimeSpan.FromSeconds(2);
        _timer = new System.Threading.Timer(_ => PollAll(), null, _pollInterval, _pollInterval);
    }

    private void PollAll()
    {
        lock (_lock)
        {
            foreach (var gpu in _adapterManager.DetectAll())
            {
                var adapter = _adapterManager.GetAdapterForGpu(gpu);
                if (adapter == null || !adapter.IsAvailable) continue;

                try
                {
                    var telemetry = adapter.ReadTelemetry(gpu);
                    TelemetryReceived?.Invoke(telemetry);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Telemetry read failed for {gpu.Model}: {ex.Message}");
                }
            }
        }
    }

    public HardwareTelemetry ReadOnce(string gpuId)
    {
        lock (_lock)
        {
            foreach (var gpu in _adapterManager.DetectAll())
            {
                if (gpu.Id != gpuId) continue;
                var adapter = _adapterManager.GetAdapterForGpu(gpu);
                if (adapter == null) throw new InvalidOperationException($"No adapter available for GPU {gpuId}.");
                return adapter.ReadTelemetry(gpu);
            }
        }
        throw new KeyNotFoundException($"GPU {gpuId} not found.");
    }

    public void Dispose()
    {
        _timer?.Dispose();
    }
}
