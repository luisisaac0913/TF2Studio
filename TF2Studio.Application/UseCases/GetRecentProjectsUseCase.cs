using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;

namespace TF2Studio.Application.UseCases;

/// <summary>
/// Obtiene los proyectos recientes ordenados del más reciente al más antiguo, verificando su existencia en disco.
/// </summary>
public sealed class GetRecentProjectsUseCase
{
    private readonly IRecentProjectsStore _recentProjectsStore;

    public GetRecentProjectsUseCase(IRecentProjectsStore recentProjectsStore)
    {
        _recentProjectsStore = recentProjectsStore;
    }

    public async Task<Result<IReadOnlyList<RecentProjectEntry>>> ExecuteAsync(
        CancellationToken cancellationToken = default)
    {
        var result = await _recentProjectsStore.GetAllAsync(cancellationToken);
        if (result.IsFailure)
        {
            return result;
        }

        var entries = result.Value!
            .Where(entry => !string.IsNullOrWhiteSpace(entry.ProjectFilePath))
            .Select(entry => new RecentProjectEntry
            {
                Id = entry.Id,
                Name = entry.Name,
                Type = entry.Type,
                ProjectFilePath = entry.ProjectFilePath,
                RootDirectory = entry.RootDirectory,
                LastOpenedAtUtc = entry.LastOpenedAtUtc,
                ExistsOnDisk = File.Exists(entry.ProjectFilePath)
            })
            .OrderByDescending(entry => entry.LastOpenedAtUtc)
            .ToList();

        return Result<IReadOnlyList<RecentProjectEntry>>.Success(entries);
    }
}

