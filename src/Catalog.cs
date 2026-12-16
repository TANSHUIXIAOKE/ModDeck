global using System.IO;
global using System.Text.Json;
global using System.Text.RegularExpressions;
global using System.Diagnostics;
global using System.Text;
namespace ModDeck;

public record Rule(string Title, string Method, string Label, string Folder, string Formats, string Tips, string Reference,
                  string Nexus = "", bool Workshop = false, string ProcessName = "", string Loader = "", string LoaderUrl = "");
public record Offer(string Game, string Name, string Description, string Source, string Url, string Filename = "", string Hash = "", string GitId = "", string Icon = "Package");
public static class Catalog
{
    public const string DD = "2054970", Wilds = "2246340", Beta = "3065170", Dawn = "2272360", Control = "3669870", Pawn = "4348910", Go = "1264970";
    const string RE = "https://github.com/praydog/REFramework/releases";
    const string CR = "https://github.com/Nnamllit1/Control-Resonant-Mod-Loader";
    public static string Store(string id) => $"https://store.steampowered.com/app/{id}/";
    public static string Workshop(string id) => $"https://steamcommunity.com/app/{id}/workshop/";
    public static string Nexus(Rule r) => $"https://www.nexusmods.com/{r.Nexus}";
    public static bool Tool(string id) => id is "431960" or "993090";
    static Rule Subscription(string id,string title,string info) => new(title,"workshop","创意工坊","","",info,Workshop(id),"",true);
    public static Rule For(string id, string fallback) => id switch {
        DD => new("龙之信条 2","lua","REFramework","reframework/autorun",".lua / 压缩包",
            "支持 REFramework 的 autorun、data 和 fonts 文件，以及 N 站 #8 的框架主文件。脚本可在游戏中执行代码。先核对 Capcom 协议、脚本来源与游戏版本，备份存档。请勿修改原程序或用于在线互动。仅检测框架文件，无法判断其版本和兼容性。",
            "https://store.steampowered.com/eula/2054970_eula_0","dragonsdogma2",false,"DD2","REFramework",RE),
        Beta => new("怪物猎人：荒野","read","测试版 · 只读","","",
            "这是独立的 Ascendance 测试客户端。与正式版的程序和版本不同，禁止在本应用内混装。仅查看安装信息、打开目录和访问 Steam，不写入测试目录。",Store(Beta)),
        Wilds => new("怪物猎人：荒野","read","联机保护","","",
            "正式版与测试版分开管理。考虑联机和许可限制，本应用只查看信息，不安装脚本或修改程序。请核对当前游戏公告与协议。",
            "https://store.steampowered.com/eula/2246340_eula_0","monsterhunterwilds"),
        Dawn => new("战锤 40K：战争黎明 IV","lang","语言包 / BepInEx","Lang",".lang / 压缩包",
            "支持新 .lang 文件及 plugins 目录结构的插件。插件需先按 N 站 #2 安装 BepInEx 并运行一次。现有语言文件一律保留。安装后在游戏设置的文本语言中选择。版本更新后请重新核对译包，不处理联机逻辑或原始资源。",
            "https://www.nexusmods.com/warhammer40000dawnofwariv/mods/8","warhammer40000dawnofwariv",false,"DawnOfWar4"),
        Pawn => new("深空当铺：可能是偷的","pawn","本地包 / 工坊","Mods","ZIP / 7Z / RAR",
            "仅导入含 manifest.xml 的单个已编译模组包。游戏内仍需审批、启用并核对依赖。DLL 可执行代码，请先确认来源。工坊已订阅项目由 Steam 更新，避免重复安装。",
            "https://probablystolenguide.com/zh-hans/guides/mod-installation/","probablystolen",true,"Probably Stolen"),
        Control => new("控制：共振","crml","CRML / crmods","crml/mods","ZIP / 7Z / RAR",
            "支持 CRML 的 mod.ini + .wasm 包，或专用 DLL Mod Loader 的 crmods 结构。请先按作者说明安装适配游戏版本的加载器。不要混用其他加载器，不接管根目录 DLL。",
            CR+"/blob/main/docs/installation.md","controlresonant",false,"CONTROLResonant","CRML",CR+"/releases"),
        Go => Subscription(id,"围棋征服","教程与棋谱等内容在 Steam 创意工坊订阅，由 Steam 管理更新。请在游戏内查看，不要手动修改订阅目录。"),
        "431960" => Subscription(id,"壁纸引擎","壁纸在创意工坊订阅。请通过 Wallpaper Engine 选择壁纸，在 Steam 中管理订阅。这里只读取本机已下载的项目。"),
        "993090" => new("Lossless Scaling","read","辅助工具","","","独立缩放工具，在其自身界面设置。不作为游戏模组安装目标。",Store(id)),
        "646570" => Subscription(id,"杀戮尖塔","通过 Steam 订阅并选择带模组启动。核对 ModTheSpire、BaseMod 和作者要求的加载顺序。"),
        "294100" => Subscription(id,"环世界","在游戏内的模组界面启用，核对游戏版本、前置和加载顺序。"),
        "322330" => Subscription(id,"饥荒联机版","客户端和服务器模组分别管理。订阅后请在游戏中检查服务器要求。"),
        "838350" => Subscription(id,"太吾绘卷","订阅后在游戏中确认版本和依赖，切换前备份存档。"),
        "413150" => new("星露谷物语","smapi","SMAPI","Mods","ZIP / 7Z / RAR","导入包含 manifest.json 的单个 SMAPI 模组。核对前置与版本，通过 SMAPI 启动。不要覆盖 Content 目录。","https://stardewvalleywiki.com/Modding:Player_Guide/Getting_Started","stardewvalley",false,"StardewModdingAPI","SMAPI","https://smapi.io/"),
        "1091500" => new("赛博朋克 2077","archive","Archive","archive/pc/mod",".archive / .zip","仅支持独立的传统 .archive 文件。REDmod、脚本和插件需要不同的部署方式，请参阅作者说明。","https://wiki.redmodding.org/cyberpunk-2077-modding/for-mod-users/users-modding-cyberpunk-2077","cyberpunk2077",false,"Cyberpunk2077"),
        _ => new(fallback,"read","仅查看","","","尚未核实此游戏的安装规则。暂不向游戏写入文件。请查看 Steam 商店的功能说明和开发者公告。",Store(id))
    };
    public static bool Ready(Rule r,string path) => r.Method switch {
        "lua" => File.Exists(Path.Combine(path,"dinput8.dll")),
        "crml" => File.Exists(Path.Combine(path,"xinput1_4.dll")) && Directory.Exists(Path.Combine(path,"crml")),
        "smapi" => File.Exists(Path.Combine(path,"StardewModdingAPI.exe")),
        _ => true
    };
    const string Git="https://github.com/Zharay/DD2-LUAModFixes";
    static Offer Lua(string title,string desc,string file,string sha,string hash,string icon) =>
        new(DD,title,desc,"GitHub",Git+"/blob/187b8b6160c58f724c97fa07bd9bcb7a627ee516/reframework/autorun/"+file+".lua",file+".lua",hash,sha,icon);

    public static readonly Offer[] Offers = [
        Lua("冒险时钟","在画面上显示游戏时间，可调整文字尺寸。Hotkeys 与 XYZApi 为可选项。","Clock","aac2f28f7b8bd21c60392be5085259ad90e20645","CACC327EAD4F3F4EB825C0D3355A7AF0BF38B197A51706F628DF3A35FA1208B8","Clock3"),
        Lua("云层控制","调整天空云层效果。需要 REFramework，请先核对脚本与当前版本。","DD2Clouds_Controls","1db4b4eaafc7c218600bf174b0dce0e804613b3d","4DEEC8D54C20A7DB088667EEE67B51997EFD9F39615259793D25AA04AA265D64","CloudSun"),
        Lua("滚轮调整视距","调节第三人称镜头距离。还需要 _ScriptCore 的 Hotkeys 1.3.54 或更高版本。","MouseWheelCameraDistance","f59b93c79517e6f2e72f9a1c17807c630223041d","F08CB2EE4A843EBF871BAFD596B555D8A1CE0C9B7E2CB70D906B6CB5B801153D","Camera"),
        Lua("非战斗时隐藏头盔","在探索时显示角色面容。还需要 Hotkeys 模块。","HideHelmetsOutofCombat","65cec92c8868cfb5a77bcbbe647506d1cc2fedb5","73EB6F556C0E216F1A4FACA99A55EFCFAEB6B8C3E43618A188BE2570C607EF2C","VenetianMask"),
        new(Pawn,"好好记账","显示信用点收支并在日历中查看交易流水，需在游戏内审批。","Steam 创意工坊","https://steamcommunity.com/sharedfiles/filedetails/?id=3832110492",Icon:"BookOpen"),
        new(Pawn,"自由聊天与议价","扩展和顾客交谈、议价与交换物品的方式。请核对作者说明。","Steam 创意工坊","https://steamcommunity.com/sharedfiles/filedetails/?id=3829066775",Icon:"MessagesSquare"),
        new(Dawn,"匈牙利语语言包","补充界面与战役字幕。下载 ZIP 后可导入独立的 hu-HU.lang 文件。","Nexus Mods","https://www.nexusmods.com/warhammer40000dawnofwariv/mods/8",Icon:"Languages"),
        new(Control,"CRML 加载器","查看社区加载器的版本、安装步骤与兼容性说明。仅手动安装加载器。","GitHub",CR+"/releases",Icon:"Layers"),
        new(DD,"REFramework","查看 RE 引擎框架的适用游戏和发行记录。请自行核对许可与版本。","GitHub",RE,Icon:"Layers"),
        new(Go,"围棋研习室","浏览社区课程和棋局，通过 Steam 订阅感兴趣的内容。","Steam 创意工坊",Workshop(Go),Icon:"GraduationCap")
    ];
}
