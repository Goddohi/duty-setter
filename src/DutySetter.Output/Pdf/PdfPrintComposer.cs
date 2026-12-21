using System.Globalization;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
using DutySetter.Output.Layout;
namespace DutySetter.Output.Pdf;

/// <summary>Print presentation over the frozen OutputModel; never modifies roster/settings data.</summary>
public static class PdfPrintComposer
{
    private sealed record NameUnit(string Text,bool Missing,IReadOnlyList<string>? SharedNames=null);
    private sealed record NameGroup(string Role,bool Leave,IReadOnlyList<NameUnit> Units);
    private sealed record NameLine(string Role,bool StartsGroup,bool Leave,string Assigned,string Missing,int SharedSeat=0)
    {
        public string Text=>Assigned+Missing;
    }
    private sealed record AppendixBlock(string? Heading,IReadOnlyList<string> Items);
    private sealed record AppendixSection(string Title,IReadOnlyList<AppendixBlock> Blocks);

    private static List<NameLine[]> SplitCalendarLines(List<NameLine> lines,int capacity)
    {
        var sheets=new List<NameLine[]>();
        for(int first=0;first<lines.Count;)
        {
            int end=Math.Min(first+capacity,lines.Count);
            if(end<lines.Count&&lines[end].SharedSeat is >0)
            {
                int seatStart=end;
                while(seatStart>first&&lines[seatStart-1].SharedSeat==lines[end].SharedSeat)seatStart--;
                // Move a readable pair together to the next sheet when the current one has other rows.
                if(seatStart>first)end=seatStart;
            }
            sheets.Add(lines.GetRange(first,end-first).ToArray());
            first=end;
        }
        return sheets;
    }
    public static IReadOnlyDictionary<string,string> Abbreviations(IReadOnlyList<OutputPerson> people,PdfNameMode mode)
    {
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var group in people.Where(p=>p.Id!="__unfilled__").GroupBy(p=>Elements(p.Name).FirstOrDefault()??"?"))
        {
            var members=group.ToArray();var used=new HashSet<string>(StringComparer.Ordinal);
            foreach(var person in members)
            {
                var chars=Elements(person.Name);string label=mode==PdfNameMode.Full?person.Name:members.Length==1?group.Key:string.Concat(chars.Take(2));
                if(mode==PdfNameMode.Surname&&members.Length>1&&(used.Contains(label)||members.Count(p=>string.Concat(Elements(p.Name).Take(2))==label)>1))
                {
                    label=group.Key+(chars.LastOrDefault()??"?");
                    if(used.Contains(label)||chars.Length<2)
                    {
                        const string fallback="가나다라마바사아자차카타파하ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
                        label=group.Key+fallback.Concat(Enumerable.Range(0xAC00,11172).Select(i=>(char)i))
                            .First(c=>!used.Contains(group.Key+c));
                    }
                }
                result[person.Id]=label;used.Add(label);
            }
        }
        result["__unfilled__"]="미배정";return result;
    }
    private static string[] Elements(string text){var starts=StringInfo.ParseCombiningCharacters(text);return starts.Select((start,i)=>text[start..(i+1<starts.Length?starts[i+1]:text.Length)]).ToArray();}
    private static IReadOnlyDictionary<string,string> ShiftLabels(IReadOnlyList<OutputLegend> legend)
    {
        var labels=new Dictionary<string,string>(StringComparer.Ordinal);
        var reserved=new HashSet<string>(legend.Select(t=>t.Label),StringComparer.Ordinal){"휴","미배정"};
        foreach(var group in legend.GroupBy(t=>t.Label,StringComparer.Ordinal))
        {
            var roles=group.ToArray();
            if(roles.Length==1&&group.Key is not ("휴" or "미배정"))
            {
                labels.Add(roles[0].Id,group.Key);
                continue;
            }
            int suffix=0;
            foreach(var role in roles)
            {
                string label;
                do{label=group.Key+(++suffix).ToString(CultureInfo.InvariantCulture);}while(!reserved.Add(label));
                labels.Add(role.Id,label);
            }
        }
        return labels;
    }
    public static PdfPrintLayout Compose(OutputModel model,PdfPrintSettings settings)
    {
        if(model.Days.Count==0)throw new ArgumentException("출력할 날짜가 없습니다.");
        var namedPeople=model.People;
        if(settings.Form!=PdfForm.Person)
        {
            var known=namedPeople.Select(person=>person.Id).ToHashSet(StringComparer.Ordinal);
            var calendarOnly=model.Days.SelectMany(day=>day.Entries)
                .Where(entry=>entry.WorkerId is not null&&known.Add(entry.WorkerId))
                .Select(entry=>new OutputPerson(entry.WorkerId!,entry.WorkerName));
            namedPeople=namedPeople.Concat(calendarOnly).ToArray();
        }
        var aliases=Abbreviations(namedPeople,settings.Names);using var fitter=new TextFitter();
        var (width,height)=PageLayouter.PaperSize(settings.Paper,settings.Orientation);
        bool wall=settings.Form==PdfForm.Wall;double left=wall?48:30,right=left,top=wall?25.5:27,usable=width-left-right;
        var pages=new List<OutputPageData>();
        var texts=new List<TextPrim>();var rects=new List<RectPrim>();
        var first=model.Days[0].Date;
        var roles=model.Legend.GroupBy(t=>DisplayNames.Strip(t.Name),StringComparer.Ordinal).Select(g=>g.First()).ToArray();
        var labels=ShiftLabels(model.Legend);
        bool hideWallTag=wall&&labels.Count==1&&labels.Values.Single()==model.Legend[0].Label;
        string Role(OutputEntry e)=>e.ShiftTypeId is { } id?labels.GetValueOrDefault(id,e.Label):e.Label;
        string CellLabel(OutputEntry entry)=>entry.State==CellState.LeaveBlank?"휴":Role(entry);
        string Name(OutputEntry entry)
        {
            if(entry.WorkerId is null)return "미배정";
            string name=entry.MemberIds.Count>0?string.Join("·",entry.MemberIds.Select(id=>aliases.GetValueOrDefault(id)??"이름 확인")):aliases.GetValueOrDefault(entry.WorkerId)??entry.WorkerName;
            return entry.State==CellState.LeaveBlank?name+" (휴가)":entry.IsFixedWeekday?name+" (고정)":name;
        }
        bool CountsFor(OutputPerson person,OutputEntry entry)=>person.Id=="__unfilled__"?entry.State==CellState.Unfilled:entry.State==CellState.Shift;
        void Text(string text,double x,double baseline,double size,string color="#1B1F27",bool bold=false,string? key=null){if(text.Length>0)texts.Add(new(text,x,baseline,size,color,bold,key));}
        void Rect(double x,double y,double w,double h,string fill,string stroke="#FFFFFF",double line=0,double radius=0)=>rects.Add(new(x,y,w,h,fill,stroke,line,radius));
        void Center(string text,double x,double y,double w,double size,string color="#1B1F27",bool bold=false,string? key=null)=>Text(text,x+Math.Max(0,(w-fitter.Width(text,size,bold))/2),y,size,color,bold,key);
        string DayColor(OutputDay day)=>day.HolidayName.Length>0&&!day.StatutoryNameOnly||day.Date.DayOfWeek==DayOfWeek.Sunday?"#C0392B":day.Date.DayOfWeek==DayOfWeek.Saturday?"#2447B8":"#4A5160";
        string TagColor(string label)=>label.StartsWith('저')?"#E7E0FF":label.StartsWith('야')?"#DCE8FB":"#FFE9C7";
        string TagInk(string label)=>label.StartsWith('저')?"#4B2FA8":label.StartsWith('야')?"#1F4AA8":"#7A4A00";
        var legendItems=model.Legend.Select(role=>
        {
            string name=labels[role.Id]==role.Label?DisplayNames.Strip(role.Name):role.Name;
            string caption=name+(role.Start is { } start&&role.End is { } end?$" {start:HH:mm}–{end:HH:mm}":"");
            string tag=labels[role.Id];
            double tagWidth=Math.Max(11,fitter.Width(tag,7,true)+4);
            return (Tag:tag,Caption:caption,TagWidth:tagWidth,Width:tagWidth+4+fitter.Width(caption,8)+14);
        }).ToArray();
        var legendRows=new List<List<int>>();
        double rowWidth=0;
        for(int i=0;i<legendItems.Length;i++)
        {
            var item=legendItems[i];
            if(legendRows.Count==0||rowWidth+item.Width>usable){legendRows.Add([]);rowWidth=0;}
            legendRows[^1].Add(i);
            rowWidth+=item.Width;
        }
        bool appendixLegend=!wall&&(legendRows.Count>2||legendItems.Any(item=>item.Width>usable));
        string status=model.Confirmed?"확정":"초안 · 미확정";
        double statusWidth=fitter.Width(status,8.5,true)+12;
        string wallCaption=model.Title==$"{first.Year}년 {first.Month}월 근무표"?$"{first.Year}년 {(roles.Length==1?"당직 ":"")}근무표":model.Title;
        var subtitles=wall?fitter.Wrap(wallCaption+" · "+status,usable,9):[];
        var titles=wall?[]:fitter.Wrap(model.Title+(settings.Form==PdfForm.Person?" · 사람별":""),usable-statusWidth-14,19.5,true);
        double headlineExtra=wall?(subtitles.Length-1)*11:(titles.Length-1)*24;
        double tableStart=top+(wall?56:58)+headlineExtra+(wall||appendixLegend?0:Math.Max(0,legendRows.Count-1)*15);
        var footer=new List<string>();
        if(settings.Form==PdfForm.Person)footer.AddRange(model.Days.Where(day=>day.StatutoryNameOnly).Select(day=>$"{day.Date:M/d} {day.HolidayName}"));
        var shortageDetails=new List<string>();
        var appendix=new List<AppendixSection>();
        void AppendNotes(string title,IReadOnlyList<string> notes)=>appendix.Add(new(title,[new(null,notes)]));
        if(appendixLegend)AppendNotes("교대 범례",legendItems.Select(item=>$"{item.Tag} · {item.Caption}").ToArray());
        const double holidaySize=6.75;
        var longHolidays=settings.Form==PdfForm.Person?[]:model.Days
            .Where(day=>fitter.Width(day.HolidayName,holidaySize)>(usable/7-23)*.99).ToArray();
        var longHolidayDates=longHolidays.Select(day=>day.Date).ToHashSet();
        if(settings.Names==PdfNameMode.Surname)footer.Add("이름 약어: "+string.Join(" · ",namedPeople.Where(p=>p.Id!="__unfilled__").Select(p=>aliases[p.Id]+" = "+p.Name)));
        if(wall&&model.Legend.Any(t=>labels[t.Id]!=t.Label))
            footer.Add("교대 기호: "+string.Join(" · ",legendItems.Select(item=>$"{item.Tag} {item.Caption}")));
        if(settings.Form==PdfForm.Calendar)footer.Add("근무 횟수: "+string.Join(" · ",model.People.Where(p=>p.Id!="__unfilled__").Select(p=>p.CountName+" "+model.Days.Sum(d=>model.ForPerson(d,p.Id).Count(e=>CountsFor(p,e)))+"회")));
        if(settings.Form==PdfForm.Person)
        {
            var pairs=model.Days.SelectMany(d=>d.Entries).Where(e=>e.MemberIds.Count>1).Select(e=>string.Join("·",e.MemberIds.Select(id=>model.People.First(p=>p.Id==id).Name))).Distinct(StringComparer.Ordinal).ToArray();
            if(pairs.Length>0)footer.Add("같이 근무: "+string.Join(", ",pairs)+" — 둘이 한 자리");
            var missing=model.Days.SelectMany(d=>d.Entries.Where(e=>e.State==CellState.Unfilled)).GroupBy(e=>(e.Date,e.ShiftTypeId));
            foreach(var entry in missing)shortageDetails.Add($"미배정: {DisplayNames.Date(entry.Key.Date)} {CellLabel(entry.First())} {entry.Count()}자리");
        }
        var footerLines=footer.SelectMany(line=>fitter.Wrap(line,usable,7.5)).ToArray();
        var shortageLines=shortageDetails.SelectMany(line=>fitter.Wrap(line,usable,7.5)).ToArray();
        if(footerLines.Length>6){AppendNotes("근무표 안내",footer);footerLines=[];}
        if(shortageLines.Length>4){AppendNotes("미배정 내역",shortageDetails);shortageLines=[];}
        var holidayNotes=longHolidays.Select(day=>$"{DisplayNames.Date(day.Date)} 휴일: {day.HolidayName}").ToArray();
        var holidayLines=holidayNotes.SelectMany(note=>fitter.Wrap(note,usable,7.5)).ToArray();
        if(footerLines.Length+holidayLines.Length>6)
        {
            AppendNotes("휴일 이름",holidayNotes);
            holidayLines=["*로 표시한 휴일의 전체 이름은 뒤쪽에 있습니다."];
        }
        footerLines=[..footerLines,..holidayLines];
        double footerHeight=(footerLines.Length+shortageLines.Length)*10+19,footerTop=height-20-footerHeight;
        double Header()
        {
            if(wall)
            {
                Center(first.Month+"월",left,top+25.5,usable,25.5,bold:true);
                for(int i=0;i<subtitles.Length;i++)Center(subtitles[i],left,top+40+i*11,usable,9,"#8A919E");
                return tableStart;
            }
            for(int i=0;i<titles.Length;i++)Text(titles[i],left,top+20+i*24,19.5,bold:true);
            Rect(width-right-statusWidth,top+7,statusWidth,17,"#FFFFFF",model.Confirmed?"#2447B8":"#8A4A00",.9,3);Center(status,width-right-statusWidth,top+19,statusWidth,8.5,model.Confirmed?"#2447B8":"#8A4A00",true);
            Rect(left,top+29+headlineExtra,usable,1.5,"#1B1F27");
            if(appendixLegend)Text("교대 기호와 시간은 뒤쪽의 교대 범례를 확인해 주세요.",left,top+46.7+headlineExtra,8,"#4A5160");
            for(int row=0;!appendixLegend&&row<legendRows.Count;row++)
            {
                double x=left,y=top+38+headlineExtra+row*15;
                foreach(int index in legendRows[row])
                {
                    var item=legendItems[index];
                    Rect(x,y,item.TagWidth,11,TagColor(item.Tag),radius:2);
                    Center(item.Tag,x,y+8.7,item.TagWidth,7,TagInk(item.Tag),true);
                    Text(item.Caption,x+item.TagWidth+4,y+8.7,8,"#4A5160");
                    x+=item.Width;
                }
            }
            return tableStart;
        }
        void Finish(){pages.Add(new(width,height,texts.ToArray(),rects.ToArray()));texts.Clear();rects.Clear();}
        List<NameLine> Lines(IReadOnlyList<NameGroup> groups,double size,double available)
        {
            var result=new List<NameLine>();
            int sharedSeat=0;
            foreach(var group in groups)
            {
                string assigned="",missing="";
                bool firstLine=true;
                foreach(var unit in group.Units)
                {
                    bool hasText=assigned.Length+missing.Length>0;
                    if(hasText&&(unit.SharedNames is not null||fitter.Width(assigned+missing+" "+unit.Text,size,wall)>available))
                    {
                        result.Add(new(group.Role,firstLine,group.Leave,assigned,missing));
                        firstLine=false;
                        assigned=missing="";
                        hasText=false;
                    }
                    if(unit.SharedNames is { } names)
                    {
                        sharedSeat++;
                        foreach(var name in names)
                        foreach(var segment in fitter.Wrap(name,available,size,wall))
                        {
                            result.Add(new(group.Role,firstLine,group.Leave,segment,"",sharedSeat));
                            firstLine=false;
                        }
                        continue;
                    }
                    if(fitter.Width(unit.Text,size,wall)>available)
                    {
                        foreach(var part in fitter.Wrap(unit.Text,available,size,wall))
                        {
                            result.Add(new(group.Role,firstLine,group.Leave,unit.Missing?"":part,unit.Missing?part:""));
                            firstLine=false;
                        }
                        continue;
                    }
                    // A comma belongs to the preceding seat, even when the next seat starts a new line.
                    string chunk=hasText?" "+unit.Text:unit.Text;
                    if(unit.Missing)missing+=chunk;
                    else assigned+=chunk;
                }
                if(assigned.Length+missing.Length>0)result.Add(new(group.Role,firstLine,group.Leave,assigned,missing));
            }
            return result;
        }
        if(settings.Form is PdfForm.Wall or PdfForm.Calendar)
        {
            double column=usable/7;int offset=((int)first.DayOfWeek-(int)model.WeekStart+7)%7,weeks=(offset+model.Days.Count+6)/7;
            double start=tableStart,weekdayHeight=wall?28:22,weekGap=wall?6:0;
            double weekHeight=(footerTop-start-weekdayHeight)/weeks,dateHeight=wall?14:17,bodyHeight=weekHeight-weekGap-dateHeight;
            var legend=model.Legend.ToArray();
            var groups=model.Days.Select(day=>day.Entries.GroupBy(e=>(e.ShiftTypeId,Leave:e.State==CellState.LeaveBlank))
                .OrderBy(g=>Array.FindIndex(legend,item=>item.Id==g.Key.ShiftTypeId)).ThenBy(g=>g.Key.Leave)
                .Select(g=>
                {
                    var units=g.OrderBy(e=>e.WorkerId is null).ToArray();
                    var label=hideWallTag?"":CellLabel(units[0]);
                    return new NameGroup(label,g.Key.Leave,units.Select((unit,index)=>
                    {
                        var separator=index+1<units.Length?",":"";
                        var names=unit.MemberIds.Count>1?unit.MemberIds.Select((id,part)=>
                            (aliases.GetValueOrDefault(id)??"이름 확인")+
                            (part+1==unit.MemberIds.Count?(unit.IsFixedWeekday?" (고정)":"")+separator:"")).ToArray():null;
                        return new NameUnit(Name(unit)+separator,unit.WorkerId is null,names);
                    }).ToArray());
                }).ToArray()).ToArray();
            double pad=wall?6:5,maxTagSize=wall?7.5:7;
            var tagWidth=groups.SelectMany(day=>day).Select(group=>fitter.Width(group.Role,maxTagSize,!wall)).DefaultIfEmpty(0).Max();
            double labelSpace=wall?(tagWidth==0?0:tagWidth+4):Math.Max(11,tagWidth+3)+6;
            double available=column-pad*2-labelSpace;
            double memo=wall?8:3;
            double size=hideWallTag?16.5:wall?10.5:9;
            double widestUnit=groups.SelectMany(day=>day).SelectMany(group=>group.Units)
                .SelectMany(unit=>unit.SharedNames??[unit.Text]).Select(name=>fitter.Width(name,size,wall)).DefaultIfEmpty(0).Max();
            double widthPerPoint=widestUnit/size;
            // Fit each person's name on its own line before wrapping at the readable minimum.
            const double minimumSize=7;
            double TagSize(double fontSize)=>Math.Min(maxTagSize,fontSize*.85);
            double Pitch(double fontSize)=>Math.Max(fontSize*1.25,tagWidth>0?TagSize(fontSize)+1:0);
            int Capacity(double fontSize)=>Math.Max(1,(int)Math.Floor((bodyHeight-memo-3)/Pitch(fontSize)));
            var linesByDay=groups.Select(day=>Lines(day,size,available)).ToArray();
            int maximum=linesByDay.Max(lines=>lines.Count);
            while(size>minimumSize&&(widthPerPoint*size>available||maximum>Capacity(size)))
            {
                size=Math.Max(minimumSize,size-.5);
                linesByDay=groups.Select(day=>Lines(day,size,available)).ToArray();
                maximum=linesByDay.Max(lines=>lines.Count);
            }
            int linesPerPage=Capacity(size);
            var sheetsByDay=linesByDay.Select(lines=>SplitCalendarLines(lines,linesPerPage)).ToArray();
            int pageCount=Math.Max(1,sheetsByDay.Max(sheets=>sheets.Count));
            double pitch=Pitch(size),tagSize=TagSize(size);
            for(int sheet=0;sheet<pageCount;sheet++)
            {
                double head=Header();if(wall){Rect(left,head,usable,1.5,"#1B1F27");Rect(left,head+weekdayHeight-1,usable,.75,"#1B1F27");}
                else Rect(left,head,usable,weekdayHeight,"#F4F5F7","#B7BECA",.5);
                for(int c=0;c<7;c++){int dow=((int)model.WeekStart+c)%7;Center("일월화수목금토"[dow].ToString(),left+c*column,head+weekdayHeight*.68,column,wall?11:9,dow==0?"#C0392B":dow==6?"#2447B8":"#1B1F27",true);}
                if(wall)for(int band=0;band<weeks;band++)Rect(left,head+weekdayHeight+band*weekHeight+weekGap,usable,dateHeight,"#D9DCE1");
                for(int slot=0;slot<weeks*7;slot++)
                {
                    int index=slot-offset;double x=left+(slot%7)*column,y=head+weekdayHeight+(slot/7)*weekHeight+weekGap;
                    if(!wall)Rect(x,y,column,weekHeight,"#FAFBFC","#D5D9E0",.4);
                    if(index<0||index>=model.Days.Count)continue;var day=model.Days[index];string key="d:"+day.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
                    if(!wall)Rect(x,y,column,weekHeight,day.HolidayName.Length>0&&!day.StatutoryNameOnly||day.Date.DayOfWeek==DayOfWeek.Sunday?"#FFF6F5":day.Date.DayOfWeek==DayOfWeek.Saturday?"#F5F8FF":"#FFFFFF","#D5D9E0",.4);
                    Text(day.Date.Day.ToString(CultureInfo.InvariantCulture),x+pad,y+(wall?10:12),wall?8.25:9.75,DayColor(day),true,key);
                    if(day.HolidayName.Length>0)
                    {
                        string holiday=longHolidayDates.Contains(day.Date)?"휴일*":day.HolidayName;
                        Text(holiday,x+column-pad-fitter.Width(holiday,holidaySize),y+10,holidaySize,"#C0392B",key:key);
                    }
                    var lines=sheet<sheetsByDay[index].Count?sheetsByDay[index][sheet]:[];
                    double baseline=y+dateHeight+Math.Max(size,tagWidth>0?tagSize:0)+4;
                    double blockX=x+pad;
                    if(wall&&lines.Length>0)
                    {
                        double longest=lines.Max(line=>fitter.Width(line.Text,size,true));
                        blockX=x+(column-labelSpace-longest)/2;
                    }
                    double nameX=blockX+labelSpace;
                    for(int lineIndex=0;lineIndex<lines.Length;lineIndex++)
                    {
                        var line=lines[lineIndex];
                        if(line.SharedSeat!=0)
                        {
                            bool starts=lineIndex==0||lines[lineIndex-1].SharedSeat!=line.SharedSeat;
                            bool ends=lineIndex+1==lines.Length||lines[lineIndex+1].SharedSeat!=line.SharedSeat;
                            double lineTop=baseline-(starts?size*.8:pitch*.75);
                            double lineBottom=baseline+(ends?size*.15:pitch*.25);
                            Rect(nameX-2.2,lineTop,.6,lineBottom-lineTop,"#8A919E");
                        }
                        if(line.Role.Length>0&&(line.StartsGroup||lineIndex==0))
                        {
                            if(wall)Text(line.Role,blockX,baseline,tagSize,"#8A919E",key:key);
                            else
                            {
                                double boxWidth=labelSpace-6;
                                double boxHeight=Math.Min(11,pitch);
                                Rect(blockX,baseline-boxHeight*.75,boxWidth,boxHeight,TagColor(line.Role),radius:2);
                                Center(line.Role,blockX,baseline,boxWidth,tagSize,TagInk(line.Role),true,key);
                            }
                        }
                        Text(line.Assigned,nameX,baseline,size,line.Leave?"#4A5160":"#1B1F27",wall,key);
                        double missingX=nameX+(line.Assigned.Length>0?fitter.Width(line.Assigned,size,wall):0);
                        Text(line.Missing,missingX,baseline,size,"#B4231A",wall,key);
                        baseline+=pitch;
                    }
                }
                Finish();
            }
        }
        else
        {
            double nameWidth=Math.Min(76,Math.Max(54,usable*.085)),countWidth=20;
            bool inlineTotals=model.Legend.Count<=6&&
                (usable-nameWidth-countWidth*(model.Legend.Count+1))/model.Days.Count>=9&&
                model.Legend.All(t=>fitter.Width(labels[t.Id],7.5,true)<=countWidth-2);
            var totalTypes=inlineTotals?model.Legend:[];
            double dayWidth=(usable-nameWidth-countWidth*(totalTypes.Count+1))/model.Days.Count;
            int Count(OutputPerson person,string? type=null)=>model.Days.Sum(d=>model.ForPerson(d,person.Id)
                .Count(e=>CountsFor(person,e)&&(type is null||e.ShiftTypeId==type)));
            if(!inlineTotals)
            {
                appendix.Add(new("유형별 근무 횟수",model.People.Select(person=>new AppendixBlock(
                    $"담당자: {aliases[person.Id]} · 총 {Count(person)}회",
                    model.Legend.Select(t=>$"{t.Name} {Count(person,t.Id)}회").ToArray())).ToArray()));
            }
            double longestLabel=model.Days.SelectMany(d=>d.Entries).Select(e=>fitter.Width(CellLabel(e),7,true)).DefaultIfEmpty(0).Max();
            double daySize=longestLabel>dayWidth-2?7*(dayWidth-2)*.98/longestLabel:7;
            double headerHeight=29,availableHeight=footerTop-tableStart-headerHeight;
            const double noteFont=6.5,notePitch=8;
            var personRows=model.People.Select(person=>
            {
                string name=aliases[person.Id];
                var employment=person.EmploymentNote.Length==0?[]:fitter.Wrap(person.EmploymentNote,nameWidth-10,noteFont);
                bool unfilled=person.Id=="__unfilled__";
                var days=model.Days.Select(day=>
                {
                    var entries=model.ForPerson(day,person.Id);
                    var parts=unfilled?entries.GroupBy(e=>e.ShiftTypeId).Select(g=>CellLabel(g.First())+(g.Count()>1?$"×{g.Count()}":"")):entries.Select(entry=>CellLabel(entry)+(entry.IsFixedWeekday?"·고정":""));
                    var lines=fitter.Wrap(string.Join("/",parts),dayWidth-2,daySize,true);
                    if(unfilled&&lines.Length*daySize*1.25+4>availableHeight)
                        lines=fitter.Wrap($"{entries.Count}자리*",dayWidth-2,daySize,true);
                    return (Entries:entries,Lines:lines);
                }).ToArray();
                double dayHeight=days.Max(day=>day.Lines.Length)*daySize*1.25+4;
                double nameHeight=fitter.Wrap(name,nameWidth-10,7,true).Length*8.4+4;
                if(employment.Length>0)nameHeight+=employment.Length*notePitch+2;
                return (Person:person,Name:name,Employment:employment,Days:days,Height:Math.Max(22.5,Math.Max(dayHeight,nameHeight)));
            }).ToArray();
            for(int begin=0;begin<personRows.Length;)
            {
                int end=begin;
                double used=0;
                while(end<personRows.Length&&used+personRows[end].Height<=availableHeight)used+=personRows[end++].Height;
                if(end==begin)throw new InvalidOperationException("한 사람의 근무 내역이 인쇄 쪽에 들어가지 않습니다.");
                var rows=personRows[begin..end];
                double nameSize=9;
                while(nameSize>7&&rows.Any(row=>fitter.Width(row.Name,nameSize,true)>nameWidth-10))nameSize-=.5;
                double y=Header();Rect(left,y,nameWidth,headerHeight,"#F4F5F7","#B7BECA",.5);Text("이름",left+6,y+18,8.5,bold:true);
                for(int i=0;i<model.Days.Count;i++){var day=model.Days[i];double x=left+nameWidth+i*dayWidth;Rect(x,y,dayWidth,headerHeight,DayColor(day)=="#C0392B"?"#FDECEA":day.Date.DayOfWeek==DayOfWeek.Saturday?"#EAF0FC":"#F4F5F7","#E3E6EB",.4);Center(day.Date.Day.ToString(CultureInfo.InvariantCulture),x,y+12,dayWidth,8,DayColor(day),true);Center("일월화수목금토"[(int)day.Date.DayOfWeek].ToString(),x,y+24,dayWidth,6.75,DayColor(day));}
                double countX=left+nameWidth+dayWidth*model.Days.Count;for(int i=0;i<=totalTypes.Count;i++){Rect(countX+i*countWidth,y,countWidth,headerHeight,"#F4F5F7","#E3E6EB",.4);Center(i==totalTypes.Count?"계":labels[totalTypes[i].Id],countX+i*countWidth,y+18,countWidth,7.5,bold:true);}
                y+=headerHeight;
                foreach(var (person,label,employment,personDays,rowHeight) in rows)
                {
                    var nameLines=fitter.Wrap(label,nameWidth-10,nameSize,true);
                    Rect(left,y,nameWidth,rowHeight,"#FFFFFF","#E3E6EB",.4);for(int line=0;line<nameLines.Length;line++)Text(nameLines[line],left+5,y+nameSize+4+line*nameSize*1.2,nameSize,bold:true);
                    double noteStart=y+nameSize+4+(nameLines.Length-1)*nameSize*1.2+notePitch;
                    for(int line=0;line<employment.Length;line++)Text(employment[line],left+5,noteStart+line*notePitch,noteFont,"#4A5160");
                    for(int i=0;i<model.Days.Count;i++)
                    {
                        var day=model.Days[i];double x=left+nameWidth+i*dayWidth;string key="p:"+person.Id+":"+day.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);var (entries,lines)=personDays[i];
                        Rect(x,y,dayWidth,rowHeight,entries.Count==0?(day.HolidayName.Length>0&&!day.StatutoryNameOnly||day.Date.DayOfWeek==DayOfWeek.Sunday?"#FFF6F5":day.Date.DayOfWeek==DayOfWeek.Saturday?"#F5F8FF":"#FFFFFF"):entries[0].State==CellState.LeaveBlank?OutputModel.NeutralColor:TagColor(entries[0].Label),"#E3E6EB",.4);
                        for(int line=0;line<lines.Length;line++)Center(lines[line],x,y+daySize+4+line*daySize*1.25,dayWidth,daySize,person.Id=="__unfilled__"?"#B4231A":"#1B1F27",true,key);
                    }
                    for(int i=0;i<=totalTypes.Count;i++){bool total=i==totalTypes.Count;int count=Count(person,total?null:totalTypes[i].Id);Rect(countX+i*countWidth,y,countWidth,rowHeight,total?"#F8F9FB":"#FFFFFF","#E3E6EB",.4);Center(count.ToString(CultureInfo.InvariantCulture),countX+i*countWidth,y+rowHeight*.65,countWidth,8,bold:total);}
                    y+=rowHeight;
                }
                Finish();
                begin=end;
            }
            if(personRows.Length==0)
            {
                double y=Header();
                Text("이 달에 표시할 근무자가 없습니다.",left,y+18,10);
                Finish();
            }
        }
        int mainPages=pages.Count;
        foreach(var section in appendix)
        {
            const double lineHeight=13;
            string title=model.Title+" · "+section.Title;
            var heading=fitter.Wrap(title,usable-55,14,true);
            double ruleY=top+38+(heading.Length-1)*18,contentTop=ruleY+11;
            int capacity=Math.Max(1,(int)((height-48-contentTop)/lineHeight));
            int used=0,sheet=0;
            void BeginPage()
            {
                if(used>0){Finish();used=0;}
                for(int i=0;i<heading.Length;i++)Text(heading[i],left,top+18+i*18,14,bold:true);
                if(sheet++>0)Text("계속",width-right-25,top+18+heading.Length*18,8.5,"#4A5160");
                Text(model.Confirmed?"확정":"초안 · 미확정",left,ruleY-4,8.5,"#4A5160");
                Rect(left,ruleY,usable,.75,"#1B1F27");
            }
            foreach(var block in section.Blocks)
            {
                var label=block.Heading is null?[]:fitter.Wrap(block.Heading,usable,9,true);
                bool needsLabel=true;
                var items=block.Heading is null?block.Items:PackAppendixItems(block.Items,fitter,usable);
                foreach(var item in items)
                {
                    var lines=fitter.Wrap(item,usable,9);
                    if(sheet==0||used+lines.Length+(needsLabel?label.Length:0)>capacity){BeginPage();needsLabel=true;}
                    if(needsLabel)
                    {
                        foreach(string line in label)Text(line,left,contentTop+used++*lineHeight,9,bold:true);
                        needsLabel=false;
                    }
                    foreach(string line in lines)Text(line,left,contentTop+used++*lineHeight,9);
                }
            }
            if(used>0)Finish();
        }
        for(int index=0;index<pages.Count;index++)
        {
            var page=pages[index];var extra=page.Texts.ToList();var boxes=page.Rects.ToList();
            double lineY=index<mainPages?footerTop:height-35;
            boxes.Add(new(left,lineY+3,usable,.5,"#B7BECA","#B7BECA",0));
            if(index<mainPages)
            {
                var lines=index==mainPages-1?footerLines.Concat(shortageLines):footerLines;
                foreach(var (line,i) in lines.Select((line,i)=>(line,i)))extra.Add(new(line,left,footerTop+14+i*10,7.5,"#8A919E"));
            }
            string date=settings.PrintedOn.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+$" 출력 · {index+1} / {pages.Count}";extra.Add(new(date,width-right-fitter.Width(date,7.5),height-20,7.5,"#8A919E"));
            pages[index]=page with {Texts=extra,Rects=boxes};
        }
        return new(new(pages));
    }
    private static IEnumerable<string> PackAppendixItems(IReadOnlyList<string> items,TextFitter fitter,double width)
    {
        string line="";
        foreach(var item in items)
        {
            string joined=line.Length==0?item:line+" · "+item;
            if(line.Length>0&&fitter.Width(joined,9)>width*.99){yield return line;line=item;}
            else line=joined;
        }
        if(line.Length>0)yield return line;
    }
}
