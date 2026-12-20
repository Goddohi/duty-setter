using DutySetter.Output.Pdf;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;

namespace DutySetter.App.UiTests;

// Use the PDF's visible weekday headings, dates and names as the coordinate system.
// None of the positions, labels or expected assignments come from the production layout.
internal static class PdfGoldenOracle
{
    private sealed record Row(double Baseline,Letter[] Letters)
    {
        public string Text=>Read(Letters);
    }
    private sealed record DayBox(int Day,double Left,double Right,double Bottom,double Top,Row[] Lines);

    private static readonly int[][] Weeks=
    [
        [0,0,1,2,3,4,5],
        [6,7,8,9,10,11,12],
        [13,14,15,16,17,18,19],
        [20,21,22,23,24,25,26],
        [27,28,29,30,31,0,0]
    ];
    private const string WeekText="일월화수목금토";

    public static void Verify(PdfDocument pdf,PdfForm form,PdfMatrixTests.Case fixture,PdfNameMode names)
    {
        string[] printedNames=fixture.Names.Select(n=>names==PdfNameMode.Full?n:n[..1]).ToArray();
        string Label(int role)=>fixture.Names.Length==6?"당":"주저야"[role].ToString();
        if(form==PdfForm.Person)
        {
            var actual=ReadPeople(pdf.GetPages().Select(Rows),printedNames.Append("미배정").ToArray());
            var people=fixture.Seats.Any(s=>s.People.Length==0)?printedNames.Append("미배정").ToArray():printedNames;
            Assert.Equal(people.Length*31,actual.Count);
            for(int i=0;i<people.Length;i++)for(int day=1;day<=31;day++)
            {
                string person=people[i];
                var jobs=fixture.Seats.Where(s=>s.Day==day&&(person=="미배정"?s.People.Length==0:s.People.Contains(i)));
                Assert.True(actual.TryGetValue((person,day),out var found),$"Missing row for {person}, Dec {day}");
                Assert.Equal(string.Join("/",jobs.Select(s=>Label(s.Role))),found);
            }
            return;
        }
        var calendar=ReadCalendar(pdf.GetPages(),form==PdfForm.Wall&&fixture.Names.Length==6);
        for(int day=1;day<=31;day++)for(int role=0;role<(fixture.Names.Length==6?1:3);role++)
        {
            string tag=Label(role);
            var expected=fixture.Seats.Where(s=>s.Day==day&&s.Role==role).Select(s=>
                s.People.Length==0?"미배정":string.Join("·",s.People.Select(i=>printedNames[i])));
            Assert.Equal(expected.Order(StringComparer.Ordinal),calendar.GetValueOrDefault((day,tag),[]).Order(StringComparer.Ordinal));
            calendar.Remove((day,tag));
        }
        Assert.Empty(calendar);
    }

    private static Dictionary<(int Day,string Tag),List<string>> ReadCalendar(IEnumerable<Page> sheets,bool labelOptional)
    {
        var assignments=new Dictionary<(int,string),List<string>>();
        foreach(var page in sheets)
        {
            var marks=SharedSeatMarks(page);
            foreach(var box in CalendarBoxes(Rows(page)))
            {
                string? shift=labelOptional?"당":null;
                bool continuesSeat=false;
                foreach(var line in box.Lines)
                {
                    var text=line.Letters;
                    if(text.Length==0)continue;
                    Assert.NotEqual(0,box.Day);
                    var tag=text.SingleOrDefault(l=>l.Value.Length==1&&"당주저야".Contains(l.Value[0])&&!NameInk(l));
                    if(tag is not null){shift=tag.Value;continuesSeat=false;}
                    Assert.NotNull(shift);
                    CheckBounds(text,box.Left,box.Right,box.Bottom,box.Top);
                    var ink=text.Where(NameInk).ToArray();
                    if(ink.Length==0)continue;
                    string names=Read(ink);
                    if(!assignments.TryGetValue((box.Day,shift),out var items))assignments[(box.Day,shift)]=items=[];
                    var seats=names.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
                    bool shared=HasSharedSeatMark(marks,ink[0]);
                    if(shared)
                    {
                        var member=Assert.Single(seats);
                        if(continuesSeat)items[^1]+="·"+member;
                        else items.Add(member);
                    }
                    else items.AddRange(seats);
                    continuesSeat=shared&&!names.EndsWith(',');
                }
            }
        }
        return assignments;
    }

    // Read the visible narrow PDF fill next to the name. No product layout or assignment metadata is used.
    private static PdfRectangle[] SharedSeatMarks(Page page)=>page.Paths
        .Select(path=>path.GetBoundingRectangle())
        .OfType<PdfRectangle>()
        .Where(box=>box.Width is >0 and <1.25&&box.Height>3).ToArray();

    private static bool HasSharedSeatMark(IEnumerable<PdfRectangle> marks,Letter first)=>
        marks.Any(box=>first.StartBaseLine.X-box.Right is >0 and <4
            &&first.StartBaseLine.Y>=box.Bottom-.1&&first.StartBaseLine.Y<=box.Top+.1);

    internal static bool HasSharedSeatMark(Page page,Letter first)=>HasSharedSeatMark(SharedSeatMarks(page),first);

    internal static IEnumerable<Letter> CalendarLetters(Page page,int? day=null)
    {
        foreach(var box in CalendarBoxes(Rows(page)).Where(box=>box.Day>0&&(day is null||box.Day==day)))
        {
            var letters=box.Lines.SelectMany(row=>row.Letters).ToArray();
            CheckBounds(letters,box.Left,box.Right,box.Bottom,box.Top);
            foreach(var letter in letters)yield return letter;
        }
    }

    private static IEnumerable<DayBox> CalendarBoxes(Row[] rows)
    {
        var weekdays=Assert.Single(rows,row=>row.Text==WeekText);
        var centers=weekdays.Letters.Select(MidX).ToArray();
        double step=centers.Zip(centers.Skip(1),(a,b)=>b-a).Average();
        double Left(int column)=>centers[column]-step/2;
        int Column(Letter letter)=>Math.Clamp((int)Math.Floor((MidX(letter)-Left(0))/step),0,6);
        double foot=FooterY(rows);
        var data=rows.Where(r=>r.Baseline<weekdays.Baseline&&r.Baseline>foot).ToArray();
        int[] Dates(Row row)=>Enumerable.Range(0,7).Select(col=>int.TryParse(
            Read(row.Letters.Where(l=>Column(l)==col&&IsDateDigit(l))),out int day)?day:0).ToArray();
        var headings=data.Where(r=>r.Letters.Any(IsDateDigit)).Select(r=>(Row:r,Days:Dates(r))).ToArray();
        Assert.Equal(Weeks.Length,headings.Length);
        for(int week=0;week<Weeks.Length;week++)
        {
            var heading=headings[week];
            Assert.Equal(Weeks[week],heading.Days);
            double bottom=week+1<headings.Length?headings[week+1].Row.Baseline:foot;
            var lines=data.Where(r=>r.Baseline<heading.Row.Baseline&&r.Baseline>bottom).ToArray();
            for(int column=0;column<7;column++)
            {
                var cellLines=lines.Select(row=>new Row(row.Baseline,row.Letters.Where(l=>Column(l)==column).ToArray())).ToArray();
                yield return new(heading.Days[column],Left(column),Left(column)+step,bottom,heading.Row.Baseline,cellLines);
            }
        }
    }

    private static Dictionary<(string Name,int Day),string> ReadPeople(IEnumerable<Row[]> sheets,string[] known)
    {
        var cells=new Dictionary<(string,int),string>();
        foreach(var rows in sheets)
        {
            var (body,left,step)=PersonGrid(rows);
            var names=body.Select(row=>(row.Baseline,Name:Read(row.Letters.Where(l=>MidX(l)<left)).Trim()))
                .Where(row=>row.Name.Length>0).ToArray();
            Assert.NotEmpty(names);
            for(int index=0;index<names.Length;index++)
            {
                var (y,name)=names[index];
                Assert.Contains(name,known);
                double upper=index>0?(names[index-1].Baseline+y)/2:y+10;
                double lower=index+1<names.Length?(names[index+1].Baseline+y)/2:y-10;
                var rowLetters=body.Where(r=>r.Baseline<upper&&r.Baseline>lower).SelectMany(r=>r.Letters).ToArray();
                for(int day=1;day<=31;day++)
                {
                    double x=left+(day-1)*step;
                    var letters=rowLetters.Where(l=>MidX(l)>=x&&MidX(l)<x+step).ToArray();
                    CheckBounds(letters,x,x+step,lower,upper);
                    Assert.True(cells.TryAdd((name,day),Read(letters).Trim()),$"Duplicate person row for {name}");
                }
            }
        }
        return cells;
    }
    internal static IEnumerable<Letter> PersonNameLetters(Page page)
    {
        var (body,left,_)=PersonGrid(Rows(page));
        return body.SelectMany(row=>row.Letters.Where(l=>MidX(l)<left));
    }
    private static (Row[] Body,double Left,double Step) PersonGrid(Row[] rows)
    {
        var dates=Assert.Single(rows.Select(Numbers),numbers=>numbers.Count==31);
        Assert.Equal(Enumerable.Range(1,31).Select(day=>day.ToString()),dates.Select(Read));
        var centers=dates.Select(number=>(number[0].StartBaseLine.X+number[^1].EndBaseLine.X)/2).ToArray();
        double step=centers.Zip(centers.Skip(1),(a,b)=>b-a).Average(),left=centers[0]-step/2;
        var head=Assert.Single(rows,row=>Read(row.Letters.Where(l=>MidX(l)<left)).Trim()=="이름");
        double foot=FooterY(rows);
        return (rows.Where(row=>row.Baseline<head.Baseline&&row.Baseline>foot).ToArray(),left,step);
    }

    private static List<List<Letter>> Numbers(Row row)
    {
        var numbers=new List<List<Letter>>();
        foreach(var letter in row.Letters.Where(IsDigit))
        {
            if(numbers.Count==0||letter.StartBaseLine.X-numbers[^1][^1].EndBaseLine.X>2)numbers.Add([]);
            numbers[^1].Add(letter);
        }
        return numbers;
    }

    private static double FooterY(Row[] rows)=>rows.Where(r=>r.Text.Contains("출력",StringComparison.Ordinal)
        ||r.Text.StartsWith("이름 약어:",StringComparison.Ordinal)||r.Text.StartsWith("근무 횟수:",StringComparison.Ordinal)
        ||r.Text.StartsWith("교대 기호:",StringComparison.Ordinal)||r.Text.Contains(" 휴일: ",StringComparison.Ordinal)
        ||r.Text.StartsWith("같이 근무:",StringComparison.Ordinal)||r.Text.StartsWith("미배정:",StringComparison.Ordinal))
        .Select(r=>r.Baseline).DefaultIfEmpty(0).Max();

    private static bool IsDigit(Letter l)=>l.Value.Length==1&&char.IsAsciiDigit(l.Value[0]);
    private static bool IsDateDigit(Letter letter)
    {
        if(!IsDigit(letter))return false;
        var (r,g,b)=letter.Color.ToRGBValues();
        return Near(r,74)&&Near(g,81)&&Near(b,96)||Near(r,192)&&Near(g,57)&&Near(b,43)||Near(r,36)&&Near(g,71)&&Near(b,184);
    }
    private static Row[] Rows(Page page)=>page.Letters.GroupBy(l=>Math.Round(l.StartBaseLine.Y,2))
        .Select(row=>new Row(row.Key,row.OrderBy(l=>l.StartBaseLine.X).ToArray())).OrderByDescending(row=>row.Baseline).ToArray();
    private static double MidX(Letter l)=>(l.StartBaseLine.X+l.EndBaseLine.X)/2;
    private static string Read(IEnumerable<Letter> letters)=>string.Concat(letters.Select(l=>l.Value));
    internal static bool NameInk(Letter l)
    {
        var (r,g,b)=l.Color.ToRGBValues();
        return Near(r,27)&&Near(g,31)&&Near(b,39)||Near(r,180)&&Near(g,35)&&Near(b,26);
    }
    private static bool Near(double value,int channel)=>Math.Abs(value-channel/255d)<.001;
    private static void CheckBounds(Letter[] letters,double left,double right,double bottom,double top)
    {
        foreach(var l in letters)
        {
            var box=l.GlyphRectangle;
            Assert.True(box.Left>=left-.7&&box.Right<=right+.7&&box.Bottom>=bottom-.7&&box.Top<=top+.7,
                $"Glyph '{l.Value}' crossed its visible cell.");
        }
    }
}
