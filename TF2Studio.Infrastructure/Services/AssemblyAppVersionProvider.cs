using TF2Studio.Application.Interfaces;

namespace TF2Studio.Infrastructure.Services;

public sealed class AssemblyAppVersionProvider : IAppVersionProvider
{
    public string VersionNumber => "1.0.0";
    public string VersionLabel => $"Version {VersionNumber}";
}

