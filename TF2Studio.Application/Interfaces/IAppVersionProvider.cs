namespace TF2Studio.Application.Interfaces;

public interface IAppVersionProvider
{
    string VersionNumber { get; }
    string VersionLabel { get; }
}

