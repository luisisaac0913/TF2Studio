using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;

namespace TF2Studio.Application.Interfaces;

public interface INavigationService
{
    AppScreen CurrentScreen { get; }
    StudioProject? ActiveProject { get; }
    event EventHandler? NavigationChanged;
    void NavigateToHome();
    void NavigateToProject(StudioProject project);
    void NavigateToModelWorkspace(StudioProject project);
}

