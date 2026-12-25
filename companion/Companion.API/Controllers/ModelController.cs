using Companion.Storage;
using Companion.Storage.Models;
using Companion.Storage.Repositories;
using Microsoft.AspNetCore.Mvc;
using System.Text.RegularExpressions;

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

    [HttpPost("upload")]
    [RequestSizeLimit(500 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Upload([FromForm] IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "No model file was provided." });

        var extension = Path.GetExtension(file.FileName).TrimStart('.').ToLowerInvariant();
        var allowed = new[] { "glb", "gltf", "obj" };
        if (!allowed.Contains(extension))
            return BadRequest(new { error = $"Unsupported format '{extension}'. Supported: glb, gltf, obj." });

        var safeName = Regex.Replace(Path.GetFileNameWithoutExtension(file.FileName), @"[^a-zA-Z0-9_-]", "_");
        if (string.IsNullOrWhiteSpace(safeName)) safeName = "model";

        var modelId = Guid.NewGuid().ToString("N");
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var modelDirectory = Path.Combine(localAppData, "GPUSetting", "models", modelId);
        Directory.CreateDirectory(modelDirectory);

        var storedName = $"{safeName}.{extension}";
        var storedPath = Path.Combine(modelDirectory, storedName);
        await using (var stream = System.IO.File.Create(storedPath))
        {
            await file.CopyToAsync(stream);
        }

        var model = new ModelInfo
        {
            Id = modelId,
            Name = file.FileName,
            FilePath = storedPath,
            Format = extension,
            FileSizeBytes = file.Length,
            HasTextures = extension != "obj",
            ImportedAt = DateTime.UtcNow
        };
        _repository.Add(model);

        model.FilePath = $"/api/model/{model.Id}/file";
        return Ok(model);
    }

    [HttpGet("{id}/file")]
    public IActionResult DownloadFile(string id)
    {
        var model = _repository.GetById(id);
        if (model == null) return NotFound();

        if (!System.IO.File.Exists(model.FilePath))
            return NotFound(new { error = "The imported model file is missing." });

        var contentType = model.Format switch
        {
            "gltf" => "model/gltf+json",
            "glb" => "model/gltf-binary",
            "obj" => "text/plain",
            _ => "application/octet-stream"
        };
        return PhysicalFile(model.FilePath, contentType);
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
