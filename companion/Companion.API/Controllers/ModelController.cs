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

    [HttpPost("upload-files")]
    [RequestSizeLimit(500 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadFiles([FromForm] IFormFileCollection files)
    {
        if (files == null || files.Count == 0)
            return BadRequest(new { error = "No model files were provided." });

        var main = files.FirstOrDefault(f =>
        {
            var ext = Path.GetExtension(f.FileName).TrimStart('.').ToLowerInvariant();
            return ext is "glb" or "gltf" or "obj";
        });
        if (main == null)
            return BadRequest(new { error = "The upload must include a GLB, GLTF, or OBJ file." });

        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "glb", "gltf", "obj", "bin", "mtl",
            "png", "jpg", "jpeg", "bmp", "webp", "tga", "ktx2"
        };
        var modelId = Guid.NewGuid().ToString("N");
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var modelDirectory = Path.Combine(localAppData, "GPUSetting", "models", modelId);
        Directory.CreateDirectory(modelDirectory);
        string? mainStoredPath = null;
        long totalSize = 0;

        foreach (var file in files)
        {
            if (file.Length == 0)
                return BadRequest(new { error = $"File '{file.FileName}' is empty." });
            totalSize += file.Length;
            if (totalSize > 500 * 1024 * 1024)
                return BadRequest(new { error = "The model upload exceeds the 500 MB limit." });

            var relativeName = Path.GetFileName(file.FileName);
            var extension = Path.GetExtension(relativeName).TrimStart('.').ToLowerInvariant();
            if (!allowed.Contains(extension))
                return BadRequest(new { error = $"Unsupported model resource '{extension}'." });

            var safeName = Regex.Replace(Path.GetFileNameWithoutExtension(relativeName), @"[^a-zA-Z0-9_-]", "_");
            var storedName = $"{safeName}.{extension}";
            var storedPath = Path.Combine(modelDirectory, storedName);
            await using (var stream = System.IO.File.Create(storedPath))
                await file.CopyToAsync(stream);

            if (ReferenceEquals(file, main))
                mainStoredPath = storedPath;
        }

        if (mainStoredPath == null)
            return BadRequest(new { error = "The main model file was not stored." });

        var format = Path.GetExtension(main.FileName).TrimStart('.').ToLowerInvariant();
        var model = new ModelInfo
        {
            Id = modelId,
            Name = main.FileName,
            FilePath = mainStoredPath,
            Format = format,
            FileSizeBytes = main.Length,
            HasTextures = files.Any(f =>
            {
                var ext = Path.GetExtension(f.FileName).TrimStart('.').ToLowerInvariant();
                return ext is "png" or "jpg" or "jpeg" or "bmp" or "webp" or "tga" or "ktx2";
            }),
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

    [HttpGet("{id}/resource/{*relativePath}")]
    public IActionResult DownloadResource(string id, string relativePath)
    {
        var model = _repository.GetById(id);
        if (model == null) return NotFound();
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Contains(".."))
            return BadRequest(new { error = "Invalid model resource path." });

        var directory = Path.GetDirectoryName(model.FilePath);
        if (string.IsNullOrWhiteSpace(directory)) return NotFound();
        var fullPath = Path.GetFullPath(Path.Combine(directory, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var root = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(fullPath))
            return NotFound(new { error = "Model resource not found." });

        var extension = Path.GetExtension(fullPath).ToLowerInvariant();
        var contentType = extension switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".bmp" => "image/bmp",
            ".webp" => "image/webp",
            ".tga" => "image/x-tga",
            ".ktx2" => "image/ktx2",
            ".bin" => "application/octet-stream",
            ".mtl" => "text/plain",
            ".gltf" => "model/gltf+json",
            ".glb" => "model/gltf-binary",
            ".obj" => "text/plain",
            _ => "application/octet-stream"
        };
        return PhysicalFile(fullPath, contentType);
    }

    [HttpGet("{id}/{*relativePath}")]
    public IActionResult DownloadRelativeResource(string id, string relativePath)
    {
        if (relativePath.Equals("file", StringComparison.OrdinalIgnoreCase))
            return DownloadFile(id);
        return DownloadResource(id, relativePath);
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
        if (Path.IsPathRooted(model.FilePath))
            return BadRequest(new { error = "Client-provided absolute file paths are not allowed." });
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
        var model = _repository.GetById(id);
        if (model != null)
        {
            var directory = Path.GetDirectoryName(model.FilePath);
            if (!string.IsNullOrWhiteSpace(directory) &&
                directory.Contains("GPUSetting", StringComparison.OrdinalIgnoreCase))
            {
                try { Directory.Delete(directory, true); } catch { }
            }
        }
        _repository.Delete(id);
        return NoContent();
    }
}
