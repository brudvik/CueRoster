using CueRoster.Domain.Scheduling;

namespace CueRoster.Domain;

// Run orders (programs). An entry is scheduled at most once in the whole
// event, so it can never be played twice or in two zones by mistake.
public sealed partial class CompetitionEvent
{
    /// <summary>Schedules an entry in a zone's run order.</summary>
    /// <param name="zoneId">The zone.</param>
    /// <param name="entryId">The entry to schedule.</param>
    /// <param name="index">Where to insert it, or <see langword="null"/> to add it last.</param>
    /// <returns>The identifier of the new line.</returns>
    /// <exception cref="DomainException">
    /// The zone or entry does not exist, the entry is already scheduled, or the position is invalid.
    /// </exception>
    public ProgramItemId ScheduleEntry(ZoneId zoneId, EntryId entryId, int? index = null)
    {
        var runOrder = GetRunOrder(zoneId);
        GetEntry(entryId);
        if (FindScheduledZone(entryId) is { } scheduledIn)
        {
            throw new DomainException(
                DomainErrorCode.AlreadyScheduled, $"Entry {entryId} is already scheduled in zone {scheduledIn}.");
        }

        var item = ProgramItem.ForEntry(ProgramItemId.New(), entryId);
        runOrder.Insert(item, index);
        return item.Id;
    }

    /// <summary>Adds a break (pause, prize-giving) to a zone's run order.</summary>
    /// <param name="zoneId">The zone.</param>
    /// <param name="label">The text shown for the break, for example "Lunch".</param>
    /// <param name="index">Where to insert it, or <see langword="null"/> to add it last.</param>
    /// <returns>The identifier of the new line.</returns>
    /// <exception cref="DomainException">The zone does not exist, or a value is invalid.</exception>
    public ProgramItemId AddBreak(ZoneId zoneId, string label, int? index = null)
    {
        var runOrder = GetRunOrder(zoneId);
        var item = ProgramItem.ForBreak(ProgramItemId.New(), Guard.Name(label, "Break"));
        runOrder.Insert(item, index);
        return item.Id;
    }

    /// <summary>Changes the text of a break.</summary>
    /// <param name="zoneId">The zone.</param>
    /// <param name="itemId">The break line.</param>
    /// <param name="label">The new text.</param>
    /// <exception cref="DomainException">The zone or line does not exist, the line is not a break, or the text is invalid.</exception>
    public void RenameBreak(ZoneId zoneId, ProgramItemId itemId, string label)
    {
        var item = GetRunOrder(zoneId).FindItem(itemId) ?? throw Guard.NotFound("Program item", itemId);
        if (item.Kind != ProgramItemKind.Break)
        {
            throw Guard.NotFound("Break", itemId);
        }

        item.Label = Guard.Name(label, "Break");
    }

    /// <summary>Moves a line to a new position in its run order.</summary>
    /// <param name="zoneId">The zone.</param>
    /// <param name="itemId">The line to move.</param>
    /// <param name="newIndex">The position after the move.</param>
    /// <exception cref="DomainException">The zone or line does not exist, or the position is invalid.</exception>
    public void MoveProgramItem(ZoneId zoneId, ProgramItemId itemId, int newIndex)
    {
        if (!GetRunOrder(zoneId).Move(itemId, newIndex))
        {
            throw Guard.NotFound("Program item", itemId);
        }
    }

    /// <summary>Removes a line from a run order. A removed entry stays registered and can be scheduled again.</summary>
    /// <param name="zoneId">The zone.</param>
    /// <param name="itemId">The line to remove.</param>
    /// <exception cref="DomainException">The zone or line does not exist.</exception>
    public void RemoveProgramItem(ZoneId zoneId, ProgramItemId itemId)
    {
        if (!GetRunOrder(zoneId).Remove(itemId))
        {
            throw Guard.NotFound("Program item", itemId);
        }
    }

    /// <summary>Finds the zone an entry is scheduled in.</summary>
    /// <param name="entryId">The entry.</param>
    /// <returns>The zone, or <see langword="null"/> if the entry is not scheduled.</returns>
    public ZoneId? FindScheduledZone(EntryId entryId) =>
        _runOrders.Values.FirstOrDefault(runOrder => runOrder.Contains(entryId))?.ZoneId;

    /// <summary>Removes an entry from whichever run order holds it.</summary>
    private void Unschedule(EntryId entryId)
    {
        foreach (var runOrder in _runOrders.Values)
        {
            runOrder.RemoveEntry(entryId);
        }
    }
}
