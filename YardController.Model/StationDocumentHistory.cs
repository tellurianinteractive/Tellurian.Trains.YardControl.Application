namespace Tellurian.Trains.YardController.Model;

/// <summary>A station being edited, with every step back to where it began.</summary>
public sealed class StationDocumentHistory(StationDocument original)
{
    private string _savedText = original.Text;
    private readonly Stack<StationDocument> _undone = [];
    private readonly Stack<StationDocument> _earlier = [];

    public StationDocument Current { get; private set; } = original;

    public bool CanUndo => _earlier.Count > 0;
    public bool CanRedo => _undone.Count > 0;
    public bool HasChanges => Current.Text != _savedText;

    /// <summary>The text the current document was made from, or last saved as.</summary>
    public string SavedText => _savedText;

    /// <summary>Notes what the file now says. Earlier steps can still be undone.</summary>
    public void MarkSaved(string text) => _savedText = text;

    /// <summary>Makes an edited document the current one. One that says the same is no step.</summary>
    public void Change(StationDocument edited)
    {
        if (edited.Text == Current.Text) return;
        _earlier.Push(Current);
        _undone.Clear();
        Current = edited;
    }

    public void Undo()
    {
        if (!CanUndo) return;
        _undone.Push(Current);
        Current = _earlier.Pop();
    }

    public void Redo()
    {
        if (!CanRedo) return;
        _earlier.Push(Current);
        Current = _undone.Pop();
    }
}
