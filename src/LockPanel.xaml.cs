using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ModDeck;

public partial class LockPanel:UserControl
{
    public LockPanel(){InitializeComponent();}
    void Drag(object sender,MouseButtonEventArgs e){
        if(e.LeftButton==MouseButtonState.Pressed)Window.GetWindow(this)?.DragMove();
    }
    public void Reset(string reason){
        Entry.Clear();Error.Text="";
        Reason.Text=reason+"。输入口令，回到刚才的页面。";
        Visibility=Visibility.Visible;
        Entry.Focus();
    }
}
