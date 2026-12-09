using DutySetter.Engine.Carry;
using DutySetter.Engine.Diagnosis;
using DutySetter.TestFixtures;

namespace DutySetter.Engine.Tests;

public class QaDefectRegressionTests
{
    [Theory] [InlineData(1)] [InlineData(3)]
    public void T51_OutsidePeriodBalanceNeverEntersDivisibilitySum(int departedTotal)
    {
        // QA U11 / T51: no monthly opportunity => no comparison or future target.
        var s=OnlyWeek(Own(),["A","B","C"]); s=Fair(s with { Carry=CarryMode.Equalize,
            Workers=s.Workers.Select(w=>w.Name=="C"?w with{EmploymentEnd=new(2026,11,30)}:w).ToArray(),
            DateExceptions=Enumerable.Range(3,29).Select(d=>new DateException(D(d),DateExceptionKind.Off,[],[])).ToArray(),
            Rules=[Rule(RuleKind.DailyStaffing,new DailyStaffingParams([]),Severity.Required)] });
        s=s with { Rules=s.Rules.Select(r=>r.Kind==RuleKind.Fairness?r with{Severity=Severity.Required}:r).ToArray(),Fairness=new(new(true,0),new(false,1),new(false,1),new(false,480)) };
        var g=Assert.Single(FairnessGroupBuilder.Build(s,"2026-12"));
        FairnessGroupLedger[] ledger=[new(g.GroupId,g.MemberWorkerIds,"2026-11",[B("A",0),B("B",0),B("C",departedTotal)])];
        var ctx=Context(s,ledger:ledger);
        var req=new SolveRequest(ctx,new([new(D(1),I("week"),I("weekday"),0),new(D(2),I("week"),I("weekday"),0)]),s.Rules.Select(r=>r.RuleId).ToHashSet(),null,new(),0);
        Assert.Null(Precheck.Check(req,CancellationToken.None)); // 2 / 2, A/B exactly one shift each, PROVEN forbidden.
        var previous=RosterFixtures.Confirm(s,new RosterView([]),"2026-11") with { Baselines=ledger };
        var generated=Generator.Generate(new("2026-12",s,OwnPositions,[previous],Seed:0,Budget:new(LocalMoves:0)));
        Assert.Equal(GenerationStatus.OK,generated.Status); Assert.Null(generated.Report);
        Assert.Equal(new[]{1,1,0},Counts(generated.Draft!,"A","B","C"));
    }

    [Theory] [InlineData(false)] [InlineData(true)]
    public void T51_GroupChangeUsesDemandLineageNotOverlappingWorkers(bool reversed)
    {
        // QA I-34/U11: week AB=10/10, separate sat BC=1/1. Add D only to week: D starts at 10.
        var old=Own() with { Carry=CarryMode.Equalize,Tracks=[Own().Tracks[0] with{QueueWorkerIds=[I("A"),I("B")]},Own().Tracks[1] with{QueueWorkerIds=[I("B"),I("C")]}] };
        var oldGroups=FairnessGroupBuilder.Build(old,"2026-12");
        var week=oldGroups.Single(g=>g.MemberWorkerIds.Contains(I("A"))); var sat=oldGroups.Single(g=>g.MemberWorkerIds.Contains(I("C")));
        FairnessGroupLedger[] ledger=[new(week.GroupId,week.MemberWorkerIds,"2026-12",[B("A",10),B("B",10)]),new(sat.GroupId,sat.MemberWorkerIds,"2026-12",[B("B",1),B("C",1)])];
        var previous=RosterFixtures.Confirm(old,new RosterView([])) with { Baselines=reversed?ledger.Reverse().ToArray():ledger };
        var current=January(old) with { Tracks=[old.Tracks[0] with{QueueWorkerIds=[I("A"),I("B"),I("D")]},old.Tracks[1]] };
        var groups=FairnessGroupBuilder.Build(current,"2027-01");
        var result=BalanceLedger.Opening(new("2027-01",current,OwnPositions,[previous]),groups);
        var newWeek=result.Single(l=>l.GroupId==groups.Single(g=>g.MemberWorkerIds.Contains(I("D"))).GroupId);
        Assert.Equal(new[]{10,10,10},new[]{"A","B","D"}.Select(id=>newWeek.Baselines.Single(b=>b.WorkerId==I(id)).TotalShifts));
        Assert.DoesNotContain(newWeek.Baselines,b=>b.WorkerId==I("C"));
        Assert.Equal(new[]{1,1},result.Single(l=>l.GroupId==sat.GroupId).Baselines.Select(b=>b.TotalShifts));
        Assert.Equal(3,result.Count); // both old ledgers preserved, only week cohort gets a new ledger.
    }

    [Fact] public void T24_T27_PatternToQueueWithManualHistoryRequiresConfirmation()
    {
        var s=Pattern() with { Rules=[] };
        var history=RosterFixtures.Confirm(s,PatternCells()) with { Snapshot=new(s,PatternPositions,[],42,new([],[])),
            Cells=PatternCells().Cells.Select(c=>c.WorkerId==I("A")&&c.Date==D(3)?c with{WorkerId=I("C"),Origin=CellOrigin.Manual}:c).ToArray() };
        var q=s.Tracks[0] with { Form=TrackForm.Queue,Steps=[],PatternWorkerIds=[],QueueWorkerIds=[I("A"),I("B"),I("C"),I("D")],QueueShiftTypeId=I("morning") };
        Assert.True(QueueStateRecovery.Recover("2027-01",s with{Tracks=[q]},[history]).NeedsConfirmation);
        var r=Generator.Generate(new("2027-01",s with{Tracks=[q]},History:[history]));
        Assert.Equal(GenerationStatus.CONFIG_INVALID,r.Status); Assert.Null(r.Draft); Assert.True(r.Recovery!.NeedsConfirmation);
        Assert.Contains(r.Recovery.Issues,i=>i.FieldPath.Contains(q.Id,StringComparison.Ordinal));
    }

    private static FairnessBaseline B(string id,int n)=>new(I(id),n,n,0,new Dictionary<string,int>{{I("weekday"),n}},n*8,0);
}
