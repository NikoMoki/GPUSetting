using Companion.Profiles;
using Companion.Storage.Models;
using Microsoft.AspNetCore.Mvc;

namespace Companion.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProfileController : ControllerBase
{
    private readonly GpuProfileService _service;

    public ProfileController(GpuProfileService service) => _service = service;

    [HttpGet]
    public IActionResult GetAll() => Ok(_service.GetAll());

    [HttpGet("{id}")]
    public IActionResult GetById(string id)
    {
        var p = _service.GetById(id);
        return p == null ? NotFound(new { error = "Profile not found." }) : Ok(p);
    }

    [HttpPost]
    public IActionResult Create([FromBody] CreateGpuProfileRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var p = _service.Create(request.Name, request.GpuId,
                request.Settings, request.Description);
            return Ok(p);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPut("{id}")]
    public IActionResult Update(string id, [FromBody] GpuProfile profile)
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
    public IActionResult Duplicate(string id, [FromBody] DuplicateProfileRequest request)
    {
        try
        {
            var p = _service.Duplicate(id, request.NewName);
            return Ok(p);
        }
        catch (KeyNotFoundException) { return NotFound(new { error = "Profile not found." }); }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("{id}/rename")]
    public IActionResult Rename(string id, [FromBody] RenameProfileRequest request)
    {
        try { return Ok(_service.Rename(id, request.NewName)); }
        catch (KeyNotFoundException) { return NotFound(new { error = "Profile not found." }); }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("{id}/default")]
    public IActionResult SetDefault(string id)
    {
        try { _service.SetDefault(id); return Ok(new { success = true }); }
        catch (KeyNotFoundException) { return NotFound(new { error = "Profile not found." }); }
    }

    [HttpPost("{id}/validate")]
    public IActionResult Validate(string id)
    {
        var p = _service.GetById(id);
        if (p == null) return NotFound(new { error = "Profile not found." });
        var result = _service.Validate(p);
        return Ok(result);
    }

    [HttpPost("export")]
    public IActionResult Export([FromBody] GpuProfile profile) => Ok(_service.Export(profile));

    [HttpPost("import")]
    public IActionResult Import([FromBody] ImportProfileRequest request)
    {
        try { return Ok(_service.Import(request.Json)); }
        catch (Exception ex) { return BadRequest(new { error = ex.Message }); }
    }
}

public record CreateGpuProfileRequest(string Name, string GpuId, GpuSettings? Settings, string? Description);
public record DuplicateProfileRequest(string NewName);
public record RenameProfileRequest(string NewName);
public record ImportProfileRequest(string Json);
