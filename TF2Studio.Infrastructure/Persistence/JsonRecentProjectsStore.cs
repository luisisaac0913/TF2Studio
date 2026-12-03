using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;
using TF2Studio.Infrastructure.FileSystem;

namespace TF2Studio.Infrastructure.Persistence;

public sealed class JsonRecentProjectsStore : IRecentProjectsStore
{
    private const int MaxEntries = 30;
    private readonly string _storeFilePath;
    private readonly AtomicFileWriter _atomicFileWriter;

    public JsonRecentProjectsStore(ILogPathProvider pathProvider, AtomicFileWriter atomicFileWriter)
    {
        _storeFilePath = Path.Combine(pathProvider.AppDataDirectory, "recent-projects.json");
        _atomicFileWriter = atomicFileWriter;
    }

    public async Task<Result<IReadOnlyList<RecentProjectEntry>>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_storeFilePath))
        {
            return Result<IReadOnlyList<RecentProjectEntry>>.Success(Array.Empty<RecentProjectEntry>());
        }

        var readResult = await JsonPersistenceHelper.ReadAsync<List<RecentProjectEntry>>(
            _storeFilePath,
            "RecentProjects",
            cancellationToken);

        if (readResult.IsFailure)
        {
            return Result<IReadOnlyList<RecentProjectEntry>>.Failure(readResult.ErrorCode!, readResult.ErrorMessage!);
        }

        var validEntries = readResult.Value!
            .Where(entry => TryNormalizePath(entry.ProjectFilePath) is not null)
            .ToList();

        return Result<IReadOnlyList<RecentProjectEntry>>.Success(validEntries);
    }

    public async Task<Result> UpsertAsync(RecentProjectEntry entry, CancellationToken cancellationToken = default)
    {
        var normalizedTarget = TryNormalizePath(entry.ProjectFilePath);
        if (normalizedTarget is null)
        {
            return Result.Failure(
                "RecentProjects.InvalidPath",
                "La ruta del proyecto para guardar en recientes no es válida.");
        }

        var current = await LoadOrEmptyAsync(cancellationToken);

        current.RemoveAll(item =>
        {
            var normalizedItem = TryNormalizePath(item.ProjectFilePath);
            return normalizedItem is null ||
                   item.Id == entry.Id ||
                   string.Equals(normalizedItem, normalizedTarget, StringComparison.OrdinalIgnoreCase);
        });

        current.Insert(0, entry);

        if (current.Count > MaxEntries)
        {
            current.RemoveRange(MaxEntries, current.Count - MaxEntries);
        }

        return await JsonPersistenceHelper.WriteAsync(
            _atomicFileWriter,
            _storeFilePath,
            current,
            createBackup: false,
            cancellationToken);
    }

    public async Task<Result> RemoveAsync(string projectFilePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_storeFilePath))
        {
            return Result.Success();
        }

        var normalizedTarget = TryNormalizePath(projectFilePath);
        if (normalizedTarget is null)
        {
            return Result.Failure(
                "RecentProjects.InvalidPath",
                "La ruta del proyecto a quitar de recientes no es válida.");
        }

        var current = await LoadOrEmptyAsync(cancellationToken);
        current.RemoveAll(item =>
        {
            var normalizedItem = TryNormalizePath(item.ProjectFilePath);
            return normalizedItem is null ||
                   string.Equals(normalizedItem, normalizedTarget, StringComparison.OrdinalIgnoreCase);
        });

        return await JsonPersistenceHelper.WriteAsync(
            _atomicFileWriter,
            _storeFilePath,
            current,
            createBackup: false,
            cancellationToken);
    }

    private static string? TryNormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            return Path.GetFullPath(path.Trim());
        }
        catch
        {
            return null;
        }
    }

    private async Task<List<RecentProjectEntry>> LoadOrEmptyAsync(CancellationToken cancellationToken)
    {
        var result = await GetAllAsync(cancellationToken);
        return result.IsSuccess && result.Value is not null
            ? result.Value.ToList()
            : [];
    }
}

