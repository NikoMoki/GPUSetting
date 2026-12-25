using System.Management;

namespace Companion.Hardware;

/// <summary>
/// Helper for Windows Management Instrumentation (WMI) queries used to detect
/// graphics adapters and read basic static GPU information.
/// </summary>
internal static class WmiHelper
{
    public static List<Dictionary<string, object?>> Query(string wmiClass, string? condition = null, params string[] properties)
    {
        var results = new List<Dictionary<string, object?>>();
        try
        {
            var query = condition == null
                ? new SelectQuery(wmiClass)
                : new SelectQuery(wmiClass, condition);

            using var searcher = new ManagementObjectSearcher(query);
            using var collection = searcher.Get();

            foreach (var obj in collection.OfType<ManagementBaseObject>())
            {
                var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var prop in properties.Length > 0 ? properties : GetProperties(obj))
                {
                    try
                    {
                        row[prop] = obj[prop];
                    }
                    catch
                    {
                        row[prop] = null;
                    }
                }
                results.Add(row);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"WMI query failed for {wmiClass}: {ex.Message}");
        }
        return results;
    }

    private static IEnumerable<string> GetProperties(ManagementBaseObject obj)
    {
        foreach (var prop in obj.Properties.OfType<PropertyData>())
        {
            yield return prop.Name!;
        }
    }

    public static string? GetString(Dictionary<string, object?> row, string key)
    {
        if (row.TryGetValue(key, out var val) && val != null)
            return val.ToString();
        return null;
    }

    public static uint? GetUInt32(Dictionary<string, object?> row, string key)
    {
        if (row.TryGetValue(key, out var val) && val != null)
        {
            try
            {
                return Convert.ToUInt32(val);
            }
            catch { }
        }
        return null;
    }

    public static GpuManufacturer DetectManufacturer(string? name, string? pnpDeviceId)
    {
        var combined = $"{(name ?? string.Empty)} {(pnpDeviceId ?? string.Empty)}".ToUpperInvariant();
        if (combined.Contains("NVIDIA") || combined.Contains("GEFORCE") || combined.Contains("QUADRO") || combined.Contains("TESLA") || combined.Contains("10DE"))
            return GpuManufacturer.NVIDIA;
        if (combined.Contains("AMD") || combined.Contains("RADEON") || combined.Contains("ATI") || combined.Contains("1002"))
            return GpuManufacturer.AMD;
        if (combined.Contains("INTEL") || combined.Contains("UHD") || combined.Contains("IRIS") || combined.Contains("8086"))
            return GpuManufacturer.Intel;
        return GpuManufacturer.Unknown;
    }
}
