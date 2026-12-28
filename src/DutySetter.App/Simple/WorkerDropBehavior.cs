using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace DutySetter.App.Simple;

internal sealed class WorkerDropBehavior
{
    private const string Format="DutySetter.Worker";
    private readonly ScrollViewer viewport;
    private readonly Func<IReadOnlyList<(string Id,FrameworkElement View)>> rows;
    private readonly Func<string,string,bool,bool> canMove;
    private readonly Action<string?,bool> preview;
    private readonly Action<string,string,bool> move;
    private readonly DispatcherTimer timer;
    private int direction;
    public WorkerDropBehavior(ScrollViewer viewport,Func<IReadOnlyList<(string Id,FrameworkElement View)>> rows,Func<string,string,bool,bool> canMove,Action<string?,bool> preview,Action<string,string,bool> move)
    {
        this.viewport=viewport;this.rows=rows;this.canMove=canMove;this.preview=preview;this.move=move;
        timer=new DispatcherTimer(DispatcherPriority.Input,viewport.Dispatcher){Interval=TimeSpan.FromMilliseconds(60)};timer.Tick+=(_,_)=>ScrollStep();
        viewport.AllowDrop=true;viewport.Loaded+=(_,_)=>EnableTargets(viewport);viewport.Unloaded+=(_,_)=>Stop();
        // Input controls have class handlers. Accept in preview, then restore the move
        // effect in bubbling even when a TextBox marked the event handled.
        viewport.AddHandler(DragDrop.PreviewDragOverEvent,new DragEventHandler(Over),true);
        viewport.AddHandler(DragDrop.DragOverEvent,new DragEventHandler(Over),true);
        viewport.AddHandler(DragDrop.DropEvent,new DragEventHandler(Drop),true);
        viewport.AddHandler(DragDrop.DragLeaveEvent,new DragEventHandler((_,e)=>{var p=e.GetPosition(viewport);if(p.X<0||p.Y<0||p.X>viewport.ActualWidth||p.Y>viewport.ActualHeight)Stop();}),true);
    }
    public static void EnableTargets(DependencyObject root)
    {
        var seen=new HashSet<DependencyObject>();void Visit(DependencyObject item){if(!seen.Add(item))return;if(item is UIElement element)element.AllowDrop=true;foreach(var child in LogicalTreeHelper.GetChildren(item).OfType<DependencyObject>())Visit(child);if(item is Visual)for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++)Visit(VisualTreeHelper.GetChild(item,i));}Visit(root);
    }
    private bool Own(DragEventArgs e,out string id){id=e.Data.GetData(Format) as string??"";return rows().Select(r=>r.Id).Contains(id);}
    private (string Id,bool After)? Target(DragEventArgs e)
    {
        var list=rows();
        if(list.Count==0||!new Rect(viewport.RenderSize).Contains(e.GetPosition(viewport)))return null;
        foreach(var row in list)
        {
            double y=e.GetPosition(row.View).Y;
            if(y>=0&&y<row.View.ActualHeight)return(row.Id,y>row.View.ActualHeight/2);
        }

        var first=list[0];
        if(e.GetPosition(first.View).Y<0)return(first.Id,false);
        var last=list[^1];
        return e.GetPosition(last.View).Y>=last.View.ActualHeight?(last.Id,true):null;
    }
    private void Over(object sender,DragEventArgs e)
    {
        if(!Own(e,out var id))return;
        var target=Target(e);
        bool allowed=target is { } destination&&canMove(id,destination.Id,destination.After);
        e.Effects=allowed?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;
        preview(allowed?target!.Value.Id:null,allowed&&target!.Value.After);
        double y=e.GetPosition(viewport).Y;
        int next=y<28?-1:y>viewport.ActualHeight-28?1:0;
        if(next==direction)return;
        direction=next;
        if(direction==0){timer.Stop();return;}
        // Start scrolling on edge entry even while WPF is laying out the rows.
        // Repeated DragOver events must not increase the repeat rate.
        ScrollStep();
        timer.Start();
    }
    private void ScrollStep()=>viewport.ScrollToVerticalOffset(viewport.VerticalOffset+direction*18);
    private void Drop(object sender,DragEventArgs e)
    {
        if(!Own(e,out var id))return;
        var target=Target(e);Stop();e.Effects=DragDropEffects.None;e.Handled=true;
        if(target is { } destination&&canMove(id,destination.Id,destination.After)){move(id,destination.Id,destination.After);e.Effects=DragDropEffects.Move;}
    }
    public void Stop(){timer.Stop();direction=0;preview(null,false);}
}
