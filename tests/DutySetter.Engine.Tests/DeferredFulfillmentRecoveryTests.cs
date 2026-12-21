using DutySetter.Engine.Carry;

namespace DutySetter.Engine.Tests;

public class DeferredFulfillmentRecoveryTests
{
    // QA follow-up: the debt fulfilled on Dec9 belongs to Dec8, not a previously consumed cycle.
    // QA S45/U09/T43-T44 require FirstSkippedDate/QueueIndexAtSkip FIFO and explicit confirmation.
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(true,true)]
    [InlineData(false,true)]
    public void DeletedSecondFulfillmentCarriesItsOwnDebtOnlyIfStillUnpaid(bool openingDebt,bool workedLater)
    {
        var s = OnlyWeek(Own(), ["A", "B", "C"]);
        s = s with {
            Tracks = [s.Tracks[0] with { LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }],
            Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)],
            Workers = s.Workers.Select(w => w.Name switch {
                "B" => w with { UnavailableDates = openingDebt ? [D(8)] : [D(1), D(8)] },
                "C" => w with { UnavailableDates = Enumerable.Range(7, 25).Select(D).ToArray() },
                _ => w
            }).ToArray(),
            DateExceptions =
            [
                ..(openingDebt?new[]{new DateException(D(2),DateExceptionKind.Off,[],[])}:[]),
                ..Enumerable.Range(workedLater?11:10,workedLater?21:22).Select(day=>new DateException(D(day),DateExceptionKind.Off,[],[]))
            ]
        };
        var opening = EmptyPositions with {
            QueueNext = new Dictionary<string, string> { [I("week")] = I(openingDebt ? "A" : "B") },
            QueueDeferred = new Dictionary<string, IReadOnlyList<DeferredTurn>> {
                [I("week")] = openingDebt ? [new(I("B"), new(2026, 11, 30), 1)] : []
            }
        };
        var december = Generator.Generate(new("2026-12", s, opening));
        Assert.Equal(GenerationStatus.OK, december.Status);
        Assert.Contains(december.Draft!.Cells, c => c.Date == D(openingDebt ? 1 : 2) && c.WorkerId == I("B") && c.FulfillsDeferredTurn);
        Assert.Contains(december.Draft.TurnEvents, e => e.Date == D(8) && e.WorkerId == I("B") && e.Kind == TurnEventKind.Deferred);
        Assert.Contains(december.Draft.Cells, c => c.Date == D(9) && c.WorkerId == I("B") && c.FulfillsDeferredTurn);
        Assert.Equal(new DeferredTurn(I("C"), D(7), 2), Assert.Single(december.Draft.EndPositions.QueueDeferred[I("week")]));

        var edited = Confirm(december.Draft) with {
            Cells = december.Draft.Cells.Where(c => !(c.Date == D(9) && c.WorkerId == I("B"))).ToArray()
        };
        var recovery = QueueStateRecovery.Recover("2027-01", January(s), [edited]);
        Assert.True(recovery.NeedsConfirmation);
        var restored = recovery.Suggested.QueueDeferred[I("week")];
        if(workedLater)
        {
            Assert.Contains(edited.Cells,c=>c.WorkerId==I("B")&&c.Date==D(10)&&!c.FulfillsDeferredTurn);
            Assert.Equal(new DeferredTurn(I("C"),D(7),2),Assert.Single(restored));
        }
        else
            Assert.Collection(restored,c=>Assert.Equal(new DeferredTurn(I("C"),D(7),2),c),
                b=>Assert.Equal(new DeferredTurn(I("B"),D(8),1),b));

        // Supplying the reviewed suggestion represents explicit confirmation, not an expected-value oracle.
        var january = Generator.Generate(new("2027-01", January(s), recovery.Suggested, [edited]));
        Assert.NotNull(january.Draft);
        Assert.Contains(january.Draft!.Cells, c => c.Date == new DateOnly(2027, 1, 4) && c.WorkerId == I("C") && c.FulfillsDeferredTurn);
        Assert.Equal(!workedLater,january.Draft.Cells.Any(c=>c.Date==new DateOnly(2027,1,5)&&c.WorkerId==I("B")&&c.FulfillsDeferredTurn));
    }
}
