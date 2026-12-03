namespace TF2Studio.Application.Interfaces;

public interface ILogPathProvider
{
    string AppDataDirectory { get; }
    string LogDirectory { get; }
}

