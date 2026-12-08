namespace TF2Studio.HUD.Screens;

/// <summary>
/// Administra la pila de navegación in-place (Padre › Hijo › Hermano), miga de pan y borradores
/// por elemento editado sin cerrar el editor de detalle, acumulando todos los cambios al confirmar.
/// </summary>
public sealed class HudDetailNavigationSession<TItem, TDraft>
    where TItem : class
    where TDraft : class
{
    private readonly List<TItem> _navigationStack = [];
    private readonly Dictionary<TItem, TDraft> _draftsByItem = [];
    private readonly Func<TItem, IReadOnlyList<TItem>> _childrenResolver;
    private readonly Func<TItem, string> _displayNameSelector;
    private readonly Func<TItem, TDraft> _draftFactory;

    public HudDetailNavigationSession(
        TItem rootItem,
        Func<TItem, IReadOnlyList<TItem>> childrenResolver,
        Func<TItem, string> displayNameSelector,
        Func<TItem, TDraft> draftFactory,
        IReadOnlyList<TItem>? initialChildren = null)
    {
        ArgumentNullException.ThrowIfNull(rootItem);
        ArgumentNullException.ThrowIfNull(childrenResolver);
        ArgumentNullException.ThrowIfNull(displayNameSelector);
        ArgumentNullException.ThrowIfNull(draftFactory);

        _childrenResolver = childrenResolver;
        _displayNameSelector = displayNameSelector;
        _draftFactory = draftFactory;
        _navigationStack.Add(rootItem);
        EnsureDraft(rootItem);
        RefreshChildrenAndSiblings(initialChildren);
    }

    public TItem CurrentItem => _navigationStack[^1];
    public bool CanNavigateBack => _navigationStack.Count > 1;
    public string BreadcrumbText => string.Join(" › ", _navigationStack.Select(_displayNameSelector));
    public string ParentLabel => _navigationStack.Count > 1 ? _displayNameSelector(_navigationStack[^2]) : string.Empty;
    public IReadOnlyList<TItem> CurrentChildren { get; private set; } = [];
    public IReadOnlyList<TItem> CurrentSiblings { get; private set; } = [];
    public IReadOnlyDictionary<TItem, TDraft> DraftsByItem => _draftsByItem;

    public TDraft EnsureDraft(TItem item)
    {
        if (!_draftsByItem.TryGetValue(item, out var draft))
        {
            draft = _draftFactory(item);
            _draftsByItem[item] = draft;
        }

        return draft;
    }

    public bool TryGetDraft(TItem item, out TDraft? draft) =>
        _draftsByItem.TryGetValue(item, out draft);

    public bool NavigateToChild(TItem child, Action stashCurrentDraft)
    {
        ArgumentNullException.ThrowIfNull(child);
        ArgumentNullException.ThrowIfNull(stashCurrentDraft);

        if (ReferenceEquals(child, CurrentItem))
        {
            return false;
        }

        stashCurrentDraft();

        if (_navigationStack.Count > 1 &&
            CurrentSiblings.Any(s => ReferenceEquals(s, child)) &&
            !CurrentChildren.Any(c => ReferenceEquals(c, child)))
        {
            _navigationStack[^1] = child;
        }
        else
        {
            _navigationStack.Add(child);
        }

        EnsureDraft(child);
        RefreshChildrenAndSiblings(explicitChildren: null);
        return true;
    }

    public bool NavigateBack(Action stashCurrentDraft)
    {
        ArgumentNullException.ThrowIfNull(stashCurrentDraft);

        if (_navigationStack.Count <= 1)
        {
            return false;
        }

        stashCurrentDraft();
        _navigationStack.RemoveAt(_navigationStack.Count - 1);
        EnsureDraft(CurrentItem);
        RefreshChildrenAndSiblings(explicitChildren: null);
        return true;
    }

    public bool NavigateToSibling(TItem sibling, Action stashCurrentDraft)
    {
        ArgumentNullException.ThrowIfNull(sibling);
        ArgumentNullException.ThrowIfNull(stashCurrentDraft);

        if (_navigationStack.Count <= 1 || ReferenceEquals(sibling, CurrentItem))
        {
            return false;
        }

        stashCurrentDraft();
        _navigationStack[^1] = sibling;
        EnsureDraft(sibling);
        RefreshChildrenAndSiblings(explicitChildren: null);
        return true;
    }

    private void RefreshChildrenAndSiblings(IReadOnlyList<TItem>? explicitChildren)
    {
        CurrentChildren = explicitChildren ?? _childrenResolver(CurrentItem);
        CurrentSiblings = _navigationStack.Count > 1
            ? _childrenResolver(_navigationStack[^2])
            : [];
    }
}
