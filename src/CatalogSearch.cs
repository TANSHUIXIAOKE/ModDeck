namespace ModDeck;

// Visibility and installation eligibility are separate decisions. Only published
// metadata is returned here. The queue and installer independently validate files.
public record SearchOptions(int Page=1,string Scope="all",string Order="best",string Rating="all");
public record SearchResult(string[] Terms,List<JsonElement> Matches,int Page,int Pages,int Total,int Hidden,string Link="",string Notice=""){
    public List<JsonElement> ExactTitles {get;init;}=[];
}
public static partial class Nexus
{
    const int PageSize=24;
    const string ResultFields="modId gameId name version author downloads summary thumbnailUrl adultContent status";
    public static string[] QueryTerms(string original,string scope){
        if(original=="")return [];
        if(scope is "author" or "title" or "description")return [original];
        return new[]{original}.Concat(LocalTerms(original)).Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToArray();
    }
    internal static string Conditions(string[] terms,string scope){
        var fields=new List<string>();
        foreach(var term in terms){
            var key=JsonSerializer.Serialize(term);
            if(scope is "all" or "title"){
                fields.Add("{name:{op:WILDCARD,value:"+key+"}}");
                if(scope=="all")fields.Add("{nameStemmed:{op:MATCHES,value:"+key+"}}");
            }
            if(scope is "all" or "description")fields.Add("{description:{op:MATCHES,value:"+key+"}}");
            if(scope=="author"||scope=="all"&&term==terms[0]){
                fields.Add("{author:{op:WILDCARD,value:"+key+"}}");
                fields.Add("{uploader:{op:WILDCARD,value:"+key+"}}");
            }
        }
        return fields.Count==0?"":",filter:[{op:OR,filter:["+string.Join(",",fields)+"]}]";
    }
    public static string RatingValue(string value)=>value is "standard" or "adult"?value:"all";
    internal static string Published(string domain,string rating)=>
        "gameDomainName:{op:EQUALS,value:"+JsonSerializer.Serialize(domain)+"},status:{value:\"published\",op:EQUALS}"+
        (RatingValue(rating) switch{"standard"=>",adultContent:{op:EQUALS,value:false}","adult"=>",adultContent:{op:EQUALS,value:true}",_=>""});
    internal static bool Rated(JsonElement mod)=>mod.TryGetProperty("adultContent",out var restricted)&&restricted.ValueKind==JsonValueKind.True;
    internal static bool Visible(JsonElement mod,string rating)=>rating switch{"standard"=>!Rated(mod),"adult"=>Rated(mod),_=>true};
    static bool PublicResult(JsonElement item,int gameId)=>item.ValueKind==JsonValueKind.Object&&
        item.GetProperty("gameId").GetInt32()==gameId&&item.GetProperty("status").ToString()=="published";
    public static async Task<SearchResult> Browse(Game game,string input,SearchOptions options,CancellationToken cancel=default,
        Func<string,CancellationToken,Task<JsonElement>>? read=null){
        var d=game.Rule.Nexus;
        int number=Number(d);
        read??=ReadCatalog;
        string text=input.Trim();
        if(text.Length>2048)throw new InvalidDataException("链接过长，请粘贴模组详情页或编号。");
        var pageUrl=Regex.Match(text,@"^(?:https?://)?(?:www\.)?nexusmods\.com/(?:games/)?([a-z0-9-]+)/mods/([0-9]+)/?(?:[?#].*)?$",RegexOptions.IgnoreCase);
        if(pageUrl.Success&&!d.Equals(pageUrl.Groups[1].Value,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("链接属于另一款游戏，请切换游戏后重试。");
        if(pageUrl.Success)text=pageUrl.Groups[2].Value;
        else if(Regex.IsMatch(text,@"https?://|nexusmods\.com/|\b(?:token|apikey|expires|key)=",RegexOptions.IgnoreCase))
            throw new InvalidDataException("请粘贴 N 站模组详情页。临时下载链接请使用「N 站直下」。");
        if(text.Length>350)throw new InvalidDataException("请缩短搜索内容。");
        var numeric=Regex.Match(text,@"^(?:#\s*|mod\s*#?\s*)?(\d+)$",RegexOptions.IgnoreCase);
        if(numeric.Success){
            if(!int.TryParse(numeric.Groups[1].Value,out int id)||id<=0)throw new InvalidDataException("模组编号不正确。");
            string link=ModUrl(d,id);
            SearchResult Missing(string why,int hidden=0)=>new([],[],1,1,0,hidden,link,why);
            JsonElement data;
            try{data=await read($"{{mod(gameId:{number},modId:{id}){{{ResultFields}}}}}",cancel);}
            catch(Exception e)when(!cancel.IsCancellationRequested&&e is InvalidOperationException or System.Net.Http.HttpRequestException){
                return Missing("公开接口暂时无法读取这条记录，可打开 N 站原页核对。");
            }
            if(!data.TryGetProperty("mod",out var mod)||!PublicResult(mod,number)||mod.GetProperty("modId").GetInt32()!=id)
                return Missing("公开接口没有返回此模组的已发布记录。请在 N 站原页检查游戏、访问权限和发布状态。");
            if(!Visible(mod,options.Rating))return Missing("这个模组不在当前所选分级内。",1);
            return new([], [mod],1,1,1,0,link);
        }
        var scope=options.Scope is "title" or "description" or "author"?options.Scope:"all";
        var terms=QueryTerms(text,scope);
        string sort=options.Order switch{"updated"=>"updatedAt","new"=>"createdAt","popular"=>"downloads","endorsed"=>"endorsements",_=>text==""?"downloads":"relevance"};
        int page=Math.Clamp(options.Page,1,1000000);
        string parts=Conditions(terms,scope);
        if(text==""&&options.Order=="best")parts+=",createdAt:{op:GTE,value:\""+DateTimeOffset.UtcNow.AddDays(-30).ToUnixTimeSeconds()+"\"}";
        string predicate=Published(d,options.Rating)+parts;
        string query="{result:mods(filter:{"+predicate+"},count:"+PageSize+",offset:"+((page-1)*PageSize)+",sort:[{"+sort+":{direction:DESC}}]){totalCount nodes{"+ResultFields+"}}";
        // A common word in descriptions can bury an exact title. Offer direct
        // lookups separately, preserving the server's page size and offsets.
        if(page==1&&sort=="relevance"&&scope=="all"&&terms.Length>0)
            query+=" titles:mods(filter:{"+Published(d,options.Rating)+Conditions(terms,"title")+"},count:24,sort:[{relevance:{direction:DESC}}]){nodes{modId name status gameId adultContent}}";
        if(RatingValue(options.Rating)!="all")query+=" hidden:mods(filter:{"+Published(d,options.Rating=="adult"?"standard":"adult")+parts+"},count:1){totalCount}";
        var json=await read(query+"}",cancel);
        var result=json.GetProperty("result");
        var rows=result.GetProperty("nodes").EnumerateArray().Where(x=>PublicResult(x,number)&&Visible(x,options.Rating))
            .DistinctBy(x=>x.GetProperty("modId").GetInt32()).ToList();
        if(sort=="relevance"&&text.Length>0)rows=rows.OrderByDescending(x=>x.GetProperty("name").ToString().Equals(text,StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(x=>x.GetProperty("name").ToString().Contains(text,StringComparison.OrdinalIgnoreCase)).ToList();
        int total=result.GetProperty("totalCount").GetInt32();
        int hidden=json.TryGetProperty("hidden",out var extra)?extra.GetProperty("totalCount").GetInt32():0;
        int pages=Math.Max(1,(total+PageSize-1)/PageSize);
        var exact=new List<JsonElement>();
        if(json.TryGetProperty("titles",out var titles))
            exact=titles.GetProperty("nodes").EnumerateArray().Where(x=>PublicResult(x,number)&&Visible(x,options.Rating)&&
                terms.Contains(x.GetProperty("name").ToString(),StringComparer.OrdinalIgnoreCase)&&
                rows.All(m=>m.GetProperty("modId").GetInt32()!=x.GetProperty("modId").GetInt32())).Take(4).ToList();
        return new(terms,rows,page,pages,total,hidden,Notice:rows.Count==0&&total>0?"此页已无结果，请返回上一页。":""){ExactTitles=exact};
    }
}
