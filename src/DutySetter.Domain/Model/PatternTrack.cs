namespace DutySetter.Domain.Model;

public record PatternStep(string? ShiftTypeId /* null = 휴무 */, int Days);

public record PatternTrack(string Id, string Name, IReadOnlyList<DayClass> DayClasses,
                    TrackForm Form,                       
                    IReadOnlyList<PatternStep> Steps,     
                    IReadOnlyList<string> PatternWorkerIds, 
                    IReadOnlyList<string> QueueWorkerIds, 
                    string? QueueShiftTypeId, int PeoplePerDay, 
                    LeaveTurnPolicy LeaveTurnPolicy)
{
    public bool SharesRotationWith(PatternTrack other) => Form==TrackForm.Queue&&other.Form==TrackForm.Queue&&
        QueueWorkerIds.SequenceEqual(other.QueueWorkerIds)&&DayClasses.Count==other.DayClasses.Count&&DayClasses.All(other.DayClasses.Contains);
}
