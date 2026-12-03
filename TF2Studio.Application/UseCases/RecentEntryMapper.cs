using TF2Studio.Core.Entities;

namespace TF2Studio.Application.UseCases;

internal static class RecentEntryMapper
{
    public static RecentProjectEntry ToRecentEntry(StudioProject project, DateTimeOffset? openedAtUtc = null) =>
        new()
        {
            Id = project.Id,
            Name = project.Name,
            Type = project.Type,
            ProjectFilePath = project.ProjectFilePath,
            RootDirectory = project.RootDirectory,
            LastOpenedAtUtc = openedAtUtc ?? DateTimeOffset.UtcNow,
            ExistsOnDisk = File.Exists(project.ProjectFilePath)
        };
}

