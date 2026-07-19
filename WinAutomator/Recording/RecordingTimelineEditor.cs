namespace WinAutomator.Recording;

public static class RecordingTimelineEditor
{
    public static void Insert(
        RecordedAutomation recording,
        IEnumerable<RecordedStep> newSteps,
        RecordingInsertMode mode,
        IEnumerable<Guid>? selectedStepIds = null)
    {
        ArgumentNullException.ThrowIfNull(recording);
        List<RecordedStep> additions = (newSteps ?? []).ToList();
        if (additions.Count == 0)
        {
            return;
        }

        HashSet<Guid> selectedIds = (selectedStepIds ?? []).ToHashSet();
        List<int> selectedIndexes = recording.Steps
            .Select((step, index) => (step, index))
            .Where(item => selectedIds.Contains(item.step.Id))
            .Select(item => item.index)
            .ToList();

        int insertionIndex = recording.Steps.Count;
        if (selectedIndexes.Count > 0)
        {
            insertionIndex = mode switch
            {
                RecordingInsertMode.InsertBefore => selectedIndexes.Min(),
                RecordingInsertMode.InsertAfter => selectedIndexes.Max() + 1,
                RecordingInsertMode.ReplaceSelected => selectedIndexes.Min(),
                _ => recording.Steps.Count
            };
        }

        if (mode == RecordingInsertMode.ReplaceSelected && selectedIndexes.Count > 0)
        {
            foreach (int index in selectedIndexes.OrderByDescending(index => index))
            {
                recording.Steps.RemoveAt(index);
            }
        }

        recording.Steps.InsertRange(Math.Min(insertionIndex, recording.Steps.Count), additions);
        Renumber(recording);
    }

    public static void Renumber(RecordedAutomation recording)
    {
        for (int index = 0; index < recording.Steps.Count; index++)
        {
            recording.Steps[index].Number = index + 1;
        }
    }
}
