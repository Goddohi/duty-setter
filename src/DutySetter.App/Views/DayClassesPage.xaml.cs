using DutySetter.Domain.Model;
using DutySetter.App.ViewModels;
namespace DutySetter.App.Views;
public partial class DayClassesPage : SettingsPage
{
    public DayClassesPage(SettingsViewModel vm) { Vm = vm; InitializeComponent(); Refresh(); }
    protected override void Render()
    {
        Begin("근무하는 날", "날짜 예외가 이 설정보다 우선합니다. 일요일과 공휴일이 겹치면 공휴일로 분류합니다.");
        var checks = Vm.Current.DayClasses.ToDictionary(d => d.Class, d => Check("Day_" + d.Class, Day(d.Class), d.Working)); Row(checks.Values.ToArray());
        Row(Button("ApplyDays", "근무일에 반영", () => Apply(() => Vm.Change(Vm.Current with { DayClasses = checks.Select(p => new DayClassConfig(p.Key, p.Value.IsChecked == true)).ToArray() }))));
    }
}
