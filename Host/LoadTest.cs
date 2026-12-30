using System;
using System.Diagnostics;
using System.Threading;
using System.Linq;
using LocalRoom;
partial class Room{
 static void LoadTest(int n){
  var ips=Enumerable.Range(1,n).Select(i=>"127.0.0."+i).ToArray();
  using var room=new Room(0,"OK",ips[0],ips[1..]);
  if(n==32){bool blocked=false;try{room.SetPeers(Enumerable.Range(2,32).Select(i=>"127.0.0."+i));}catch(ArgumentException){blocked=true;}if(!blocked)throw new Exception("33rd admitted");Console.WriteLine("PASS 33rd IP refused");}
  var clients=ips.Select((ip,i)=>new Client(room.Port,"OK",ip,ips[0],"D"+i)).ToArray();
  var watch=Stopwatch.StartNew();
  var cpu=Process.GetCurrentProcess().TotalProcessorTime;
  void Frame(int t){
   for(int i=0;i<n;i++)clients[i].Tick(new Pose(2*i,1,t,110));
   Thread.Sleep(2);room.Pump();Thread.Sleep(2);
  }
  for(int t=0;t<5;t++)Frame(t);
  clients[0].Ctl=new Control(Text:"hello",Hours:3,Weather:2,Power:80);
  clients[0].Command(11);
  clients[1].State=new Drive(7,1,2,4200,40);
  Frame(5);Frame(6);Frame(7);
  if(clients.Any(c=>c.Players.Length!=n||c.World.Weather!=2||c.World.Hours!=3||c.World.Chat.Length!=1||c.Players.Single(m=>m.Id==clients[1].Id).State.Zone!=7))throw new Exception("social");
  clients[0].Ctl=new Control(Target:clients[2].Id);clients[0].Command(12);
  for(int t=8;t<12;t++)Frame(t);
  if(!clients[2].Race.Owner||clients[0].Race.Owner)throw new Exception("leader");
  clients[2].Command(14);
  for(int t=12;t<16;t++)Frame(t);
  if(clients[1].World.Stake!=250)throw new Exception("stake");
  for(int i=0;i<n;i++){clients[i].State=new Drive(0,3,1,6500,90,20,4,135,true,3);var bytes=new byte[66022];new Random(42+i).NextBytes(bytes);clients[i].SetCar(4,bytes);}
  var start=watch.ElapsedMilliseconds;
  for(int t=0;t<100;t++){
   Frame(t);
   int wait=(int)(start+(t+1)*50-watch.ElapsedMilliseconds);
   if(wait>0)Thread.Sleep(wait);
  }
  Frame(101);Frame(102);
  int min=clients.Min(c=>c.Skins.Values.Count(x=>x.Data?.Length==66022));
  foreach(var client in clients)foreach(var pair in client.Skins){
   var expected=new byte[66022];new Random(42+Array.FindIndex(clients,c=>c.Id==pair.Key)).NextBytes(expected);
   if(pair.Value.Data==null||!pair.Value.Data.SequenceEqual(expected))throw new Exception("payload differs");
  }
  int full=clients.Count(c=>c.Players.Length==n);
  Console.WriteLine($"UDP {n} IP: {full} full lists; min complete builds {min}/{n-1}; 100 ticks in {watch.ElapsedMilliseconds-start}ms; combined CPU {(Process.GetCurrentProcess().TotalProcessorTime-cpu).TotalSeconds:F2}s, RSS {Environment.WorkingSet/1048576}MiB");
  if(full!=n||min!=n-1)throw new Exception("load");
  clients[2].Dispose();Thread.Sleep(10);room.Pump();
  foreach(var c in clients.Where((c,i)=>i!=2)){c.Tick(new Pose(0,1,2,3));}
  Thread.Sleep(10);room.Pump();Thread.Sleep(10);clients[0].Tick(new Pose(0,1,2,3));
  if(room.leader!=clients[0].Id)throw new Exception("fallback");
  for(int i=0;i<n;i++)if(i!=2)clients[i].Dispose();
  Console.WriteLine("PASS chat, zones, telemetry, weather, time, stake change, owner transfer + fallback");
 }
}

