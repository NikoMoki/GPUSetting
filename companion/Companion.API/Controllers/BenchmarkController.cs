using Companion.Benchmark;
using Companion.Storage.Models;
using Companion.Storage.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Companion.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BenchmarkController : ControllerBase
{
    private readonly BenchmarkEngine _engine;
    private readonly BenchmarkRepository _repository;
    private readonly ModelRepository _models;

    public BenchmarkController(
        BenchmarkEngine engine,
        BenchmarkRepository repository,
        ModelRepository models)
    {
        _engine = engine;
        _repository = repository;
        _models = models;
    }

    [HttpGet("status")]
    public IActionResult Status() => Ok(new { running = _engine.IsRunning });

    [HttpPost("run")]
    public IActionResult Run([FromBody] BenchmarkConfiguration config)
        => BadRequest(new
        {
            error = "Use POST /api/benchmark/start, submit measured frames, then POST /api/benchmark/complete."
        });

    [HttpPost("start")]
    public IActionResult Start([FromBody] BenchmarkConfiguration config)
    {
        try
        {
            if (config.Mode == BenchmarkMode.Custom &&
                (string.IsNullOrWhiteSpace(config.ModelId) || _models.GetById(config.ModelId) == null))
                return BadRequest(new { error = "The selected custom benchmark model was not found." });
            var result = _engine.Start(config);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("frames")]
    public IActionResult AddFrames([FromBody] BenchmarkFrameRequest request)
    {
        if (request.RendererMetadata == null)
            return BadRequest(new { error = "Actual renderer metadata is required." });

        try
        {
            _engine.SetRendererMetadata(
                request.RendererMetadata.RenderWidth,
                request.RendererMetadata.RenderHeight,
                request.RendererMetadata.DevicePixelRatio,
                request.RendererMetadata.DurationSeconds,
                request.RendererMetadata.DrawCalls,
                request.RendererMetadata.TriangleCount,
                request.RendererMetadata.ModelId);
            _engine.AddFrameSamples(request.Frames ?? Array.Empty<BenchmarkFrameSample>());
            return Ok(new { accepted = true });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("complete")]
    public IActionResult Complete([FromBody] BenchmarkCompleteRequest request)
    {
        try
        {
            var result = _engine.Complete(request.Cancelled);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("results")]
    public IActionResult GetResults() => Ok(_repository.GetAll());

    [HttpGet("results/{id}")]
    public IActionResult GetResult(string id)
    {
        var r = _repository.GetById(id);
        return r == null ? NotFound(new { error = "Result not found." }) : Ok(r);
    }

    [HttpDelete("results/{id}")]
    public IActionResult DeleteResult(string id)
    {
        _repository.Delete(id);
        return NoContent();
    }

    [HttpGet("results/{id}/telemetry")]
    public IActionResult GetTelemetry(string id) => Ok(_repository.GetTelemetrySamples(id));

    [HttpPost("compare")]
    public IActionResult Compare([FromBody] CompareRequest request)
    {
        if (request.Ids == null || request.Ids.Length < 2)
            return BadRequest(new { error = "At least two benchmark IDs are required." });

        var results = new List<BenchmarkResult>();
        foreach (var id in request.Ids)
        {
            var r = _repository.GetById(id);
            if (r == null) return NotFound(new { error = $"Benchmark {id} not found." });
            results.Add(r);
        }

        var pairs = results.Zip(results.Skip(1), (a, b) => (First: a, Second: b)).ToList();
        var comparison = pairs.Select(pair => BenchmarkComparison.Compare(pair.First, pair.Second)).ToList();
        var compatibility = pairs
            .Select(pair => BenchmarkComparison.GetCompatibilityWarnings(pair.First, pair.Second))
            .ToList();
        return Ok(new { results, comparisons = comparison, compatibility });
    }
}

public record CompareRequest(string[]? Ids);
public record BenchmarkRendererMetadata(
    int RenderWidth,
    int RenderHeight,
    double DevicePixelRatio,
    double DurationSeconds,
    int DrawCalls,
    int TriangleCount,
    string? ModelId);
public record BenchmarkFrameRequest(
    BenchmarkFrameSample[]? Frames,
    BenchmarkRendererMetadata? RendererMetadata);
public record BenchmarkCompleteRequest(bool Cancelled = false);
