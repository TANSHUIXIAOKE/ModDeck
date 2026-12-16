using System.Net.Http;
using System.Net.Http.Json;

namespace ModDeck;

internal record CatalogQuery(string? Domain,string[]? Terms,int[]? Ids,bool More=false);

// Responses and Chat Completions use different tool and streaming envelopes.
// The optional second tool can nominate one current search result. It has no
// access to the filesystem, the downloader, URLs, credentials or installation.
public static partial class Nexus
{
    const string ToolName="search_nexus";
    const string PrepareName="prepare_install";
    static object PrepareTool(bool open){
        const string description="将本轮已查到的一个主模组交给 ModDeck 核对前置、下载和准备安装。仅在用户明确委托且目标明确时调用。若候选有歧义、用户只咨询或要求先确认，请回复文字和卡片。";
        var parameters=new{
            type="object",additionalProperties=false,required=new[]{"card","reason"},
            properties=new{
                card=new{type="integer",minimum=1,description="本轮 search_nexus 候选的卡片序号。例如 [[3]] 填 3。不要填 N 站模组编号。"},
                reason=new{type="string",description="简短说明选中这款的原因和关键限制，直接对用户说。不要声称已下载或安装。"}
            }
        };
        return open?new{type="function",name=PrepareName,description,parameters,strict=false}:
            new{type="function",function=new{name=PrepareName,description,parameters}};
    }
    static object CatalogTool(bool open){
        const string description="按需查找 Nexus Mods 候选，或按编号读取公开作者说明、前置和可用文件。只在需要实际查证时调用。每次只查一款游戏。";
        var parameters=new {
            type="object",additionalProperties=false,
            properties=new {
                domain=new{type="string",description="所谈游戏的 N 站英文域名标识。沿用当前游戏可留空。"},
                terms=new{type="array",items=new{type="string"},description="按功能找模组时使用 1 至 3 个英文短语，覆盖实现方式和作者常用说法。不要传入聊天原文、隐私信息。"},
                ids=new{type="array",items=new{type="integer"},description="核实指定 N 站模组时填写模组编号，最多 4 个。"},
                more=new{type="boolean",description="想换一批时为 true，排除已展示的模组。"}
            }
        };
        return open?new{type="function",name=ToolName,description,parameters,strict=false}:
            new{type="function",function=new{name=ToolName,description,parameters}};
    }
    sealed class ToolCall {
        public string Id="",Name="";
        public StringBuilder Arguments=new();
    }
    sealed class Completion(Action<string>? onText){
        public readonly StringBuilder Text=new();
        public readonly SortedDictionary<int,ToolCall> Calls=[];
        public readonly List<object> Outputs=[];
        readonly Stopwatch elapsed=Stopwatch.StartNew();
        static string Get(JsonElement item,string name)=>item.TryGetProperty(name,out var value)?value.ToString():"";
        void Add(string text){
            if(text.Length==0)return;
            if(text.Length+Text.Length>64000)throw new InvalidDataException("回复太长，可以把问题分开聊。");
            bool first=Text.Length==0;
            Text.Append(text);
            if(onText!=null&&(first||elapsed.ElapsedMilliseconds>=65)){onText(Text.ToString());elapsed.Restart();}
        }
        public void Read(JsonElement data,bool open){
            if(data.TryGetProperty("error",out _))throw new InvalidDataException("模型服务中断了回复，请重试。");
            if(open){
                var type=Get(data,"type");
                if(type=="response.output_text.delta"){Add(Get(data,"delta"));return;}
                if(type is "response.failed" or "response.incomplete" or "error")throw new InvalidDataException("回复没有完成，请重试。");
                if(type=="response.completed")data=data.GetProperty("response");
                if(!data.TryGetProperty("output",out var output))return;
                bool streamed=Text.Length>0;
                foreach(var item in output.EnumerateArray()){
                    Outputs.Add(item.Clone());
                    if(Get(item,"type")=="function_call"){
                        var call=new ToolCall{Id=Get(item,"call_id"),Name=Get(item,"name")};
                        call.Arguments.Append(Get(item,"arguments"));Calls[Calls.Count]=call;
                    }else if(!streamed&&Get(item,"type")=="message"){
                        foreach(var part in item.GetProperty("content").EnumerateArray())
                            Add(Get(part,"type")=="refusal"?Get(part,"refusal"):Get(part,"text"));
                    }
                }
                return;
            }
            var choices=data.GetProperty("choices");
            if(choices.GetArrayLength()==0)return;
            var choice=choices[0];
            var msg=choice.TryGetProperty("delta",out var delta)?delta:choice.GetProperty("message");
            Add(Get(msg,"content"));
            if(!msg.TryGetProperty("tool_calls",out var calls)||calls.ValueKind!=JsonValueKind.Array)return;
            int ordinal=0;
            foreach(var part in calls.EnumerateArray()){
                var index=part.TryGetProperty("index",out var pos)?pos.GetInt32():ordinal;
                if(!Calls.TryGetValue(index,out var call))Calls[index]=call=new ToolCall();
                if(Get(part,"id") is {Length:>0} id)call.Id=id;
                if(part.TryGetProperty("function",out var fun)){
                    if(Get(fun,"name") is {Length:>0} name)call.Name=name;
                    call.Arguments.Append(Get(fun,"arguments"));
                }
                ordinal++;
            }
        }
    }
    static async Task<Completion> ReadAnswer(HttpResponseMessage response,bool open,Action<string>? onText,CancellationToken cancel){
        var result=new Completion(onText);
        if(response.Content.Headers.ContentType?.MediaType=="text/event-stream"){
            using var reader=new StreamReader(await response.Content.ReadAsStreamAsync(cancel));
            int total=0;bool ended=false;
            while(await reader.ReadLineAsync(cancel) is string line){
                if((total+=line.Length)>4*1024*1024)throw new InvalidDataException("响应过大，请缩短消息后重试。");
                if(!line.StartsWith("data:",StringComparison.Ordinal))continue;
                var payload=line[5..].Trim();
                if(payload=="[DONE]"){ended=true;break;}
                if(payload=="")continue;
                using var doc=JsonDocument.Parse(payload);
                var ev=doc.RootElement;
                result.Read(ev,open);
                if(open&&ev.TryGetProperty("type",out var kind)&&kind.GetString()=="response.completed"){ended=true;break;}
                if(!open&&ev.TryGetProperty("choices",out var choices)&&choices.GetArrayLength()>0&&
                   choices[0].TryGetProperty("finish_reason",out var finish)&&finish.ValueKind==JsonValueKind.String)ended=true;
            }
            if(!ended)throw new InvalidDataException("回复途中断开了，可以重试。");
        }else{
            await response.Content.LoadIntoBufferAsync(2*1024*1024);
            result.Read(await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken:cancel),open);
        }
        return result;
    }
    internal static async Task<string> Converse(Preferences prefs,string instructions,List<object> messages,
        Func<CatalogQuery,Task<string>>? lookup,Action<string>? onText,CancellationToken cancel,HttpClient? testClient,
        Func<int,bool>? nominate=null){
        bool open=prefs.Provider=="openai";
        var key=prefs.Provider switch{"deepseek"=>prefs.DeepSeekKey,"openai"=>prefs.OpenAIKey,_=>prefs.ModelKey};
        string model=prefs.ActiveModel();
        if(!open)messages.Insert(0,new{role="system",content=instructions});
        bool basic=false;
        int uses=0;
        while(true){
            cancel.ThrowIfCancellationRequested();
            bool search=lookup!=null&&uses<2&&!basic;
            bool canChoose=nominate!=null&&uses>0&&!basic;
            bool tools=search||canChoose;
            var body=new Dictionary<string,object>{{"model",model},{"stream",!basic},{open?"input":"messages",messages}};
            if(open){
                body["instructions"]=instructions;
                body["store"]=false;
                if(tools){body["parallel_tool_calls"]=false;body["include"]=new[]{"reasoning.encrypted_content"};}
            }else if(prefs.Provider=="deepseek")body["thinking"]=new{type="disabled"};
            if(tools){
                var definitions=new List<object>();
                if(search)definitions.Add(CatalogTool(open));
                if(canChoose)definitions.Add(PrepareTool(open));
                body["tools"]=definitions;
            }
            using var req=new HttpRequestMessage(HttpMethod.Post,AiUrl(prefs)){Content=JsonContent.Create(body)};
            if(key!="")req.Headers.Authorization=new("Bearer",Preferences.Unlock(key));
            using var res=await (testClient??Writer).SendAsync(req,HttpCompletionOption.ResponseHeadersRead,cancel);
            if(!res.IsSuccessStatusCode){
                if(!basic&&uses==0&&prefs.Provider=="custom"&&(int)res.StatusCode is 400 or 422){
                    basic=true;
                    messages[0]=new{role="system",content=instructions+"\n这次没有联网工具。按普通对话回答，不声称已查询。"};
                    continue;
                }
                throw new InvalidOperationException("模型服务返回 HTTP "+(int)res.StatusCode+"，请检查连接、密钥和模型名。");
            }
            Completion part;
            try{part=await ReadAnswer(res,open,onText,cancel);}
            catch(Exception e)when(e is JsonException or KeyNotFoundException or InvalidOperationException){
                throw new InvalidDataException("没能读出这次回复，请检查模型接口或重试。");
            }
            if(part.Calls.Count==0){
                var answer=part.Text.ToString().Trim();
                return answer.Length>0?answer:throw new InvalidDataException("没有收到回复，请重试。");
            }
            if(!tools||part.Calls.Count>6)throw new InvalidDataException("本轮工具请求无法执行。");
            if(part.Calls.Values.Any(c=>c.Name==PrepareName)){
                if(!canChoose||part.Calls.Count!=1)throw new InvalidDataException("请先核实一个明确的模组，再继续下载。");
                var payload=part.Calls.Values.Single().Arguments.ToString();
                if(payload.Length>2048)throw new InvalidDataException("选择的模组信息过长。");
                try{
                    using var doc=JsonDocument.Parse(payload);
                    var root=doc.RootElement;
                    if(root.ValueKind==JsonValueKind.Object&&root.EnumerateObject().Count()==2&&
                       root.TryGetProperty("card",out var number)&&number.ValueKind==JsonValueKind.Number&&number.TryGetInt32(out int n)&&
                       root.TryGetProperty("reason",out var reason)&&reason.ValueKind==JsonValueKind.String&&
                       reason.GetString()?.Trim() is {Length:>0 and <=600} why&&nominate!(n))return why;
                }catch(JsonException){}
                return "这次没有选出能核实的安装目标，已停止自动下载。可以指定游戏和模组名再试。";
            }
            if(!search)throw new InvalidDataException("本次检索已结束，请缩小范围后再试。");
            if(open)messages.AddRange(part.Outputs);
            else messages.Add(new{role="assistant",content=part.Text.ToString(),
                tool_calls=part.Calls.Values.Select(x=>new{id=x.Id,type="function",function=new{name=x.Name,arguments=x.Arguments.ToString()}}).ToArray()});
            foreach(var call in part.Calls.Values){
                cancel.ThrowIfCancellationRequested();
                string output="该工具不可用，请用当前资料回答。";
                if(++uses<=2&&call.Name==ToolName&&call.Arguments.Length<=2048){
                    CatalogQuery? query=null;
                    try{query=JsonSerializer.Deserialize<CatalogQuery>(call.Arguments.ToString(),Storage.Json);}catch(JsonException){}
                    if(query!=null)output=await lookup!(query);
                }
                messages.Add(open?new{type="function_call_output",call_id=call.Id,output}:
                    new{role="tool",tool_call_id=call.Id,content=output});
            }
        }
    }
}
