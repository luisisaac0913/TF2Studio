using TF2Studio.Application.Interfaces;

namespace TF2Studio.Application.Services;

/// <summary>
/// Pila de Deshacer / Rehacer para operaciones reversibles del editor visual.
/// </summary>
public sealed class UndoRedoService : IUndoRedoService
{
    private const int MaxHistory = 100;
    private readonly Stack<IUndoableAction> _undoStack = new();
    private readonly Stack<IUndoableAction> _redoStack = new();

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    public event EventHandler? StateChanged;

    public void RecordAndExecute(IUndoableAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        action.Execute();
        RecordExecuted(action);
    }

    public void RecordExecuted(IUndoableAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _undoStack.Push(action);
        _redoStack.Clear();

        if (_undoStack.Count > MaxHistory)
        {
            TrimOldest();
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool Undo()
    {
        if (_undoStack.Count == 0)
        {
            return false;
        }

        var action = _undoStack.Pop();
        action.Undo();
        _redoStack.Push(action);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool Redo()
    {
        if (_redoStack.Count == 0)
        {
            return false;
        }

        var action = _redoStack.Pop();
        action.Execute();
        _undoStack.Push(action);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Clear()
    {
        _undoStack.Clear();
        _redoStack.Clear();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void TrimOldest()
    {
        var items = _undoStack.ToArray();
        _undoStack.Clear();
        for (var i = Math.Min(items.Length, MaxHistory) - 1; i >= 0; i--)
        {
            _undoStack.Push(items[i]);
        }
    }
}

