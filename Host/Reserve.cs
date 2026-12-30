using System;
using System.Linq;
using System.Net;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using LocalRoom;
partial class Room{
 IPAddress reserve;
 Move snapshot;readonly System.Collections.Generic.Dictionary<string,int> pendingDamage=new();
 long checkAt,checkNumber,checkedAt,due;
 string checkId="";
 readonly Dictionary<IPAddress,long> votes=new();
 string ActiveReserve()=>reserve!=null&&checkedAt>0&&Environment.TickCount64-checkedAt<2300&&(automatic||!sprint.Running&&sprint.State(0,false).Goal==null)?reserve.ToString():"";
 void Checkpoint(long now){
  if(upstream!=null||destination!=null||now<due)return;
  if(automatic)Elect(now);
  if(reserve==null)return;
  due=now+700;
  if(!readyAt.TryGetValue(reserve,out var t)||now-t>2200||!Trusted(reserve)||!automatic&&(sprint.Running||sprint.State(0,false).Goal!=null)){checkedAt=0;return;}
  var ips=peers.Values.Select(p=>p.port.Address.ToString()).Distinct().ToArray();
  if(ips.Length<(automatic?2:3)||!ips.Contains(reserve.ToString())||!ips.Contains(local.ToString())){checkedAt=0;return;}
  checkId=Guid.NewGuid().ToString("N");
  var payload=JsonSerializer.SerializeToUtf8Bytes(Attach(new Move(key,checkId,"checkpoint",ips.Select(sprint.league.Export).ToArray(),ips,chat.ToArray(),weather,power,hours,sprint.league.stake,sprint.Contacts,++checkNumber,automatic?sprint.Save(now):null,automatic?contacts.Export():null,route),reserve));
  if(payload.Length>49152){checkedAt=0;return;}payload=Packing.Pack(payload);if(payload.Length<=48000)SendMove(reserve,payload);else checkedAt=0;
 }
 bool Vote(IPEndPoint ep,Request r,long now){
  if(snapshot==null||now-checkAt<6300||now-checkAt>22000||!allowed.Contains(ep.Address)||!snapshot.Addresses.Contains(ep.Address.ToString())||ep.Address.Equals(upstream)||r.Leave||!r.Apply||!Member.Valid(r.Nick)||!snapshot.Addresses.All(x=>allowed.Contains(IPAddress.Parse(x))))return false;
  votes[ep.Address]=now;
  if(votes.Count(x=>now-x.Value<1800)<(automatic&&snapshot.Addresses.Length==2?1:snapshot.Addresses.Length/2+1))return false;
  var m=snapshot;
  if(m.Table!=null&&ratings?.Install(m.Table)!=true)return false; sprint.league.Import(m.Addresses,m.Accounts);
  foreach(var msg in m.Messages){chat.Enqueue(msg);chatNumber=msg.Serial;}
  weather=m.Weather;power=m.Power;hours=m.Hours;sprint.league.stake=m.Stake;sprint.RestoreContacts(m.Contacts);
  restoreWorld=now+1800;transfer=m.Id;
  if(automatic){sprint.Resume(m.Race,now,now-checkAt);route=m.Route;foreach(var pair in m.Damage)pendingDamage[pair.Key]=pair.Value;preferPromoted=true;SetPeers(m.Addresses.Where(ip=>ip!=upstream.ToString()&&ip!=local.ToString()));upstream=null;checkedAt=0;reserve=null;readyAt.Clear();due=0;}snapshot=null;Console.WriteLine("Standby active after quorum");return true;
 }
 static void FailoverTest(){
  const string a="127.0.0.1",b="127.0.0.2",c="127.0.0.3";
  using var one=new Room(0,"SIM",a,b,c){reserve=IPAddress.Parse(b)};
  using var two=new Room(one.Port,"SIM",b,a,c){upstream=IPAddress.Parse(a)};
  using var x=new Client(one.Port,"SIM",a,a,"Lead");
  using var y=new Client(one.Port,"SIM",b,a,"Second"){Backup=b,Apply=true};
  using var z=new Client(one.Port,"SIM",c,a,"Third"){Backup=b,Apply=true};
  var p=new Pose(0,0,0,0);var end=Environment.TickCount64+2000;
  x.Ctl=new Control(Text:"checkpoint",Weather:2,Power:83);x.Command(11);
  while(Environment.TickCount64<end){x.Tick(p);y.Tick(p);z.Tick(p);one.Pump();two.Pump();Thread.Sleep(15);}
  if(y.World?.Standby!=b||z.World?.Standby!=b)throw new Exception("not armed");
  one.Dispose();
  long outage=Environment.TickCount64;
  while(Environment.TickCount64-outage<7350){y.Tick(p);two.Pump();Thread.Sleep(25);}
  for(int i=0;i<4;i++){y.Tick(p);two.Pump();Thread.Sleep(14);}
  if(two.Count!=0)throw new Exception("minority activated");
  for(int i=0;i<18;i++){y.Tick(p);z.Tick(p);two.Pump();Thread.Sleep(14);}
  Console.WriteLine($"standby count={two.Count} votes={two.votes.Count} y={y.MovedTo} z={z.MovedTo} players={y.Players.Length} weather={z.World?.Weather} power={z.World?.Power} msgs={z.World?.Chat.Length}");if(two.Count!=2||z.World?.Weather!=2||z.World?.Power!=83||z.World?.Chat.Length!=1||y.Players.Length!=2||y.MovedTo!=b)throw new Exception("failed recovery");
  Console.WriteLine("PASS 3 peer outage, minority blocked, two survivors recover chat");
 }
}

