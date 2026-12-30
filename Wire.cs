using System;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
namespace LocalRoom;
public record Pose(float X,float Y,float Z,float Yaw,float Pitch=0,float Roll=0,long Ms=0,float Vx=0,float Vy=0,float Vz=0,float Steer=0){
 public bool Valid()=>Math.Abs(X)<=100000 && Math.Abs(Y)<=100000 && Math.Abs(Z)<=100000 && Math.Abs(Yaw)<=360 && Math.Abs(Pitch)<=360 && Math.Abs(Roll)<=360&&Ms>=0&&Ms<9000000000000L&&Math.Abs(Vx)<=220&&Math.Abs(Vy)<=220&&Math.Abs(Vz)<=220&&Math.Abs(Steer)<=1;
}
public record Request(int V,string Code,string Id,long Seq,Pose Car,bool Leave=false,string Nick="",int Action=0,long Serial=0,Piece Part=null,Traffic[] Cars=null,Drive State=null,Control Ctl=null,string[] Have=null,bool Apply=false,Actor[] Crowd=null,Features Options=null,Chapter Story=null,string Rider=null,int Ranking=-1);
public record Applicant(string Token,string Name,string Address);
public record AccessList(Applicant[] Pending,Applicant[] Approved);
public record Member(string Id,Pose Car,string Nick,Drive State=null,int Damage=0,Pose Bay=null,int Model=0,int Revision=0){
 public static bool Valid(string n)=>n!=null && System.Text.RegularExpressions.Regex.IsMatch(n,@"\A[A-Za-z\u0410-\u044F\u0401\u04510-9_-]{1,16}\z");
}
public record Result(string Id,int Ms);
public record Race(Pose Goal,int Countdown,bool Owner,Result[] Results,string[] Ready,bool Contact,int Votes,Pose Next,int Index,int Total,string Rival="",long Round=0,string EventId="",Pose GridPoint=null,int Rule=0,int Health=100,int OtherHealth=100,string Notice="");
public record Snapshot(int V,string Id,long Seq,Member[] Players,Race Race,Score Stats,Shared World,Impact Hit,long Ack=0,AccessList Access=null,int BuildAck=0);
public sealed class Client:IDisposable{
 UdpClient udp;
 public Frames Frames=new();
 void Rebind(IPAddress dest,int port){
  var local=((IPEndPoint)udp.Client.LocalEndPoint).Address;
  var next=new UdpClient(new IPEndPoint(Bind(local.ToString(),dest.ToString()),0));
  try{
   next.Connect(dest,port);
   if(OperatingSystem.IsWindows())next.Client.IOControl(unchecked((int)0x9800000C),new byte[4],null);
   next.Client.ReceiveBufferSize=524288;next.Client.Blocking=false;
  }catch{next.Dispose();throw;}
  var old=udp;udp=next;Frames=new();old.Dispose();
 }
 int acknowledged; public long Gaps,Replies;
 public int Jitter,ExpiredCommands;
 public long Silence=>seen==0?0:Environment.TickCount64-seen;
 public bool Uploaded=>revision>0&&revision==acknowledged;
 public void RefreshVisuals(){Skins.Clear();Cars=Array.Empty<Traffic>();trafficSeen=0;trafficSeq=0;Crowd=null;crowdSeq=crowdTime=0;have=Array.Empty<string>();}
 public void RefreshBuild(){acknowledged=0;cursor=0;}
 
 readonly string code,nick;
 public readonly string Id=Guid.NewGuid().ToString("N");
 long seq,last,seen,serial;
 readonly long[] sent=new long[32];
 public bool Apply;public Features Options;public Chapter Story;
 public int Admission;
 public long LastStatus;
 public AccessList Access;
 public bool AutoStandby;
 public string Backup="",MovedTo="";
 public int ResponseMs{get;private set;}
 int action;
 public Race Race;
 public Shared World;
 public int Ranking=-1;
 string seed=Guid.NewGuid().ToString("N"),scope="",token;
 public void Profile(string path){
  try{
   if(!System.IO.File.Exists(path))System.IO.File.WriteAllText(path,seed);
   var v=System.IO.File.ReadAllText(path);if(Guid.TryParseExact(v,"N",out _))seed=v;
  }catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
 }
 string Rider(){
  var id=World?.Top?.Server;
  if(!Guid.TryParseExact(id,"N",out _))return null;
  if(id!=scope){scope=id;token=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(seed+id)))[..32];}
  return token;
 }public Impact Hit;
 public Drive State=new();
 public Control Ctl=new();
 public Score Stats;
 public Traffic[] Cars=Array.Empty<Traffic>();
 public Traffic[] Outgoing;
 public Actor[] SendCrowd,Crowd;
 public long crowdTime,crowdSeq;
 public readonly System.Collections.Generic.Dictionary<string,Skin> Skins=new();
 Piece[] pieces;
 int cursor,revision;
 long trafficSeq, trafficSeen; public bool TrafficFresh=>trafficSeen!=0&&Environment.TickCount64-trafficSeen<900;
 public void SetCar(int model,byte[] data){
  revision++;cursor=0;pieces=new Piece[(data.Length+767)/768];
  for(int i=0;i<pieces.Length;i++)pieces[i]=new(model,revision,i,pieces.Length,data[(i*768)..Math.Min(data.Length,(i+1)*768)]);
 }

 readonly System.Collections.Generic.Queue<(int cmd,Control ctl,long at)> queue=new();
 Control active;
 long sentAt;
 public void Command(int value){if(queue.Count<12)queue.Enqueue((value,Ctl,Environment.TickCount64));}
 void Pump(){
  long now=Environment.TickCount64;
  if(action!=0&&now-sentAt>3500){ExpiredCommands++;action=0;}
  while(action==0&&queue.Count>0){
   var item=queue.Dequeue();if(now-item.at>5000){ExpiredCommands++;continue;}
   action=item.cmd;active=item.ctl;sentAt=now;serial++;
  }
 }
 public Member[] Players=Array.Empty<Member>();
  public static IPAddress Bind(string local,string remote){
  var ip=IPAddress.Parse(local);var other=IPAddress.Parse(remote);
  if(IPAddress.IsLoopback(ip)&&IPAddress.IsLoopback(other)&&ip.AddressFamily==AddressFamily.InterNetwork)return ip;
  if(ip.AddressFamily==AddressFamily.InterNetwork && other.AddressFamily==ip.AddressFamily &&
     ip.GetAddressBytes()[0]==26 && other.GetAddressBytes()[0]==26)
   foreach(var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
    if(nic.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up &&
       (nic.Name+" "+nic.Description).Contains("Radmin",StringComparison.OrdinalIgnoreCase))
     foreach(var u in nic.GetIPProperties().UnicastAddresses)if(u.Address.Equals(ip))return ip;
  throw new ArgumentException("Require loopback or active Radmin IPv4");
 }
 public Client(int port,string key,string local="127.0.0.1",string remote="127.0.0.1",string nickname="Driver"){
  nick=Member.Valid(nickname)?nickname:"Driver";
  code=key;udp=new(new IPEndPoint(Bind(local,remote),0));udp.Connect(IPAddress.Parse(remote),port);
  if(OperatingSystem.IsWindows())udp.Client.IOControl(unchecked((int)0x9800000C),new byte[4],null);udp.Client.ReceiveBufferSize=524288;udp.Client.Blocking=false;
 }
 public void Send(Request r)=>Frames.Send(udp,BinaryWire.Encode(r));
 string[] have=Array.Empty<string>();
 string armed="";
 void Failover(){
  if(seen==0||Silence<7200||MovedTo!=""||armed==""||Backup!=armed||!IPAddress.TryParse(armed,out var address))return;
  var ep=(IPEndPoint)udp.Client.RemoteEndPoint;
  if(ep.Address.Equals(address)||address.AddressFamily!=AddressFamily.InterNetwork||address.GetAddressBytes()[0]!=ep.Address.GetAddressBytes()[0])return;
  Rebind(address,ep.Port);MovedTo=armed;action=0;queue.Clear();Admission=0;Access=null;Race=null;World=null;Hit=null;Players=Array.Empty<Member>();RefreshVisuals();RefreshBuild();seen=0;
 }
 public void Tick(Pose car){
  try{TickCore(car);}
  catch(SocketException e)when(e.SocketErrorCode is SocketError.ConnectionReset or SocketError.ConnectionRefused or SocketError.HostUnreachable or SocketError.NetworkUnreachable or SocketError.WouldBlock or SocketError.TimedOut or SocketError.NoBufferSpaceAvailable){
   if(Silence>=6000){Players=Array.Empty<Member>();World=null;Race=null;Access=null;RefreshVisuals();}
  }
 }
 void TickCore(Pose car){
  Failover();
  if(seq%8==0){
   var list=new System.Collections.Generic.List<string>();
   foreach(var pair in Skins)if(pair.Value.Version>0)list.Add(pair.Key.Substring(0,10)+":"+pair.Value.Version+(pair.Value.Data==null?"?"+pair.Value.Missing:""));
   have=list.ToArray();
  }
  Pump();sent[(seq+1)%32]=Environment.TickCount64;
  var control=action==0?new Control(Hours:Ctl.Hours,Weather:Ctl.Weather,Power:Ctl.Power):active with {Hours=Ctl.Hours,Weather=Ctl.Weather,Power=Ctl.Power};
  if(Apply&&World==null)Send(new(13,code,Id,++seq,car,false,nick,State:State,Apply:true));
  else Send(new(13,code,Id,++seq,car,false,nick,action,serial,!Uploaded&&pieces?.Length>0?pieces[cursor++%pieces.Length]:null,Outgoing,State,control,have,Apply,SendCrowd,seq%12==0?Options:null,seq%(Story?.Run!=null||Story?.Pair!=null||Story?.Phone>0?3:15)==0?Story:null,Rider(),Ranking));
  for(int i=0;i<80 && udp.Available>0;i++){
   IPEndPoint from=null;
   var raw=udp.Receive(ref from);var b=Frames.Join(raw,from);if(b==null)continue;
   if(b.Length>49152)continue;try{b=Packing.Unpack(b);}catch(System.IO.InvalidDataException){continue;}
   try{
    if(b.Length==34&&b[0]==126&&System.Text.Encoding.ASCII.GetString(b,2,32)==Id){
     Admission=b[1]-48;LastStatus=Environment.TickCount64;
     if(Admission>=2){World=null;Race=null;Access=null;Players=Array.Empty<Member>();Skins.Clear();}
     continue;
    }
    if(b.Length>1 && b[0]==33){
     var x=BinaryWire.ReadRelay(b);
     if(x?.To!=Id||x.Seq<seq-20||x.Seq>seq)continue;
     if(x.Part!=null&&Array.Exists(Players,m=>m.Id==x.From)){
      if(!Skins.TryGetValue(x.From,out var skin))Skins[x.From]=skin=new Skin();
      skin.Receive(x.Part);
     }
     if(x.From==World?.TrafficOwner&&x.Crowd is {Length:<=32}&&x.Zone==State.Zone&&x.SourceSeq>crowdSeq&&Array.TrueForAll(x.Crowd,a=>a?.Valid()==true)){Crowd=x.Crowd;crowdSeq=x.SourceSeq;crowdTime=Environment.TickCount64;}
     if(x.From==World?.TrafficOwner&&x.Cars!=null&&x.Zone==State.Zone&&x.Cars.Length<=(x.Zone==0?16:48)&&(x.SourceSeq>0?x.SourceSeq:x.Seq)>trafficSeq&&Array.TrueForAll(x.Cars,c=>c?.Valid()==true)){Cars=x.Cars;trafficSeq=x.SourceSeq>0?x.SourceSeq:x.Seq;trafficSeen=Environment.TickCount64;}
     continue;
    }
    if(b.Length>1&&b[0]==62){
     var ip=System.Text.Encoding.ASCII.GetString(b,1,b.Length-1);
     if(ip==Backup&&MovedTo==""&&IPAddress.TryParse(ip,out var dst)){
      var endpoint=(IPEndPoint)udp.Client.RemoteEndPoint;
      if(dst.GetAddressBytes()[0]!=endpoint.Address.GetAddressBytes()[0])continue;
      Rebind(dst,endpoint.Port);MovedTo=ip;action=0;queue.Clear();World=null;Race=null;Players=Array.Empty<Member>();Skins.Clear();seen=0;
     }
     continue;
    }
    var s=BinaryWire.ReadSnapshot(b);
    if(s?.V!=13||s.Id!=Id||s.Seq<=last||s.Seq>seq||seq-s.Seq>20||s.Players==null||s.Players.Length>32||
       Array.Exists(s.Players,m=>m?.Car?.Valid()!=true||m.State?.Valid()!=true||!Member.Valid(m.Nick)||!Guid.TryParseExact(m.Id,"N",out _)))continue;
    if(s.Race?.Results==null||s.Race.Results.Length>32||Array.Exists(s.Race.Results,r=>r==null)||s.Race.Goal?.Valid()==false)continue;
    if(s.Race.Ready==null||s.Stats==null)continue;
    if(s.World?.Chat==null)continue;
    int elapsed=(int)Math.Clamp(Environment.TickCount64-sent[s.Seq%32],0,5000);
    armed=s.World.Standby??"";
    if(AutoStandby&&Apply&&IPAddress.TryParse(armed,out var nextHost)&&nextHost.AddressFamily==AddressFamily.InterNetwork&&nextHost.GetAddressBytes()[0]==((IPEndPoint)udp.Client.RemoteEndPoint).Address.GetAddressBytes()[0])Backup=armed;acknowledged=s.BuildAck;
    if(last!=0){Gaps+=Math.Max(0,s.Seq-last-1);Jitter=(Jitter*7+Math.Abs(elapsed-ResponseMs)+4)/8;}Replies++;
    ResponseMs=ResponseMs==0?elapsed:(ResponseMs*3+elapsed)/4;if(s.Ack==serial)action=0;
    if(AutoStandby&&s.World.Standby!=""&&s.World.Standby!=MovedTo)MovedTo="";
    if(World?.TrafficOwner!=s.World.TrafficOwner||Array.Find(Players,m=>m.Id==Id)?.State.Zone!=Array.Find(s.Players,m=>m.Id==Id)?.State.Zone){Cars=Array.Empty<Traffic>();trafficSeen=0;trafficSeq=0;Crowd=null;crowdSeq=crowdTime=0;}
    Admission=0;Access=s.Access;World=s.World;Hit=s.Hit;Stats=s.Stats;Race=s.Race;Players=s.Players;
    foreach(var id in new System.Collections.Generic.List<string>(Skins.Keys))if(!Array.Exists(Players,m=>m.Id==id))Skins.Remove(id);last=s.Seq;seen=Environment.TickCount64;
   }catch(Exception e)when(BinaryWire.Bad(e)){}
  }
  if(Environment.TickCount64-seen>6000){Players=Array.Empty<Member>();Race=null;World=null;Access=null;Cars=Array.Empty<Traffic>();Crowd=null;Skins.Clear();}
 }
 int disposed;public void Dispose(){if(System.Threading.Interlocked.Exchange(ref disposed,1)!=0)return;try{Send(new(13,code,Id,++seq,null,true,nick,Apply:Apply));}catch(SocketException){}finally{udp.Dispose();}}
}


public static class RoomLogin {
 public static int Port=>int.TryParse(Environment.GetEnvironmentVariable("NR_ROOM_PORT"),out var port)&&port>=1024&&port<=65535?port:36747;
 public static int Capacity=>int.TryParse(Environment.GetEnvironmentVariable("NR_ROOM_LIMIT"),out var v)&&v>=2&&v<=32?v:32;
 public static string TestAddress=>Environment.GetEnvironmentVariable("NR_ROOM_TEST_IP") is string s&&s is "127.0.0.1" or "127.0.0.2"?s:"";
 public static bool Address(string s)=>TestAddress!=""?s is "127.0.0.1" or "127.0.0.2":IPAddress.TryParse(s,out var ip)&&ip.AddressFamily==AddressFamily.InterNetwork&&ip.GetAddressBytes()[0]==26&&ip.ToString()==s;
 public static string[] Detect(){
  if(TestAddress!="")return new[]{TestAddress};
  var list=new System.Collections.Generic.SortedSet<string>(StringComparer.Ordinal);
  foreach(var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()){
   if(nic.OperationalStatus!=System.Net.NetworkInformation.OperationalStatus.Up||!(nic.Name+" "+nic.Description).Contains("Radmin",StringComparison.OrdinalIgnoreCase))continue;
   foreach(var a in nic.GetIPProperties().UnicastAddresses)if(Address(a.Address.ToString()))list.Add(a.Address.ToString());
  }
  return new System.Collections.Generic.List<string>(list).ToArray();
 }
 public static string Error(string name,string host,string code,string local){
  if(!Member.Valid(name))return "Ник — 1–16 букв, цифр, дефис или подчёркивание.";
  if(!Address(host))return "Нужен IPv4 хоста в Radmin, например 26.1.2.3.";
  if(code.Length!=12||!System.Linq.Enumerable.All(code,Uri.IsHexDigit))return "Код комнаты — 12 символов от 0 до 9 и от A до F.";
  if(!Address(local))return "Включите Radmin VPN и нажмите «Обновить».";
  return "";
 }
}
public static class RoomInvite{
 public static string Create(string address,string code)=>address+"/"+code;
 public static string Link(string address,string code,int port,bool campaign)=>address+"/"+code+"/"+port+"/"+(campaign?"C":"M");
 public static bool Read(string text,out string ip,out string code,out int port,out bool campaign){
  ip=code="";port=0;campaign=false;
  if(string.IsNullOrEmpty(text)||text.Length>48)return false;
  var f=text.Trim().Split('/');
  if(f.Length!=4||(f[3]!="C"&&f[3]!="M")||!int.TryParse(f[2],out int udp)||udp is <1024 or >65535||!Split(f[0]+"/"+f[1],out ip,out code))return false;
  port=udp;campaign=f[3]=="C";return true;
 }
 public static bool Split(string text,out string ip,out string code){
  ip="";code="";
  var p=text.Trim().Split('/');
  if(p.Length!=2||!RoomLogin.Address(p[0])||p[1].Length!=12||!System.Linq.Enumerable.All(p[1],Uri.IsHexDigit))return false;
  ip=p[0];code=p[1].ToUpperInvariant();return true;
 }
 public static string Proof(string nonce,string addr,string key){
  using var mac=new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.ASCII.GetBytes(key));
  return Convert.ToHexString(mac.ComputeHash(System.Text.Encoding.ASCII.GetBytes("NR347/v7/"+nonce+"/"+addr)));
 }
 public static byte[] Query(string nonce)=>System.Text.Encoding.ASCII.GetBytes("NR347?"+nonce);
 public static byte[] Reply(byte[] probe,string ip,string key){
  if(probe.Length!=38)return null;
  var s=System.Text.Encoding.ASCII.GetString(probe);
  if(!s.StartsWith("NR347?",StringComparison.Ordinal)||!Guid.TryParseExact(s[6..],"N",out _))return null;
  return System.Text.Encoding.ASCII.GetBytes("NR347!"+s[6..]+Proof(s[6..],ip,key));
 }
}
public sealed class RoomBrowser:IDisposable {
 readonly UdpClient socket;
 readonly IPEndPoint target;
 string nonce="";
 public readonly string Local;
 readonly System.Collections.Generic.Dictionary<string,(string nonce,string proof,long time)> hosts=new();
 long next;
 public RoomBrowser(string ip,int port=36747){
  var addr=Client.Bind(ip,ip);Local=ip;
  IPAddress broadcast=IPAddress.Loopback;
  if(!IPAddress.IsLoopback(addr)){
   var bytes=addr.GetAddressBytes();bool found=false;
   foreach(var n in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()){
    if(n.OperationalStatus!=System.Net.NetworkInformation.OperationalStatus.Up||!(n.Name+" "+n.Description).Contains("Radmin",StringComparison.OrdinalIgnoreCase))continue;
    foreach(var a in n.GetIPProperties().UnicastAddresses)if(a.Address.Equals(addr)&&a.PrefixLength>=8&&a.PrefixLength<=30){
     var mask=a.IPv4Mask.GetAddressBytes();for(int i=0;i<4;i++)bytes[i]|=(byte)~mask[i];
     broadcast=new IPAddress(bytes);found=true;
    }
   }
   if(!found)throw new ArgumentException();
  }
  target=new IPEndPoint(broadcast,port);
  socket=new UdpClient(new IPEndPoint(addr,0));socket.EnableBroadcast=true;socket.Client.Blocking=false;
 }
 public string[] Visible(long now){
  foreach(var ip in new System.Collections.Generic.List<string>(hosts.Keys))if(now-hosts[ip].time>5500)hosts.Remove(ip);
  var keys=new System.Collections.Generic.List<string>(hosts.Keys);keys.Sort(StringComparer.Ordinal);return keys.ToArray();
 }
 public bool Matches(string ip,string code)=>hosts.TryGetValue(ip,out var h)&&RoomInvite.Proof(h.nonce,ip,code)==h.proof;
 public void Tick(){
  long now=Environment.TickCount64;
  if(now>=next){
   next=now+2000;nonce=Guid.NewGuid().ToString("N");var b=RoomInvite.Query(nonce);
   socket.Send(b,b.Length,target);
  }
  for(int i=0;i<32&&socket.Available>0;i++){
   IPEndPoint ep=null;var data=socket.Receive(ref ep);
   if(ep.Port!=target.Port||data.Length!=102||ep.Address.GetAddressBytes()[0]!=target.Address.GetAddressBytes()[0])continue;
   var s=System.Text.Encoding.ASCII.GetString(data);
   if(s.StartsWith("NR347!"+nonce,StringComparison.Ordinal)&&hosts.Count<32)hosts[ep.Address.ToString()]=(nonce,s[38..],now);
  }
 }
 public void Dispose()=>socket.Dispose();
}


