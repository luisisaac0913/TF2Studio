using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;

namespace TF2Studio.App.Services;

public sealed class NavigationService : INavigationService
{
    public AppScreen CurrentScreen { get; private set; } = AppScreen.Home;
    public StudioProject? ActiveProject { get; private set; }

    public event EventHandler? NavigationChanged;

    public void NavigateToHome()
    {
        ActiveProject = null;
        CurrentScreen = AppScreen.Home;
        NavigationChanged?.Invoke(this, EventArgs.Empty);
    }

    public void NavigateToProject(StudioProject project)
    {
        ActiveProject = project;
        if (project.Type == ProjectType.Model)
        {
            CurrentScreen = project.SelectedModelCategory is not null
                ? AppScreen.ModelWorkspace
                : AppScreen.ModelSelector;
        }
        else
        {
            CurrentScreen = AppScreen.HudWorkspace;
        }

        NavigationChanged?.Invoke(this, EventArgs.Empty);
    }

    public void NavigateToModelWorkspace(StudioProject project)
    {
        ActiveProject = project;
        CurrentScreen = AppScreen.ModelWorkspace;
        NavigationChanged?.Invoke(this, EventArgs.Empty);
    }
}

