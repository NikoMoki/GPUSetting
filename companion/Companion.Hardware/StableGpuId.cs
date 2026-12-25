using System.Security.Cryptography;
using System.Text;

namespace Companion.Hardware;

public static class StableGpuId
{
    public static string Create(string manufacturer, string? pnpDeviceId, string? model)
    {
        var prefix = manufacturer.ToLowerInvariant();
        var identity = !string.IsNullOrWhiteSpace(pnpDeviceId)
            ? pnpDeviceId.Trim()
            : $"{manufacturer}:{model?.Trim()}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
        return $"{prefix}-{Convert.ToHexString(bytes)[..16].ToLowerInvariant()}";
    }
}
