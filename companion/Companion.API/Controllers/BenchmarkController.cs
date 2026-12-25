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
    {
        if (_engine.IsRunning)
            return BadRequest(new { error = "A benchmark is already running." });

        try
        {
            var result = _engine.Run(config);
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
