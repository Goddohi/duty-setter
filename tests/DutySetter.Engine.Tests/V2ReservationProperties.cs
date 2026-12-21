using FsCheck.Xunit;

namespace DutySetter.Engine.Tests;

public class V2ReservationProperties
{
    [Property(MaxTest=4)]
    public void FixedReservationsAndTurnCarryAgreeAfterReviewAndRegeneration(int seed)
    {
        foreach(var mask in Enumerable.Range(0,128))
        {
            bool fixedA=(mask&1)!=0,leaveA=(mask&2)!=0,openingDebt=(mask&4)!=0,rest=(mask&8)!=0;
            bool lockDay=(mask&16)!=0,lockRotation=(mask&32)!=0,shared=(mask&64)!=0;
            foreach(var mode in Enum.GetValues<ScheduleMode>())
                Check(seed,mode,fixedA,leaveA,openingDebt,rest,lockDay,lockRotation,shared);
        }
    }

    [Fact]
    public void LockingTwoOfTwoSeatsSuppressesTheNewDebtAndUnlockingOneRestoresIt()
    {
        var s=OnlyWeek(Own(),["A","B","C"],2);
        var track=s.Tracks[0];
        s=s with
        {
            Workers=s.Workers.Select(w=>w.Id==I("A")?w with {AvailableDays=[DayOfWeek.Friday]}:w).ToArray(),
            DayClasses=s.DayClasses.Select(c=>c with {Working=false}).ToArray(),
            DateExceptions=[new(D(3),DateExceptionKind.Work,[track.Id],[])],
            Rules=[]
        };
        var input=new GenerateInput("2026-12",s,EmptyPositions with {QueueNext=new Dictionary<string,string>{{track.Id,I("A")}}},Seed:42);
        var original=Assert.IsType<DraftRoster>(Generator.Generate(input).Draft);
        var one=Toggle(original,"B",true);
        Assert.Equal(new DeferredTurn(I("A"),D(3),0){Reason=DeferredReason.Weekday},
            Assert.Single(one.EndPositions.QueueDeferred[track.Id]));
        Assert.Equal(I("A"),one.EndPositions.QueueNext[track.Id]);
        var two=Toggle(one,"C",true);
        Assert.Empty(two.EndPositions.QueueDeferred[track.Id]);
        Assert.Empty(two.TurnEvents);
        var unlocked=Toggle(two,"B",false);
        Assert.Equal(new DeferredTurn(I("A"),D(3),0){Reason=DeferredReason.Weekday},
            Assert.Single(unlocked.EndPositions.QueueDeferred[track.Id]));
        Assert.Equal(I("C"),unlocked.EndPositions.QueueNext[track.Id]);
        Assert.Equal(I("C"),Assert.Single(unlocked.Cells,c=>c.IsDateLocked).WorkerId);

        static DraftRoster Toggle(DraftRoster draft,string worker,bool locked) =>
            RosterReview.ChangeDateLock(draft,[Assert.Single(draft.Cells,c=>c.WorkerId==I(worker))],locked,[]);
    }

    private static void Check(int seed,ScheduleMode mode,bool fixedA,bool leaveA,bool openingDebt,bool rest,
        bool lockDay,bool lockRotation,bool shared)
    {
        var s=Basic(6);
        var night=Own().Tracks[0] with
        {
            QueueShiftTypeId=I("night"),PeoplePerDay=2,QueueWorkerIds=s.Workers.Select(w=>w.Id).ToArray(),
            LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst
        };
        var day=Own().Tracks[1] with {DayClasses=[DayClass.Weekday],QueueShiftTypeId=I("morning"),QueueWorkerIds=[I("A"),I("F")]};
        var rules=new List<RuleConfig>
        {
            Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("B"),[DayOfWeek.Tuesday],night.Id),Severity.Required,id:"가상-B"),
            Rule(RuleKind.Unavailable,severity:Severity.Required),
            Rule(RuleKind.DailyStaffing,new DailyStaffingParams([]),Severity.Required),
            Rule(RuleKind.Fairness),
            Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(I("night"),1),Severity.Required,enabled:rest)
        };
        if(fixedA)rules.Add(Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("A"),[DayOfWeek.Tuesday],night.Id),Severity.Required,id:"가상-A"));
        if(shared)rules.Add(Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("B"),I("E"),null,null)
            {SharedSlot=true},Severity.Required));
        s=s with
        {
            Mode=mode,Tracks=[night,day],AllowMultipleShiftsPerDay=false,Rules=rules,Fairness=s.Fairness with {Total=new(true,1)},
            DayClasses=s.DayClasses.Select(c=>c with {Working=false}).ToArray(),
            DateExceptions=[new(D(1),DateExceptionKind.Work,[night.Id],[]),new(D(2),DateExceptionKind.Work,[day.Id],[])],
            Workers=s.Workers.Select(w=>leaveA&&w.Id==I("A")?w with {UnavailableDates=[D(1)]}:w).ToArray()
        };
        var oldDebt=new DeferredTurn(I("D"),new(2026,11,30),3){Reason=DeferredReason.Weekday};
        var p=EmptyPositions with
        {
            QueueNext=new Dictionary<string,string>{{night.Id,I("A")},{day.Id,I("F")}},
            QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{{night.Id,openingDebt?[oldDebt]:[]}}
        };
        // Independent oracle: B (with optional E) fills one fixed seat.
        // The other is A if fixed and available, then D's prior debt, then A or C.
        bool aCanWork=!leaveA&&!(lockDay&&rest);
        bool aReserved=fixedA&&aCanWork;
        string second=aReserved?"A":openingDebt?"D":aCanWork?"A":"C";
        bool paid=openingDebt&&!aReserved;
        string? replaces=fixedA&&!aCanWork?I("A"):null;
        var input=new GenerateInput("2026-12",s,p,Seed:seed)
        {
            QueueStarts=[new(day.Id,D(2),I("F")),new(night.Id,D(1),I(second))],
            DateLocks=lockDay?[new(D(2),I("A"),I("morning"),day.Id,CellState.Shift,CellOrigin.Manual){IsDateLocked=true}]:[]
        };
        var original=Generate(input);
        var target=Assert.Single(original.Cells,c=>c.Date==D(1)&&c.WorkerId==I(second));
        bool locked=lockRotation&&!aReserved;
        CheckRoster(original,false);
        if(!locked)return;
        var reviewed=RosterReview.ChangeDateLock(original,[target],true,[]);
        CheckRoster(reviewed,true);
        var held=reviewed.Cells.Where(c=>c.IsDateLocked).ToArray();
        var regenerated=Generate(input with {DateLocks=held});
        CheckRoster(regenerated,true);
        // Simulate a legacy file that did not retain which fixed worker a held
        // replacement covered. A viable B (and E) must still retain the fixed seat.
        CheckRoster(Generate(input with {DateLocks=held.Select(c=>c with {FixedReplacementFor=null}).ToArray()}),true,false);

        void CheckRoster(DraftRoster draft,bool rotationLocked,bool hasReplacementLink=true)
        {
            var cells=draft.Cells.Where(c=>c.Date==D(1)).ToArray();
            Assert.Equal((shared?new[]{I("B"),I("E"),I(second)}:new[]{I("B"),I(second)}).Order(),
                cells.Select(c=>c.WorkerId).Order());
            Assert.All(cells.Where(c=>c.WorkerId!=I(second)),c=>Assert.True(c.IsFixedWeekday));
            var other=Assert.Single(cells,c=>c.WorkerId==I(second));
            Assert.Equal(rotationLocked,other.IsDateLocked);
            Assert.Equal(aReserved,other.IsFixedWeekday);
            if(hasReplacementLink)Assert.Equal(replaces,other.FixedReplacementFor);
            Assert.Equal(paid&&!rotationLocked,other.FulfillsDeferredTurn);
            string expectedNext=rotationLocked||aReserved||paid?"A":second=="A"?"B":"D";
            Assert.Equal(I(expectedNext),draft.EndPositions.QueueNext[night.Id]);
            var expectedDebt=new List<DeferredTurn>();
            if(openingDebt&&(!paid||rotationLocked))expectedDebt.Add(oldDebt);
            if(leaveA&&!fixedA&&!paid&&!rotationLocked)expectedDebt.Add(new(I("A"),D(1),0));
            Assert.Equal(expectedDebt,draft.EndPositions.QueueDeferred[night.Id]);
            if(lockDay)Assert.Equal(I("A"),Assert.Single(draft.Cells,c=>c.Date==D(2)&&c.IsDateLocked).WorkerId);
            Assert.DoesNotContain(RosterReview.Evaluate(draft,[]).Evaluation.Violations,v=>v.Severity==Severity.Required);
        }
    }

    private static DraftRoster Generate(GenerateInput input)
    {
        var result=Generator.Generate(input);
        Assert.True(result.Draft is not null,$"{input.Settings.Mode}: {result.Status} {string.Join(", ",result.Issues.Select(issue=>issue.FieldPath+" "+issue.MessageKo))}");
        return result.Draft!;
    }
}
