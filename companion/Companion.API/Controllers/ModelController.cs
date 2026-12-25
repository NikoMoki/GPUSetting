using Companion.API;
using Companion.Storage.Models;
using Companion.Storage.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Companion.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ModelController : ControllerBase
{
    private static readonly HashSet<string> ModelExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".glb", ".gltf", ".obj"
    };
    private static readonly HashSet<string> TextureExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".webp", ".tga", ".ktx2"
    };

    private readonly ModelRepository _repository;
    private readonly ModelStorageService _storage;
    private readonly ILogger<ModelController> _logger;

    public ModelController(
        ModelRepository repository,
        ModelStorageService storage,
        ILogger<ModelController> logger)
    {
        _repository = repository;
        _storage = storage;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult GetAll() => Ok(_repository.GetAll().Select(PublicModel));

    [HttpGet("{id}")]
    public IActionResult GetById(string id)
    {
        if (!IsModelId(id)) return NotFound();
        var model = _repository.GetById(id);
        return model == null ? NotFound(new { error = "Model not found." }) : Ok(PublicModel(model));
    }

    [HttpPost("upload")]
    [RequestSizeLimit(500 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public Task<IActionResult> Upload(
        [FromForm] IFormFile file,
        CancellationToken cancellationToken) =>
        UploadFilesCore(new[] { file }, file, cancellationToken);

    [HttpPost("upload-files")]
    [RequestSizeLimit(500 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public Task<IActionResult> UploadFiles(
        [FromForm] IFormFileCollection files,
        CancellationToken cancellationToken)
    {
        var main = files?.FirstOrDefault(file => ModelExtensions.Contains(Path.GetExtension(file.FileName)));
        return UploadFilesCore(
            files == null ? Array.Empty<IFormFile>() : files.ToArray(),
            main,
            cancellationToken);
    }

    private async Task<IActionResult> UploadFilesCore(
        IReadOnlyCollection<IFormFile> files,
        IFormFile? main,
        CancellationToken cancellationToken)
    {
        if (files.Count == 0 || main == null)
            return BadRequest(new { error = "The upload must include a GLB, GLTF, or OBJ model file." });

        var storageId = ModelStorageService.NewStorageId();
        var modelId = Guid.NewGuid().ToString("N");
        var uploads = new List<(IFormFile File, string RelativeName)>();
        long totalSize = 0;
        string mainName;
        try
        {
            mainName = GetUploadName(main, allowDirectories: true);
            foreach (var file in files)
            {
                if (file.Length <= 0)
                    return BadRequest(new { error = "Empty model resources are not allowed." });
                totalSize += file.Length;
                if (totalSize > 500L * 1024 * 1024)
                    return BadRequest(new { error = "The model upload exceeds the 500 MB limit." });

                var relativeName = GetUploadName(file, allowDirectories: true);
                var resourceExtension = Path.GetExtension(relativeName);
                if (!ModelExtensions.Contains(resourceExtension) &&
                    !ModelStorageService.IsAllowedResourceExtension(resourceExtension))
                    return BadRequest(new { error = $"Unsupported model resource '{resourceExtension}'." });
                uploads.Add((file, relativeName));
            }

            if (!uploads.Any(upload => ReferenceEquals(upload.File, main)))
                return BadRequest(new { error = "The main model file is not part of the upload." });

            await _storage.SaveFilesAsync(storageId, uploads, cancellationToken);
        }
        catch (InvalidDataException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (IOException ex)
        {
            _logger.LogError(ex, "Model upload failed for model {ModelId}.", modelId);
            return Problem(statusCode: StatusCodes.Status500InternalServerError, title: "Model upload failed.");
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogError(ex, "Model upload failed for model {ModelId}.", modelId);
            return Problem(statusCode: StatusCodes.Status500InternalServerError, title: "Model upload failed.");
        }

        var extension = Path.GetExtension(mainName);
        var model = new ModelInfo
        {
            Id = modelId,
            Name = Path.GetFileName(mainName),
            StorageId = storageId,
            MainFileName = mainName,
            Format = extension.TrimStart('.').ToLowerInvariant(),
            FileSizeBytes = main.Length,
            HasTextures = uploads.Any(upload => TextureExtensions.Contains(Path.GetExtension(upload.RelativeName))),
            ImportedAt = DateTime.UtcNow
        };

        try
        {
            _repository.Add(model);
        }
        catch (Microsoft.Data.Sqlite.SqliteException ex)
        {
            _logger.LogError(ex, "Could not save metadata for uploaded model {ModelId}.", modelId);
            _storage.DeleteModel(storageId);
            return Problem(statusCode: StatusCodes.Status500InternalServerError, title: "Model metadata could not be saved.");
        }

        return Ok(PublicModel(model));
    }

    [HttpGet("{id}/file")]
    public IActionResult DownloadFile(string id)
    {
        if (!IsModelId(id)) return NotFound();
        var model = _repository.GetById(id);
        if (model == null) return NotFound();

        try
        {
            return PhysicalFile(_storage.ResolveMainFile(model), ContentType(model.Format));
        }
        catch (InvalidDataException)
        {
            return NotFound(new { error = "The model file is unavailable." });
        }
        catch (FileNotFoundException)
        {
            return NotFound(new { error = "The model file is unavailable." });
        }
        catch (IOException ex)
        {
            _logger.LogError(ex, "Could not access model file for model {ModelId}.", id);
            return Conflict(new { error = "The model file is unavailable." });
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogError(ex, "Could not access model file for model {ModelId}.", id);
            return Conflict(new { error = "The model file is unavailable." });
        }
    }

    [HttpGet("{id}/resource/{*relativePath}")]
    public IActionResult DownloadResource(string id, string relativePath)
    {
        if (!IsModelId(id)) return NotFound();
        var model = _repository.GetById(id);
        if (model == null) return NotFound();

        try
        {
            var path = _storage.ResolveResource(model.StorageId, relativePath);
            return PhysicalFile(path, ContentType(Path.GetExtension(path)));
        }
        catch (InvalidDataException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (FileNotFoundException)
        {
            return NotFound(new { error = "The model resource is unavailable." });
        }
        catch (IOException ex)
        {
            _logger.LogError(ex, "Could not access a resource for model {ModelId}.", id);
            return Conflict(new { error = "The model resource is unavailable." });
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogError(ex, "Could not access a resource for model {ModelId}.", id);
            return Conflict(new { error = "The model resource is unavailable." });
        }
    }

    [HttpGet("{id}/{*relativePath}")]
    public IActionResult DownloadRelativeResource(string id, string relativePath)
    {
        if (string.Equals(relativePath, "file", StringComparison.OrdinalIgnoreCase))
            return DownloadFile(id);
        return DownloadResource(id, relativePath);
    }

    [HttpPut("{id}")]
    public IActionResult Update(string id, [FromBody] ModelInfo update)
    {
        if (!IsModelId(id) || id != update.Id)
            return BadRequest(new { error = "Invalid model ID." });
        if (string.IsNullOrWhiteSpace(update.Name) || update.Name.Length > 256)
            return BadRequest(new { error = "Model name must contain 1 to 256 characters." });

        var model = _repository.GetById(id);
        if (model == null) return NotFound(new { error = "Model not found." });
        model.Name = update.Name;

        try
        {
            _repository.Update(model);
            return Ok(PublicModel(model));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { error = "Model not found." });
        }
    }

    [HttpDelete("{id}")]
    public IActionResult Delete(string id)
    {
        if (!IsModelId(id)) return NotFound();
        var model = _repository.GetById(id);
        if (model == null) return NoContent();

        try
        {
            _storage.DeleteModel(model.StorageId);
        }
        catch (InvalidDataException)
        {
            return Conflict(new { error = "Model storage is unavailable." });
        }
        catch (IOException ex)
        {
            _logger.LogError(ex, "Could not remove model storage for model {ModelId}.", id);
            return Conflict(new { error = "Model storage could not be safely removed." });
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogError(ex, "Could not remove model storage for model {ModelId}.", id);
            return Conflict(new { error = "Model storage could not be safely removed." });
        }

        _repository.Delete(id);
        return NoContent();
    }

    private ModelInfo PublicModel(ModelInfo model)
    {
        var relativePath = string.Join(
            '/',
            model.MainFileName.Replace('\\', '/')
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(Uri.EscapeDataString));
        model.FilePath = relativePath.Length == 0
            ? $"/api/model/{model.Id}/file"
            : $"/api/model/{model.Id}/{relativePath}";
        model.PreviewImagePath = null;
        return model;
    }

    private static string GetUploadName(IFormFile file, bool allowDirectories)
    {
        var name = file.FileName.Replace('\\', '/');
        if (!allowDirectories)
            name = name[(name.LastIndexOf('/') + 1)..];
        else if (name.StartsWith('/') || (name.Length >= 2 && name[1] == ':'))
            throw new InvalidDataException("Rooted upload paths are not allowed.");

        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidDataException("A model resource name is required.");
        return name;
    }

    private static bool IsModelId(string id) =>
        id.Length == 32 && id.All(Uri.IsHexDigit);

    private static string ContentType(string extensionOrFormat) =>
        extensionOrFormat.TrimStart('.').ToLowerInvariant() switch
        {
            "gltf" => "model/gltf+json",
            "glb" => "model/gltf-binary",
            "obj" or "mtl" => "text/plain",
            "png" => "image/png",
            "jpg" or "jpeg" => "image/jpeg",
            "bmp" => "image/bmp",
            "webp" => "image/webp",
            "tga" => "image/x-tga",
            "ktx2" => "image/ktx2",
            "bin" => "application/octet-stream",
            _ => "application/octet-stream"
        };
}
