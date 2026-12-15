using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace BossArchive;

internal sealed record PersonalScores(RankedScore Best,RankedScore Last);
internal static class RankStore
{
    static readonly ConcurrentDictionary<(string,bool),RankBoard> boards=new();
    static readonly Dictionary<(string,bool),long> retry=new();
    static readonly HttpClient client=new(){Timeout=TimeSpan.FromSeconds(24)};
    static string directory;
    public static string Warning {get;private set;}
    public static int Count=>boards.Count;
    public static RankBoard Get(Event e,bool elite)
    {
        if(e?.source!="Open Data" || e.end>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())return null;
        return boards.TryGetValue((e.id,elite),out var b) && b.Mode==(elite?e.es:e.ns)?b:null;
    }
    public static bool Available(Event e)=>Get(e,false)!=null || Get(e,true)!=null;
    public static void Load(string folder)
    {
        directory=folder;
        boards.Clear();retry.Clear();Warning=null;
        using var resource=typeof(RankStore).Assembly.GetManifestResourceStream("solo.json.gz");
        using var zip=new GZipStream(resource,CompressionMode.Decompress);
        foreach(var board in JsonSerializer.Deserialize<RankBoard[]>(zip))
            if(board.Valid())boards[(board.Id,board.Elite)]=board;
        if(!Directory.Exists(folder))return;
        foreach(string file in Directory.EnumerateFiles(folder,"*.board.json")){
            try{
                if(new FileInfo(file).Length>1500000)continue;
                var b=JsonSerializer.Deserialize<RankBoard>(File.ReadAllText(file));
                if(b?.Valid()==true && Path.GetFileName(file)==FileName(b))Install(b,false);
            }catch(Exception ex){Warning="Ignored damaged leaderboard: "+ex.Message;}
        }
    }
    static string FileName(RankBoard board)=>board.Id+(board.Elite?".elite":".normal")+".board.json";
    static void Write<T>(string path,T data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(tmp,JsonSerializer.Serialize(data));
            File.Move(tmp,path,true);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static void Install(RankBoard board,bool persist)
    {
        var key=(board.Id,board.Elite);
        if(boards.TryGetValue(key,out var prior) && prior.Mode==board.Mode){
            if(board.Rows.Length<prior.Rows.Length)return;
            if(board.Rows.Length<RankBoard.Limit && board.Thousandth==null && prior.Thousandth!=null &&
                board.Rows[^1].Against(prior.Thousandth)<=0)board=board with{Thousandth=prior.Thousandth};
        }
        if(persist)Write(Path.Combine(directory,FileName(board)),board);
        boards[key]=board;
    }
    static async Task<string> Batch(IEnumerable<string> paths)
    {
        var url="https://btd6data.com/api/batch?"+string.Join("&",paths.Select(p=>"k="+Uri.EscapeDataString(p)));
        return await client.GetStringAsync(url).ConfigureAwait(false);
    }
    public static async Task<RankBoard> Fetch(string id,bool elite,string mode)
    {
        if(!RankBoard.Supported(id,mode))throw new ArgumentException("Unsupported board");
        var board=new RankBoard(id,elite,mode,null);
        var rows=new List<RankedScore>();
        for(int page=1;page!=0;){
            string response=await Batch(Enumerable.Range(page,8).Select(board.PathFor)).ConfigureAwait(false);
            page=board.Append(response,page,rows);
            if(page!=0)await Task.Delay(450).ConfigureAwait(false);
        }
        if(rows.Count==0)return null;
        board=board with{Rows=rows.ToArray()};
        if(rows.Count<RankBoard.Limit){
            try{
                var tail=board.Tail(await Batch(new[]{board.PathFor(40)}).ConfigureAwait(false));
                if(tail!=null && rows[^1].Against(tail)<=0)board=board with{Thousandth=tail};
            }catch(Exception){/* A missing cutoff never invalidates the contiguous pages. */}
        }
        return board.Valid()?board:null;
    }
    // Runs on a single background worker. Retry partial archives while they
    // are still recent. Recheck new events after the service has settled.
    public static async Task Refresh(Event[] events)
    {
        Warning=null;
        long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        const long day=86400000;
        foreach(var e in events.Where(e=>e.source=="Open Data" && e.end<=now).OrderByDescending(e=>e.end)){
            foreach(bool elite in new[]{false,true}){
                var key=(e.id,elite);
                string mode=elite?e.es:e.ns;
                if(!RankBoard.Supported(e.id,mode) || (retry.TryGetValue(key,out long until) && now<until))continue;
                var prior=Get(e,elite);
                if(prior!=null){
                    if(now-e.end>45*day)continue;
                    var path=Path.Combine(directory,FileName(prior));
                    if(File.Exists(path)){
                        long saved=new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeMilliseconds();
                        if(saved>=e.end+day && prior.Rows.Length==RankBoard.Limit)continue;
                        if(now-saved<2*3600000)continue;
                    }else if(prior.Rows.Length==RankBoard.Limit)continue;
                }
                retry[key]=now+(prior==null?30*60000:2*3600000);
                try{
                    var board=await Fetch(e.id,elite,mode).ConfigureAwait(false);
                    if(board!=null)Install(board,true);
                    else Warning="No leaderboard yet for "+e.Title;
                }catch(Exception ex){
                    Warning="Leaderboard refresh: "+ex.Message;
                    if(ex is HttpRequestException or TaskCanceledException)return;
                }
                await Task.Delay(600).ConfigureAwait(false);
            }
        }
    }
    static string RecordPath(string user,RankBoard b)=>Path.Combine(directory,"Records",
        ClaimLedger.Key(user,b.Id+"/"+b.Mode,b.Elite,5)+".json");
    public static PersonalScores Read(string user,RankBoard board)
    {
        if(string.IsNullOrWhiteSpace(user))return null;
        try{
            string file=RecordPath(user,board);
            if(!File.Exists(file))return null;
            var scores=JsonSerializer.Deserialize<PersonalScores>(File.ReadAllText(file));
            if(scores?.Last?.Valid(board.Mode)==true && scores.Best?.Valid(board.Mode)==true &&
               scores.Last.Tier==5 && scores.Best.Tier==5)return scores;
        }catch(Exception){ }
        return null;
    }
    public static PersonalScores Save(string user,RankBoard board,RankedScore run)
    {
        if(!run.Valid(board.Mode) || run.Tier!=5)throw new InvalidDataException("Incomplete run");
        var old=Read(user,board);
        var scores=new PersonalScores(old==null || run.Against(old.Best)<0?run:old.Best,run);
        Write(RecordPath(user,board),scores);
        return scores;
    }
}
