namespace DutySetter.Engine.Fairness;

internal static class PatternCompletion
{
    public static IReadOnlyList<RosterCell> Through(IEnumerable<RosterCell> source, EvaluationContext ctx, DateOnly through)
    {
        var cells = source.ToList();
        foreach (var track in ctx.Settings.Tracks.Where(t => t.Form == TrackForm.Pattern))
            foreach (var day in ctx.Days.Where(d => d.Date <= through && d.Tracks.Any(t => t.TrackId == track.Id)))
                foreach (var id in track.PatternWorkerIds)
                    if (EmploymentPeriod.Contains(ctx.Settings.Workers.First(w => w.Id == id), day.Date) && !cells.Any(c => c.Date == day.Date && c.TrackId == track.Id && c.WorkerId == id))
                        cells.Add(new(day.Date, id, null, track.Id, CellState.PatternOff, CellOrigin.Generated));
        return cells;
    }
    public static RosterMove CompleteMove(RosterView roster, RosterMove move, EvaluationContext ctx)
    {
        var tracks = ctx.Settings.Tracks.Where(t => t.Form == TrackForm.Pattern).Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        if (tracks.Count == 0) return move;
        var beforeKeys = move.Changes.Select(c => c.Before).OfType<RosterCell>().Where(c => c.State == CellState.Shift).Select(c => (c.Date, c.WorkerId, c.TrackId)).ToHashSet();
        var afterKeys = move.Changes.Select(c => c.After).OfType<RosterCell>().Where(c => c.State == CellState.Shift).Select(c => (c.Date, c.WorkerId, c.TrackId)).ToHashSet();
        if (beforeKeys.SetEquals(afterKeys)) return move;
        var changes = move.Changes.ToList(); var after = roster.Apply(move);
        foreach (var c in move.Changes.SelectMany(c => new[] { c.Before, c.After }).OfType<RosterCell>().Where(c => c.WorkerId is not null && c.TrackId is not null && tracks.Contains(c.TrackId)))
        {
            var off = roster.Cells.FirstOrDefault(x => x.State == CellState.PatternOff && x.Date == c.Date && x.WorkerId == c.WorkerId && x.TrackId == c.TrackId);
            var working = after.ForDate(c.Date).Any(x => x.WorkerId == c.WorkerId && x.TrackId == c.TrackId);
            if (working && off is not null && !changes.Any(x => x.Before == off)) changes.Add(new(off, null));
            if (!working && off is null && !changes.Any(x => x.After is { State: CellState.PatternOff } a && a.Date == c.Date && a.WorkerId == c.WorkerId && a.TrackId == c.TrackId))
                changes.Add(new(null, new(c.Date, c.WorkerId, null, c.TrackId, CellState.PatternOff, CellOrigin.Generated)));
        }
        return new(changes);
    }
    public static StartPositions EndPositions(IReadOnlyList<RosterCell> cells, EvaluationContext ctx,bool followQueues=false)
    {
        var positions = ctx.StartPositions ?? EngineContext.EmptyPositions();
        var map = new SortedDictionary<string, IReadOnlyDictionary<string, TrackPosition>>(StringComparer.Ordinal);
        foreach (var track in ctx.Settings.Tracks.Where(t => t.Form == TrackForm.Pattern))
            foreach (var id in track.PatternWorkerIds)
            {
                var recovered = Carry.PositionRecovery.Recover(cells, EngineContext.EmptyPositions(), track, id);
                if (recovered.State != "ready" || recovered.Position is null) continue;
                if (!map.TryGetValue(id, out var person)) map[id] = person = new SortedDictionary<string, TrackPosition>(StringComparer.Ordinal);
                ((SortedDictionary<string, TrackPosition>)person)[track.Id] = recovered.Position;
            }
        if(!followQueues)return positions with {Map=map};

        var next=new SortedDictionary<string,string>(positions.QueueNext.ToDictionary(pair=>pair.Key,pair=>pair.Value),StringComparer.Ordinal);
        foreach(var track in ctx.Settings.Tracks.Where(track=>track.Form==TrackForm.Queue&&track.QueueWorkerIds.Count>0))
        {
            var queue=track.QueueWorkerIds;
            int pointer=Math.Max(0,queue.ToList().IndexOf(next.GetValueOrDefault(track.Id)??""));
            foreach(var day in cells.Where(cell=>cell.TrackId==track.Id&&cell.State==CellState.Shift)
                        .GroupBy(cell=>cell.Date).OrderBy(group=>group.Key))
            {
                var assigned=day.Select(cell=>cell.WorkerId).ToHashSet();
                int last=Enumerable.Range(0,queue.Count).Select(offset=>(pointer+offset)%queue.Count)
                    .LastOrDefault(index=>assigned.Contains(queue[index]),-1);
                if(last>=0)pointer=(last+1)%queue.Count;
            }
            next[track.Id]=queue[pointer];
        }
        return positions with {Map=map,QueueNext=next};
    }
}
