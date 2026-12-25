using Companion.Storage;
using Companion.Storage.Models;
using Companion.Storage.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Companion.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ModelController : ControllerBase
{
    private readonly ModelRepository _repository;

    public ModelController(ModelRepository repository) => _repository = repository;

    [HttpGet]
    public IActionResult GetAll() => Ok(_repository.GetAll());

    [HttpGet("{id}")]
    public IActionResult GetById(string id)
    {
        var m = _repository.GetById(id);
        return m == null ? NotFound(new { error = "Model not found." }) : Ok(m);
    }

    [HttpPost]
    public IActionResult Add([FromBody] ModelInfo model)
    {
        if (string.IsNullOrWhiteSpace(model.Name))
            return BadRequest(new { error = "Model name is required." });
        if (string.IsNullOrWhiteSpace(model.FilePath))
            return BadRequest(new { error = "Model file path is required." });
        var allowed = new[] { "glb", "gltf", "obj" };
        if (!allowed.Contains(model.Format.ToLowerInvariant()))
            return BadRequest(new { error = $"Unsupported format '{model.Format}'. Supported: glb, gltf, obj." });
        _repository.Add(model);
        return Ok(model);
    }

    [HttpPut("{id}")]
    public IActionResult Update(string id, [FromBody] ModelInfo model)
    {
        if (id != model.Id) return BadRequest(new { error = "ID mismatch." });
        try { _repository.Update(model); return Ok(model); }
        catch (KeyNotFoundException) { return NotFound(new { error = "Model not found." }); }
    }

    [HttpDelete("{id}")]
    public IActionResult Delete(string id)
    {
        _repository.Delete(id);
        return NoContent();
    }
}
