using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using LocalRoom;
partial class Room{
 record Move(string Key,string Id,string Kind,League.Account[] Accounts=null,string[] Addresses=null,Message[] Messages=null,int Weather=0,int Power=0,float Hours=-1,int Stake=100,bool Contacts=false,long Number=0,Sprint.Progress Race=null,Dictionary<string,int> Damage=null,string Route="",RankState Table=null,string Digest=null,int Index=0,int Total=0,byte[] Block=null);
 IPAddress upstream,destination;
 string transfer="",redirect="";
 byte[] offer;
 long retry;
 readonly System.Collections.Generic.Dictionary<IPAddress,long> readyAt=new();
 void Announce(long now){
  if(upstream==null||transfer!=""||now<retry)return;
  retry=now+750;
  SendMove(upstream,JsonSerializer.SerializeToUtf8Bytes(new Move(key,Guid.NewGuid().ToString("N"),"ready",Addresses:allowed.Select(x=>x.ToString()).ToArray())));
 }
 void SendMove(IPAddress addr,byte[] payload)=>frames.Send(socket,payload,new IPEndPoint(addr,Port));
 bool BeginMove(IPAddress addr){
  if(!readyAt.TryGetValue(addr,out long stamp)||Environment.TickCount64-stamp>2200||destination!=null||upstream!=null||addr.Equals(local)||!allowed.Contains(addr)||sprint.Running||sprint.State(0,false).Goal!=null||!peers.Values.Any(p=>p.port.Address.Equals(addr)))return false;
  var ips=peers.Values.Select(p=>p.port.Address.ToString()).Distinct().ToArray();
  var id=Guid.NewGuid().ToString("N");
  var data=JsonSerializer.SerializeToUtf8Bytes(Attach(new Move(key,id,"offer",ips.Select(sprint.league.Export).ToArray(),ips,chat.ToArray(),weather,power,hours,sprint.league.stake,sprint.Contacts),addr));
  if(data.Length>48000)return false;data=Packing.Pack(data);
  destination=addr;transfer=id;offer=data;retry=0;Console.WriteLine("Transfer started. Keep both hosts running until confirmed.");return true;
 }
 bool TakeMove(IPEndPoint ep,byte[] b){
  if(ep.Port!=Port)return false;

  Move m;try{m=JsonSerializer.Deserialize<Move>(Packing.Unpack(b));}catch(Exception e)when(e is JsonException or InvalidDataException){return true;}
  if(m?.Key!=key||!Guid.TryParseExact(m.Id,"N",out _))return true;
  if(!ReadTable(ep.Address,ref m))return true;
  if(automatic&&m.Kind=="checkpoint"&&ep.Address.Equals(upstream)&&transfer==""&&m.Number>checkNumber&&m.Addresses is {Length:>=2 and <=32}&&m.Addresses.Contains(local.ToString())&&m.Addresses.Contains(upstream.ToString())&&m.Addresses.All(x=>IPAddress.TryParse(x,out var remote)&&remote.ToString()==x&&remote.AddressFamily==local.AddressFamily&&remote.GetAddressBytes()[0]==local.GetAddressBytes()[0])&&m.Addresses.Distinct().Count()==m.Addresses.Length){
   SetPeers(m.Addresses.Where(x=>x!=local.ToString()));
  }
  if(m.Kind=="checkpoint"&&ep.Address.Equals(upstream)&&transfer==""&&m.Number>checkNumber&&
     m.Addresses is {Length:>=2 and <=32}&&m.Accounts!=null&&m.Accounts.Length==m.Addresses.Length&&m.Accounts.All(x=>x!=null)&&
     m.Messages is {Length:<=8}&&m.Messages.All(x=>x!=null)&&m.Addresses.Distinct().Count()==m.Addresses.Length&&
     m.Addresses.Contains(local.ToString())&&m.Addresses.All(x=>IPAddress.TryParse(x,out var ip)&&allowed.Contains(ip))){
   if(automatic&&(m.Race?.Valid(m.Addresses)!=true||m.Damage is not {Count:<=32}))return true;if(m.Table!=null&&!Ratings.Valid(m.Table))return true;snapshot=m;checkNumber=m.Number;checkAt=Environment.TickCount64;votes.Clear();
   SendMove(upstream,JsonSerializer.SerializeToUtf8Bytes(new Move(key,m.Id,"checked")));return true;
  }
  if(m.Kind=="checked"&&m.Id==checkId&&ep.Address.Equals(reserve)){checkedAt=Environment.TickCount64;return true;}
  if(m.Kind=="ready"&&m.Addresses!=null&&(automatic&&ep.Address.Equals(reserve)||allowed.All(a=>m.Addresses.Contains(a.ToString())))){readyAt[ep.Address]=Environment.TickCount64;return true;}
  if(m.Kind=="ack"&&m.Id==transfer&&ep.Address.Equals(destination)&&offer!=null){
   redirect=destination.ToString();offer=null;Console.WriteLine("Transfer confirmed. Redirecting clients.");return true;
  }
  if(m.Kind!="offer"||!ep.Address.Equals(upstream))return true;
  if(transfer==""){
   if(m.Addresses==null||m.Accounts==null||m.Messages==null||m.Addresses.Length>32||m.Addresses.Length!=m.Accounts.Length||m.Addresses.Any(x=>!IPAddress.TryParse(x,out var a)||!allowed.Contains(a))||m.Accounts.Any(x=>x==null)||m.Messages.Length>8||m.Messages.Any(x=>x==null))return true;
   if(m.Table!=null&&ratings?.Install(m.Table)!=true)return true; sprint.league.Import(m.Addresses,m.Accounts);
   foreach(var msg in m.Messages){chat.Enqueue(msg);chatNumber=msg.Serial;}
   weather=m.Weather;power=m.Power;hours=m.Hours;sprint.league.stake=m.Stake;sprint.RestoreContacts(m.Contacts);restoreWorld=Environment.TickCount64+1800;transfer=m.Id;
   Console.WriteLine("Transfer accepted. Active room.");
  }
  if(transfer==m.Id)SendMove(upstream,JsonSerializer.SerializeToUtf8Bytes(new Move(key,transfer,"ack")));
  return true;
 }
 static void MoveTest(){
  string a="127.0.0.1",b="127.0.0.2",c="127.0.0.3";
  using var one=new Room(0,"TEST",a,b,c);
  using var two=new Room(one.Port,"TEST",b,a,c){upstream=IPAddress.Parse(a)};
  Client Make(string ip,string name)=>new Client(one.Port,"TEST",ip,a,name){Backup=b};
  using var x=Make(a,"First");using var y=Make(b,"Second");using var z=Make(c,"Third");
  void Run(int count){for(int i=0;i<count;i++){foreach(var t in new[]{x,y,z})t.Tick(new Pose(0,0,0,0));Thread.Sleep(6);one.Pump();two.Pump();Thread.Sleep(6);}}
  var folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N"));
  one.ratings=new Ratings(folder,"testA");two.ratings=new Ratings(folder,"testB");
  for(int i=0;i<650;i++)one.ratings.Bind(i.ToString(),Guid.NewGuid().ToString("N"),"Test"+i);
  one.ratings.Finish(Guid.NewGuid().ToString("N"),"ABCDEF123456","Haruna",Enumerable.Range(0,650).ToDictionary(i=>i.ToString(),i=>5000+i));
  if(one.BeginMove(IPAddress.Parse(b)))throw new Exception("offline");Run(6);x.Ctl=new Control(Text:"move",Weather:1,Power:49);x.Command(11);Run(5);
  if(one.BeginMove(IPAddress.Parse("127.0.0.5"))||!one.BeginMove(IPAddress.Parse(b)))throw new Exception("transfer guard");
  Run(170);
  if(two.ratings.State.Drivers.Count!=650||two.ratings.State.Server!=one.ratings.State.Server||one.redirect!=b||two.Count!=3||x.World.Chat.Length!=1||new[]{x,y,z}.Any(t=>t.MovedTo!=b||t.Players.Length!=3))throw new Exception("transfer failed");
  Console.WriteLine("PASS standby takeover, 3 redirected clients, retained chat and rejected unlisted target");
 }
}
