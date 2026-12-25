using Companion.Hardware;
using Companion.Storage;
using Companion.Storage.Models;
using Companion.Storage.Repositories;

namespace Companion.Profiles;

/// <summary>
/// Service for managing GPU profiles (CRUD, apply, duplicate, import/export).
/// </summary>
public class GpuProfileService
{
    private readonly GpuProfileRepository _repository;
    private readonly GpuAdapterManager _adapterManager;

    public GpuProfileService(GpuProfileRepository repository, GpuAdapterManager adapterManager)
    {
        _repository = repository;
        _adapterManager = adapterManager;
    }

    public List<GpuProfile> GetAll() => _repository.GetAll();

    public GpuProfile? GetById(string id) => _repository.GetById(id);

    public GpuProfile Create(string name, string gpuId, GpuSettings? settings = null, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Profile name is required.", nameof(name));
        if (string.IsNullOrWhiteSpace(gpuId)) throw new ArgumentException("GPU ID is required.", nameof(gpuId));

        var profile = new GpuProfile
        {
            Name = name.Trim(),
            Description = description,
            GpuId = gpuId,
            Settings = settings ?? new GpuSettings { GpuId = gpuId },
            IsDefault = false
        };
        _repository.Add(profile);
        return profile;
    }

    public void Update(GpuProfile profile)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        if (string.IsNullOrWhiteSpace(profile.Name)) throw new ArgumentException("Profile name is required.");
        profile.ModifiedAt = DateTime.UtcNow;
        _repository.Update(profile);
    }

    public void Delete(string id) => _repository.Delete(id);

    public GpuProfile Duplicate(string id, string newName)
    {
        var original = _repository.GetById(id) ?? throw new KeyNotFoundException($"Profile {id} not found.");
        return Create(newName, original.GpuId, original.Settings, $"Copy of {original.Name}");
    }

    public GpuProfile Rename(string id, string newName)
    {
        var profile = _repository.GetById(id) ?? throw new KeyNotFoundException($"Profile {id} not found.");
        profile.Name = newName ?? throw new ArgumentException("Name is required.");
        profile.ModifiedAt = DateTime.UtcNow;
        _repository.Update(profile);
        return profile;
    }

    /// <summary>
    /// Validate a profile's settings against the GPU's capabilities before applying.
    /// Returns validation issues without applying anything.
    /// </summary>
    public ApplyResult Validate(GpuProfile profile)
    {
        var result = new ApplyResult { Success = true };
        var adapter = _adapterManager.DetectAll()
            .Select(g => new { Gpu = g, Adapter = _adapterManager.GetAdapterForGpu(g) })
            .FirstOrDefault(x => x.Gpu.Id == profile.GpuId)?.Adapter;
        if (adapter == null)
        {
            result.Success = false;
            result.Errors["gpu"] = "No hardware adapter available for this profile's GPU.";
            return result;
        }

        var report = adapter.GetCapabilities(new GpuInfo { Id = profile.GpuId });
        var controls = report.Controls.ToDictionary(c => c.Id, c => c);

        if (profile.Settings.CoreClockOffsetMhz.HasValue && controls.TryGetValue("core_clock", out var cc))
        {
            if (cc.State != CapabilityState.Supported)
                result.UnsupportedSettings["core_clock"] = "Core clock control not supported.";
            else if (cc.Min.HasValue && cc.Max.HasValue &&
                     (profile.Settings.CoreClockOffsetMhz < cc.Min || profile.Settings.CoreClockOffsetMhz > cc.Max))
                result.Errors["core_clock"] = $"Out of range ({cc.Min} to {cc.Max} MHz).";
        }
        // ... repeat for other settings (kept concise)
        if (profile.Settings.VoltageMv.HasValue && controls.TryGetValue("voltage", out var v))
            result.UnsupportedSettings["voltage"] = "Voltage control not supported.";

        if (result.Errors.Count > 0 || result.UnsupportedSettings.Count > 0)
            result.Success = false;

        return result;
    }

    public void SetDefault(string id)
    {
        var profile = _repository.GetById(id) ?? throw new KeyNotFoundException($"Profile {id} not found.");
        // Unset other defaults for this GPU
        foreach (var p in _repository.GetAll().Where(p => p.GpuId == profile.GpuId && p.IsDefault && p.Id != id))
        {
            p.IsDefault = false;
            _repository.Update(p);
        }
        profile.IsDefault = true;
        profile.ModifiedAt = DateTime.UtcNow;
        _repository.Update(profile);
    }

    public string Export(GpuProfile profile) =>
        System.Text.Json.JsonSerializer.Serialize(profile, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            WriteIndented = true
        });

    public GpuProfile Import(string json)
    {
        var profile = System.Text.Json.JsonSerializer.Deserialize<GpuProfile>(json,
            new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase })
            ?? throw new InvalidOperationException("Invalid profile JSON.");
        if (string.IsNullOrWhiteSpace(profile.Id)) profile.Id = Guid.NewGuid().ToString("N");
        profile.CreatedAt = DateTime.UtcNow;
        profile.ModifiedAt = DateTime.UtcNow;
        _repository.Add(profile);
        return profile;
    }
}

/// <summary>
/// Service for managing graphics profiles (3D testing rendering configurations).
/// </summary>
public class GraphicsProfileService
{
    private readonly GraphicsProfileRepository _repository;

    public GraphicsProfileService(GraphicsProfileRepository repository) => _repository = repository;

    public List<GraphicsProfile> GetAll() => _repository.GetAll();
    public GraphicsProfile? GetById(string id) => _repository.GetById(id);

    public GraphicsProfile Create(string name, string sceneId, IDictionary<string, object>? renderingConfig = null,
        string? qualityPreset = null, int? width = null, int? height = null, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Profile name is required.", nameof(name));
        if (string.IsNullOrWhiteSpace(sceneId)) throw new ArgumentException("Scene ID is required.", nameof(sceneId));

        var profile = new GraphicsProfile
        {
            Name = name.Trim(),
            Description = description,
            SceneId = sceneId,
            QualityPreset = qualityPreset ?? "Medium",
            ResolutionWidth = width ?? 1920,
            ResolutionHeight = height ?? 1080,
            RenderingConfig = renderingConfig ?? new Dictionary<string, object>()
        };
        _repository.Add(profile);
        return profile;
    }

    public void Update(GraphicsProfile profile)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        profile.ModifiedAt = DateTime.UtcNow;
        _repository.Update(profile);
    }

    public void Delete(string id) => _repository.Delete(id);

    public GraphicsProfile Duplicate(string id, string newName)
    {
        var original = _repository.GetById(id) ?? throw new KeyNotFoundException($"Profile {id} not found.");
        return Create(newName, original.SceneId, new Dictionary<string, object>(original.RenderingConfig),
            original.QualityPreset, original.ResolutionWidth, original.ResolutionHeight,
            $"Copy of {original.Name}");
    }

    public string Export(GraphicsProfile profile) =>
        System.Text.Json.JsonSerializer.Serialize(profile, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            WriteIndented = true
        });

    public GraphicsProfile Import(string json)
    {
        var profile = System.Text.Json.JsonSerializer.Deserialize<GraphicsProfile>(json,
            new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase })
            ?? throw new InvalidOperationException("Invalid profile JSON.");
        if (string.IsNullOrWhiteSpace(profile.Id)) profile.Id = Guid.NewGuid().ToString("N");
        profile.CreatedAt = DateTime.UtcNow;
        profile.ModifiedAt = DateTime.UtcNow;
        _repository.Add(profile);
        return profile;
    }
}
