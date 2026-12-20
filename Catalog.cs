using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Globalization;

namespace BossArchive;

#pragma warning disable CS0649
internal sealed class Event
{
    public string id,boss,map,source,ns,es,tag;
    public int n;
    public long start,end;
    public int? count;
    public bool dayOnly;
    public Rules normal,elite;
    public bool HasRules=>normal!=null && elite!=null;
    public string RuleLabel=>HasRules?"Event rules":"Map only";
    public Rules RulesFor(bool hard)=>HasRules?(hard?elite:normal):null;
    public static bool Matches(Event entry,string boss,string map)=>entry!=null && !string.IsNullOrEmpty(map) &&
        string.Equals(entry.map,map,StringComparison.OrdinalIgnoreCase) &&
        string.Equals(entry.boss,boss,StringComparison.OrdinalIgnoreCase);
    public DateTime LocalStart => DateTimeOffset.FromUnixTimeMilliseconds(start).LocalDateTime;
    public string Title => char.ToUpperInvariant(boss[0])+boss.Substring(1)+(n>0?" #"+n:" · "+tag);
    public string MapName => map switch {
        "Tutorial"=>"Monkey Meadow","KartsNDarts"=>"Karts 'n' Darts","AdorasTemple"=>"Adora's Temple",
        "ThreeMinesAround"=>"Three Mines 'Round","OneTwoTree"=>"One Two Tree","SkullTweak"=>"Skull Tweak",
        _=>Regex.Replace(map,@"(?<=[a-z])(?=[A-Z])"," ")
    };
    public string Dates {
        get {
            var finish=DateTimeOffset.FromUnixTimeMilliseconds(end).LocalDateTime;
            var fmt=dayOnly?"dd MMM":"dd MMM HH:mm";
            var inv=CultureInfo.InvariantCulture;
            return LocalStart.ToString(fmt+(LocalStart.Year!=finish.Year?" yyyy":""),inv)+" – "+finish.ToString(fmt+" yyyy",inv);
        }
    }
    public string Score(bool hard) => (hard?es:ns) switch {
        "GameTime"=>"Fastest Time","LeastCash"=>"Least Cash","LeastTiers"=>"Least Tiers",_=>"Unknown"
    };
}
internal sealed class Rules
{
    public string mode,difficulty,map;
    public int startingCash,lives,maxLives,maxTowers,maxParagons,startRound,endRound;
    public bool disableMK,disableSelling,disableInstas,disableDoubleCash,disablePowers,noContinues;
    public float removeableCostMultiplier=1,abilityCooldownReductionMultiplier=1;
    public string[] roundSets;
    public Mods _bloonModifiers;
    public Tower[] _towers;
    // Both archive sources encode an unrestricted total as 9999. BTD6's
    // DailyChallengeModel.SetDefaults uses -1 for the Max Monkeys field.
    public int GameMaxTowers=>maxTowers==9999?-1:maxTowers;
    public bool Valid()=>startingCash>=0 && lives>0 && endRound>=startRound && (maxTowers>0 || maxTowers==-1) &&
        _bloonModifiers?.healthMultipliers!=null && _towers?.Length>0 && _towers.Length<200 &&
        !string.IsNullOrEmpty(difficulty) && !string.IsNullOrEmpty(mode);
}
internal sealed class Mods
{
    public float speedMultiplier=1,moabSpeedMultiplier=1,bossSpeedMultiplier=1,regrowRateMultiplier=1;
    public Health healthMultipliers;
    public bool allCamo,allRegen,allFortified;
}
internal sealed class Health { public float bloons=1,moabs=1,boss=1; }
internal sealed class Tower {
    public string tower;
    public bool isHero,restrictParagon;
    public int max,path1NumBlockedTiers,path2NumBlockedTiers,path3NumBlockedTiers;
}
#pragma warning restore CS0649

internal static class Catalog
{
    static readonly JsonSerializerOptions Json = new(){IncludeFields=true,IgnoreReadOnlyProperties=true};
    public static string FileName=Path.Combine(AppContext.BaseDirectory,"UserData","BossArchive.json");
    static readonly HttpClient Client=new(){Timeout=TimeSpan.FromSeconds(18)};
    public static Event[] Load()
    {
        using var stream=typeof(Catalog).Assembly.GetManifestResourceStream("bosses.gz");
        using var data=new GZipStream(stream,CompressionMode.Decompress);
        var list=JsonSerializer.Deserialize<Event[]>(data,Json);
        try {
            if(File.Exists(FileName)){
                var saved=JsonSerializer.Deserialize<Event[]>(File.ReadAllText(FileName),Json);
                list=Merge(list,saved.Where(e=>e.normal?.Valid()==true&&e.elite?.Valid()==true));
            }
        } catch(IOException){} catch(JsonException){} catch(UnauthorizedAccessException){}
        return list;
    }
    static Event[] Merge(Event[] list,IEnumerable<Event> additions) =>
        additions.Concat(list).Where(e=>e.end<=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
        .GroupBy(e=>e.id).Select(g=>g.First()).OrderByDescending(e=>e.start).ToArray();

    public static int Skipped {get;private set;}
    public static async Task<Event[]> Refresh(Event[] list)
    {
        Skipped=0;
        const string api="https://btd6data.com/api/";
        using var doc=JsonDocument.Parse(await Client.GetStringAsync(api+"history/boss?limit=50").ConfigureAwait(false));
        var added=new List<Event>();
        foreach(var m in doc.RootElement.GetProperty("body").EnumerateArray()){
            try{
                var entry=await ReadEvent(m,list,api).ConfigureAwait(false);
                if(entry!=null)added.Add(entry);
            }catch(Exception ex) when(ex is HttpRequestException or TaskCanceledException or
                JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException){
                // A partially archived event must not block other, complete entries.
                Skipped++;
            }
        }
        if(added.Count==0)return list;
        var result=Merge(list,added);
        Directory.CreateDirectory(Path.GetDirectoryName(FileName));
        File.WriteAllText(FileName+".tmp",JsonSerializer.Serialize(result.Where(x=>x.source=="Open Data").ToArray(),Json));
        File.Move(FileName+".tmp",FileName,true);
        return result;
    }

    static async Task<Event> ReadEvent(JsonElement m,Event[] list,string api)
    {
        string Str(string k)=>m.GetProperty(k).GetString();
        long Num(string k)=>m.GetProperty(k).GetInt64();
        string id=Str("id");
        if(Num("end")>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()||list.Any(x=>x.id==id))return null;
        if(!Regex.IsMatch(id??"",@"^[a-zA-Z0-9_-]{1,90}$") || string.IsNullOrWhiteSpace(Str("bossType")) ||
            Num("start")<=0 || Num("start")>=Num("end"))throw new JsonException("Invalid boss event");
        string path="/btd6/bosses/"+id+"/metadata/";
        string data=await Client.GetStringAsync(api+"batch?k="+Uri.EscapeDataString(path+"standard")+
            "&k="+Uri.EscapeDataString(path+"elite")).ConfigureAwait(false);
        Rules normal=null,elite=null;
        foreach(string line in data.Split('\n',StringSplitOptions.RemoveEmptyEntries)){
            using var reply=JsonDocument.Parse(line);
            var r=reply.RootElement;
            if(r.GetProperty("s").GetInt32()!=200)continue;
            var rules=r.GetProperty("b").GetProperty("body").Deserialize<Rules>(Json);
            var key=r.GetProperty("k").GetString();
            if(key==path+"standard")normal=rules;
            if(key==path+"elite")elite=rules;
        }
        if(normal?.Valid()!=true||elite?.Valid()!=true||normal.map!=elite.map||string.IsNullOrEmpty(normal.map))
            throw new JsonException("Incomplete boss rules");
        int.TryParse(Regex.Match(Str("name")??"",@"\d+$").Value,out int n);
        return new Event{id=id,boss=Str("bossType"),n=n,map=normal.map,source="Open Data",
            start=Num("start"),end=Num("end"),count=(int)(Num("totalScores_standard")+Num("totalScores_elite")),
            ns=Str("normalScoringType"),es=Str("eliteScoringType"),normal=normal,elite=elite};
    }
}
