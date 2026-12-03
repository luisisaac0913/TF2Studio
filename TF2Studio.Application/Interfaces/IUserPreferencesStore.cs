using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;

namespace TF2Studio.Application.Interfaces;

public interface IUserPreferencesStore
{
    Task<Result<UserPreferences>> LoadAsync(CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(UserPreferences preferences, CancellationToken cancellationToken = default);
}

