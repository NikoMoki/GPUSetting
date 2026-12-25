using Xunit;
using Companion.API;
using Companion.API.Controllers;
using Companion.Benchmark;
using Companion.Hardware;
using Companion.Monitoring;
using Companion.Profiles;
using Companion.Security;
using Companion.Storage;
using Companion.Storage.Models;
using Companion.Storage.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net.Http.Json;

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
    public void AccessToken_ExpiresOnIdleAndAbsoluteLifetimes()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UtcNow);
        var service = new LocalAccessTokenService(clock);
        var idleToken = service.IssueToken();
        clock.Advance(TimeSpan.FromMinutes(31));
        Assert.False(service.ValidateToken(idleToken));

        var maximumLifetimeClock = new MutableTimeProvider(DateTimeOffset.UtcNow);
        service = new LocalAccessTokenService(maximumLifetimeClock);
        var maximumLifetimeToken = service.IssueToken();
        for (var minute = 0; minute < 16; minute++)
        {
            maximumLifetimeClock.Advance(TimeSpan.FromMinutes(29));
            Assert.True(service.ValidateToken(maximumLifetimeToken));
        }
        maximumLifetimeClock.Advance(TimeSpan.FromMinutes(16));
        Assert.False(service.ValidateToken(maximumLifetimeToken));
    }

    [Fact]
    public void BootstrapSecret_IsSingleUseAndExpires()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UtcNow);
        var service = new BootstrapSecretService(clock);
        var secret = service.Create();

        Assert.True(service.TryGetDeliverySecret(out var deliveredSecret, out _));
        Assert.Equal(secret, deliveredSecret);
        Assert.True(service.Consume(secret));
        Assert.False(service.Consume(secret));

        secret = service.Create();
        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.False(service.TryGetDeliverySecret(out _, out _));
        Assert.False(service.Consume(secret));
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

    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan duration) => _now += duration;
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
        Assert.Equal(0, result.Result.ResolutionWidth);
        Assert.Equal(0, result.Result.ResolutionHeight);
        Assert.Equal("1920x1080", result.Result.ConfigurationSnapshot["requested_resolution"]);
        Assert.Equal("5", result.Result.ConfigurationSnapshot["warmup_seconds"]);
        Assert.Equal(60, result.Result.DurationSeconds);
        engine.Complete(cancelled: true);
    }

    [Fact]
    public void CustomBenchmark_RejectsNonFiniteDuration()
    {
        using var manager = new GpuAdapterManager(true);
        using var db = new DatabaseContext(Path.Combine(Path.GetTempPath(), $"benchmark_duration_{Guid.NewGuid():N}.db"));
        using var monitoring = new GpuMonitoringService(manager, TimeSpan.FromSeconds(60));
        using var engine = new BenchmarkEngine(monitoring, new BenchmarkRepository(db), manager);

        Assert.Throws<ArgumentException>(() => engine.Start(new BenchmarkConfiguration
        {
            Mode = BenchmarkMode.Custom,
            ModelId = "abcdef0123456789abcdef0123456789",
            DurationSeconds = double.NaN,
            GpuId = "mock-nvidia-rtx-4080"
        }));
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
            ModelId = "0123456789abcdef0123456789abcdef",
            DurationSeconds = 1,
            GpuId = "mock-nvidia-rtx-4080"
        });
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
            ModelId = "abcdef0123456789abcdef0123456789",
            QualityPreset = "Medium",
            ResolutionWidth = 1920,
            ResolutionHeight = 1080,
            DurationSeconds = 1,
            GpuId = "mock-nvidia-rtx-4080"
        };

        engine.Start(config);
        engine.SubmitRendererMeasurement(new[]
        {
            new BenchmarkFrameSample { FrameTimeMs = 900, IsWarmup = true },
            new BenchmarkFrameSample { FrameTimeMs = 16.6666666667 },
            new BenchmarkFrameSample { FrameTimeMs = 20 },
            new BenchmarkFrameSample { FrameTimeMs = 25 }
        }, RendererMetadata(config.ModelId));

        var completed = engine.Complete();
        Assert.True(completed.Success);
        Assert.InRange(completed.Result.AverageFps!.Value, 49.99, 50.01);
        Assert.Equal(40, completed.Result.MinFps);
        Assert.InRange(completed.Result.MaxFps!.Value, 59.99, 60.01);
        Assert.InRange(completed.Result.AverageFrameTimeMs!.Value, 20.55, 20.57);
        Assert.Equal(config.ModelId, completed.Result.ModelId);
        Assert.Equal(24.5, double.Parse(completed.Result.ConfigurationSnapshot["frame_time_p95_ms"], System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(24.9, double.Parse(completed.Result.ConfigurationSnapshot["frame_time_p99_ms"], System.Globalization.CultureInfo.InvariantCulture), 1);
        Assert.Equal("PossibleMatch", completed.Result.ConfigurationSnapshot["renderer_identity_status"]);
        Assert.Equal(1, completed.Result.DurationSeconds);
        Assert.Equal("1", completed.Result.ConfigurationSnapshot["measurement_duration_seconds"]);
        Assert.Equal(config.ModelId, repository.GetById(completed.Result.Id)?.ModelId);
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
        Assert.Equal("Actual renderer metadata was not received.", completed.ErrorMessage);
    }

    [Fact]
    public void Complete_FailsWithoutActualRendererMetadata()
    {
        using var manager = new GpuAdapterManager(true);
        using var db = new DatabaseContext(Path.Combine(Path.GetTempPath(), $"benchmark_metadata_{Guid.NewGuid():N}.db"));
        using var monitoring = new GpuMonitoringService(manager, TimeSpan.FromSeconds(60));
        var repository = new BenchmarkRepository(db);
        using var engine = new BenchmarkEngine(monitoring, repository, manager);

        engine.Start(new BenchmarkConfiguration
        {
            Name = "Missing renderer metadata",
            Mode = BenchmarkMode.Custom,
            ModelId = "abcdef0123456789abcdef0123456789",
            DurationSeconds = 1,
            GpuId = "mock-nvidia-rtx-4080"
        });
        Assert.Throws<ArgumentException>(() => engine.SubmitRendererMeasurement(
            new[] { new BenchmarkFrameSample { FrameTimeMs = 16.67 } },
            null));

        var completed = engine.Complete();

        Assert.False(completed.Success);
        Assert.Equal("Actual renderer metadata was not received.", completed.ErrorMessage);
        Assert.Empty(repository.GetAll());
    }

    [Fact]
    public void SubmitRendererMeasurement_RejectsInvalidBatchWithoutPartialMutation()
    {
        using var manager = new GpuAdapterManager(true);
        using var db = new DatabaseContext(Path.Combine(Path.GetTempPath(), $"benchmark_invalid_{Guid.NewGuid():N}.db"));
        using var monitoring = new GpuMonitoringService(manager, TimeSpan.FromSeconds(60));
        using var engine = new BenchmarkEngine(monitoring, new BenchmarkRepository(db), manager);
        var modelId = "abcdef0123456789abcdef0123456789";
        engine.Start(new BenchmarkConfiguration
        {
            Mode = BenchmarkMode.Custom,
            ModelId = modelId,
            DurationSeconds = 1,
            GpuId = "mock-nvidia-rtx-4080"
        });

        Assert.Throws<ArgumentException>(() => engine.SubmitRendererMeasurement(
            new[]
            {
                new BenchmarkFrameSample { FrameTimeMs = 16 },
                new BenchmarkFrameSample { FrameTimeMs = double.NaN }
            },
            RendererMetadata(modelId)));
        Assert.Throws<ArgumentException>(() => engine.SubmitRendererMeasurement(
            new[] { new BenchmarkFrameSample { FrameTimeMs = 16 } },
            RendererMetadata(modelId, renderWidth: 1280)));
        Assert.Throws<ArgumentException>(() => engine.SubmitRendererMeasurement(
            new[] { new BenchmarkFrameSample { FrameTimeMs = 16, IsWarmup = true } },
            RendererMetadata(modelId)));

        engine.SubmitRendererMeasurement(
            new[] { new BenchmarkFrameSample { FrameTimeMs = 16 } },
            RendererMetadata(modelId));
        var completed = engine.Complete();

        Assert.True(completed.Success);
        Assert.Equal(62.5, completed.Result.AverageFps);
    }

    [Fact]
    public void Complete_ClearsTheActiveRunBeforeReturning()
    {
        using var manager = new GpuAdapterManager(true);
        using var db = new DatabaseContext(Path.Combine(Path.GetTempPath(), $"benchmark_lifecycle_{Guid.NewGuid():N}.db"));
        using var monitoring = new GpuMonitoringService(manager, TimeSpan.FromSeconds(60));
        using var engine = new BenchmarkEngine(monitoring, new BenchmarkRepository(db), manager);
        var configuration = new BenchmarkConfiguration
        {
            Mode = BenchmarkMode.Custom,
            ModelId = "abcdef0123456789abcdef0123456789",
            DurationSeconds = 1,
            GpuId = "mock-nvidia-rtx-4080"
        };

        engine.Start(configuration);
        engine.Complete(cancelled: true);

        Assert.False(engine.IsRunning);
        Assert.Throws<InvalidOperationException>(() => engine.Complete());
        engine.Start(configuration);
        Assert.True(engine.IsRunning);
    }

    private static BenchmarkRendererMetadata RendererMetadata(
        string? modelId,
        int renderWidth = 1920,
        double durationSeconds = 1) => new()
    {
        RenderWidth = renderWidth,
        RenderHeight = 1080,
        DevicePixelRatio = 1,
        DurationSeconds = durationSeconds,
        DrawCalls = 3,
        TriangleCount = 1200,
        ModelId = modelId,
        WebGlVersion = "WebGL 2.0",
        WebGlVendor = "WebKit",
        WebGlRenderer = "WebKit WebGL",
        UnmaskedVendor = "NVIDIA",
        UnmaskedRenderer = "NVIDIA GeForce RTX",
        RendererIdentityStatus = "PossibleMatch",
        ContextAttributesJson = "{\"antialias\":true}"
    };
}

public class BenchmarkComparisonTests
{
    [Fact]
    public void CompatibilityWarnings_IdentifyDifferentOrMissingRendererConditions()
    {
        var first = new BenchmarkResult
        {
            Id = "first",
            GpuId = "gpu-a",
            ConfigurationSnapshot = new Dictionary<string, string>
            {
                ["measurement_category"] = "Renderer",
                ["scene"] = "builtin-standard",
                ["resolution_actual"] = "1920x1080",
                ["device_pixel_ratio"] = "1",
                ["quality"] = "High",
                ["rendering_options"] = "{\"aa\":true}",
                ["warmup_seconds"] = "5",
                ["gpu_driver"] = "driver-a",
                ["webgl_renderer_identity"] = "GPU A",
                ["renderer_identity_status"] = "PossibleMatch",
                ["webgl_context_attributes"] = "{\"antialias\":true}"
            }
        };
        var second = new BenchmarkResult
        {
            Id = "second",
            GpuId = "gpu-b",
            ConfigurationSnapshot = new Dictionary<string, string>
            {
                ["measurement_category"] = "Renderer",
                ["scene"] = "builtin-standard",
                ["device_pixel_ratio"] = "1",
                ["quality"] = "High",
                ["rendering_options"] = "{\"aa\":true}",
                ["warmup_seconds"] = "5",
                ["gpu_driver"] = "driver-a",
                ["webgl_renderer_identity"] = "GPU B",
                ["renderer_identity_status"] = "PossibleMatch",
                ["webgl_context_attributes"] = "{\"antialias\":true}"
            }
        };

        var warnings = BenchmarkComparison.GetCompatibilityWarnings(first, second);

        Assert.Contains("Actual render resolutions differ or are missing.", warnings);
        Assert.Contains("Runs used different GPUs; this is a cross-GPU comparison.", warnings);
        Assert.Contains("WebGL renderer strings differ or are missing.", warnings);
        Assert.DoesNotContain("Scenes differ.", warnings);
    }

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

public class ModelStorageSecurityTests
{
    private static string NewTempDirectory() =>
        Path.Combine(Path.GetTempPath(), $"gpust_model_{Guid.NewGuid():N}");

    private static ModelStorageService CreateStorage(string root, string? legacyRoot = null) =>
        new(root, legacyRoot ?? Path.Combine(root, "legacy"), NullLogger<ModelStorageService>.Instance);

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("nested/../../outside.txt")]
    [InlineData("%2e%2e%2foutside.txt")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("\\\\server\\share\\file")]
    [InlineData("folder\\..\\outside.txt")]
    public void ResolveResource_RejectsRootedOrTraversingPaths(string path)
    {
        var root = NewTempDirectory();
        var storage = CreateStorage(root);
        var storageId = ModelStorageService.NewStorageId();
        Directory.CreateDirectory(Path.Combine(root, storageId));

        Assert.Throws<InvalidDataException>(() => storage.ResolveResource(storageId, path));
    }

    [Fact]
    public void ResolveResource_RejectsInvalidStorageIdentifiers()
    {
        var storage = CreateStorage(NewTempDirectory());

        Assert.Throws<InvalidDataException>(() => storage.ResolveResource("../escape", "model.glb"));
    }

    [Fact]
    public async Task SaveFilesAsync_PreservesNestedResourcesAndIsolatesModels()
    {
        var root = NewTempDirectory();
        var storage = CreateStorage(root);
        var firstId = ModelStorageService.NewStorageId();
        var secondId = ModelStorageService.NewStorageId();
        IFormFile NewFile() =>
            new FormFile(new MemoryStream(new byte[] { 1, 2, 3 }), 0, 3, "files", "scene/model.glb");

        await storage.SaveFilesAsync(
            firstId,
            new (IFormFile File, string RelativeName)[] { (NewFile(), "scene/model.glb") });
        await storage.SaveFilesAsync(
            secondId,
            new (IFormFile File, string RelativeName)[] { (NewFile(), "scene/model.glb") });

        Assert.Equal(
            Path.Combine(root, firstId, "scene", "model.glb"),
            storage.ResolveResource(firstId, "scene/model.glb"));
        Assert.NotEqual(
            storage.ResolveResource(firstId, "scene/model.glb"),
            storage.ResolveResource(secondId, "scene/model.glb"));
        Assert.Equal(
            new byte[] { 1, 2, 3 },
            await File.ReadAllBytesAsync(storage.ResolveResource(firstId, "scene/model.glb")));
    }

    [Fact]
    public async Task SaveFilesAsync_RejectsTraversalAndCleansStagingFiles()
    {
        var root = NewTempDirectory();
        var storage = CreateStorage(root);
        var storageId = ModelStorageService.NewStorageId();
        var file = new FormFile(new MemoryStream(new byte[] { 1, 2, 3 }), 0, 3, "files", "model.glb");

        await Assert.ThrowsAsync<InvalidDataException>(() => storage.SaveFilesAsync(
            storageId,
            new (IFormFile File, string RelativeName)[] { (file, "../outside.glb") }));

        Assert.False(File.Exists(Path.Combine(root, "outside.glb")));
        Assert.False(Directory.Exists(Path.Combine(root, storageId)));
        Assert.Empty(Directory.EnumerateFileSystemEntries(root));
    }

    [Fact]
    public async Task SaveFilesAsync_RejectsStorageRootInsideDirectoryLink()
    {
        var root = NewTempDirectory();
        var target = Path.Combine(root, "target");
        var link = Path.Combine(root, "linked");
        Directory.CreateDirectory(target);
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            Console.WriteLine($"Skipping symbolic-link assertion because links are unavailable: {ex.Message}");
            return;
        }

        var storage = CreateStorage(Path.Combine(link, "storage"));
        var id = ModelStorageService.NewStorageId();
        var file = new FormFile(new MemoryStream(new byte[] { 1 }), 0, 1, "files", "model.glb");

        await Assert.ThrowsAsync<IOException>(() => storage.SaveFilesAsync(
            id,
            new (IFormFile File, string RelativeName)[] { (file, "model.glb") }));

        Assert.False(Directory.Exists(Path.Combine(target, "storage")));
    }

    [Fact]
    public void MigrateLegacyModels_CopiesOnlyContainedLegacyModelAndPersistsStorageId()
    {
        var root = NewTempDirectory();
        var legacyRoot = Path.Combine(root, "legacy");
        var legacyDirectory = Path.Combine(legacyRoot, "old-model");
        Directory.CreateDirectory(legacyDirectory);
        var legacyFile = Path.Combine(legacyDirectory, "scene.obj");
        File.WriteAllText(legacyFile, "legacy model");

        using var db = new DatabaseContext(Path.Combine(root, "models.db"));
        var repository = new ModelRepository(db);
        var id = Guid.NewGuid().ToString("N");
        using (var connection = db.CreateConnection())
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = @"
INSERT INTO models (id, name, file_path, storage_id, main_file_name, format,
    file_size_bytes, has_textures, imported_at, preview_image_path)
VALUES (@id, 'Legacy model', @path, '', '', 'obj', 12, 0, @imported, NULL)";
            command.Parameters.AddWithValue("@id", id);
            command.Parameters.AddWithValue("@path", legacyFile);
            command.Parameters.AddWithValue("@imported", DateTime.UtcNow.ToString("o"));
            command.ExecuteNonQuery();
        }

        var storage = CreateStorage(Path.Combine(root, "storage"), legacyRoot);
        storage.MigrateLegacyModels(repository);

        var migrated = repository.GetById(id)!;
        Assert.Equal("scene.obj", migrated.MainFileName);
        Assert.Matches("^[0-9a-f]{32}$", migrated.StorageId);
        Assert.Equal("legacy model", File.ReadAllText(storage.ResolveMainFile(migrated)));
        Assert.True(File.Exists(legacyFile));
    }

    [Fact]
    public void MigrateLegacyModels_LeavesOutsideLegacyPathsUnchanged()
    {
        var root = NewTempDirectory();
        var legacyRoot = Path.Combine(root, "legacy");
        Directory.CreateDirectory(legacyRoot);
        var outsideDirectory = Path.Combine(root, "outside");
        Directory.CreateDirectory(outsideDirectory);
        var outsideFile = Path.Combine(outsideDirectory, "scene.obj");
        File.WriteAllText(outsideFile, "outside model");

        using var db = new DatabaseContext(Path.Combine(root, "models.db"));
        var repository = new ModelRepository(db);
        var id = Guid.NewGuid().ToString("N");
        using (var connection = db.CreateConnection())
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = @"
INSERT INTO models (id, name, file_path, storage_id, main_file_name, format,
    file_size_bytes, has_textures, imported_at, preview_image_path)
VALUES (@id, 'Outside model', @path, '', '', 'obj', 12, 0, @imported, NULL)";
            command.Parameters.AddWithValue("@id", id);
            command.Parameters.AddWithValue("@path", outsideFile);
            command.Parameters.AddWithValue("@imported", DateTime.UtcNow.ToString("o"));
            command.ExecuteNonQuery();
        }

        CreateStorage(Path.Combine(root, "storage"), legacyRoot).MigrateLegacyModels(repository);

        var unchanged = repository.GetById(id)!;
        Assert.Empty(unchanged.StorageId);
        Assert.Empty(unchanged.MainFileName);
        Assert.Equal("outside model", File.ReadAllText(outsideFile));
    }

    [Fact]
    public void Update_CannotReplaceServerOwnedStorageMetadata()
    {
        var root = NewTempDirectory();
        using var db = new DatabaseContext(Path.Combine(root, "models.db"));
        var repository = new ModelRepository(db);
        var storageId = ModelStorageService.NewStorageId();
        var model = new ModelInfo
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = "Before",
            Format = "glb",
            StorageId = storageId,
            MainFileName = "main.glb",
            FileSizeBytes = 10
        };
        repository.Add(model);

        var controller = new ModelController(
            repository,
            CreateStorage(Path.Combine(root, "storage")),
            NullLogger<ModelController>.Instance);
        var response = controller.Update(model.Id, new ModelInfo
        {
            Id = model.Id,
            Name = "After",
            FilePath = "C:\\Windows\\win.ini",
            StorageId = ModelStorageService.NewStorageId(),
            MainFileName = "../outside.glb",
            Format = "obj"
        });

        Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(response);
        var persisted = repository.GetById(model.Id)!;
        Assert.Equal("After", persisted.Name);
        Assert.Equal(storageId, persisted.StorageId);
        Assert.Equal("main.glb", persisted.MainFileName);
        Assert.Equal("glb", persisted.Format);
        Assert.DoesNotContain("C:\\Windows", System.Text.Json.JsonSerializer.Serialize(persisted));
    }

    [Fact]
    public void Delete_RemovesOnlyTheSelectedModelStorage()
    {
        var root = NewTempDirectory();
        using var db = new DatabaseContext(Path.Combine(root, "models.db"));
        var storageRoot = Path.Combine(root, "storage");
        var storage = CreateStorage(storageRoot);
        var repository = new ModelRepository(db);
        var first = CreateStoredModel(repository);
        var second = CreateStoredModel(repository);
        Directory.CreateDirectory(Path.Combine(storageRoot, first.StorageId));
        Directory.CreateDirectory(Path.Combine(storageRoot, second.StorageId));
        File.WriteAllText(Path.Combine(storageRoot, first.StorageId, "first.glb"), "one");
        var otherModelFile = Path.Combine(storageRoot, second.StorageId, "second.glb");
        File.WriteAllText(otherModelFile, "two");

        var controller = new ModelController(repository, storage, NullLogger<ModelController>.Instance);
        var response = controller.Delete(first.Id);

        Assert.IsType<Microsoft.AspNetCore.Mvc.NoContentResult>(response);
        Assert.False(Directory.Exists(Path.Combine(storageRoot, first.StorageId)));
        Assert.True(File.Exists(otherModelFile));
    }

    private static ModelInfo CreateStoredModel(ModelRepository repository)
    {
        var model = new ModelInfo
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = "Model",
            Format = "glb",
            StorageId = ModelStorageService.NewStorageId(),
            MainFileName = "main.glb"
        };
        repository.Add(model);
        return model;
    }
}

public class ModelEndpointAuthorizationTests
{
    [Fact]
    public async Task ModelFileAndDeleteRoutes_RequireAnAuthorizedSession()
    {
        using var app = new TestCompanion();
        var modelId = Guid.NewGuid().ToString("N");

        var download = await app.Client.GetAsync($"/api/model/{modelId}/file");
        var delete = await app.Client.DeleteAsync($"/api/model/{modelId}");
        using var forgedOriginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/session/bootstrap");
        forgedOriginRequest.Headers.Add("Origin", "http://evil.example.com");
        var forgedOrigin = await app.Client.SendAsync(forgedOriginRequest);

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, download.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, delete.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, forgedOrigin.StatusCode);
    }

    [Fact]
    public async Task BootstrappedSession_CanAccessOnlyItsModelStorage()
    {
        using var app = new TestCompanion();
        await app.AuthorizeAsync();
        var repository = app.Factory.Services.GetRequiredService<ModelRepository>();
        var storage = app.Factory.Services.GetRequiredService<ModelStorageService>();
        var first = await app.AddModelAsync(repository, storage, "first.glb", new byte[] { 1, 2, 3 });
        var second = await app.AddModelAsync(repository, storage, "second.glb", new byte[] { 4, 5, 6 });

        var download = await app.Client.GetAsync($"/api/model/{first.Id}/file");
        Assert.Equal(System.Net.HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(new byte[] { 1, 2, 3 }, await download.Content.ReadAsByteArrayAsync());
        Assert.Contains("HttpOnly", app.BootstrapCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SameSite=Strict", app.BootstrapCookie, StringComparison.OrdinalIgnoreCase);

        var delete = await app.Client.DeleteAsync($"/api/model/{first.Id}");
        Assert.Equal(System.Net.HttpStatusCode.NoContent, delete.StatusCode);
        Assert.False(Directory.Exists(Path.Combine(app.StorageRoot, first.StorageId)));
        Assert.True(File.Exists(Path.Combine(app.StorageRoot, second.StorageId, second.MainFileName)));
    }

    [Fact]
    public async Task UploadFiles_PreservesGltfDependencyPaths()
    {
        using var app = new TestCompanion();
        await app.AuthorizeAsync();
        using var content = new MultipartFormDataContent();
        AddFile(content, "scene/model.gltf", "{}");
        AddFile(content, "scene/mesh.bin", "mesh data");
        AddFile(content, "scene/textures/albedo.png", "texture data");

        using var response = await app.Client.PostAsync("/api/model/upload-files", content);

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var model = await response.Content.ReadFromJsonAsync<ModelInfo>();
        Assert.NotNull(model);
        Assert.Equal("scene/model.gltf", app.Factory.Services.GetRequiredService<ModelRepository>()
            .GetById(model.Id)!.MainFileName);
        Assert.True(model.HasTextures);
        Assert.Equal($"/api/model/{model.Id}/scene/model.gltf", model.FilePath);

        var mainFile = await app.Client.GetAsync(model.FilePath);
        Assert.Equal(System.Net.HttpStatusCode.OK, mainFile.StatusCode);
        Assert.Equal("{}", await mainFile.Content.ReadAsStringAsync());

        var dependency = await app.Client.GetAsync($"/api/model/{model.Id}/scene/mesh.bin");
        Assert.Equal(System.Net.HttpStatusCode.OK, dependency.StatusCode);
        Assert.Equal("mesh data", await dependency.Content.ReadAsStringAsync());

        static void AddFile(MultipartFormDataContent form, string name, string value)
        {
            var file = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(value));
            form.Add(file, "files", name);
        }
    }

    [Fact]
    public async Task BootstrapSecret_IsSingleUseAndNeverReturnedAsSessionToken()
    {
        using var app = new TestCompanion();
        var response = await app.PostBootstrapAsync();
        var responseBody = await response.Content.ReadAsStringAsync();

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("token", responseBody, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("gpust_session=", app.BootstrapCookie, StringComparison.Ordinal);
        Assert.Contains("HttpOnly", app.BootstrapCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SameSite=Strict", app.BootstrapCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("gpust_bootstrap=", app.LaunchCookie, StringComparison.Ordinal);
        Assert.Contains("HttpOnly", app.LaunchCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SameSite=Strict", app.LaunchCookie, StringComparison.OrdinalIgnoreCase);

        using var anonymousClient = app.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        anonymousClient.DefaultRequestHeaders.Add("Origin", "http://127.0.0.1:47123");
        var replay = await anonymousClient.PostAsync("/api/session/bootstrap", content: null);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [Fact]
    public async Task AuthenticatedMutation_RequiresAllowedOriginAndLocalHost()
    {
        using var app = new TestCompanion();
        await app.AuthorizeAsync();

        using var noOriginClient = app.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var noOriginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/session/revoke");
        noOriginRequest.Headers.Add("Cookie", app.SessionCookiePair);
        var noOrigin = await noOriginClient.SendAsync(noOriginRequest);

        using var remoteHostRequest = new HttpRequestMessage(HttpMethod.Get, "/");
        remoteHostRequest.Headers.Host = "attacker.example";
        var remoteHost = await app.Client.SendAsync(remoteHostRequest);

        Assert.Equal(System.Net.HttpStatusCode.Forbidden, noOrigin.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, remoteHost.StatusCode);
    }

    [Fact]
    public async Task PlainLocalHttpClient_CannotBootstrapWithoutBrowserNavigation()
    {
        using var app = new TestCompanion();
        using var localClient = app.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        localClient.DefaultRequestHeaders.Add("Origin", "http://127.0.0.1:47123");

        var landing = await localClient.GetAsync("/");
        Assert.False(landing.Headers.TryGetValues("Set-Cookie", out var cookies) &&
                     cookies.Any(cookie => cookie.StartsWith("gpust_bootstrap=", StringComparison.Ordinal)));

        var bootstrap = await localClient.PostAsync("/api/session/bootstrap", content: null);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, bootstrap.StatusCode);
    }

    private sealed class TestCompanion : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), $"gpust_api_{Guid.NewGuid():N}");

        public TestCompanion()
        {
            Directory.CreateDirectory(_root);
            StorageRoot = Path.Combine(_root, "model-storage");
            Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(webBuilder =>
            {
                webBuilder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Companion:DatabasePath"] = Path.Combine(_root, "companion.db"),
                        ["Companion:ModelStorageRoot"] = StorageRoot,
                        ["Companion:LegacyModelStorageRoot"] = Path.Combine(_root, "legacy-models"),
                        ["Companion:OpenBrowser"] = "false",
                        ["Companion:Port"] = "0",
                        ["Companion:MockOnly"] = "true"
                    }));
            });
            Client = Factory.CreateClient();
            Client.DefaultRequestHeaders.Add("Origin", "http://127.0.0.1:47123");
        }

        public WebApplicationFactory<Program> Factory { get; }
        public HttpClient Client { get; }
        public string StorageRoot { get; }
        public string BootstrapCookie { get; private set; } = string.Empty;
        public string LaunchCookie { get; private set; } = string.Empty;
        public string SessionCookiePair => BootstrapCookie
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(value => value.TrimStart().StartsWith("gpust_session=", StringComparison.Ordinal))
            ?.Trim() ?? string.Empty;

        public async Task AuthorizeAsync()
        {
            var response = await PostBootstrapAsync();
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        }

        public async Task<HttpResponseMessage> PostBootstrapAsync()
        {
            using var landingRequest = new HttpRequestMessage(HttpMethod.Get, "/");
            landingRequest.Headers.Add("Sec-Fetch-Dest", "document");
            landingRequest.Headers.Add("Sec-Fetch-Mode", "navigate");
            landingRequest.Headers.Add("Sec-Fetch-Site", "none");
            using var landing = await Client.SendAsync(landingRequest);
            if (landing.Headers.TryGetValues("Set-Cookie", out var launchValues))
                LaunchCookie = string.Join("; ", launchValues);
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/session/bootstrap");
            var response = await Client.SendAsync(request);
            if (response.Headers.TryGetValues("Set-Cookie", out var values))
                BootstrapCookie = string.Join("; ", values);
            return response;
        }

        public async Task<ModelInfo> AddModelAsync(
            ModelRepository repository,
            ModelStorageService storage,
            string fileName,
            byte[] contents)
        {
            var storageId = ModelStorageService.NewStorageId();
            var upload = new FormFile(new MemoryStream(contents), 0, contents.Length, "files", fileName);
            await storage.SaveFilesAsync(
                storageId,
                new (IFormFile File, string RelativeName)[] { (upload, fileName) });
            var model = new ModelInfo
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = fileName,
                Format = "glb",
                StorageId = storageId,
                MainFileName = fileName,
                FileSizeBytes = contents.Length
            };
            repository.Add(model);
            return model;
        }

        public void Dispose()
        {
            Client.Dispose();
            Factory.Dispose();
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
                Directory.Delete(_root, recursive: true);
        }
    }
}
