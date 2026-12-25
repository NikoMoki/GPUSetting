using Companion.Profiles;
using Companion.Storage.Models;
using Microsoft.AspNetCore.Mvc;

namespace Companion.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GraphicsProfileController : ControllerBase
{
    private readonly GraphicsProfileService _service;

    public GraphicsProfileController(GraphicsProfileService service) => _service = service;

    [HttpGet]
    public IActionResult GetAll() => Ok(_service.GetAll());

    [HttpGet("{id}")]
    public IActionResult GetById(string id)
    {
        var p = _service.GetById(id);
        return p == null ? NotFound(new { error = "Profile not found." }) : Ok(p);
    }

    [HttpPost]
    public IActionResult Create([FromBody] CreateGraphicsProfileRequest request)
    {
        try
        {
            var p = _service.Create(request.Name, request.SceneId, request.RenderingConfig,
                request.QualityPreset, request.Width, request.Height, request.Description);
            return Ok(p);
        }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPut("{id}")]
    public IActionResult Update(string id, [FromBody] GraphicsProfile profile)
    {
        if (id != profile.Id) return BadRequest(new { error = "ID mismatch." });
        try { _service.Update(profile); return Ok(profile); }
        catch (KeyNotFoundException) { return NotFound(new { error = "Profile not found." }); }
    }

    [HttpDelete("{id}")]
    public IActionResult Delete(string id)
    {
        try { _service.Delete(id); return NoContent(); }
        catch (KeyNotFoundException) { return NotFound(new { error = "Profile not found." }); }
    }

    [HttpPost("{id}/duplicate")]
    public IActionResult Duplicate(string id, [FromBody] DuplicateRequest request)
    {
        try { return Ok(_service.Duplicate(id, request.NewName)); }
        catch (KeyNotFoundException) { return NotFound(new { error = "Profile not found." }); }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("export")]
    public IActionResult Export([FromBody] GraphicsProfile profile) => Ok(_service.Export(profile));

    [HttpPost("import")]
    public IActionResult Import([FromBody] ImportRequest request)
    {
        try { return Ok(_service.Import(request.Json)); }
        catch (Exception ex) { return BadRequest(new { error = ex.Message }); }
    }
}

public record CreateGraphicsProfileRequest(string Name, string SceneId, IDictionary<string, object>? RenderingConfig,
    string? QualityPreset, int? Width, int? Height, string? Description);
public record DuplicateRequest(string NewName);
public record ImportRequest(string Json);
