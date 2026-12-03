using CommunityToolkit.Mvvm.ComponentModel;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;

namespace TF2Studio.App.ViewModels;

public sealed partial class RecentProjectItemViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isMenuOpen;

    public RecentProjectItemViewModel(RecentProjectEntry entry)
    {
        Id = entry.Id;
        Name = entry.Name;
        Type = entry.Type;
        ProjectFilePath = entry.ProjectFilePath;
        RootDirectory = entry.RootDirectory;
        LastOpenedAtUtc = entry.LastOpenedAtUtc;
        ExistsOnDisk = entry.ExistsOnDisk;
    }

    public Guid Id { get; }
    public string Name { get; }
    public ProjectType Type { get; }
    public string ProjectFilePath { get; }
    public string RootDirectory { get; }
    public DateTimeOffset LastOpenedAtUtc { get; }
    public bool ExistsOnDisk { get; }

    public string TypeBadgeText => Type == ProjectType.Hud ? "HUD" : "Modelo";
    public bool IsHud => Type == ProjectType.Hud;
}

