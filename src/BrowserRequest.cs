namespace ModDeck;

// The vault stores identifiers, never an authorization, a signed URL or chat text.
public record BrowserRequest(string Ticket,string Game,int Mod,int File,DateTime Started,string Inbox,
    string Destination,string[] Remaining,string[] Received,string[] Install,bool DownloadOnly)
{
    public bool Expired(DateTime now)=>now<Started||now-Started>=TimeSpan.FromHours(24);
    public object View()=>new{Ticket,Game,Mod,Started,Remaining,Received,Install,DownloadOnly,expired=Expired(DateTime.UtcNow)};
}
public partial class Storage
{
    public BrowserRequest BeginBrowser(Game game,int mod,Pack? job,string[] remaining,string[] received,string[] install,bool only){
        if(Data.Browser!=null)throw new InvalidOperationException("已有网页下载，请在下载清单继续或结束匹配。");
        if(mod<=0||game.Rule.Nexus==""||job!=null&&(job.Mod!=mod||job.Game!=game.Id||job.Cached||!Data.Packs.Contains(job)))
            throw new InvalidDataException("网页下载目标已失效。");
        // The web layer cannot persist arbitrary strings, file paths or cross-game install plans.
        if(remaining.Length+received.Length>500||install.Length>20||
           remaining.Any(k=>!Data.Packs.Any(p=>p.Key==k&&!p.Cached&&p.Source=="Nexus Mods"))||
           received.Any(k=>!Data.Packs.Any(p=>p.Key==k&&p.Cached&&!p.Installed))||
           install.Any(k=>!Data.Packs.Any(p=>p.Key==k&&p.Game==game.Id&&!p.Installed)))
            throw new InvalidDataException("清单发生变化，请重新选择下载任务。");
        var request=new BrowserRequest(job?.Key??"web-"+Guid.NewGuid().ToString("N"),game.Id,mod,job?.File??0,
            DateTime.UtcNow,Data.Prefs.Inbox,Downloads,remaining,received,install,only);
        Data.Browser=request;
        try{Save();}catch{Data.Browser=null;throw;}
        return request;
    }
    public void ForgetBrowser(string ticket){
        if(Data.Browser is not {} request||ticket!=request.Ticket)return;
        Data.Browser=null;
        try{Save();}catch{Data.Browser=request;throw;}
    }
    public Pack? CheckBrowser(BrowserRequest request,Game game,DateTime now){
        if(request!=Data.Browser||request.Expired(now)||request.Game!=game.Id||game.Rule.Nexus==""||
           !string.Equals(request.Inbox,Data.Prefs.Inbox,StringComparison.OrdinalIgnoreCase)||
           !string.Equals(request.Destination,Downloads,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("任务已过期或目录已变化，请结束匹配后手动关联文件。");
        if(request.File==0)return null;
        return Data.Packs.SingleOrDefault(p=>p.Key==request.Ticket&&p.Game==game.Id&&p.Mod==request.Mod&&p.File==request.File&&!p.Installed)
            ??throw new InvalidOperationException("目标版本或记录有变化，请结束匹配并核对文件。");
    }
}
