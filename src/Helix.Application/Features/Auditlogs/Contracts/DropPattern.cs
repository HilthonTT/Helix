namespace Helix.Application.Features.Auditlogs.Contracts;

public sealed record DropSlot(DayOfWeek Day, int Hour, int Count);

public sealed record DropPattern(int WindowDays, IReadOnlyList<DropSlot> Slots, DropSlot? Peak)
{
    public int Total => Slots.Sum(slot => slot.Count);

    public int Count(DayOfWeek day, int hour) =>
        Slots.FirstOrDefault(slot => slot.Day == day && slot.Hour == hour)?.Count ?? 0;
}
