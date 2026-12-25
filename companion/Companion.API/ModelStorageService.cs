using Companion.Storage.Models;
using Companion.Storage.Repositories;

namespace Companion.API;

public sealed class ModelStorageService
{
    private static readonly HashSet<string> AllowedResourceExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".glb", ".gltf", ".obj", ".bin", ".mtl",
        ".png", ".jpg", ".jpeg", ".bmp", ".webp", ".tga", ".ktx2"
    };

    public static bool IsAllowedResourceExtension(string extension) =>
        AllowedResourceExtensions.Contains(extension);

    private readonly string _root;
    private readonly string _legacyRoot;
    private readonly ILogger<ModelStorageService> _logger;

    public ModelStorageService(IConfiguration configuration, ILogger<ModelStorageService> logger)
        : this(
            configuration.GetValue<string>("Companion:ModelStorageRoot")
                ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "GPUSetting",
                    "model-storage"),
            configuration.GetValue<string>("Companion:LegacyModelStorageRoot")
                ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "GPUSetting",
                    "models"),
            logger)
    {
    }

    public ModelStorageService(string root, string legacyRoot, ILogger<ModelStorageService> logger)
    {
        _root = Path.GetFullPath(root);
        _legacyRoot = Path.GetFullPath(legacyRoot);
        _logger = logger;
    }

    public static string NewStorageId() => Guid.NewGuid().ToString("N");

    public async Task SaveFilesAsync(
        string storageId,
        IReadOnlyCollection<(IFormFile File, string RelativeName)> files,
        CancellationToken cancellationToken = default)
    {
        ValidateStorageId(storageId);
        if (files.Count == 0)
            throw new InvalidDataException("No model files were provided.");

        EnsureRoot();
        var destination = GetModelDirectory(storageId);
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new IOException("Model storage already exists.");

        var staging = GetContainedPath($".upload-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);
        try
        {
            EnsureNoReparsePoints(staging);
            foreach (var (file, relativeName) in files)
            {
                var safeName = ValidateRelativeName(relativeName);
                var extension = Path.GetExtension(safeName);
                if (!AllowedResourceExtensions.Contains(extension))
                    throw new InvalidDataException($"Unsupported model resource '{extension}'.");

                var target = ResolveInside(staging, safeName);
                var parent = Path.GetDirectoryName(target)!;
                Directory.CreateDirectory(parent);
                EnsureNoReparsePoints(parent);
                await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await file.CopyToAsync(output, cancellationToken);
            }

            EnsureNoReparsePoints(staging);
            Directory.Move(staging, destination);
            EnsureNoReparsePoints(destination);
        }
        catch
        {
            DeleteStagingDirectory(staging);
            throw;
        }
    }

    public string ResolveMainFile(ModelInfo model)
    {
        var path = ResolveModelFile(model.StorageId, model.MainFileName);
        if (!File.Exists(path))
            throw new FileNotFoundException("The imported model file is missing.");
        EnsureNoReparsePoints(path);
        return path;
    }

    public string ResolveResource(string storageId, string relativeName)
    {
        var safeName = ValidateRelativeName(relativeName);
        var extension = Path.GetExtension(safeName);
        if (!AllowedResourceExtensions.Contains(extension))
            throw new InvalidDataException("Unsupported model resource.");

        var path = ResolveModelFile(storageId, safeName);
        if (!File.Exists(path))
            throw new FileNotFoundException("The model resource is missing.");
        EnsureNoReparsePoints(path);
        return path;
    }

    public void DeleteModel(string storageId)
    {
        ValidateStorageId(storageId);
        EnsureRoot();
        var directory = GetModelDirectory(storageId);
        if (!Directory.Exists(directory))
            return;

        EnsureNoReparseTree(directory);
        Directory.Delete(directory, recursive: true);
    }

    public void MigrateLegacyModels(ModelRepository repository)
    {
        if (!Directory.Exists(_legacyRoot))
            return;

        EnsureRoot();
        EnsureNoReparsePoints(_legacyRoot);
        foreach (var model in repository.GetAll())
        {
            if (!string.IsNullOrEmpty(model.StorageId) || !string.IsNullOrEmpty(model.MainFileName))
                continue;

            if (!TryGetLegacyModelDirectory(model.LegacyFilePath, out var sourceDirectory, out var mainFileName))
            {
                _logger.LogWarning("Skipping legacy model {ModelId}: its stored path is invalid.", model.Id);
                continue;
            }

            try
            {
                EnsureNoReparseTree(sourceDirectory);
                var mainPath = ResolveInside(sourceDirectory, mainFileName);
                if (!File.Exists(mainPath))
                {
                    _logger.LogWarning("Skipping legacy model {ModelId}: its model file is missing.", model.Id);
                    continue;
                }

                var storageId = NewStorageId();
                var staging = GetContainedPath($".migration-{Guid.NewGuid():N}");
                Directory.CreateDirectory(staging);
                try
                {
                    CopyDirectoryContents(sourceDirectory, staging);
                    var target = GetModelDirectory(storageId);
                    Directory.Move(staging, target);
                    EnsureNoReparseTree(target);
                    model.StorageId = storageId;
                    model.MainFileName = mainFileName;
                    model.LegacyFilePath = string.Empty;
                    repository.Update(model);
                }
                catch
                {
                    DeleteStagingDirectory(staging);
                    throw;
                }
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "Could not migrate legacy model {ModelId}.", model.Id);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Could not migrate legacy model {ModelId}.", model.Id);
            }
        }
    }

    private string ResolveModelFile(string storageId, string relativeName)
    {
        ValidateStorageId(storageId);
        var directory = GetModelDirectory(storageId);
        EnsureNoReparsePoints(directory);
        return ResolveInside(directory, ValidateRelativeName(relativeName));
    }

    private string GetModelDirectory(string storageId)
    {
        ValidateStorageId(storageId);
        return GetContainedPath(storageId);
    }

    private string GetContainedPath(string relativeName)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_root, relativeName));
        EnsureContained(_root, fullPath);
        return fullPath;
    }

    private static string ResolveInside(string directory, string relativeName)
    {
        var fullDirectory = Path.GetFullPath(directory);
        var fullPath = Path.GetFullPath(Path.Combine(fullDirectory, relativeName));
        EnsureContained(fullDirectory, fullPath);
        return fullPath;
    }

    private static void EnsureContained(string root, string candidate)
    {
        var fullRoot = Path.GetFullPath(root);
        var rootPrefix = Path.EndsInDirectorySeparator(fullRoot)
            ? fullRoot
            : fullRoot + Path.DirectorySeparatorChar;
        if (!candidate.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The requested path is outside model storage.");
    }

    private static string ValidateRelativeName(string relativeName)
    {
        if (string.IsNullOrWhiteSpace(relativeName))
            throw new InvalidDataException("A model resource path is required.");

        string decoded;
        try
        {
            decoded = Uri.UnescapeDataString(relativeName);
        }
        catch (UriFormatException ex)
        {
            throw new InvalidDataException("The model resource path is invalid.", ex);
        }

        if (decoded.IndexOf('\0') >= 0 || Path.IsPathRooted(decoded) || decoded.Contains(':'))
            throw new InvalidDataException("Rooted model resource paths are not allowed.");

        var segments = decoded.Replace('\\', '/').Split('/');
        if (segments.Any(segment =>
                segment.Length == 0 ||
                segment is "." or ".." ||
                segment.EndsWith(' ') ||
                segment.EndsWith('.') ||
                segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new InvalidDataException("The model resource path is invalid.");

        return Path.Combine(segments);
    }

    private static void ValidateStorageId(string storageId)
    {
        if (storageId.Length != 32 ||
            storageId.Any(character => !Uri.IsHexDigit(character)))
            throw new InvalidDataException("The model storage identifier is invalid.");
    }

    private void EnsureRoot()
    {
        EnsureNoReparsePoints(_root);
        Directory.CreateDirectory(_root);
        EnsureNoReparsePoints(_root);
    }

    private static void EnsureNoReparsePoints(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var root = Path.GetPathRoot(fullPath)
            ?? throw new IOException("The model storage path is invalid.");
        var current = root;
        CheckReparsePoint(current);

        foreach (var segment in fullPath[root.Length..].Split(
                     new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                     StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            CheckReparsePoint(current);
        }
    }

    private static void CheckReparsePoint(string path)
    {
        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(path);
        }
        catch (FileNotFoundException)
        {
            return;
        }
        catch (DirectoryNotFoundException)
        {
            return;
        }

        if ((attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Reparse points are not allowed in model storage.");
    }

    private static void EnsureNoReparseTree(string directory)
    {
        EnsureNoReparsePoints(directory);
        foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
        {
            EnsureNoReparsePoints(entry);
            if (Directory.Exists(entry))
                EnsureNoReparseTree(entry);
        }
    }

    private bool TryGetLegacyModelDirectory(string legacyPath, out string directory, out string mainFileName)
    {
        directory = string.Empty;
        mainFileName = string.Empty;
        if (string.IsNullOrWhiteSpace(legacyPath) || !Path.IsPathRooted(legacyPath))
            return false;

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(legacyPath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        var relative = Path.GetRelativePath(_legacyRoot, fullPath);
        var segments = relative.Split(
            new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
            StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length != 2 || segments.Any(segment => segment is "." or ".."))
            return false;

        directory = Path.GetFullPath(Path.Combine(_legacyRoot, segments[0]));
        if (!directory.StartsWith(
                Path.EndsInDirectorySeparator(_legacyRoot) ? _legacyRoot : _legacyRoot + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
            return false;

        mainFileName = segments[1];
        return Directory.Exists(directory);
    }

    private static void CopyDirectoryContents(string source, string destination)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(source))
        {
            EnsureNoReparsePoints(entry);
            var target = Path.Combine(destination, Path.GetFileName(entry));
            if (Directory.Exists(entry))
            {
                Directory.CreateDirectory(target);
                CopyDirectoryContents(entry, target);
            }
            else
            {
                File.Copy(entry, target, overwrite: false);
            }
        }
    }

    private void DeleteStagingDirectory(string directory)
    {
        if (Directory.Exists(directory))
        {
            EnsureNoReparseTree(directory);
            Directory.Delete(directory, recursive: true);
        }
    }
}
