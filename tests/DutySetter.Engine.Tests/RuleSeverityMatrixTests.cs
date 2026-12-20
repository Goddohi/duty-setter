namespace DutySetter.Engine.Tests;

public class RuleSeverityMatrixTests
{
    public enum Contract { Staffing, Fairness, Unavailable, Consecutive, PatternOrder, PatternLength, MinRest, Balance, ShiftConsecutive, RestAfterShift, ForbiddenNext, AllowedWorkers }
    public static IEnumerable<object[]> Cases()
    {
        foreach(var mode in Enum.GetValues<ScheduleMode>()) foreach(var severity in Enum.GetValues<Severity>()) foreach(bool enabled in new[]{false,true})
            foreach(var contract in Enum.GetValues<Contract>()) yield return [mode,severity,enabled,contract];
    }
    [Theory] [MemberData(nameof(Cases))]
    public void T37_EnabledStrengthAcrossModes(ScheduleMode mode,Severity severity,bool enabled,Contract contract)
    {
        // QA T37, with numeric witnesses from T09/T13/T15/T16/T18/T19/T22.
        // The injected solver intentionally returns the fixed witness, including violations.
        // This tests final evaluation/status even if a solver incorrectly claims Found.
        var s=Pattern(); var positions=PatternPositions; var witness=PatternCells().Cells;
        RuleKind kind=contract switch {
            Contract.Staffing=>RuleKind.DailyStaffing,Contract.Fairness=>RuleKind.Fairness,Contract.Unavailable=>RuleKind.Unavailable,
            Contract.Consecutive=>RuleKind.MaxConsecutiveWork,Contract.PatternOrder=>RuleKind.PatternOrder,Contract.PatternLength=>RuleKind.PatternRunLength,
            Contract.MinRest=>RuleKind.MinRestHours,Contract.Balance=>RuleKind.DayBalance,_=>RuleKind.ShiftSpecific };
        RuleParams parameters=contract switch {
            Contract.Staffing=>new DailyStaffingParams(Enum.GetValues<DayClass>().SelectMany(c=>new[]{new StaffingDemand(c,I("pattern"),I("morning"),2),new(c,I("pattern"),I("mid"),1),new(c,I("pattern"),I("night"),1)}).ToArray()),
            Contract.Consecutive=>new MaxConsecutiveParams(5),Contract.MinRest=>new MinRestParams(660),Contract.Balance=>new DayBalanceParams(0),
            Contract.ShiftConsecutive=>new ShiftMaxConsecutiveParams(I("morning"),1),Contract.RestAfterShift=>new RestAfterShiftParams(I("night"),3),
            Contract.ForbiddenNext=>new ForbiddenNextParams(I("night"),I("morning")),Contract.AllowedWorkers=>new AllowedWorkersParams(I("morning"),[I("A")]),_=>new NoParams() };
        int expected=contract switch { Contract.Staffing=>31,Contract.Fairness=>1,Contract.Unavailable=>1,Contract.Consecutive=>13,
            Contract.PatternOrder=>2,Contract.PatternLength=>2,Contract.MinRest=>15,Contract.Balance=>1,Contract.ShiftConsecutive=>15,
            Contract.RestAfterShift=>14,Contract.ForbiddenNext=>15,Contract.AllowedWorkers=>23,_=>throw new ArgumentOutOfRangeException(nameof(contract)) };
        if(contract is Contract.MinRest or Contract.ForbiddenNext)
        {
            s=s with { Workers=[Worker("A")],Tracks=[s.Tracks[0] with { PatternWorkerIds=[I("A")],Steps=[new(I("night"),1),new(I("morning"),1)] }] };
            positions=EmptyPositions with { Map=new Dictionary<string,IReadOnlyDictionary<string,TrackPosition>> { [I("A")]=new Dictionary<string,TrackPosition>{{I("pattern"),new(0,1)}} } };
            witness=NightMorning().Cells.Select(c=>c with { TrackId=I("pattern") }).ToArray();
        }
        if(contract is Contract.PatternOrder or Contract.PatternLength)
            witness=witness.Select(c=>c.WorkerId==I("A")&&c.Date==D(3)?c with{ShiftTypeId=I("night"),Origin=CellOrigin.Manual}:c).ToArray();
        var config=Rule(kind,parameters,severity,enabled);
        s=s with { Mode=mode,Rules=kind==RuleKind.Fairness?[config]:[config,Rule(RuleKind.Fairness)],
            Fairness=kind==RuleKind.Fairness?new(new(true,0),new(false,1),new(false,1),new(false,480)):new(new(true,1000000),new(false,1),new(false,1),new(false,480)),
            Carry=kind==RuleKind.DayBalance?CarryMode.Equalize:CarryMode.Continue,
            Workers=s.Workers.Select(w=>w.Name=="A"?w with{UnavailableDates=[D(3)]}:w).ToArray() };
        if(contract is Contract.PatternOrder or Contract.PatternLength)
        {
            var manual=RosterEvaluator.CreateRule(config).Evaluate(new RosterView(witness),Context(s,positions:positions)).ToArray();
            Assert.Equal(enabled?(contract==Contract.PatternOrder&&mode==ScheduleMode.Sequential?1:2):0,manual.Length);
            if(enabled) Assert.Equal(contract==Contract.PatternOrder&&mode==ScheduleMode.Sequential?new[]{D(3)}:new[]{D(3),D(4)},manual.SelectMany(v=>v.Dates));
        }
        var result=Generator.Generate(new("2026-12",s,positions,Seed:1,Budget:new(LocalMoves:0)),new WitnessSolver(witness));
        if(mode==ScheduleMode.Fairness&&contract==Contract.Fairness&&!enabled)
        {
            Assert.Equal(GenerationStatus.CONFIG_INVALID,result.Status); Assert.Null(result.Draft); return; // QA T21, fairness cannot be off in this mode.
        }
        if(!enabled) expected=0;
        else if(mode==ScheduleMode.Sequential && (contract is Contract.PatternOrder or Contract.PatternLength || contract==Contract.Unavailable&&severity==Severity.Required)) expected=0;
        AssertMatrixResult(result,config,mode,severity,enabled,expected);
    }
    private static void AssertMatrixResult(GenerateResult r,RuleConfig config,ScheduleMode mode,Severity severity,bool enabled,int expectedCount)
    {
        Assert.NotNull(r.Draft); Assert.NotNull(r.Evaluation);
        var violations=r.Evaluation.Violations.Where(v=>v.RuleId==config.RuleId).ToArray();
        Assert.Equal(expectedCount,violations.Length);
        Assert.All(violations,v=>Assert.Equal(severity,v.Severity));
        var status=expectedCount==0?GenerationStatus.OK:severity==Severity.Recommended?GenerationStatus.OK_WITH_WARNINGS:
            mode==ScheduleMode.Sequential?GenerationStatus.PATTERN_CONFLICT:GenerationStatus.INFEASIBLE;
        Assert.Equal(status,r.Status);
        if(!enabled) Assert.Empty(violations);
        if(mode==ScheduleMode.Fairness&&r.Status is GenerationStatus.OK or GenerationStatus.OK_WITH_WARNINGS)
            Assert.DoesNotContain(r.Evaluation.Violations,v=>v.Severity==Severity.Required);
    }
    [Fact] public void T37_RejectsMissingViolationInsteadOfAcceptingEmptyEvaluation()
    {
        var config=Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("morning"),[]));
        var r=Generator.Generate(new("2026-12",Pattern() with {Rules=[]},PatternPositions));
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(()=>AssertMatrixResult(r,config,ScheduleMode.Sequential,Severity.Recommended,true,1));
    }
    [Fact] public void T37_MatrixCoversAllNineFamiliesAndFourShiftSubtypes()
    {
        Assert.Equal(12,Cases().Select(c=>c[3]).Distinct().Count()); Assert.Equal(96,Cases().Count());
        Assert.Equal(4,Enum.GetValues<Contract>().Count(c=>c is Contract.ShiftConsecutive or Contract.RestAfterShift or Contract.ForbiddenNext or Contract.AllowedWorkers));
    }
    private sealed class WitnessSolver(IReadOnlyList<RosterCell> cells):IFairnessSolver
    {
        public SolveOutcome Solve(SolveRequest request,CancellationToken cancellationToken)=>new(SolveKind.Found,cells,new(0,0,null,new Dictionary<string,int>()));
    }
    [Fact] public void T21_InvalidFairnessAndMissingPatternPositionsDoNotRunSolver()
    {
        var s = F6().Settings; Assert.Equal(GenerationStatus.CONFIG_INVALID, Generator.Generate(new("2026-12", s with { Rules = [] })).Status);
        Assert.Equal(GenerationStatus.CONFIG_INVALID, Generator.Generate(new("2026-12", s with { Fairness = new(new(false, 1), new(false, 1), new(false, 1), new(false, 0)) })).Status);
        Assert.Equal(GenerationStatus.CONFIG_INVALID, Generator.Generate(new("2026-12", Fair(Pattern()))).Status);
        Assert.NotEqual(GenerationStatus.CONFIG_INVALID, Generator.Generate(new("2026-12", F6().Settings)).Status);
    }
}
