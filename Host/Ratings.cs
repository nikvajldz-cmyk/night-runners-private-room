using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using LocalRoom;
record DriverResult(string Name,int Wins,int Count,Dictionary<string,int> Best);
record RankState(string Server,long Version,string Last,HashSet<string> Events,Dictionary<string,DriverResult> Drivers,Dictionary<string,string> Tracks);
sealed class Ratings{
 readonly string root;readonly string slot;
 readonly Dictionary<string,(string key,string nick)> sessions=new();
 RankState state;
 public RankState State=>state;
 public static string Hash(string s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..32];
 string FileFor(string id)=>Path.Combine(root,id+".json");
 public Ratings(string path,string profile){
  root=path;Directory.CreateDirectory(root);
  slot=Path.Combine(root,Hash(profile)+".id");
  if(!File.Exists(slot))File.WriteAllText(slot,Guid.NewGuid().ToString("N"));
  var id=File.ReadAllText(slot);
  if(!Guid.TryParseExact(id,"N",out _))throw new InvalidDataException();
  state=new(id,0,"",new(),new(),new());
  bool loaded=false;foreach(var file in new[]{FileFor(id),FileFor(id)+".bak",FileFor(id)+".tmp"}){
   if(!File.Exists(file))continue;
   try{var s=JsonSerializer.Deserialize<RankState>(File.ReadAllBytes(file));if(Valid(s)&&s.Server==id&&s.Version>=state.Version){state=s;loaded=true;}}catch(JsonException){}
  }
  if(!loaded&&File.Exists(FileFor(id)))throw new InvalidDataException();
 }
 public static bool Valid(RankState s)=>s!=null&&Guid.TryParseExact(s.Server,"N",out _)&&s.Events!=null&&s.Events.Count==s.Version&&s.Events.All(k=>Guid.TryParseExact(k,"N",out _))&&(s.Version==0||s.Events.Contains(s.Last)&&Guid.TryParseExact(s.Last,"N",out _))&&s.Tracks!=null&&s.Tracks.All(p=>p.Key.Length==12&&p.Value is {Length:<=48}&&!p.Value.Any(c=>char.IsControl(c)||c=='<'||c=='>'))&&s.Drivers!=null&&s.Drivers.All(p=>Guid.TryParseExact(p.Key,"N",out _)&&p.Value is {Wins:>=0,Count:>0,Best:not null} d&&Member.Valid(d.Name)&&d.Wins<=d.Count&&d.Best.All(t=>s.Tracks.ContainsKey(t.Key)&&t.Value is >0 and <=600000));
 public bool Install(RankState s){
  if(!Valid(s))return false;
  if(s.Server==state.Server&&s.Version<=state.Version)return true;
  try{
   var f=FileFor(s.Server);
   using(var stream=File.Create(f+".tmp")){JsonSerializer.Serialize(stream,s);stream.Flush(true);}
   File.Move(f+".tmp",f,true);
   if(state.Server!=s.Server){
    File.WriteAllText(slot+".next",s.Server);File.Move(slot+".next",slot,true);
   }
   state=s;views.Clear();
   File.Copy(f,f+".bak",true);
   return true;
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException){Console.Error.WriteLine("Rank storage unavailable");return false;}
 }
 public void Bind(string id,string token,string name){
  if(Guid.TryParseExact(token,"N",out _)&&Member.Valid(name)&&!sessions.ContainsKey(id))sessions[id]=(Hash(state.Server+token),name);
 }
 public void Finish(string race,string track,string label,Dictionary<string,int> times){
  if(times.Count<2||state.Events.Contains(race)||!Guid.TryParseExact(race,"N",out _))return;
  var order=times.Where(p=>p.Value>0&&p.Value<=600000).OrderBy(p=>p.Value).ThenBy(p=>p.Key).ToArray();
  if(order.Length==0||order.Any(p=>!sessions.ContainsKey(p.Key))||order.Select(p=>sessions[p.Key].key).Distinct().Count()!=order.Length)return;
  var next=state with {Version=state.Version+1,Last=race,Events=new(state.Events){race},Drivers=new(state.Drivers),Tracks=new(state.Tracks)};
  next.Tracks[track]=string.IsNullOrWhiteSpace(label)?"Custom":label;
  foreach(var p in order){
   var (key,nick)=sessions[p.Key];
   var d=next.Drivers.GetValueOrDefault(key)??new(nick,0,0,new());
   var best=new Dictionary<string,int>(d.Best);best[track]=Math.Min(p.Value,best.GetValueOrDefault(track,int.MaxValue));
   next.Drivers[key]=new(nick,d.Wins+(order[0].Key==p.Key?1:0),d.Count+1,best);
  }
  Install(next);
 }
 readonly Dictionary<int,Board> views=new();
 public Board View(int page){
  var n=state.Tracks.Count;
  page=Math.Clamp(page,0,n+1);
  if(views.TryGetValue(page,out var cached))return cached;
  var track=page>=2?state.Tracks.OrderBy(x=>x.Key).ElementAt(page-2):default;
  var q=state.Drivers.Values.Where(d=>page<2||d.Best.ContainsKey(track.Key)).OrderBy(d=>page==0?-d.Wins:page==1?-d.Count:d.Best[track.Key]).ThenByDescending(d=>d.Wins).ThenBy(d=>d.Name,StringComparer.Ordinal);
  if(views.Count>=64)views.Clear();
  return views[page]=new(state.Server,page,n+2,page<2?"":track.Value+" #"+track.Key[..6],q.Take(8).Select(d=>new Placing(d.Name,d.Wins,d.Count,page<2?0:d.Best[track.Key])).ToArray());
 }
}
partial class Room{Ratings ratings;}
sealed partial class Sprint{
 public void Record(Ratings ratings,string label){
  if(ratings==null||grid.Count<2||times.Count!=grid.Count||ratings.State.Last==eventId||goal==null)return;
  static string Cell(Pose p)=>FormattableString.Invariant($"{Math.Round(p.X/25)},{Math.Round(p.Y/25)},{Math.Round(p.Z/25)}");
  var path=Cell(gridPoint??grid.Values.First())+"|"+string.Join("|",gates.Select(Cell))+"|"+Cell(goal);
  if(rule!=0){path=rule+"|"+path;label=(rule==1?"Drag ":"Survival ")+label;}
  ratings.Finish(eventId,Ratings.Hash(path)[..12],label,times);
 }
}
partial class Room{
 static void RankingTest(){
  string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
  var a=new Ratings(folder,"A MP");var b=new Ratings(folder,"B MP");var c=new Ratings(folder,"A COOP");
  string u=Guid.NewGuid().ToString("N"),v=Guid.NewGuid().ToString("N"),e=Guid.NewGuid().ToString("N"),t="ABCDEF123456";
  a.Bind("1",u,"One");a.Bind("2",v,"Two");
  a.Finish(e,t,"Hill",new(){{"1",52000},{"2",54000}});
  a.Bind("3",v,"NewNick");a.Finish(Guid.NewGuid().ToString("N"),t,"Hill",new(){{"1",-1},{"3",51000}});
  File.WriteAllText(Path.Combine(folder,a.State.Server+".json"),"{");
  var again=new Ratings(folder,"A MP");
  again.Bind("1",u,"One");again.Bind("2",v,"Two");
  again.Finish(e,t,"Hill",new(){{"1",49000},{"2",50000}});
  if(again.State.Version!=2||again.View(2).Rows[0]!=new Placing("NewNick",1,2,51000)||again.View(1).Rows[1].Count!=1||b.View(0).Rows.Length!=0||c.State.Server==a.State.Server||!b.Install(again.State)||b.View(2).Rows[0].Ms!=51000||new Ratings(folder,"B MP").View(2).Rows[0].Ms!=51000)throw new Exception("ratings");
  Console.WriteLine("PASS server scoped ranks, XP modes, reconnect, DNF, replay, backup and import");
 }
}
