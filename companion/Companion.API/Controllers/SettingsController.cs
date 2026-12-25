using Companion.Storage;
using Companion.Storage.Models;
using Companion.Storage.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Companion.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SettingsController : ControllerBase
{
    private readonly AppSettingRepository _repository;

    public SettingsController(AppSettingRepository repository) => _repository = repository;

    [HttpGet]
    public IActionResult GetAll()
    {
        // Return a small set of known settings.
        var keys = new[] { "language", "theme", "preview_quality", "companion_url", "auto_check_updates" };
        var values = keys.ToDictionary(k => k, k => _repository.Get(k, k == "language" ? "en" : k == "theme" ? "dark" : "false"));
        return Ok(values);
    }

    [HttpGet("{key}")]
    public IActionResult Get(string key) => Ok(new { key, value = _repository.Get(key) });

    [HttpPost("{key}")]
    public IActionResult Set(string key, [FromBody] SetSettingRequest request)
    {
        _repository.Set(key, request.Value);
        return Ok(new { key, value = request.Value });
    }
}

public record SetSettingRequest(string Value);
