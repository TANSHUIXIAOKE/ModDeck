using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
namespace ModDeck;

public sealed class BrowserAuthorizationRequired(string message):InvalidOperationException(message);

public class Preferences
{
    public List<string> Favorites {get;set;}=[];
    public List<string> Libraries {get;set;}=[];
    public List<PersonalGame> Personal {get;set;}=[];
    public string Rating {get;set;}="all";
    public string Model {get;set;}="";
    public string Endpoint {get;set;}="";
    public string Token {get;set;}="";
    public string ModelKey {get;set;}="";
    public string Provider {get;set;}="deepseek";
    public string DeepSeekKey {get;set;}="";
    public string OpenAIKey {get;set;}="";
    public string DeepSeekModel {get;set;}="deepseek-flash";
    public string OpenAIModel {get;set;}="gpt-6.1-terra";
    public string ActiveModel()=>Provider switch{
        "deepseek"=>DeepSeekKey==""?"":DeepSeekModel,
        "openai"=>OpenAIKey==""?"":OpenAIModel,
        "custom"=>Endpoint==""?"":Model,
        _=>""
    };
    public string DownloadFolder {get;set;}="";
    public bool ManualInbox {get;set;}
    public int IdleMinutes {get;set;}=30;
    public static bool IsIdleSetting(int minutes)=>minutes is 0 or 5 or 15 or 30 or 60;
    public bool ShouldLock(long elapsed)=>IdleMinutes!=0&&elapsed>=(IsIdleSetting(IdleMinutes)?IdleMinutes:30)*60000L;
    public string Inbox {get;set;}=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
    public static string Lock(string key) => key.Length==0?"":Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key),null,DataProtectionScope.CurrentUser));
    public static string Unlock(string value)=>value==""?"":Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value),null,DataProtectionScope.CurrentUser));
    public object View()=>new{Favorites,Libraries,Personal,Rating=Nexus.RatingValue(Rating),Provider,Model=ActiveModel(),CustomModel=Model,DeepSeekModel,OpenAIModel,
        Endpoint,Inbox,IdleMinutes,HasKey=Token!="",HasModelKey=ModelKey!="",HasDeepSeek=DeepSeekKey!="",HasOpenAI=OpenAIKey!=""};
}
public record NexusFile(int FileId,string Name,string Version,long Size,string Ext,int Category,string Scan,string Notes,bool Primary);
public record Requirement(int Id,string Name,string Notes,bool Optional);
public record ListedFile(string Path,long Size);
public record Node(int ModId,string Name,string Notes,bool Optional,bool External,string Url,List<NexusFile> Files,string Warning,bool Main){
    public List<Requirement> Requires {get;init;}=[];
    public string Instructions {get;init;}="";
    public string AuthorUsage {get;init;}="";
}
public record Plan(string Game,List<Node> Nodes,List<string> Warnings);
public static partial class Nexus
{
    static HttpClient Client()=>new(new HttpClientHandler{AllowAutoRedirect=false,AutomaticDecompression=System.Net.DecompressionMethods.All})
        {Timeout=TimeSpan.FromSeconds(32),MaxResponseContentBufferSize=8*1024*1024};
    static readonly HttpClient Http=Client();
    const string Base="https://api.nexusmods.com";
    public static int Number(string domain)=>domain switch{
        "dragonsdogma2"=>6234,"controlresonant"=>10317,"warhammer40000dawnofwariv"=>10934,"probablystolen"=>9791,
        "monsterhunterwilds"=>6993,"monsterhunterrise"=>4095,"phantombladezero"=>10614,"stardewvalley"=>1303,"cyberpunk2077"=>3333,
        _=>throw new InvalidOperationException("这款游戏尚未关联 Nexus Mods。")};
    public static string ModUrl(string d,int id)=>$"https://www.nexusmods.com/{d}/mods/{id}";
    static async Task<JsonElement> Call(string route,string token="",string? query=null,CancellationToken cancel=default){
        using var req=new HttpRequestMessage(query==null?HttpMethod.Get:HttpMethod.Post,Base+route);
        req.Headers.Add("Application-Name","ModDeck");
        req.Headers.Add("Application-Version","2.0.1");
        req.Headers.UserAgent.ParseAdd("ModDeck/2.0.1");
        if(token!="")req.Headers.Add("apikey",Preferences.Unlock(token));
        if(query!=null)req.Content=JsonContent.Create(new {query});
        using var res=await Http.SendAsync(req,cancel);
        if(route.EndsWith("/download-link")&&(int)res.StatusCode is 401 or 403)
            throw new BrowserAuthorizationRequired("N 站需要网页授权，请在默认浏览器确认本次下载。");
        if(!res.IsSuccessStatusCode)throw new InvalidOperationException((int)res.StatusCode switch{
            401=>"N 站密钥无效，请在设置中更新。",
            403=>"此文件需要网页授权，或当前账户无下载权限。请在 N 站确认。",
            429=>"N 站请求已达频率上限，请稍后再试。",
            _=>"Nexus Mods 请求失败 · HTTP "+(int)res.StatusCode});
        var value=await res.Content.ReadFromJsonAsync<JsonElement>(cancellationToken:cancel);
        if(value.TryGetProperty("errors",out var err))throw new InvalidOperationException("N 站查询失败 · "+err[0].GetProperty("message").GetString());
        return query==null?value:value.GetProperty("data");
    }
    public static async Task<string> Validate(string token) {
        if(token=="")throw new Exception("请先保存 N 站个人 API Key。");
        var me=await Call("/v1/users/validate.json",token);
        return me.TryGetProperty("is_premium",out var p)&&p.ValueKind==JsonValueKind.True?"已连接 Premium 账户":"已连接 Nexus Mods";
    }
    public static async Task<Uri> GetLink(string domain,int id,string token) {
        if(token=="")throw new Exception("请在网页上确认下载，或在设置中连接 Nexus Mods。");
        var data=await Call($"/v3/games/{domain}/mod-file-versions/{id}/download-link",token);
        var url=new Uri(data.GetProperty("links")[0].GetProperty("url").GetString()!);
        if(url.Scheme!="https"||!url.Host.EndsWith(".nexusmods.com",StringComparison.OrdinalIgnoreCase))throw new Exception("不是可识别的 Nexus CDN 地址，请通过网页下载。");
        return url;
    }
    static Uri AiUrl(Preferences prefs){
        if(prefs.Provider=="deepseek")return new Uri("https://api.deepseek.com/chat/completions");
        if(prefs.Provider=="openai")return new Uri("https://api.openai.com/v1/responses");
        if(!Uri.TryCreate(prefs.Endpoint.TrimEnd('/')+"/chat/completions",UriKind.Absolute,out var uri)||
            (uri.Scheme!="https"&&!(uri.Scheme=="http"&&uri.IsLoopback))||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!=""||prefs.Model.Trim()=="")
            throw new Exception("请填写兼容 Chat Completions 的 HTTPS 基础地址和模型名。本机可用 HTTP。");
        return uri;
    }
    static readonly HttpClient Writer=new(new HttpClientHandler{AllowAutoRedirect=false,AutomaticDecompression=System.Net.DecompressionMethods.All})
        {Timeout=TimeSpan.FromMinutes(3),MaxResponseContentBufferSize=2*1024*1024};
    public static async Task<string> Complete(Preferences prefs,string instructions,string input,CancellationToken cancel,HttpClient? testClient=null){
        var model=prefs.ActiveModel();
        if(model=="")throw new Exception("请先为所选服务配置密钥和模型名。");
        using var req=new HttpRequestMessage(HttpMethod.Post,AiUrl(prefs));
        var key=prefs.Provider switch{"deepseek"=>prefs.DeepSeekKey,"openai"=>prefs.OpenAIKey,_=>prefs.ModelKey};
        if(key!="")req.Headers.Authorization=new("Bearer",Preferences.Unlock(key));
        var messages=new[]{new{role="system",content=instructions},new{role="user",content=input}};
        var provider=prefs.Provider;
        req.Content=provider switch{
            "openai"=>JsonContent.Create(new{model,instructions,input,store=false}),
            "deepseek"=>JsonContent.Create(new{model,messages,thinking=new{type="disabled"}}),
            _=>JsonContent.Create(new{model,messages})
        };
        using var res=await (testClient??Writer).SendAsync(req,cancel);
        if(!res.IsSuccessStatusCode)throw new Exception("模型服务返回 HTTP "+(int)res.StatusCode+"，请检查基础地址、密钥和模型名。");
        var body=await res.Content.ReadFromJsonAsync<JsonElement>();
        string s=provider=="openai"?string.Concat(body.GetProperty("output").EnumerateArray()
            .Where(m=>m.GetProperty("type").ToString()=="message")
            .SelectMany(m=>m.GetProperty("content").EnumerateArray())
            .Where(c=>c.GetProperty("type").ToString()=="output_text").Select(c=>c.GetProperty("text").ToString()))
            :body.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()??"";
        return s;
    }
    internal static Task<JsonElement> ReadCatalog(string query,CancellationToken cancel)=>Call("/v2/graphql",query:query,cancel:cancel);

    public static string[] LocalTerms(string text){
        (string pattern,string terms)[] hints=[
            ("时钟|时间|几点","clock|time"),("视距|镜头|视野|视角","camera|FOV|zoom"),
            ("头盔|头部装备","helmet|headgear"),("负重|重量","weight|carry"),("背包|物品栏","inventory|storage"),
            ("汉化|中文|翻译","Chinese|translation"),("菜单","menu"),("前置|框架|加载器","framework|loader"),
            ("外观|服装|衣服","outfit|armor"),("光影|滤镜|色调","reshade|lighting"),("地图","map"),
            ("画质|材质|贴图","texture|HD"),("发型|头发","hair"),("天气|云层","weather|cloud"),
            ("性能|帧率|卡顿","performance|fps"),("字幕|文字|字体","font|subtitle"),("界面|血条","HUD|UI"),
            ("整理|分类|排序","sort|inventory"),("鉴定|估价","appraisal|price"),("自动施法","auto cast")
        ];
        var terms=hints.Where(x=>Regex.IsMatch(text,x.pattern)).SelectMany(x=>x.terms.Split('|')).Distinct().Take(3).ToArray();
        return terms.Length==0?[text]:terms;
    }
    public static async Task<object> Search(Game g,string text,bool ai,Preferences p){
        if(ai&&text.Trim()!=""&&p.ActiveModel()!=""&&!text.Contains("nexusmods.com",StringComparison.OrdinalIgnoreCase)&&!int.TryParse(text,out _))
            return await new Finder().Ask(g,p,text,0,CancellationToken.None);
        return await Browse(g,text,new(Rating:p.Rating));
    }
    public static string Plain(string raw,int limit=1400){
        var text=Regex.Replace(raw,@"<br\s*/?>|\[\*\]","\n",RegexOptions.IgnoreCase);
        text=System.Net.WebUtility.HtmlDecode(Regex.Replace(text,@"<[^>\n]{1,300}>|\[/?(?:img|url|color|size|font|list|b|u|quote|i|center|spoiler|s)(?:=[^\]\n]{1,400})?\]","",RegexOptions.IgnoreCase));
        text=Regex.Replace(text,@"(\s*\n\s*)+","\n",RegexOptions.NonBacktracking).Trim();
        return text.Length>limit?text[..limit]+"…":text;
    }
    static string Instructions(string raw){
        var lines=Plain(raw,60000).Split('\n');
        var indexes=new SortedSet<int>();
        for(int i=0;i<lines.Length;i++){
            if(!Regex.IsMatch(lines[i],@"\b(installation|install|installing|conflicts?|incompatible|requires?|requirements?|dependencies|manual|not compatible)\b|安装|依赖|前置|冲突|不兼容",RegexOptions.IgnoreCase))continue;
            for(int j=i;j<Math.Min(i+4,lines.Length);j++)indexes.Add(j);
        }
        return Plain(string.Join("\n",indexes.Select(i=>lines[i])),2600);
    }
    public static async Task<Dictionary<int,List<ListedFile>>> Index(Game game,List<(Node node,NexusFile file)> items){
        var result=new Dictionary<int,List<ListedFile>>();
        foreach(var part in items.Chunk(4)){
            string query="{"+string.Join(" ",part.Select(x=>"f"+x.file.FileId+":modFileContents(filter:{gameId:{op:EQUALS,value:"+Number(game.Rule.Nexus)+"},modId:{op:EQUALS,value:"+x.node.ModId+"},fileId:{op:EQUALS,value:"+x.file.FileId+"}},count:100){totalCount nodes{filePath fileSize}}"))+"}";
            try{
                var data=await Call("/v2/graphql",query:query);
                foreach(var (_,file) in part){
                    var fields=data.GetProperty("f"+file.FileId);
                    var rows=fields.GetProperty("nodes");
                    if(rows.GetArrayLength()==0||rows.GetArrayLength()!=fields.GetProperty("totalCount").GetInt32())continue;
                    result[file.FileId]=rows.EnumerateArray().Select(x=>new ListedFile(x.GetProperty("filePath").ToString().Replace('\\','/'),long.Parse(x.GetProperty("fileSize").ToString()))).ToList();
                }
            }catch(Exception e)when(e is not OutOfMemoryException){
                // Never claim verification if the optional file index is unavailable.
            }
        }
        return result;
    }
    public static async Task<Plan> Resolve(Game game,int mod,bool includeRated=true){
        string domain=game.Rule.Nexus; int gameId=Number(domain);
        if(mod<=0)throw new Exception("N 站编号无效。");
        var warnings=new List<string>();var nodes=new List<Node>();var seen=new HashSet<int>();
        async Task Visit(int id,string name,string notes,int depth,bool optional){
            if(!seen.Add(id)){
                var index=nodes.FindIndex(x=>x.ModId==id&&!x.External);
                if(index>=0&&!optional)nodes[index]=nodes[index] with{Optional=false,Notes=notes};
                if(index<0) warnings.Add("循环引用 · "+name);
                return;
            }
            if(depth>5||seen.Count>16){warnings.Add("依赖链较长，请手动核对 "+name);return;}
            string args=$"(gameId:{gameId},modId:{id})";
            string query="{mod"+args+@"{name description status adultContent modRequirements{dlcRequirements{__typename} nexusRequirements(count:30){totalCount nodes{modId modName gameId notes externalRequirement url}}}}
                modFiles"+args+"{fileId name version categoryId sizeInBytes detectedFileExtension primary description scannedV2}}";
            JsonElement data;
            try{ data=await Call("/v2/graphql",query:query); }
            catch(Exception)when(depth>0){ nodes.Add(new(id,name,notes,optional,false,ModUrl(domain,id),[],"查询失败，需手动核实文件和前置。",false));return;}
            var item=data.GetProperty("mod");
            if(item.ValueKind!=JsonValueKind.Object||item.GetProperty("status").ToString()!="published"){
                warnings.Add("公开接口未返回已发布的记录 · "+name);return;
            }
            if(!includeRated&&Rated(item)){
                warnings.Add("已按当前分级筛选隐藏 · "+name+"。可从「发现模组」调整分级筛选。");return;
            }
            name=item.GetProperty("name").ToString();
            var req=item.GetProperty("modRequirements");
            var requirements=new List<Requirement>();
            string warn="";
            if(req.ValueKind==JsonValueKind.Object){
                if(req.GetProperty("dlcRequirements") is {ValueKind:JsonValueKind.Array} dlcs && dlcs.GetArrayLength()>0)warnings.Add(name+" 需要 DLC，请在作者页面确认。");
                var list=req.GetProperty("nexusRequirements");
                if(list.ValueKind==JsonValueKind.Object){
                    if(list.GetProperty("totalCount").GetInt32()>30)warnings.Add(name+" 的前置超过 30 项，请查看原页。");
                    foreach(var r in list.GetProperty("nodes").EnumerateArray()){
                        var title=r.GetProperty("modName").ToString();
                        var desc=r.GetProperty("notes").ToString();
                        var opt=optional||Regex.IsMatch(desc,@"\boptional\b|not required|可选|非必需",RegexOptions.IgnoreCase);
                        bool external=r.GetProperty("externalRequirement").ValueKind==JsonValueKind.True||r.GetProperty("gameId").ToString()!=gameId.ToString();
                        requirements.Add(new(!external&&int.TryParse(r.GetProperty("modId").ToString(),out var reqId)?reqId:0,title,Plain(desc,400),opt));
                        if(r.GetProperty("externalRequirement").ValueKind==JsonValueKind.True||r.GetProperty("gameId").ToString()!=gameId.ToString()||!int.TryParse(r.GetProperty("modId").ToString(),out var child)){
                            nodes.Add(new(0,title,desc,opt,true,r.GetProperty("url").ToString(),[],"站外或跨游戏依赖，请在作者页面核对。",false));
                        }else if(opt && !seen.Contains(child)&&!nodes.Any(n=>n.ModId==child)){
                            nodes.Add(new(child,title,desc,true,false,ModUrl(domain,child),[],"可按需加入。",false));
                        }else if(!opt)await Visit(child,title,desc,depth+1,false);
                    }
                }
            }else warn="未提供结构化前置，请查看作者说明。";
            var files=new List<NexusFile>();
            foreach(var f in data.GetProperty("modFiles").EnumerateArray()){
                int category=f.GetProperty("categoryId").GetInt32();
                if(category is not (1 or 2 or 3 or 6))continue;
                long.TryParse(f.GetProperty("sizeInBytes").ToString(),out long size);
                files.Add(new(f.GetProperty("fileId").GetInt32(),f.GetProperty("name").ToString(),f.GetProperty("version").ToString(),size,
                    f.GetProperty("detectedFileExtension").ToString(),category,f.GetProperty("scannedV2").ToString(),f.GetProperty("description").ToString(),f.GetProperty("primary").ToString()=="1"));
            }
            if(files.Count==0)warn="没有当前可选文件，请打开作者页面。";
            if(domain=="dragonsdogma2"&&id==1)warn="外部管理工具，需按作者指引单独设置。";
            nodes.RemoveAll(n=>n.Optional&&n.ModId==id);
            nodes.Add(new(id,name,notes,optional,false,ModUrl(domain,id),files.OrderBy(f=>f.Category).ThenByDescending(f=>f.Primary).ThenByDescending(f=>f.FileId).ToList(),warn,depth==0){
                Requires=requirements,Instructions=Instructions(item.GetProperty("description").ToString()),
                AuthorUsage=UsageExcerpt(item.GetProperty("description").ToString())});
        }
        await Visit(mod,"#"+mod,"",0,false);
        return new(game.Id,nodes,warnings);
    }
    public static Plan Include(Plan original,Plan optional,int id){
        var selected=original.Nodes.Single(n=>n.Optional&&!n.External&&n.ModId==id);
        if(original.Game!=optional.Game||!optional.Nodes.Any(n=>n.Main&&n.ModId==id))throw new Exception("此可选项无法获取。");
        var part=optional.Nodes.Select(n=>n.Main?n with{Main=false,Optional=false,Notes=selected.Notes}:n).ToList();
        var nodes=original.Nodes.Where(n=>!n.Optional||!part.Any(p=>p.ModId==n.ModId&&n.ModId>0)).ToList();
        var extra=part.Where(n=>n.ModId==0||nodes.All(x=>x.ModId!=n.ModId)).ToList();
        nodes.InsertRange(Math.Max(0,nodes.FindIndex(n=>n.Main)),extra);
        return new(original.Game,nodes,original.Warnings.Concat(optional.Warnings).Distinct().ToList());
    }
}
