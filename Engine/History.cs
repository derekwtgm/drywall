namespace Drywall;

// One saved change: the project before and after, a short label for the status
// bar and the drawing and page it happened on (null when it has no single page).
public sealed record Change(string Label, Project Before, Project After, int? Page, Guid? Drawing = null);

// Undo and redo for saved changes to the open project. Projects are immutable
// snapshots, so undo simply saves the earlier snapshot again. History lives for
// the session only and is cleared when another project opens or a drawing is
// imported (an import stores a PDF, which undo does not remove).
public sealed class History
{
    readonly List<Change> done = [], undone = [];
    public int Limit { get; }
    public History(int limit = 200)
    {
        Rules.Require(limit > 0, "History must keep at least one step.");
        Limit = limit;
    }
    public bool CanUndo => done.Count > 0;
    public bool CanRedo => undone.Count > 0;
    public string? UndoLabel => done.Count > 0 ? done[^1].Label : null;
    public string? RedoLabel => undone.Count > 0 ? undone[^1].Label : null;
    public int Count => done.Count;

    public void Record(string label, Project before, Project after, int? page = null, Guid? drawing = null)
    {
        Rules.Require(before.Id == after.Id, "Undo history belongs to one project.");
        if (ReferenceEquals(before, after)) return;
        if (done.Count > 0 && done[^1].After.Id != after.Id) Clear();
        done.Add(new(label, before, after, page, drawing));
        if (done.Count > Limit) done.RemoveAt(0);
        undone.Clear();
    }
    // Returns the change to reverse. The caller saves change.Before.
    // The current project must be the one the last change produced; otherwise
    // something was saved outside the history and undo would lose it.
    public Change Undo(Project current)
    {
        Rules.Require(CanUndo, "Nothing to undo.");
        var c = done[^1];
        Current(current, c.After);
        done.RemoveAt(done.Count - 1);
        undone.Add(c);
        return c;
    }
    // Returns the change to reapply. The caller saves change.After.
    public Change Redo(Project current)
    {
        Rules.Require(CanRedo, "Nothing to redo.");
        var c = undone[^1];
        Current(current, c.Before);
        undone.RemoveAt(undone.Count - 1);
        done.Add(c);
        return c;
    }
    // Puts a step back if saving the undo or redo failed.
    public void Revert(Change c, bool wasUndo)
    {
        var from = wasUndo ? undone : done;
        var to = wasUndo ? done : undone;
        Rules.Require(from.Count > 0 && ReferenceEquals(from[^1], c), "History changed while saving.");
        from.RemoveAt(from.Count - 1);
        to.Add(c);
    }
    void Current(Project current, Project expected)
    {
        if (ReferenceEquals(current, expected)) return;
        Clear();
        throw new ArgumentException("Undo history no longer matches the open project and was cleared. Your saved work is unchanged.");
    }
    public void Clear() { done.Clear(); undone.Clear(); }
}
