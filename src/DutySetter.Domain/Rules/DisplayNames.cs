namespace DutySetter.Domain.Rules;
public static class DisplayNames
{
    public static string Shift(ShiftType? type)
    {
        return Strip(type?.Name??"근무");
    }
    public static string Strip(string name)
    {
        string[] prefixes=["평일·토요일·휴일 ","평일·토요일 ","토요일·휴일 ","전체 ","평일 ","토요일 ","휴일 "];
        bool removed;do{removed=false;foreach(var prefix in prefixes)if(name.StartsWith(prefix,StringComparison.Ordinal)){name=name[prefix.Length..];removed=true;break;}}while(removed);return name;
    }
    public static string Date(DateOnly date)=>$"{date.Month}월 {date.Day}일({"일월화수목금토"[(int)date.DayOfWeek]})";

    public static string EmploymentNote(Worker worker,DateOnly first,DateOnly last)
    {
        var notes=new List<string>();
        if(worker.EmploymentStart is { } start&&start>=first&&start<=last)notes.Add($"{start.Month}/{start.Day}~ 입사");
        if(worker.EmploymentEnd is { } end&&end>=first&&end<=last)notes.Add($"~{end.Month}/{end.Day} 퇴사");
        return string.Join("\n",notes);
    }
}
