using System;
using System.Collections.Generic;
namespace LocalRoom;
public record Score(int Balance,int Starts,int Wins,int Rep,bool Bet,int Pool);
public record Traffic(int Id,int Entry,int Seed,int Lane,float Distance,float Speed,Pose P,string Pool=null){
 public bool Valid()=>(Pool==null||Pool.Length<=160)&&Entry>=0&&Entry<1024&&Lane>=0&&Lane<100000&&Distance>=0&&Distance<100000&&Speed>=0&&Speed<150&&P?.Valid()==true;
}
public record Piece(int Model,int Version,int Index,int Total,byte[] Data){
 public bool Valid()=>Model>=1&&Model<=84&&Version>0&&Total>0&&Total<=130&&Index>=0&&Index<Total&&Data!=null&&Data.Length>0&&Data.Length<=768&&(Index==Total-1||Data.Length==768);
}
public sealed class Skin {
 public int Model,Version; public byte[] Data;
 public int Missing=>parts==null||Data!=null?-1:Array.IndexOf(parts,null);
 byte[][] parts;int count;
 public void Receive(Piece p){
  if(!p.Valid()||p.Version<Version)return;
  if(parts==null||p.Version>Version){parts=new byte[p.Total][];count=0;Version=p.Version;Model=p.Model;Data=null;}
  if(p.Total!=parts.Length||p.Model!=Model||parts[p.Index]!=null)return;
  parts[p.Index]=p.Data;
  if(++count!=p.Total)return;
  var bytes=new byte[768*(count-1)+parts[count-1].Length];
  for(int i=0;i<count;i++)Array.Copy(parts[i],0,bytes,i*768,parts[i].Length);
  Data=bytes;
 }
}

public record Relay(string To,long Seq,string From,Piece Part,Traffic[] Cars,long SourceSeq=0,int Zone=0,Actor[] Crowd=null);
public record Drive(int Zone=0,int Lamps=0,int Indicator=0,int Rpm=0,int Gas=0,int Brake=0,int Gear=0,int Speed=0,bool Smoke=false,int Neon=0,int Mass=1400,ulong Wheels=0,bool Measured=false,short Left=0,short Right=0,short Water=0,short Oil=0,short Tyre=0,short Health=0){
 public bool Valid()=>Water is >=-100 and <=500 && Oil is >=-100 and <=500 && Tyre is >=-100 and <=500 && Health is >=0 and <=10000 && Zone is >=0 and <=1024 && Lamps is >=0 and <=3 && Indicator is >=0 and <=3 && Rpm is >=0 and <=20000 && Gas is >=0 and <=100 && Brake is >=0 and <=100 && Gear is >=-2 and <=16 && Speed is >=0 and <=600 && Mass is >=500 and <=3500 && Math.Abs((int)Left)<=850 && Math.Abs((int)Right)<=850 && Neon is >=-1 and <=255;
}
public record Message(long Serial,string Nick,string Body);
public record Control(string Target="",string Text="",float Hours=-1,int Weather=-1,int Power=0,Pose End=null,string Route="",Pose[] Gates=null,string Ticket=null,int Yen=0,int Objective=0){public Pose Origin{get;init;}}
public record Shared(string Leader,Message[] Chat,float Hours,int Weather,int Power,string Route,int Limit,int Stake,string TrafficOwner="",string Standby="",bool Prepare=false,Match Compatible=null,string Mission=null,string Workshop=null,YenSlip Payment=null,string PayError=null,StoryBook Book=null,Board Top=null,string Sky="");
public record Placing(string Name,int Wins,int Count,int Ms);
public record Board(string Server,int Page,int Total,string Track,Placing[] Rows);
public record Chapter(int Teams,int Houses,int Tasks,int Flags,int Wins,int Rep,int Crew,int Rank,int Goal,int Parts,int Vehicles,int[] Counts=null,int Bosses=0,int Subs=0,int Calls=0,int Phone=0,int Battle=0,int RivalId=0,int RoundsWon=0,int RoundsLost=0,int SeenRival=0,int House=0,bool Captions=false,string Line="",bool Answer=false,RunState Run=null,PairAction Pair=null,Earned Prize=null){
 public bool CountsOK()=>Counts is {Length:13} && Array.TrueForAll(Counts,v=>v>=0&&v<1000000);
 public bool Valid()=>(Prize==null||Prize.Valid())&&(Pair==null||Pair.Valid())&&(Run==null||Run.Valid())&&Line is {Length:<=160} && !System.Linq.Enumerable.Any(Line,c=>char.IsControl(c)||c==60||c==62) && House is >=0 and <=11 && Battle is >=0 and <=13 && RoundsWon is >=0 and <=100 && RoundsLost is >=0 and <=100 && Calls is >=0 and <2097152 && Phone is >=0 and <=21 && (Counts==null||CountsOK()) && Bosses is >=0 and <8192 && Subs is >=0 and <8192 && Teams is >=0 and <8192 && (Houses & ~4070)==0 && Tasks is >=0 and <2048 && Flags is >=0 and <128 && Wins>=0 && Crew is >=0 and <=13 && Goal is >=0 and <=13 && Rank>=0 && Parts>=0 && Vehicles>=0;
}
public record StoryBook(Chapter Mine,Chapter Peer,Chapter Joint,int Revision,string Note,int Active=0,int Done=0,int Vote=0,int OtherVote=0,bool Won=false,bool OtherWon=false,string Driver="",int JointWins=0,int Visited=0,string Campaign="",int Completed=0,int Funded=0,int PaidWins=0,string[] FinishKeys=null,int[] PrizeBits=null);
public record RunState(string Key,string Route,int Phase,int Laps,int Passed,int Total,bool Finished,bool Missed){
 public bool Valid()=>Guid.TryParseExact(Key,"N",out _)&&Guid.TryParseExact(Route,"N",out _)&&Phase is >=1 and <=7&&Laps is >=1 and <=20&&Total is >=1 and <=4096&&Passed>=0&&Passed<=Total&&(!Finished||Phase>=4&&!Missed);
}
public record YenSlip(string Token,string Other,int Amount,bool Sender,int Stage,bool Online);
public static class Packing{
 public static byte[] Pack(byte[] data){
  if(data.Length<1150)return data;
  using var stream=new System.IO.MemoryStream();
  stream.WriteByte(35);
  using(var zip=new System.IO.Compression.DeflateStream(stream,System.IO.Compression.CompressionLevel.Fastest,true))zip.Write(data,0,data.Length);
  return stream.ToArray();
 }
 public static byte[] Unpack(byte[] b){
  if(b.Length<2||b[0]!=35)return b;
  using var input=new System.IO.MemoryStream(b,1,b.Length-1);
  using var zip=new System.IO.Compression.DeflateStream(input,System.IO.Compression.CompressionMode.Decompress);
  using var output=new System.IO.MemoryStream();
  byte[] part=System.Buffers.ArrayPool<byte>.Shared.Rent(4096);
  try{int n;while((n=zip.Read(part,0,4096))>0){if(output.Length+n>49152)throw new System.IO.InvalidDataException();output.Write(part,0,n);}return output.ToArray();}
  finally{System.Buffers.ArrayPool<byte>.Shared.Return(part);}
 }
}
public record Impact(long Id,float X,float Z,float ArmX=0,float ArmZ=0);
public sealed class CareerTicket {
 string observed="",pending="";
 public int Cash{get;private set;}
 public int Rep{get;private set;}
 public void Watch(Race race,string id){
  if(race==null||!Guid.TryParseExact(race.EventId,"N",out _)||race.Results.Length<2)return;
  var own=Array.Find(race.Results,x=>x.Id==id);
  if(own==null)return;
  if(own.Ms==-2&&race.Countdown>0){observed=race.EventId;return;}
  if(observed!=race.EventId||own.Ms<0||Array.Exists(race.Results,x=>x.Ms==-2))return;
  observed="";
  if(Cash!=0)return;
  bool win=!Array.Exists(race.Results,x=>x.Ms>=0&&(x.Ms<own.Ms||x.Ms==own.Ms&&string.CompareOrdinal(x.Id,id)<0));
  pending=race.EventId;Cash=win?5000:1000;Rep=win?25:5;
 }
 public bool Consume(string folder,Action<int,int> apply){
  if(Cash==0)return false;
  System.IO.Directory.CreateDirectory(folder);
  var path=System.IO.Path.Combine(folder,pending+".claimed");
  try{using var receipt=new System.IO.FileStream(path,System.IO.FileMode.CreateNew,System.IO.FileAccess.Write);receipt.WriteByte(1);receipt.Flush(true);}
  catch(System.IO.IOException) when(System.IO.File.Exists(path)){Cash=0;return false;}
  var amount=Cash;Cash=0;apply(amount,Rep);return true;
 }
}
public static class RoadSpace {
 public static bool Overlap(Pose a,Pose b){
  float x=b.X-a.X,z=b.Z-a.Z;
  if(Math.Abs(b.Y-a.Y)>2.1f||x*x+z*z>49)return false;
  float angle=(b.Yaw-a.Yaw)*MathF.PI/180;
  float c=Math.Abs(MathF.Cos(angle)),s=Math.Abs(MathF.Sin(angle));
  bool Test(float yaw){
   var r=yaw*MathF.PI/180;
   float along=x*MathF.Sin(r)+z*MathF.Cos(r),side=x*MathF.Cos(r)-z*MathF.Sin(r);
   return Math.Abs(along)<2.65f*(1+c)+1.12f*s&&Math.Abs(side)<1.12f*(1+c)+2.65f*s;
  }
  return Test(a.Yaw)&&Test(b.Yaw);
 }
}
public static class RoomImage{
 public static byte[] Encode(byte[] rgba){
  if(rgba?.Length!=262144)return null;
  var b=new byte[96000];
  if(!System.IO.Compression.BrotliEncoder.TryCompress(rgba,b,out int count,3,18)||count==65536)return null;
  return b[..count];
 }
 public static byte[] Decode(ReadOnlySpan<byte> data){
  if(data.Length==65536)return data.ToArray();
  if(data.Length>96000||data.Length==0)return null;
  var raw=new byte[262144];
  return System.IO.Compression.BrotliDecoder.TryDecompress(data,raw,out int length)&&length==raw.Length?raw:null;
 }
}

public record Actor(bool Rival,int Kind,Pose P,int Anim=0,float Phase=0,int Id=0,byte[] Build=null,int Lamps=0,int Person=0){
 public bool Valid()=>P?.Valid()==true&&(Build==null||Rival&&Build.Length is >=41 and <=948&&Build[3]==Kind)&&Lamps is >=0 and <=7&&(!Rival||Kind is >0 and <=84)&&Phase is >=0 and <=1;
}
public sealed class PositionGate{
 Pose good,pending;int area;
 static float Distance2(Pose a,Pose b)=>(a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y)+(a.Z-b.Z)*(a.Z-b.Z);
 public Pose Check(Pose p,int zone){
  if(good!=null&&zone==area&&zone==0&&p.Ms>good.Ms&&p.Ms-good.Ms<500){
   float radius=6+0.19f*(p.Ms-good.Ms);
   if(Distance2(good,p)>radius*radius&&(pending==null||Distance2(pending,p)>radius*radius)){
    pending=p;return good with {Vx=0,Vy=0,Vz=0};
   }
  }
  pending=null;area=zone;return good=p;
 }
 public static float Loss(int damage)=>Math.Min(.35f,.017f*(damage&15)+.004f*((damage>>4)&15)+.002f*((damage>>8)&15)+.002f*((damage>>12)&15));
}

public readonly record struct Wear(int Engine,int Cooler,int Gearbox,int Left,int Right){
 static int Tier(int n)=>n>=12?3:n>=7?2:n>=3?1:0;
 public static Wear From(int damage){
  int nose=damage&15,tail=(damage>>4)&15,left=(damage>>12)&15,right=(damage>>8)&15;
  return new(Tier(nose),Tier(Math.Max(0,nose-2)),Tier(tail),Tier(left),Tier(right));
 }
 public float Camber(int wheel)=>wheel%2==0?-Left*2.4f:Right*2.4f;
 public float Derate(float temp,int gear,float speed)=>Math.Clamp(.065f*Engine+.025f*Cooler*Math.Clamp((temp-60)/40,0,1)+.025f*Gearbox*(gear>=2?1:.5f)+.012f*(Left+Right)*Math.Clamp(speed/60,0,1),0,.35f);
 public string Summary()=>$"ENG {Engine} RAD {Cooler} GB {Gearbox} L {Left} R {Right}";
}

public record Song(string Id,float Seconds,bool Pause){
 public bool Valid()=>Features.Hash(Id)&&Id.Length==64&&Seconds is >=0 and <=43200;
}
public record Features(string Tape="",string Music="",string Spec="",bool Visual=false,bool Audio=false,bool Free=false,int Preset=-1,Song Track=null,bool Climate=false,string Mod="",int Count=0){
 public static bool Hash(string s)=>s!=null&&(s.Length==0||s.Length==64&&System.Array.TrueForAll(s.ToCharArray(),Uri.IsHexDigit));
 public bool Valid()=>Count is >=0 and <=128&&Mod!=null&&(Count==0?Mod=="":Mod.Length==80&&System.Array.TrueForAll(Mod.ToCharArray(),Uri.IsHexDigit))&&Hash(Tape)&&Hash(Music)&&Hash(Spec)&&Preset is >=-1 and <=6&&(Track==null||Track.Valid());
}
public record Match(bool Visual,bool Audio,bool Free,int Preset,Song Track,int Climate=-1,int Strength=0,bool Directed=false,string Check="",int Status=0);
public static class RoomAddons{
 public static string Tape="",Music="",Spec="";
 public static Action<int> Select;
 public static Action<bool> Editor;
 public static Action<int,int,int> Manual;
 public static bool Graphics=>!string.IsNullOrEmpty(Tape)&&Select!=null&&Editor!=null;
 public static Action<int,int> Weather;
 public static bool BlockDelete,Any;
 public static readonly System.Collections.Concurrent.ConcurrentDictionary<int,string> Tracks=new();
}
public record PairAction(string Key,int Kind,int Item,int Value,int Choice=0,string Options="",bool Reply=false,string Prompt="",bool Submitted=false){
 public bool Valid()=>Guid.TryParseExact(Key,"N",out _)&&Prompt!=null&&(Prompt==""||Kind==1&&Prompt.Length==64&&System.Array.TrueForAll(Prompt.ToCharArray(),Uri.IsHexDigit))&&(!Submitted||Kind==1&&!Reply&&Choice>0&&Prompt.Length==64)&&Options is {Length:<=240}&&!System.Linq.Enumerable.Any(Options,c=>char.IsControl(c)||c==60||c==62)&&
 (Kind switch{
  1=>Item is >=1 and <=21&&Value is >=2 and <=6&&Choice>=0&&Choice<=Value&&Options.Split('|').Length==Value,
  2=>Item is >=1 and <=11&&(4070&(1<<Item))!=0&&Value is >0 and <=199999998&&Choice is 0 or 1,
  3=>Item is >=1 and <=13&&Value is >0 and <=199999998&&Choice is 0 or 1,

  _=>false});
 public bool Same(PairAction x)=>x!=null&&x.Key==Key&&x.Kind==Kind&&x.Item==Item&&x.Value==Value&&x.Options==Options&&x.Prompt==Prompt;
 public bool CanConfirmCopy(PairAction source,string current)=>Kind==1&&Reply&&source?.Submitted==true&&Prompt!=""&&Prompt==current&&Agreed(source);
 public bool Agreed(PairAction x)=>Valid()&&Same(x)&&x.Valid()&&Reply!=x.Reply&&Choice>0&&Choice==x.Choice;
}

public record Earned(string Key,int Mask){public bool Valid()=>Guid.TryParseExact(Key,"N",out _)&&Mask is >=1 and <=7;}
