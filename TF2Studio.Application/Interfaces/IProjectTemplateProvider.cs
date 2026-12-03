using TF2Studio.Core.DTOs;
using TF2Studio.Core.Results;

namespace TF2Studio.Application.Interfaces;

/// <summary>
/// Prepara los archivos base de TF2 al crear un proyecto de tipo HUD.
/// </summary>
public interface IProjectTemplateProvider
{
    Task<Result<TemplatePopulationResult>> PopulateHudTemplateAsync(
        string projectRootDirectory,
        string projectName,
        CancellationToken cancellationToken = default);
}

