using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;
using TF2Studio.Infrastructure.FileSystem;

namespace TF2Studio.Infrastructure.Persistence;

public sealed class JsonUserPreferencesStore : IUserPreferencesStore
{
    private readonly string _preferencesFilePath;
    private readonly AtomicFileWriter _atomicFileWriter;

    public JsonUserPreferencesStore(ILogPathProvider pathProvider, AtomicFileWriter atomicFileWriter)
    {
        _preferencesFilePath = Path.Combine(pathProvider.AppDataDirectory, "preferences.json");
        _atomicFileWriter = atomicFileWriter;
    }

    public async Task<Result<UserPreferences>> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_preferencesFilePath))
        {
            return Result<UserPreferences>.Success(new UserPreferences());
        }

        return await JsonPersistenceHelper.ReadAsync<UserPreferences>(
            _preferencesFilePath,
            "Preferences",
            cancellationToken);
    }

    public Task<Result> SaveAsync(UserPreferences preferences, CancellationToken cancellationToken = default) =>
        JsonPersistenceHelper.WriteAsync(
            _atomicFileWriter,
            _preferencesFilePath,
            preferences,
            createBackup: false,
            cancellationToken);
}

