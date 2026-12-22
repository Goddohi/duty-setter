using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using DutySetter.App.Views;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;

namespace DutySetter.App.Simple;

internal static class ShiftAvailabilityUi
{
    internal static string Label(IReadOnlyList<ShiftType> types,ShiftType? type)
    {
        var name=DisplayNames.Shift(type);
        return type is not null&&types.Any(other=>other.Id!=type.Id&&DisplayNames.Shift(other)==name)?type.Name:name;
    }

    internal static string Caption(IReadOnlyList<ShiftType> types,IReadOnlyCollection<string>? selected)
    {
        if(selected is null||types.Count>0&&types.All(type=>selected.Contains(type.Id)))return "모든 근무";
        var names=types.Where(type=>selected.Contains(type.Id)).Select(type=>Label(types,type)).ToArray();
        return names.Length switch {0=>"근무 선택 필요",1=>names[0]+"만",_=>string.Join("·",names)};
    }

    internal static Border? Badge(IReadOnlyList<ShiftType> types,Worker worker,string id)
    {
        var selected=worker.AvailableShiftTypeIds;
        var full=Caption(types,selected);
        if(full=="모든 근무")return null;
        var matched=types.Where(type=>worker.CanWorkShift(type.Id)).ToArray();
        var abbreviated=full.Length>7&&matched.Length>0?$"{matched.Length}종 가능":full;
        bool night=matched.Length==1&&(matched[0].ShortLabel=="야"||matched[0].Name.Contains("야간"));
        string palette=night?"NightRestriction":matched.Length>1?"MultiRestriction":"SingleRestriction";
        var badge=FlowUi.Id(SimpleUi.Badge(abbreviated,palette+"Background",palette+"Text",12),id);
        badge.MinHeight=22;badge.Padding=new(8,2,8,2);badge.CornerRadius=new(7);badge.ToolTip=full;
        badge.Margin=new(6,0,0,0);
        var text=(TextBlock)badge.Child;text.FontWeight=FontWeights.SemiBold;
        badge.SetResourceReference(Border.BackgroundProperty,palette+"Background");
        text.SetResourceReference(TextBlock.ForegroundProperty,palette+"Text");
        AutomationProperties.SetName(badge,full);
        return badge;
    }

    internal static Grid WithName(FrameworkElement name,Border? badge)
    {
        var grid=new Grid{HorizontalAlignment=HorizontalAlignment.Left};
        grid.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        grid.Children.Add(name);
        if(badge is not null){Grid.SetColumn(badge,1);grid.Children.Add(badge);}
        return grid;
    }

    internal static void DrawCounts(Grid meter,IReadOnlyList<int> counts,int maximum)
    {
        meter.Children.Clear();
        meter.ColumnDefinitions.Clear();
        var baseline=new Border{Background=SimpleUi.Tone("Track"),CornerRadius=new(3)};
        Grid.SetColumnSpan(baseline,counts.Count+1);meter.Children.Add(baseline);
        string[] palettes=["ShiftCountMorning","ShiftCountAfternoon","ShiftCountNight","ShiftCountOther"];
        for(int index=0;index<counts.Count;index++)
        {
            meter.ColumnDefinitions.Add(new(){Width=new(counts[index],GridUnitType.Star)});
            if(counts[index]==0)continue;
            var slice=new Border{CornerRadius=new(3)};
            slice.SetResourceReference(Border.BackgroundProperty,palettes[index]);
            Grid.SetColumn(slice,index);meter.Children.Add(slice);
        }
        meter.ColumnDefinitions.Add(new(){Width=new(Math.Max(0,maximum-counts.Sum()),GridUnitType.Star)});
    }
}
