namespace DutySetter.Domain.Rules;

/// <summary>Shared seats retain one cell per person; only staffing/display groups them.</summary>
public static class SharedSeats
{
    public static IReadOnlyList<IReadOnlyList<string>> Units(Settings s,DateOnly date,IReadOnlyList<string> ids)
    {
        var used=new HashSet<string>(StringComparer.Ordinal);var result=new List<IReadOnlyList<string>>();
        foreach(var id in ids){if(!used.Add(id))continue;var other=Partner(s,date,id);if(other is null)result.Add([id]);else{used.Add(other);result.Add([id,other]);}}
        return result;
    }
    public static string? NextAfter(Settings s,DateOnly date,IReadOnlyList<string> ids,string last)
    {
        var units=Units(s,date,ids);if(units.Count==0)return null;int at=units.ToList().FindIndex(unit=>unit.Contains(last));return units[at<0?0:(at+1)%units.Count][0];
    }
    public static bool Enabled(Settings s)=>s.Rules.Any(r=>r.Enabled&&r.Params is WorkRelationParams {SharedSlot:true,Relation:RelationKind.Together});
    public static IEnumerable<WorkRelationParams> Active(Settings s,DateOnly date)=>s.Rules.Where(r=>r.Enabled).Select(r=>r.Params).OfType<WorkRelationParams>().Where(p=>p.SharedSlot&&p.Relation==RelationKind.Together&&(p.From is null||p.From<=date)&&(p.To is null||p.To>=date));
    public static string? Partner(Settings s,DateOnly date,string id)=>Active(s,date).Where(p=>p.WorkerA==id||p.WorkerB==id).Select(p=>p.WorkerA==id?p.WorkerB:p.WorkerA).FirstOrDefault();
    public static IReadOnlyList<IReadOnlyList<RosterCell>> Group(IEnumerable<RosterCell> source,Settings s)
    {
        if(!Enabled(s))return source.Select(c=>(IReadOnlyList<RosterCell>)new[]{c}).ToArray();
        var cells=source.ToList();var groups=new List<IReadOnlyList<RosterCell>>();
        while(cells.Count>0){var c=cells[0];cells.RemoveAt(0);var partner=c.State==CellState.Shift&&c.WorkerId is { } id?Partner(s,c.Date,id):null;var other=partner is null?null:cells.FirstOrDefault(x=>x.State==CellState.Shift&&x.WorkerId==partner&&x.Date==c.Date&&x.TrackId==c.TrackId&&x.ShiftTypeId==c.ShiftTypeId);
            if(other is null)groups.Add([c]);else{cells.Remove(other);groups.Add(new[]{c,other}.OrderBy(x=>s.Workers.FirstOrDefault(w=>w.Id==x.WorkerId)?.DisplayOrder??int.MaxValue).ThenBy(x=>x.WorkerId,StringComparer.Ordinal).ToArray());}}
        return groups;
    }
}
