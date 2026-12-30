namespace ModDeck;

// Build both the local chat view and the optional model attachment from the same
// installation records. Never serialize a Pack, Game, or filesystem path to a model.
public record InventoryRow(string Key,string Name,string Version,int Mod,string State,string Warning,string Item="");
public record InventoryGroup(string Game,string Title,string Loader,List<InventoryRow> Rows);
public static class ModInventory
{
    static readonly JsonSerializerOptions Plain=new(){Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    static string Clean(string value,int max=100){
        var s=Regex.Replace(value,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]+"," ").Trim();
        return Installer.Redact(s,max);
    }
    public static InventoryGroup[] Collect(IEnumerable<Game> games,IEnumerable<Pack> packs){
        var installed=packs.Where(p=>p.Installed).ToLookup(p=>p.Game);
        return games.Where(g=>!g.Tool).Select(g=>{
            var rows=new List<InventoryRow>();
            var owned=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string prefix=g.Rule.Folder.TrimEnd('/')+"/";
            foreach(var p in installed[g.Id]){
                bool moved=p.Root!=""&&!string.Equals(p.Root,g.Root,StringComparison.OrdinalIgnoreCase);
                string warning=moved?"游戏目录已变更，需复查":
                    p.Build!=""&&p.Build!=g.Build?"游戏版本已变更，需复查":"";
                rows.Add(new(p.Key,Clean(p.Name),Clean(p.Version,40),p.Mod,p.Enabled?"已启用":"已停用",warning));
                if(moved||!p.Enabled)continue;
                foreach(var f in p.Files){
                    string path=f.Path.Replace('\\','/');
                    if(path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))owned.Add(path[prefix.Length..].Split('/')[0]);
                }
            }
            foreach(var x in g.External){
                if(x.Item==""&&owned.Contains(x.Name))continue;
                rows.Add(new("",Clean(x.Name),"",0,x.Item!=""?"创意工坊":"外部文件","启用状态未知",x.Item));
            }
            string loader=g.Rule.Loader==""?"":g.Rule.Loader+(g.Ready?" 文件已检测到":" 文件未检测到");
            return new InventoryGroup(g.Id,Clean(g.Rule.Title)+(g.Id==Catalog.Beta?" · 测试版":""),loader,rows);
        }).ToArray();
    }

    // Cap only the shared view. All rows remain available locally.
    public static string Describe(IEnumerable<InventoryGroup> groups,int limit=9000){
        var list=groups.ToArray();
        int total=list.Sum(g=>g.Rows.Count),managed=list.Sum(g=>g.Rows.Count(x=>x.Key!=""));
        var text=new StringBuilder($"本机清单 · ModDeck 已安装 {managed} 项，外部检测 {total-managed} 项。仅反映管理记录和扫描结果，未验证游戏内运行情况。\n");
        int count=0;
        foreach(var g in list.OrderByDescending(g=>g.Rows.Count>0)){
            if(list.Length>1&&g.Rows.Count==0&&g.Loader=="")continue;
            string header=JsonSerializer.Serialize(new{游戏=g.Title,加载器=g.Loader},Plain);
            if(text.Length+header.Length>limit)break;
            text.AppendLine(header);
            foreach(var row in g.Rows){
                string line=JsonSerializer.Serialize(new{名称=row.Name,版本=row.Version,状态=row.State,
                    Nexus=row.Mod>0?(int?)row.Mod:null,提示=row.Warning},Plain);
                if(text.Length+line.Length>limit||count>=100){
                    return text.Append($"仅列出 {count}/{total} 项，清单已截断，未列出不代表未安装。").ToString();
                }
                text.AppendLine(line);
                count++;
            }
        }
        if(count<total)text.Append($"仅列出 {count}/{total} 项，清单已截断，未列出不代表未安装。");
        return text.ToString();
    }
}
