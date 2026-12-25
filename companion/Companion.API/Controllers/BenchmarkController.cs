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

    public BenchmarkController(BenchmarkEngine engine, BenchmarkRepository repository)
    {
        _engine = engine;
        _repository = repository;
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
            var result = _engine.Start(config);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("frames")]
    public IActionResult AddFrames([FromBody] BenchmarkFrameRequest request)
    {
        try
        {
            _engine.AddFrameSamples(request.Frames ?? Array.Empty<BenchmarkFrameSample>());
            return Ok(new { accepted = true });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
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
        catch (Exception ex)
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

        var comparison = results.Zip(results.Skip(1), (a, b) => BenchmarkComparison.Compare(a, b)).ToList();
        return Ok(new { results, comparisons = comparison });
    }
}

public record CompareRequest(string[]? Ids);
public record BenchmarkFrameRequest(BenchmarkFrameSample[]? Frames);
public record BenchmarkCompleteRequest(bool Cancelled = false);
