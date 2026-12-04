using System.Collections.ObjectModel;
using TF2Studio.Application.Interfaces;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.App.ViewModels;

public sealed class ModifyHudElementAction : IUndoableAction
{
    private readonly HudCanvasItemViewModel _item;
    private readonly HudElementSnapshot _before;
    private readonly HudElementSnapshot _after;
    private readonly Action _onChanged;

    public ModifyHudElementAction(
        string description,
        HudCanvasItemViewModel item,
        HudElementSnapshot before,
        HudElementSnapshot after,
        Action onChanged)
    {
        Description = description;
        _item = item;
        _before = before;
        _after = after;
        _onChanged = onChanged;
    }

    public string Description { get; }

    public void Execute()
    {
        _item.ApplySnapshot(_after);
        _onChanged();
    }

    public void Undo()
    {
        _item.ApplySnapshot(_before);
        _onChanged();
    }
}

public sealed class AddHudElementAction : IUndoableAction
{
    private readonly HudScreenDocument _screenDocument;
    private readonly ObservableCollection<HudCanvasItemViewModel> _canvasItems;
    private readonly HudCanvasItemViewModel _item;
    private readonly Action<HudCanvasItemViewModel?> _selectAndNotify;

    public AddHudElementAction(
        string description,
        HudScreenDocument screenDocument,
        ObservableCollection<HudCanvasItemViewModel> canvasItems,
        HudCanvasItemViewModel item,
        Action<HudCanvasItemViewModel?> selectAndNotify)
    {
        Description = description;
        _screenDocument = screenDocument;
        _canvasItems = canvasItems;
        _item = item;
        _selectAndNotify = selectAndNotify;
    }

    public string Description { get; }

    public void Execute()
    {
        if (!_screenDocument.Elements.Contains(_item.Model))
        {
            _screenDocument.Elements.Add(_item.Model);
        }

        if (!_canvasItems.Contains(_item))
        {
            _canvasItems.Add(_item);
        }

        _selectAndNotify(_item);
    }

    public void Undo()
    {
        _screenDocument.Elements.Remove(_item.Model);
        _canvasItems.Remove(_item);

        var rootBlock = _screenDocument.RootBlock;
        var vdfNode = rootBlock?.FindBlock(_item.Model.Id);
        if (vdfNode is not null)
        {
            rootBlock!.Children.Remove(vdfNode);
        }

        _selectAndNotify(_canvasItems.FirstOrDefault(i => i.IsVisibleOnCanvas) ?? _canvasItems.FirstOrDefault());
    }
}

public sealed class RemoveHudElementAction : IUndoableAction
{
    private readonly HudScreenDocument _screenDocument;
    private readonly ObservableCollection<HudCanvasItemViewModel> _canvasItems;
    private readonly HudCanvasItemViewModel _item;
    private readonly Action<HudCanvasItemViewModel?> _selectAndNotify;

    private int _elementIndex = -1;
    private int _canvasIndex = -1;
    private int _vdfIndex = -1;
    private VdfBlockNode? _removedVdfNode;
    private HudElementSnapshot? _previousSnapshot;

    public RemoveHudElementAction(
        string description,
        HudScreenDocument screenDocument,
        ObservableCollection<HudCanvasItemViewModel> canvasItems,
        HudCanvasItemViewModel item,
        Action<HudCanvasItemViewModel?> selectAndNotify)
    {
        Description = description;
        _screenDocument = screenDocument;
        _canvasItems = canvasItems;
        _item = item;
        _selectAndNotify = selectAndNotify;
    }

    public string Description { get; }

    public void Execute()
    {
        if (_item.Model.IsAddedByEditor)
        {
            _elementIndex = _screenDocument.Elements.IndexOf(_item.Model);
            _canvasIndex = _canvasItems.IndexOf(_item);

            _screenDocument.Elements.Remove(_item.Model);
            _canvasItems.Remove(_item);

            var rootBlock = _screenDocument.RootBlock;
            if (rootBlock is not null)
            {
                var found = rootBlock.FindBlock(_item.Model.Id);
                if (found is not null)
                {
                    _vdfIndex = rootBlock.Children.IndexOf(found);
                    _removedVdfNode = found;
                    rootBlock.Children.RemoveAt(_vdfIndex);
                }
            }

            _selectAndNotify(_canvasItems.FirstOrDefault(i => i.IsVisibleOnCanvas) ?? _canvasItems.FirstOrDefault());
            return;
        }

        _previousSnapshot ??= _item.CaptureSnapshot();
        var hiddenSnapshot = _previousSnapshot with
        {
            Visible = false,
            IsHiddenByUser = true
        };
        _item.ApplySnapshot(hiddenSnapshot);
        _selectAndNotify(_canvasItems.FirstOrDefault(i => i.IsVisibleOnCanvas && !ReferenceEquals(i, _item)));
    }

    public void Undo()
    {
        if (_item.Model.IsAddedByEditor)
        {
            if (!_screenDocument.Elements.Contains(_item.Model))
            {
                var idx = _elementIndex >= 0 && _elementIndex <= _screenDocument.Elements.Count
                    ? _elementIndex
                    : _screenDocument.Elements.Count;
                _screenDocument.Elements.Insert(idx, _item.Model);
            }

            if (!_canvasItems.Contains(_item))
            {
                var idx = _canvasIndex >= 0 && _canvasIndex <= _canvasItems.Count
                    ? _canvasIndex
                    : _canvasItems.Count;
                _canvasItems.Insert(idx, _item);
            }

            if (_removedVdfNode is not null && _screenDocument.RootBlock is { } rootBlock && !rootBlock.Children.Contains(_removedVdfNode))
            {
                var idx = _vdfIndex >= 0 && _vdfIndex <= rootBlock.Children.Count
                    ? _vdfIndex
                    : rootBlock.Children.Count;
                rootBlock.Children.Insert(idx, _removedVdfNode);
            }

            _selectAndNotify(_item);
            return;
        }

        if (_previousSnapshot is not null)
        {
            _item.ApplySnapshot(_previousSnapshot);
        }

        _selectAndNotify(_item);
    }
}

public sealed record BatchElementSnapshotChange(
    HudCanvasItemViewModel Item,
    HudElementSnapshot Before,
    HudElementSnapshot After);

public sealed class BatchMoveElementsAction : IUndoableAction
{
    private readonly IReadOnlyList<BatchElementSnapshotChange> _changes;
    private readonly Action _onChanged;

    public BatchMoveElementsAction(
        string description,
        IReadOnlyList<BatchElementSnapshotChange> changes,
        Action onChanged)
    {
        Description = description;
        _changes = changes;
        _onChanged = onChanged;
    }

    public string Description { get; }

    public void Execute()
    {
        foreach (var change in _changes)
        {
            change.Item.ApplySnapshot(change.After);
        }

        _onChanged();
    }

    public void Undo()
    {
        foreach (var change in _changes)
        {
            change.Item.ApplySnapshot(change.Before);
        }

        _onChanged();
    }
}

