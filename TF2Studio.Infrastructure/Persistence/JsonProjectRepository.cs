using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;
using TF2Studio.Infrastructure.FileSystem;

namespace TF2Studio.Infrastructure.Persistence;

public sealed class JsonProjectRepository : IProjectRepository
{
    private readonly AtomicFileWriter _atomicFileWriter;

    public JsonProjectRepository(AtomicFileWriter atomicFileWriter)
    {
        _atomicFileWriter = atomicFileWriter;
    }

    public Task<Result> SaveAsync(StudioProject project, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(project.ProjectFilePath))
        {
            return Task.FromResult(Result.Failure("Project.EmptyPath", "La ruta de .tf2studio.json es obligatoria."));
        }

        return JsonPersistenceHelper.WriteAsync(
            _atomicFileWriter,
            project.ProjectFilePath,
            project,
            createBackup: true,
            cancellationToken);
    }

    public Task<Result<StudioProject>> LoadAsync(string projectFilePath, CancellationToken cancellationToken = default) =>
        JsonPersistenceHelper.ReadAsync<StudioProject>(projectFilePath, "Project", cancellationToken);
}

