using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TF2Studio.HUD.Screens;

namespace TF2Studio.App.ViewModels;

public sealed partial class HudTreeNodeViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isExpanded = true;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _existsInProject;

    public HudTreeNodeViewModel(string title, HudScreenDefinition? screen = null, bool existsInProject = true)
    {
        Title = title;
        Screen = screen;
        _existsInProject = existsInProject;
    }

    public string Title { get; }
    public HudScreenDefinition? Screen { get; }
    public bool IsScreen => Screen is not null;
    public ObservableCollection<HudTreeNodeViewModel> Children { get; } = [];
}

