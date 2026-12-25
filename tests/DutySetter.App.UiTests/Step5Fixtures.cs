using System.Windows.Controls;
using DutySetter.App;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;

namespace DutySetter.App.UiTests;
internal static class Step5Fixtures
{
    private static Settings WithCalendar(Settings s) => s with { Holidays = DutySetter.Domain.Holidays.HolidayCatalog.Merge(DutySetter.Domain.Holidays.HolidayCatalog.BuiltIn(), s.Holidays) };
    public static StartPositions OwnPositions => EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("A"), [I("sat")] = I("D") } };
    public static async Task<SettingsViewModel> Session(Settings? value = null, StartPositions? positions = null)
    {
        var vm = new SettingsViewModel(UiThread.Root());
        Assert.True(vm.Change(WithCalendar(value ?? Own()), positions ?? OwnPositions), vm.Message); Assert.True(await vm.SaveAsync(), vm.Message); return vm;
    }
    public static async Task<MainWindow> Window(Settings? value = null, StartPositions? positions = null)
    {
        var w = new MainWindow(UiThread.Root(), false) { ConfirmUnsavedChanges = _ => true };
        w.Roster.SelectInitialPositions=p=>Task.FromResult<StartPositions?>(p);
        Assert.True(w.Session.Change(WithCalendar(value ?? Own()), positions ?? OwnPositions)); Assert.True(await w.Session.SaveAsync()); return w;
    }
    public static async Task Wait(RosterViewModel vm)
    {
        var until = DateTime.UtcNow.AddSeconds(30);
        while (vm.Busy && DateTime.UtcNow < until) await Task.Delay(10);
        Assert.False(vm.Busy, vm.Message);
    }
    public static async Task Create(RosterViewModel vm, StartPositions? positions = null, string month = "2026-12")
    {
        Assert.True(await vm.OpenMonthAsync(month), vm.Message);
        if (!vm.PositionsConfirmed) Assert.True(vm.AcceptPositions(positions ?? vm.Positions!), vm.Message);
        Assert.True(await vm.GenerateAsync(), vm.Message);
    }
    public static Settings SingleQueue(int count = 3) => Own() with
    {
        Workers = Own().Workers.Take(count).ToArray(),
        Tracks = [Own().Tracks[0] with { QueueWorkerIds = Own().Workers.Take(count).Select(w => w.Id).ToArray() }],
        DayClasses = Own().DayClasses.Select(d => d with { Working = d.Class == DayClass.Weekday }).ToArray()
    };
    public static Settings Large()
    {
        var workers = Enumerable.Range(0, 30).Select(i => Worker("W" + i) with { DisplayOrder = i, UnavailableDates = [D(i % 31 + 1), D((i + 7) % 31 + 1)] }).ToArray();
        return Basic(0) with { Workers = workers, Mode = ScheduleMode.Fairness,
            ShiftTypes = [Shift("morning"), Shift("mid", 8, "14:00", "22:00"), Shift("night", 10, "22:00", "06:00")],
            DayClasses = Enum.GetValues<DayClass>().Select(d => new DayClassConfig(d, true)).ToArray(),
            Fairness = new(new(true, 1), new(true, 1), new(true, 1), new(true, 600)),
            Rules = [Rule(RuleKind.Fairness), Rule(RuleKind.Unavailable, severity: Severity.Required), Rule(RuleKind.MaxConsecutiveWork, new MaxConsecutiveParams(6), Severity.Required), Rule(RuleKind.ShiftSpecific, new RestAfterShiftParams(I("night"), 1), Severity.Required),
                Rule(RuleKind.DailyStaffing, new DailyStaffingParams(Enum.GetValues<DayClass>().SelectMany(c => new[] { new StaffingDemand(c, null, I("morning"), c == DayClass.Weekday ? 8 : 4), new(c, null, I("mid"), c == DayClass.Weekday ? 6 : 3), new(c, null, I("night"), c == DayClass.Weekday ? 4 : 3) }).ToArray()), Severity.Required)] };
    }
}
