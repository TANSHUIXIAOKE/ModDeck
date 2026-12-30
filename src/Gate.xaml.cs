using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Input;

namespace ModDeck;
public partial class Gate:Window
{
    readonly string home;
    readonly bool create;
    readonly Storage? active;
    bool changing;
    public Storage? Store {get;private set;}
    public Vault? Secret {get;private set;}
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint mode);
    public static bool Protect(Window w)=>SetWindowDisplayAffinity(new WindowInteropHelper(w).Handle,0x11);
    public Gate(string home,Storage? active=null){
        this.home=home;
        this.active=active;
        InitializeComponent();
        create=!File.Exists(Path.Combine(home,"private.mdk"));
        Heading.Text=create?"创建私人空间":"解锁私人空间";
        Hint.Text=create?"请设置至少 6 位的独立口令，建议混合字母和数字。忘记口令将无法恢复加密配置。":"输入应用口令后，才会读取 Steam 游戏库与个人配置。";
        if(!create)ConfirmBlock.Visibility=Visibility.Collapsed;
        Go.Content=create?"创建并进入":"解锁";
        if(create||active!=null)SwitchMode.Visibility=Visibility.Collapsed;
        if(active!=null)SetMode(true);
        SourceInitialized+=(_,_)=>{if(!Protect(this))Privacy.Text="当前系统未开启窗口捕获保护";};
        Loaded+=(_,_)=>First.Focus();
    }
    void ToggleMode(object sender,RoutedEventArgs e)=>SetMode(!changing);
    void SetMode(bool change){
        changing=change;
        NewBlock.Visibility=ConfirmBlock.Visibility=change?Visibility.Visible:Visibility.Collapsed;
        FirstLabel.Text=change?"原口令":"应用口令";
        Heading.Text=change?"修改应用口令":"解锁私人空间";
        Hint.Text=change?"用原口令验证身份，保留已保存的密钥、设置和模组记录。":"解锁后读取 Steam 游戏库与个人配置。";
        SwitchMode.Content=change?"返回解锁":"修改口令";
        Go.Content=change?(active==null?"修改并进入":"保存新口令"):"解锁";
        First.Clear();Again.Clear();Replacement.Clear();Error.Text="";First.Focus();
    }
    internal static char[] Read(PasswordBox field){
        using var secure=field.SecurePassword;
        IntPtr ptr=Marshal.SecureStringToGlobalAllocUnicode(secure);
        try{var chars=new char[secure.Length];Marshal.Copy(ptr,chars,0,chars.Length);return chars;}
        finally{Marshal.ZeroFreeGlobalAllocUnicode(ptr);field.Clear();}
    }
    async void Unlock(object sender,RoutedEventArgs e){
        Go.IsEnabled=false;
        var one=Read(First);var two=Read(Again);var replacement=Read(Replacement);
        try{
            if(one.Length<Vault.Minimum||one.All(char.IsWhiteSpace)||changing&&(replacement.Length<Vault.Minimum||replacement.All(char.IsWhiteSpace))){Error.Text="口令至少需要 6 位。";return;}
            if((changing||create)&&!(changing?replacement:one).SequenceEqual(two)){Error.Text="两次输入不一致，请重新输入。";return;}
            var db=Path.Combine(home,"private.mdk");
            if(create==File.Exists(db))throw new IOException();
            if(active!=null)Store=active;
            else{
                Secret=new Vault(one,db);
                Store=new Storage(home,Secret);
            }
            if(changing)Store.ChangePassword(one,replacement);
            DialogResult=true;
        }catch{
            Secret?.Dispose();Secret=null;
            Error.Text="口令、账户或数据校验失败。请核对后再试。";
            await Task.Delay(1800);
        }finally{Array.Clear(one);Array.Clear(two);Array.Clear(replacement);Go.IsEnabled=true;First.Focus();}
    }
    void Cancel(object sender,RoutedEventArgs e)=>Close();
    void MoveGate(object sender,MouseButtonEventArgs e){if(e.ButtonState==MouseButtonState.Pressed)DragMove();}
}
