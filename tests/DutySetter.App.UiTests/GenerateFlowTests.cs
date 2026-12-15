using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Domain.Calendar;
using DutySetter.Engine.Ports;
using DutySetter.Storage;
using Xunit.Abstractions;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;
public class GenerateFlowTests
{
    [Fact] public Task AC8_F6UsesActualGeneratedCellsAndFourLimits() => UiThread.Run(async () => {
        var session = await Session(F6().Settings, EmptyPositions); var vm = new RosterViewModel(session); await Create(vm, EmptyPositions);
        var cells = vm.Draft!.Cells.Where(c => c.State == CellState.Shift).ToArray(); Assert.Equal(62, cells.Length);
        var ids = session.Current.Workers.Select(w => w.Id).ToArray();
        int Spread(Func<string, int> metric) => ids.Max(metric) - ids.Min(metric);
        Assert.InRange(Spread(id => cells.Count(c => c.WorkerId == id)), 0, 1);
        Assert.InRange(Spread(id => cells.Count(c => c.WorkerId == id && (c.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || c.Date == D(25)))), 0, 1);
        foreach (var t in session.Current.ShiftTypes) Assert.InRange(Spread(id => cells.Count(c => c.WorkerId == id && c.ShiftTypeId == t.Id)), 0, 1);
        var hours = ids.Select(id => cells.Where(c => c.WorkerId == id).Sum(c => session.Current.ShiftTypes.Single(t => t.Id == c.ShiftTypeId).Hours)).ToArray();
        Assert.InRange(hours.Max() - hours.Min(), 0, 8); Assert.DoesNotContain(vm.Evaluation!.Violations, v => v.Severity == Severity.Required);
        Assert.All(cells.GroupBy(c => (c.Date, c.WorkerId)), g => Assert.Single(g));
    });

}
