namespace TF2Studio.Application.Interfaces;

public interface IUndoableAction
{
    string Description { get; }
    void Execute();
    void Undo();
}

public interface IUndoRedoService
{
    bool CanUndo { get; }
    bool CanRedo { get; }
    event EventHandler? StateChanged;

    void RecordAndExecute(IUndoableAction action);
    void RecordExecuted(IUndoableAction action);
    bool Undo();
    bool Redo();
    void Clear();
}

