using DutySetter.Domain.Model;

namespace DutySetter.Domain.Rules;

public static class WorkerLabels
{
    public static IReadOnlyDictionary<string,string> For(IEnumerable<Worker> workers)
    {
        var labels=new Dictionary<string,string>();
        foreach(var group in workers.OrderBy(w=>w.Id,StringComparer.Ordinal).GroupBy(w=>w.Name,StringComparer.Ordinal))
        {
            var matches=group.ToArray();
            for(int i=0;i<matches.Length;i++)labels[matches[i].Id]=matches.Length==1?group.Key:$"{group.Key} ({i+1})";
        }
        return labels;
    }
}
