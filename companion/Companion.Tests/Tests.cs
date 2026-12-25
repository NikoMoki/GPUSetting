using Xunit;
using Companion.Benchmark;
using Companion.Hardware;
using Companion.Monitoring;
using Companion.Profiles;
using Companion.Security;
using Companion.Storage;
using Companion.Storage.Models;
using Companion.Storage.Repositories;

namespace Companion.Tests;

public class SecurityTests
{
    [Fact]
    public void LocalHostPolicy_AllowsOnlyLoopback()
    {
        Assert.True(LocalHostPolicy.IsLocalBindAddress("127.0.0.1"));
        Assert.True(LocalHostPolicy.IsLocalBindAddress("::1"));
        Assert.True(LocalHostPolicy.IsLocalBindAddress("localhost"));
        Assert.False(LocalHostPolicy.IsLocalBindAddress("192.168.1.50"));
        Assert.False(LocalHostPolicy.IsLocalBindAddress("0.0.0.0"));
        Assert.False(LocalHostPolicy.IsLocalBindAddress("example.com"));
    }

    [Fact]
    public void OriginValidator_RejectsRemoteOrigins()
    {
        var validator = new OriginValidator();
        Assert.True(validator.IsOriginAllowed("http://127.0.0.1:47123"));
        Assert.True(validator.IsOriginAllowed("http://localhost:5173"));
        Assert.False(validator.IsOriginAllowed(null));
        Assert.False(validator.IsOriginAllowed(""));
        Assert.False(validator.IsOriginAllowed("http://evil.example.com"));
        Assert.False(validator.IsOriginAllowed("http://192.168.1.50:47123"));
    }

    [Fact]
    public void AccessToken_IssueAndValidate()
    {
        var service = new LocalAccessTokenService();
        var token = service.IssueToken();
        Assert.True(service.ValidateToken(token));
        service.RevokeToken(token);
        Assert.False(service.ValidateToken(token));
        Assert.False(service.ValidateToken(""));
        Assert.False(service.ValidateToken("invalid-token"));
    }

    [Fact]
    public void RequestValidator_SettingRange()
    {
        Assert.True(RequestValidator.IsValidSettingValue(50, 0, 100));
        Assert.False(RequestValidator.IsValidSettingValue(150, 0, 100));
        Assert.False(RequestValidator.IsValidSettingValue(-10, 0, 100));
        Assert.True(RequestValidator.IsValidSettingValue(null, 0, 100));
        Assert.False(RequestValidator.IsValidGpuId(null));
        Assert.True(RequestValidator.IsValidGpuId("gpu-123"));
        Assert.False(RequestValidator.IsValidProfileName(""));
    }
}

public class RepositoryTests
{
    private static DatabaseContext CreateTempDb() =>
        new(Path.Combine(Path.GetTempPath(), $"gpustest_{Guid.NewGuid():N}.db"));

    [Fact]
    public void GpuProfile_Crud()
    {
        using var db = CreateTempDb();
        var repo = new GpuProfileRepository(db);
        var profile = new GpuProfile
        {
            Name = "Test Profile",
            GpuId = "gpu-1",
            Settings = new GpuSettings { GpuId = "gpu-1", CoreClockOffsetMhz = 50 }
        };
        repo.Add(profile);

        var all = repo.GetAll();
        Assert.Single(all);
        Assert.Equal("Test Profile", all[0].Name);

        var byId = repo.GetById(profile.Id);
        Assert.NotNull(byId);
        Assert.Equal(50, byId!.Settings.CoreClockOffsetMhz);

        byId.Name = "Renamed";
        repo.Update(byId);
        Assert.Equal("Renamed", repo.GetById(profile.Id)!.Name);

        repo.Delete(profile.Id);
        Assert.Empty(repo.GetAll());
    }

    [Fact]
    public void Benchmark_Result_And_Telemetry()
    {
        using var db = CreateTempDb();
        var repo = new BenchmarkRepository(db);
        var result = new BenchmarkResult
        {
            Name = "Test Benchmark",
            Mode = "Standard",
            GpuId = "gpu-1",
            SceneId = "scene-1",
            QualityPreset = "Medium",
            ResolutionWidth = 1920,
            ResolutionHeight = 1080,
            DurationSeconds = 60,
            AverageFps = 75.5,
            MinFps = 60.0,
            MaxFps = 90.0,
            Completed = true,
            StartedAt = DateTime.UtcNow,
            CompletedAt = DateTime.UtcNow.AddSeconds(60)
        };
        repo.Add(result);

        var all = repo.GetAll();
        Assert.Single(all);
        Assert.Equal(75.5, all[0].AverageFps);

        repo.AddTelemetrySample(new BenchmarkTelemetrySample
        {
            BenchmarkId = result.Id,
            Timestamp = DateTime.UtcNow,
            Fps = 70.0,
            GpuUsagePercent = 55.0
        });
        var samples = repo.GetTelemetrySamples(result.Id);
        Assert.Single(samples);
        Assert.Equal(70.0, samples[0].Fps);

        repo.Delete(result.Id);
        Assert.Empty(repo.GetAll());
    }

    [Fact]
    public void GraphicsProfile_Crud()
    {
        using var db = CreateTempDb();
        var repo = new GraphicsProfileRepository(db);
        var profile = new GraphicsProfile
        {
            Name = "Ultra Profile",
            SceneId = "scene-1",
            QualityPreset = "Ultra",
            ResolutionWidth = 3840,
            ResolutionHeight = 2160,
            RenderingConfig = new Dictionary<string, object> { ["ray_tracing"] = true }
        };
        repo.Add(profile);
        Assert.Single(repo.GetAll());

        var byId = repo.GetById(profile.Id);
        Assert.NotNull(byId);
        Assert.Equal("Ultra", byId!.QualityPreset);
        // JSON round-trip deserializes object values as JsonElement.
        var rayTracing = byId.RenderingConfig["ray_tracing"];
        Assert.True(rayTracing is System.Text.Json.JsonElement je && je.GetBoolean());

        repo.Delete(profile.Id);
        Assert.Empty(repo.GetAll());
    }

    [Fact]
    public void AppSetting_GetSet()
    {
        using var db = CreateTempDb();
        var repo = new AppSettingRepository(db);
        Assert.Equal("en", repo.Get("language", "en"));
        repo.Set("language", "de");
        Assert.Equal("de", repo.Get("language", "en"));
    }
}

public class HardwareAdapterTests
{
    [Fact]
    public void StableGpuId_IsPersistentAndNotHashCode()
    {
        var first = StableGpuId.Create("nvidia", "PCI\\\\VEN_10DE&DEV_TEST", "Test GPU");
        var second = StableGpuId.Create("nvidia", "PCI\\\\VEN_10DE&DEV_TEST", "Renamed GPU");
        Assert.Equal(first, second);
        Assert.StartsWith("nvidia-", first);
        Assert.DoesNotContain("hash", first, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AdapterManager_DetectsRealAdaptersOnly()
    {
        using var manager = new GpuAdapterManager(true);
        var adapters = manager.Adapters.ToList();
        // Should include NVIDIA, AMD, Intel, and the clearly-labelled mock.
        Assert.Contains(adapters, a => a.Manufacturer == GpuManufacturer.NVIDIA);
        Assert.Contains(adapters, a => a.Manufacturer == GpuManufacturer.AMD);
        Assert.Contains(adapters, a => a.Manufacturer == GpuManufacturer.Intel);
        Assert.Contains(adapters, a => a.ManufacturerName.Contains("MOCK"));
    }

    [Fact]
    public void MockAdapter_IsClearlyLabelled()
    {
        using var manager = new GpuAdapterManager(true);
        var mock = manager.Adapters.FirstOrDefault(a => a.ManufacturerName.Contains("MOCK"));
        Assert.NotNull(mock);
        Assert.True(mock.IsAvailable);
        var info = mock.Detect();
        Assert.Contains("MOCK", info.Model);
    }

    [Fact]
    public void NvidiaAdapter_ReportsVoltageUnsupported()
    {
        var adapter = new NvidiaAdapter();
        var info = new GpuInfo { Id = "x", Manufacturer = GpuManufacturer.NVIDIA, Model = "Test" };
        var report = adapter.GetCapabilities(info);
        var voltage = report.Controls.FirstOrDefault(c => c.Id == "voltage");
        Assert.NotNull(voltage);
        Assert.Equal(CapabilityState.Unsupported, voltage.State);
    }

    [Fact]
    public void AmdAdapter_DoesNotReportUnimplementedControlsAsSupported()
    {
        var adapter = new AmdAdapter();
        var report = adapter.GetCapabilities(new GpuInfo
        {
            Id = "amd-test",
            Manufacturer = GpuManufacturer.AMD,
            Model = "Test Radeon"
        });
        Assert.All(report.Controls, control => Assert.Equal(CapabilityState.Unsupported, control.State));
        Assert.All(report.Monitors, monitor => Assert.NotEqual(CapabilityState.Supported, monitor.State));
    }

    [Fact]
    public void ApplySettings_RejectsVoltageAndOutOfRange()
    {
        var adapter = new NvidiaAdapter();
        var info = new GpuInfo { Id = "x", Manufacturer = GpuManufacturer.NVIDIA, Model = "Test" };
        var settings = new GpuSettings
        {
            GpuId = "x",
            CoreClockOffsetMhz = 9999, // out of range
            VoltageMv = 1200 // unsupported
        };
        var result = adapter.ApplySettings(info, settings);
        Assert.False(result.Success);
        Assert.Contains("core_clock", result.UnsupportedSettings);
        Assert.Contains("voltage", result.UnsupportedSettings);
    }
}

public class ProfileServiceTests
{
    [Fact]
    public void Validate_ReportsUnsupportedVoltage()
    {
        using var manager = new GpuAdapterManager(true);
        using var db = new DatabaseContext(Path.Combine(Path.GetTempPath(), $"profilesvc_{Guid.NewGuid():N}.db"));
        var service = new GpuProfileService(new GpuProfileRepository(db), manager);

        var profile = service.Create("Voltage Profile", "mock-nvidia-rtx-4080",
            new GpuSettings { GpuId = "mock-nvidia-rtx-4080", VoltageMv = 1200 });

        var validation = service.Validate(profile);
        Assert.False(validation.Success);
        Assert.Contains("voltage", validation.UnsupportedSettings);
    }

    [Fact]
    public void Duplicate_ReturnsCopy()
    {
        using var manager = new GpuAdapterManager(true);
        using var db = new DatabaseContext(Path.Combine(Path.GetTempPath(), $"profilesvc2_{Guid.NewGuid():N}.db"));
        var service = new GpuProfileService(new GpuProfileRepository(db), manager);

        var original = service.Create("Original", "mock-nvidia-rtx-4080",
            new GpuSettings { GpuId = "mock-nvidia-rtx-4080", CoreClockOffsetMhz = 100 });

        var copy = service.Duplicate(original.Id, "Copy");
        Assert.NotEqual(original.Id, copy.Id);
        Assert.Equal("Copy", copy.Name);
        Assert.Equal(100, copy.Settings.CoreClockOffsetMhz);
    }
}

public class BenchmarkEngineTests
{
    [Fact]
    public void StandardBenchmark_EnforcesFixedConfiguration()
    {
        using var manager = new GpuAdapterManager(true);
        using var db = new DatabaseContext(Path.Combine(Path.GetTempPath(), $"benchmark_standard_{Guid.NewGuid():N}.db"));
        using var monitoring = new GpuMonitoringService(manager, TimeSpan.FromSeconds(60));
        var repository = new BenchmarkRepository(db);
        using var engine = new BenchmarkEngine(monitoring, repository, manager);

        var result = engine.Start(new BenchmarkConfiguration
        {
            Name = "Standard",
            Mode = BenchmarkMode.Standard,
            SceneId = "ignored",
            QualityPreset = "Ultra",
            ResolutionWidth = 2560,
            ResolutionHeight = 1440,
            DurationSeconds = 5,
            GpuId = "mock-nvidia-rtx-4080"
        });

        Assert.Equal("builtin-standard", result.Result.SceneId);
        Assert.Equal("High", result.Result.QualityPreset);
        Assert.Equal(1920, result.Result.ResolutionWidth);
        Assert.Equal(1080, result.Result.ResolutionHeight);
        Assert.Equal(60, result.Result.DurationSeconds);
        engine.Complete(cancelled: true);
    }

    [Fact]
    public void CancelledBenchmark_IsNotPersisted()
    {
        using var manager = new GpuAdapterManager(true);
        using var db = new DatabaseContext(Path.Combine(Path.GetTempPath(), $"benchmark_cancel_{Guid.NewGuid():N}.db"));
        using var monitoring = new GpuMonitoringService(manager, TimeSpan.FromSeconds(60));
        var repository = new BenchmarkRepository(db);
        using var engine = new BenchmarkEngine(monitoring, repository, manager);

        engine.Start(new BenchmarkConfiguration
        {
            Name = "Cancelled",
            Mode = BenchmarkMode.Custom,
            SceneId = "scene",
            DurationSeconds = 1,
            GpuId = "mock-nvidia-rtx-4080"
        });
        engine.AddFrameSamples(new[] { new BenchmarkFrameSample { Fps = 60, FrameTimeMs = 16.67 } });
        var completed = engine.Complete(cancelled: true);

        Assert.False(completed.Success);
        Assert.Empty(repository.GetAll());
    }

    [Fact]
    public void Complete_AggregatesRendererFrameSamples()
    {
        using var manager = new GpuAdapterManager(true);
        using var db = new DatabaseContext(Path.Combine(Path.GetTempPath(), $"benchmark_{Guid.NewGuid():N}.db"));
        using var monitoring = new GpuMonitoringService(manager, TimeSpan.FromSeconds(60));
        var repository = new BenchmarkRepository(db);
        using var engine = new BenchmarkEngine(monitoring, repository, manager);

        var config = new BenchmarkConfiguration
        {
            Name = "Real frame test",
            Mode = BenchmarkMode.Custom,
            SceneId = "test-scene",
            QualityPreset = "Medium",
            ResolutionWidth = 1920,
            ResolutionHeight = 1080,
            DurationSeconds = 1,
            GpuId = "mock-nvidia-rtx-4080"
        };

        engine.Start(config);
        engine.AddFrameSamples(new[]
        {
            new BenchmarkFrameSample { Fps = 60, FrameTimeMs = 16.67 },
            new BenchmarkFrameSample { Fps = 50, FrameTimeMs = 20 },
            new BenchmarkFrameSample { Fps = 40, FrameTimeMs = 25 }
        });

        var completed = engine.Complete();
        Assert.True(completed.Success);
        Assert.Equal(50, completed.Result.AverageFps);
        Assert.Equal(40, completed.Result.MinFps);
        Assert.Equal(60, completed.Result.MaxFps);
        Assert.InRange(completed.Result.AverageFrameTimeMs!.Value, 20.55, 20.57);
    }

    [Fact]
    public void Complete_FailsWithoutMeasuredFrames()
    {
        using var manager = new GpuAdapterManager(true);
        using var db = new DatabaseContext(Path.Combine(Path.GetTempPath(), $"benchmark_{Guid.NewGuid():N}.db"));
        using var monitoring = new GpuMonitoringService(manager, TimeSpan.FromSeconds(60));
        var repository = new BenchmarkRepository(db);
        using var engine = new BenchmarkEngine(monitoring, repository, manager);

        engine.Start(new BenchmarkConfiguration
        {
            Name = "No frames",
            GpuId = "mock-nvidia-rtx-4080",
            DurationSeconds = 1
        });

        var completed = engine.Complete();
        Assert.False(completed.Success);
        Assert.Equal("No measured frame samples were received.", completed.ErrorMessage);
    }
}

public class BenchmarkComparisonTests
{
    [Fact]
    public void Compare_ShowsDeltas()
    {
        var a = new BenchmarkResult
        {
            Id = "a", AverageFps = 100, MinFps = 80, MaxFps = 120,
            AverageFrameTimeMs = 10.0, AvgTemperatureC = 70, AvgPowerWatt = 200
        };
        var b = new BenchmarkResult
        {
            Id = "b", AverageFps = 80, MinFps = 60, MaxFps = 100,
            AverageFrameTimeMs = 12.5, AvgTemperatureC = 65, AvgPowerWatt = 180
        };

        var deltas = BenchmarkComparison.Compare(a, b);
        var fps = deltas.First(d => d.Label == "Average FPS");
        Assert.Equal(20.0, fps.AbsoluteDifference);
        Assert.Equal(25.0, fps.PercentDifference);

        var temp = deltas.First(d => d.Label == "Temperature");
        Assert.Equal(5.0, temp.AbsoluteDifference);
    }

    [Fact]
    public void Compare_HandlesNulls()
    {
        var a = new BenchmarkResult { Id = "a" };
        var b = new BenchmarkResult { Id = "b" };
        var deltas = BenchmarkComparison.Compare(a, b);
        foreach (var d in deltas)
        {
            Assert.Null(d.AbsoluteDifference);
            Assert.Null(d.PercentDifference);
        }
    }
}
