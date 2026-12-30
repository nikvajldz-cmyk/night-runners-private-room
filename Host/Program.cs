using System;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using LocalRoom;
using System.IO;
partial class Room:IDisposable{
 readonly Dictionary<string,Piece[]> builds=new();
 readonly Dictionary<string,(int model,int version)> identity=new();
 readonly ContactSolver contacts=new(); readonly Sprint sprint=new();
 readonly UdpClient socket;
 readonly string key;
 readonly Dictionary<string,(IPEndPoint port,long seq,long time,Pose pose,string nick)> peers=new();
 readonly Dictionary<string,(long seq,long until)> retired=new();
 public int Port=>((IPEndPoint)socket.Client.LocalEndPoint).Port;
 public int Count=>peers.Count;
 readonly IPAddress local;
 HashSet<IPAddress> allowed;
 bool single;
 readonly Dictionary<string,HashSet<(int,int,string)>> activeFlow=new();
 public Room(int port,string code,string bind="127.0.0.1",params string[] friends){
  if(port!=0&&!IPAddress.IsLoopback(IPAddress.Parse(bind)))sprint.league=new League(Path.Combine(AppContext.BaseDirectory,"room-stats.json"));
  local=Client.Bind(bind,bind);key=code;single=!IPAddress.IsLoopback(local)||friends.Length>0;
  limit=single?RoomLogin.Capacity:8;SetPeers(friends);
  socket=new(new IPEndPoint(local,port));socket.Client.ReceiveBufferSize=2097152;
 }
 public void SetPeers(IEnumerable<string> ips){
  var next=new HashSet<IPAddress>{local};
  foreach(var raw in ips){
   var line=raw.Trim(); if(line.Length==0||line.StartsWith("#"))continue;
   if(!IPAddress.TryParse(line,out var ip)||ip.ToString()!=line||ip.AddressFamily!=AddressFamily.InterNetwork||
      ip.GetAddressBytes()[0]!=local.GetAddressBytes()[0]||!next.Add(ip)||next.Count>limit)
    throw new ArgumentException("Expected up to 31 distinct peer IPv4 addresses, excluding host.");
  }
  allowed=next;
  foreach(var id in peers.Keys.Where(id=>!Trusted(peers[id].port.Address)).ToArray())peers.Remove(id);
 }
 long probeWindow;int probes; readonly Frames frames=new();
 public void Pump(){
  long now=Environment.TickCount64;
  foreach(var id in retired.Keys.Where(x=>retired[x].until<now).ToArray())retired.Remove(id);
  foreach(var id in peers.Keys.Where(x=>now-peers[x].time>(states.GetValueOrDefault(x)?.Zone==1024?30000:6000)).ToArray()){
   retired[id]=(peers[id].seq,now+5000);peers.Remove(id);
  }
  Sweep(now);Announce(now);Checkpoint(now);PumpTable(now);
  if(offer!=null&&now>=retry){SendMove(destination,offer);retry=now+400;}
  for(int i=0;i<64 && socket.Available>0;i++){
   IPEndPoint ep=null;byte[] b;try{b=socket.Receive(ref ep);}catch(SocketException err)when(err.SocketErrorCode==SocketError.ConnectionReset||err.SocketErrorCode==SocketError.ConnectionRefused){continue;}
   if(b.Length>12000||ep.Address.GetAddressBytes()[0]!=local.GetAddressBytes()[0])continue;
   if(b.Length==38&&b[0]==78&&destination==null&&(upstream==null||transfer!="")){
    if(now>=probeWindow){probeWindow=now+1000;probes=0;}
    if(++probes<=48){
     var response=RoomInvite.Reply(b,local.ToString(),key);
     if(response!=null)socket.Send(response,response.Length,ep);
    }
    continue;
   }
   bool trusted=Trusted(ep.Address);
   if(!trusted&&(b.Length>1600||(upstream!=null&&transfer=="")||destination!=null))continue;
   
   Request r;
   try{
    if(!trusted&&b.Length>0&&b[0]==94)continue;
    b=frames.Join(b,ep);if(b==null)continue;
    if(trusted&&(allowed.Contains(ep.Address)||automatic&&ep.Address.Equals(reserve))&&TakeMove(ep,b))continue;
    b=Packing.Unpack(b);if(b.Length>16000)continue;
    r=BinaryWire.ReadRequest(b);
   }catch(Exception e)when(BinaryWire.Bad(e)){continue;}
   if(r?.V!=13||r.Code!=key||!Guid.TryParseExact(r.Id,"N",out _)||r.Seq<=0)continue;
   if(upstream!=null&&transfer==""&&!Vote(ep,r,now))continue;
   if(!trusted){ApplyForEntry(r,ep,now);continue;}
   if(redirect!=""){var msg2=System.Text.Encoding.ASCII.GetBytes(">"+redirect);socket.Send(msg2,msg2.Length,ep);continue;}
   Announce(now);
  if(offer!=null)continue;
   if(peers.TryGetValue(r.Id,out var p)){
    if(!p.port.Equals(ep))continue;
    if(p.seq>=r.Seq){
     // Delayed immutable chunks can fill holes, but must never replay inputs or reset the clock.
     if(p.seq-r.Seq<64&&r.Part is Piece late&&late.Valid()&&identity.TryGetValue(r.Id,out var cur)&&cur.version==late.Version&&cur.model==late.Model&&builds.TryGetValue(r.Id,out var buf)&&buf.Length==late.Total)
      buf[late.Index]??=late;
     continue;
    }

   }else if(peers.Count>=limit||peers.Values.Any(x=>single?x.port.Address.Equals(ep.Address):x.port.Equals(ep))||(retired.TryGetValue(r.Id,out var prev)&&prev.seq>=r.Seq)||retired.Count>=512)continue;
   if(journey==null&&!r.Leave){
    if(r.Action is >=22 and <=28||r.Story!=null)r=r with{Action=r.Action is >=22 and <=28?0:r.Action,Story=null};
    if(r.State?.Zone==1023)r=r with{State=new Drive(Zone:1024),Cars=null,Crowd=null};
   }
   if(r.Leave){if(peers.Remove(r.Id))retired[r.Id]=(long.MaxValue,now+5000);continue;}
   if(r.Car?.Valid()!=true||r.State?.Valid()==false)continue;
   string nick=p.nick;
   if(nick==null){
    if(!Member.Valid(r.Nick))continue;
    nick=r.Nick;
    for(int suffix=2;peers.Values.Any(v=>String.Equals(v.nick,nick,StringComparison.OrdinalIgnoreCase));suffix++)
     nick=r.Nick.Substring(0,Math.Min(15-suffix.ToString().Length,r.Nick.Length))+"_"+suffix;
   }
   peers[r.Id]=(ep,r.Seq,now,r.Car,nick);
   var access=Moderate(r,ep,now);if(journey!=null){PaymentCommand(r);ReadStory(r,now);}
   bool owner=Social(r,nick,now);
   foreach(var gone in identity.Keys.Where(k=>!peers.ContainsKey(k)).ToArray()){identity.Remove(gone);builds.Remove(gone);}
   var part=r.Part?.Valid()==true?r.Part:null;
   if(part!=null){
    var old=identity.GetValueOrDefault(r.Id);if(old.model!=0&&old.model!=part.Model&&part.Version>old.version)contacts.ResetCar(r.Id);
    if(part.Version<old.version||part.Version==old.version&&part.Model!=old.model)part=null;
    else {
     if(part.Version>old.version||!builds.ContainsKey(r.Id))builds[r.Id]=new Piece[part.Total];
     var slots=builds[r.Id];
     if(slots.Length!=part.Total)part=null;
     else{identity[r.Id]=(part.Model,part.Version);slots[part.Index]??=part;part=slots[part.Index];}
    }
   }
   var all=peers.Select(x=>new Member(x.Key,x.Value.pose,x.Value.nick,states.GetValueOrDefault(x.Key)??new Drive(),Model:identity.GetValueOrDefault(x.Key).model,Revision:identity.GetValueOrDefault(x.Key).version)).ToArray();

   sprint.league.Join(r.Id,single?ep.Address.ToString():r.Id,r.Action,r.Serial);
   sprint.league.Prune(all);
   ratings?.Bind(r.Id,r.Rider,r.Nick);sprint.Update(r,owner,now,all);route=sprint.routeName;sprint.Record(ratings,route);
   if(pendingDamage.Remove(r.Id,out int priorDamage))contacts.Resume(r.Id,priorDamage);contacts.Update(all,r.Id,now,sprint.Contacts);contacts.Prune(all);Service(all,r,now);AssignBays(all);GroupTraffic(now);var raceNow=sprint.State(now,owner,r.Id);var data=BinaryWire.Encode(new Snapshot(13,r.Id,r.Seq,all,raceNow,sprint.league.Info(r.Id),World(r.Id) with {Sky=sprint.sky,Top=ratings==null?null:r.Ranking<0?new Board(ratings.State.Server,-1,0,"",Array.Empty<Placing>()):ratings.View(r.Ranking),Mission=Mission(all,raceNow),Book=StoryFor(all,r.Id,now),Workshop=journey?.ServiceInfo(now),Payment=journey==null?null:Slip(r.Id),PayError=journey==null?null:payErrors.GetValueOrDefault(r.Id)},contacts.Get(r.Id,now),r.Serial,access,builds.TryGetValue(r.Id,out var done)&&Array.TrueForAll(done,v=>v!=null)?done[0].Version:0));
   frames.Send(socket,data,ep);
   var traffic=TrafficOwner(r.Id)==r.Id&&r.Cars!=null&&r.Cars.Length<=(states[r.Id].Zone==0?16:48)&&Array.TrueForAll(r.Cars,x=>x?.Valid()==true)?r.Cars:null;
   if(traffic!=null){
    foreach(var gone in activeFlow.Keys.Where(k=>!peers.ContainsKey(k)).ToArray())activeFlow.Remove(gone);
    activeFlow.TryGetValue(r.Id,out var prior);
    traffic=traffic.Where(t=>(states[r.Id].Zone==0&&prior?.Contains((t.Id,t.Seed,t.Pool))==true)||!all.Any(m=>m.State.Zone==states[r.Id].Zone&&RoadSpace.Overlap(t.P,m.Car))).DistinctBy(t=>t.Id).ToArray();
    if(states[r.Id].Zone==0)activeFlow[r.Id]=traffic.Select(t=>(t.Id,t.Seed,t.Pool)).ToHashSet();else activeFlow.Remove(r.Id);
   }else activeFlow.Remove(r.Id);
   // Repair one missing visual chunk per guest request window, only within the same scene.
   if(r.Seq%4==0)foreach(var req in received[r.Id]){
    if(req==null||req.Length>30||!req.Contains('?'))continue;
    var fields=req.Split('?');
    if(fields.Length!=2||!int.TryParse(fields[1],out int idx)||idx<0)continue;
    var keyId=identity.Keys.FirstOrDefault(k=>k!=r.Id&&states[k].Zone==states[r.Id].Zone&&fields[0]==k.Substring(0,10)+":"+identity[k].version);
    if(keyId==null||!builds.TryGetValue(keyId,out var cache)||idx>=cache.Length||cache[idx]==null)continue;
    var repair=BinaryWire.Encode(new Relay(r.Id,r.Seq,keyId,cache[idx],null,peers[keyId].seq));
    frames.Send(socket,repair,ep);break;
   }
   var crowd=TrafficOwner(r.Id)==r.Id&&r.Crowd is {Length:<=32}&&Array.TrueForAll(r.Crowd,c=>c?.Valid()==true&&Math.Abs(c.P.X-r.Car.X)<500&&Math.Abs(c.P.Z-r.Car.Z)<500&&Math.Abs(c.P.Y-r.Car.Y)<100)?r.Crowd:null;
   if(part!=null||crowd!=null||traffic!=null||builds.ContainsKey(r.Id))foreach(var other in peers){
    if(other.Key==r.Id||states[other.Key].Zone!=states[r.Id].Zone)continue;
    var piece=part;
    if(piece==null&&builds.TryGetValue(r.Id,out var known))piece=known[(int)(r.Seq%known.Length)];
    if(piece!=null&&Array.IndexOf(received[other.Key],r.Id.Substring(0,10)+":"+piece.Version)>=0)piece=null;
    if(crowd!=null&&TrafficOwner(other.Key)==r.Id)frames.Send(socket,BinaryWire.Encode(new Relay(other.Key,other.Value.seq,r.Id,null,null,r.Seq,states[r.Id].Zone,crowd)),other.Value.port);
    if(piece==null&&traffic==null)continue;
    if(piece!=null)frames.Send(socket,BinaryWire.Encode(new Relay(other.Key,other.Value.seq,r.Id,piece,null,r.Seq)),other.Value.port);
    if(traffic!=null&&TrafficOwner(other.Key)==r.Id)frames.Send(socket,BinaryWire.Encode(new Relay(other.Key,other.Value.seq,r.Id,null,traffic,r.Seq,states[r.Id].Zone)),other.Value.port);
   }
  }
 }
 public void Dispose()=>socket.Dispose();
 Client echo;long echoAt;int echoVersion;string echoFor;
 readonly Queue<Pose> history=new();
 void Practice(){
  if(!IPAddress.IsLoopback(local)||Environment.TickCount64<echoAt)return;
  echoAt=Environment.TickCount64+50;
  var lead=peers.FirstOrDefault(x=>x.Key!=echo?.Id);
  if(lead.Key==null){echo?.Dispose();echo=null;history.Clear();echoVersion=0;return;}
  if(echoFor!=lead.Key){history.Clear();echoFor=lead.Key;echoVersion=0;}
  echo??=new Client(Port,key,nickname:"Echo");
  history.Enqueue(lead.Value.pose);
  var point=history.Count>24?history.Dequeue():history.Peek();
  if(history.Count<24){
   float yaw=point.Yaw*MathF.PI/180;
   point=point with {X=point.X-8*MathF.Sin(yaw),Z=point.Z-8*MathF.Cos(yaw)};
  }
  if(echo.Skins.TryGetValue(lead.Key,out var skin)&&skin.Data!=null&&skin.Version!=echoVersion){
   echo.SetCar(skin.Model,skin.Data);echoVersion=skin.Version;Console.WriteLine($"Echo received model {skin.Model} ({skin.Data.Length} bytes)");
  }
  echo.Tick(point);
 }
 static void Main(string[] args){
  if(args.Length!=2||args[0] is not ("dedicated" or "game")){RunMain(args);return;}
  try{RunMain(args);}
  catch(System.Net.Sockets.SocketException ex){Console.Error.WriteLine("UDP "+ex.SocketErrorCode);Environment.ExitCode=2;}
  catch(Exception ex)when(ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException or FormatException or InvalidOperationException){Console.Error.WriteLine("Host: "+ex.GetType().Name);Environment.ExitCode=3;}
 }
 static void RunMain(string[] args){
  if(args.FirstOrDefault()=="battle"){Sprint.BattleTest();BattleUdp();return;}if(args.FirstOrDefault()=="ranks"){RankingTest();MoveTest();return;}if(args.FirstOrDefault()=="load"){LoadTest(16);LoadTest(32);return;}if(args.FirstOrDefault()=="test"){Test();return;}
  string key=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(6));
  var file=Path.Combine(AppContext.BaseDirectory,"peers.txt");
  if(args.Length==3&&args[0]=="reserve"){RunSpare(args[1],args[2]);return;}
  bool dedicated=args.Length==2&&args[0]=="dedicated";
  bool embedded=dedicated||args.Length==2&&args[0]=="game";
  if(embedded)args=new[]{args[1]};
  bool practice=args.Length==1&&args[0]=="practice";
  if(practice)args=Array.Empty<string>();
  IPAddress from=null;
  if(args.Length==3&&args[0]=="standby"){
   from=IPAddress.Parse(args[2]);args=new[]{args[1]};
   Console.WriteLine("Enter current room code");key=(Console.ReadLine()??"").Trim();
   if(key.Length!=12||!key.All(Uri.IsHexDigit))throw new ArgumentException("Invalid code");
  }
  bool watch=!embedded&&args.Length==1;
  using var room=args.Length==0?new Room(RoomLogin.Port,key):new Room(RoomLogin.Port,key,args[0],watch?(File.Exists(file)?File.ReadAllLines(file):Array.Empty<string>()):args.Skip(1).ToArray());
  if(embedded&&Environment.GetEnvironmentVariable("NR_ROOM_COOP")=="1")room.bank=new YenBank(Path.Combine(AppContext.BaseDirectory,"Transfers",room.local+"-"+room.Port+".json"));
  room.automatic=embedded&&!dedicated;if(embedded)room.single=true;if(embedded)room.limit=RoomLogin.Capacity;
  if(embedded&&Environment.GetEnvironmentVariable("NR_ROOM_COOP")=="1"){
   room.limit=2;room.automatic=false;
   string id=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Environment.GetEnvironmentVariable("NR_ROOM_TITLE")??"Haruna")));
   room.journey=new Journey(Path.Combine(AppContext.BaseDirectory,"Campaign",id+".json"));
  }
   room.sprint.Configure(room.journey==null,Environment.GetEnvironmentVariable("NR_ROOM_RACE"));
  if(room.journey==null)room.sprint.sky=Clean(Environment.GetEnvironmentVariable("NR_ROOM_SKY")??"",64);
  try{room.ratings=new Ratings(Path.Combine(AppContext.BaseDirectory,"Rankings"),(dedicated?"D":"L")+"|"+room.Port+"|"+(room.journey==null?"MP":"COOP")+"|"+(Environment.GetEnvironmentVariable("NR_ROOM_TITLE")??"Haruna"));}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidDataException){Console.Error.WriteLine("Rankings unavailable");}
  if(from!=null){if(!room.allowed.Contains(from)||from.Equals(room.local))throw new ArgumentException("Source not allowed");room.upstream=from;}

  bool independent=dedicated&&Environment.GetEnvironmentVariable("NR_ROOM_DETACH")=="1";
  if(independent)room.ControlHost(key);
  Console.WriteLine($"{room.local}:{room.Port} code {key}");
  if(independent)Console.SetOut(TextWriter.Null);
  var stop=embedded&&!independent?System.Threading.Tasks.Task.Run(()=>Console.ReadLine()):null;
  int n=-1;long poll=0;string previous=null;
  while(!room.quitHost&&(stop==null||!stop.IsCompleted)){
   if(watch && Environment.TickCount64>=poll){
    poll=Environment.TickCount64+1500;
    try{
     var reserveFile=Path.Combine(AppContext.BaseDirectory,"standby.txt");
     if(!room.automatic&&room.upstream==null&&File.Exists(reserveFile)&&IPAddress.TryParse(File.ReadAllText(reserveFile).Trim(),out var ip)&&room.allowed.Contains(ip)&&!ip.Equals(room.local))room.reserve=ip;
     else if(!room.automatic)room.reserve=null;
     var move=Path.Combine(AppContext.BaseDirectory,"transfer.txt");
     if(File.Exists(move)&&room.destination==null&&room.upstream==null){
      var address=File.ReadAllText(move).Trim();
      File.Move(move,move+"."+Guid.NewGuid().ToString("N")+".used");
      if(!IPAddress.TryParse(address,out var to)||!room.BeginMove(to))Console.WriteLine("Transfer refused. Reset race and check target.");
     }
     var text=File.Exists(file)?File.ReadAllText(file):"";
     if(text!=previous){room.SetPeers(text.Split('\n'));Console.WriteLine($"Allowed IPs: {room.allowed.Count}/{room.limit}");previous=text;}
    }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){
     if(previous!="INVALID")Console.WriteLine("Cannot load peers.txt; retaining previous list.");previous="INVALID";
    }
   }
   try{room.Pump();if(practice)room.Practice();}catch(SocketException){}
   if(n!=room.Count)Console.WriteLine($"Players {n=room.Count}");Thread.Sleep(10);
  }
 }
 static void Test(){  var rgba=new byte[262144];for(int i=0;i<rgba.Length;i++)rgba[i]=(byte)(i%193);
  var packed=RoomImage.Encode(rgba);
  if(packed==null||!RoomImage.Decode(packed).SequenceEqual(rgba)||RoomImage.Decode(packed[..^2])!=null)throw new Exception("livery");
  new Random(123).NextBytes(rgba);if(RoomImage.Encode(rgba)!=null||!RoomImage.Decode(rgba[..65536]).SequenceEqual(rgba[..65536]))throw new Exception("fallback");
  var sample=new Drive(Measured:true,Wheels:0xffff0000fe030abcUL,Left:-356,Right:-287);
  for(int i=1;i<=84;i++){
   var rq=new Request(13,"SIM",Guid.NewGuid().ToString("N"),1,new Pose(0,0,0,0),Part:new Piece(i,1,0,1,new byte[]{3}),State:sample);
   var read=BinaryWire.ReadRequest(Packing.Unpack(BinaryWire.Encode(rq)));
   if(read.State!=sample||read.Part.Model!=i||!read.Part.Valid())throw new Exception("drive");
  }
  Console.WriteLine("PASS 84 model IDs, separate wheel RPM and angles, 256 RGBA, fallback, truncation");

  using(var trainer=new Room(0,"local")){
   using var player=new Client(trainer.Port,"local");
   player.SetCar(4,new byte[486]);
   for(int i=0;i<35;i++){player.Tick(new Pose(i,1,2,0));Thread.Sleep(5);trainer.Pump();trainer.echoAt=0;trainer.Practice();Thread.Sleep(5);}
   if(player.Players.Length!=2||player.Skins.Values.Single().Data.Length!=486||player.Players.Single(m=>m.Nick=="Echo").Car.X>=25)throw new Exception("echo");
   trainer.echo.Dispose();Console.WriteLine("PASS loopback replay companion and build return");
  }
  ApprovalTest();MoveTest();FailoverTest();BayTest();ContactSolver.Test();League.Test();Sprint.Test();
  var ips=Enumerable.Range(1,9).Select(i=>"127.0.0."+i).ToArray();
  using(var server=new Room(0,"OK",ips[0],ips[1..8])){
   var clients=ips.Select((ip,i)=>new Client(server.Port,"OK",ip,ips[0],"Car"+i)).ToArray();
   for(int t=0;t<5;t++){
    foreach(var c in clients)c.Tick(new Pose(t,2,3,90));
    Thread.Sleep(20);server.Pump();Thread.Sleep(20);
   }
   if(server.Count!=8||clients.Take(8).Any(c=>c.Players.Length!=8)||clients[8].Players.Length!=0)throw new Exception("IP test");
   Console.WriteLine("PASS eight distinct IPs each see eight players; ninth excluded");
   void Frame(float x){
    for(int j=0;j<8;j++)clients[j].Tick(new Pose(x,j,0,90,5,7));
    Thread.Sleep(15);server.Pump();Thread.Sleep(15);
   }
   if(!RoadSpace.Overlap(new Pose(0,0,0,0),new Pose(0,0,3,90))||RoadSpace.Overlap(new Pose(0,0,0,0),new Pose(3,0,0,0))||RoadSpace.Overlap(new Pose(0,0,0,0),new Pose(0,5,0,0)))throw new Exception("geometry");
   for(int j=0;j<8;j++)clients[j].SetCar(j+1,new byte[]{(byte)j});
   clients[0].Outgoing=new[]{new Traffic(8,1,42,3,10,5,new Pose(0,0,0,90)),new Traffic(9,1,42,3,10,5,new Pose(0,0,15,90),"van")};
   for(int j=0;j<8;j++)Frame(0);
   foreach(var c in clients.Take(8)){
    if(c!=clients[0]&&(c.Cars.Length!=1||c.Cars[0].Pool!="van"))throw new Exception("overlap");
    foreach(var peer in c.Players.Where(m=>m.Id!=c.Id))if(c.Skins[peer.Id].Model!=peer.Model||c.Skins[peer.Id].Data[0]!=peer.Model-1)throw new Exception("identity");
   }
   var before=clients[0].Outgoing;
   clients[0].Outgoing=new[]{before[1] with {P=before[0].P}};
   for(int j=0;j<8;j++)Frame(0);
   if(clients[1].Cars.Length!=1||clients[1].Cars[0].Id!=9)throw new Exception("contact removed active car");
   clients[0].Outgoing=new[]{before[1] with {P=before[0].P,Seed=888}};
   for(int j=0;j<8;j++)Frame(0);
   if(clients[1].Cars.Length!=0)throw new Exception("reused pool spawned inside car");
   clients[0].Outgoing=before;
   Console.WriteLine("PASS active contact retained, recycled identity blocked");
   Console.WriteLine("PASS model identity across 8 clients, occupied lane, cross traffic, bridge, traffic pool");
   var payload=Enumerable.Range(0,66022).Select(x=>(byte)(x%251)).ToArray();
   foreach(var c in clients.Take(8))c.SetCar(9,payload);
   clients[0].Outgoing=new[]{new Traffic(11,1,42,3,10,5,new Pose(1,1,31,1),"pool-a")};
   clients[0].Command(1);Frame(500);Frame(500);Frame(0);Frame(0);
   foreach(var c in clients.Take(8))c.Command(5);
   Frame(0);Frame(0);
   for(int i=0;i<90;i++)Frame(0);
   if(clients.Take(8).Any(c=>c.Skins.Values.Count(s=>s.Data!=null&&s.Data.SequenceEqual(payload))!=7)||clients[6].Cars.Length!=1)throw new Exception("relay");
   clients[0].Outgoing=Enumerable.Range(1,16).Select(k=>new Traffic(k,1,k,1,20,15,new Pose(0,0,100+k*10,0,Ms:1000,Vz:15),"pool-vehicle")).ToArray();
   for(int cycle=0;cycle<8;cycle++)Frame(0);
   if(clients.Skip(1).Take(7).Any(c=>c.Cars.Length!=16))throw new Exception("16 traffic");
   Console.WriteLine("PASS 16 traffic replicas to seven clients");
   clients[0].Outgoing=new[]{new Traffic(11,1,42,3,10,5,new Pose(1,1,31,1),"pool-a")};
   var damaged=new Skin();
   foreach(var slot in server.builds[clients[0].Id])if(slot.Index!=64)damaged.Receive(slot);
   clients[1].Skins[clients[0].Id]=damaged;
   for(int j=0;j<15;j++)Frame(0);
   if(damaged.Data==null||!damaged.Data.SequenceEqual(payload))throw new Exception("repair");
   Console.WriteLine("PASS repair missing chunk 64 before full retransmit");
   Console.WriteLine("PASS seven byte-exact 66022-byte builds per client and shared traffic");
   clients[0].Command(2);Frame(0);Frame(0);Frame(0);
   if(clients.Take(8).Any(c=>c.Race?.Countdown<=0||c.Race.Results.Length!=8))throw new Exception("countdown");
   var ticket=new CareerTicket();var started=clients[0].Race;
   ticket.Watch(started,clients[0].Id);
   for(int tick=0;tick<104;tick++){Frame(0);Thread.Sleep(20);}
   Frame(500);Frame(500);Frame(500);
   if(clients.Take(8).Any(c=>c.Race.Results.Any(r=>r.Ms<0)))throw new Exception("results");
   var folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
   int paid=0;
   for(int i=0;i<2;i++){
    ticket.Watch(started,clients[0].Id);ticket.Watch(clients[0].Race,clients[0].Id);
    ticket.Consume(folder,(cash,rep)=>{if(cash<=0||rep<=0)throw new Exception("amount");paid++;});
    ticket=new CareerTicket();
   }
   if(paid!=1)throw new Exception("duplicate offline reward");
   File.Delete(Path.Combine(folder,started.EventId+".claimed"));Directory.Delete(folder);
   Console.WriteLine("PASS observed race, one local reward callback across repeated results and new client ledger");
   Console.WriteLine("PASS 8 UDP clients received start and 8 finish times");
   clients[0].Command(3);clients[0].Command(1);
   for(int i=0;i<6;i++)Frame(420);
   if(clients[1].Race.Goal?.X!=420)throw new Exception("queued commands");
   clients[0].Ctl=new Control(Target:clients[1].Id);clients[0].Command(15);
   for(int i=0;i<5;i++)Frame(0);
   clients[1].Command(5);clients[2].Command(5);
   for(int i=0;i<5;i++)Frame(0);
   if(clients[0].Race.Ready.Length!=2||clients[2].Race.Ready.Contains(clients[2].Id))throw new Exception("invite isolation");
   if(clients[1].ResponseMs<=0)throw new Exception("ACK timing");
   Console.WriteLine("PASS response time sampling");
   Console.WriteLine("PASS queued reset and rematch, directed UDP invite, spectator excluded");
   var framesTest=new Frames();var endTest=new IPEndPoint(IPAddress.Loopback,321);
   var framePayload=new byte[48000];new Random(91).NextBytes(framePayload);
   var split=framesTest.Split(framePayload).Reverse().ToArray();
   if(split.Any(b=>b.Length>1200)||framesTest.Join(new byte[1201],endTest)!=null||framesTest.Join(split[0],endTest)!=null)throw new Exception("MTU");
   var joined=split.Select(b=>framesTest.Join(b,endTest)).Single(b=>b!=null);
   if(!joined.SequenceEqual(framePayload)||clients.Take(8).Any(c=>!c.Uploaded))throw new Exception("assembly / ack");
   Console.WriteLine("PASS 48k reversed fragments, duplicates, oversized drops, 8 build ACK");
   for(int i=0;i<10;i++){
    for(int j=0;j<8;j++)clients[j].Tick(new Pose(j<4?0:1000,j,0,90,5,7));
    Thread.Sleep(15);server.Pump();Thread.Sleep(15);
   }
   var owners=clients.Take(8).Select(c=>c.World.TrafficOwner).Distinct().ToArray();
   if(owners.Length!=2||clients.Skip(4).Take(4).Any(c=>c.World.TrafficOwner==clients[0].Id||c.Cars.Length>0))throw new Exception("split traffic");
   for(int i=0;i<8;i++)Frame(0);
   if(clients.Take(8).Any(c=>c.World.TrafficOwner!=clients[0].Id))throw new Exception("merge traffic");
   Console.WriteLine("PASS 1 km split into two traffic groups, no cross-feed, merge");
   var roadSet=clients[0].Outgoing;
   clients[0].Outgoing=Enumerable.Range(0,48).Select(i=>new Traffic(i+1,1,42,0,0,0,new Pose(20+i*3,0,20,0),"parked")).ToArray();
   clients[0].State=new Drive(Zone:4);clients[1].State=new Drive(Zone:4);
   for(int i=0;i<8;i++)Frame(0);
   if(clients[1].World.TrafficOwner!=clients[0].Id||clients[1].Cars.Length!=48||clients[2].World.TrafficOwner==clients[0].Id)throw new Exception("parking partition");
   clients[0].Outgoing=roadSet;Console.WriteLine("PASS 48 parked cars isolated from road");
   clients[1].State=new Drive();
   for(int i=0;i<5;i++)Frame(0);
   var replacement=clients.Single(c=>c.Id==clients[1].World.TrafficOwner);
   if(replacement==clients[0]||clients[1].World.Leader!=clients[0].Id)throw new Exception("traffic handoff");
   replacement.Outgoing=clients[0].Outgoing.Select(t=>t with {Id=21}).ToArray();
   for(int i=0;i<5;i++)Frame(0);
   if(clients.Skip(1).Take(7).Any(c=>c!=replacement&&!c.Cars.Any(t=>t.Id==21)))throw new Exception("road traffic");
   clients[0].State=new Drive();
   for(int i=0;i<5;i++)Frame(0);
   if(clients[1].World.TrafficOwner!=clients[0].Id)throw new Exception("traffic restore");
   Console.WriteLine("PASS parking handoff, shared road traffic, original owner return");
   server.SetPeers(ips[2..9]);clients[8].Tick(new Pose(0,0,0,0));Thread.Sleep(20);server.Pump();
   if(server.Count!=8||!server.peers.ContainsKey(clients[8].Id))throw new Exception("rotation");
   Console.WriteLine("PASS live peer replacement");
   foreach(var c in clients)c.Dispose();
  }
  using var room=new Room(0,"OK");
  using var a=new Client(room.Port,"OK");
  using var bad=new Client(room.Port,"wrong");
  Pose one=new(1,2,3,90),two=new(5,6,7,180);
  void Check(bool ok,string s){if(!ok)throw new Exception(s);Console.WriteLine("PASS "+s);}
  void Flush(){Thread.Sleep(15);room.Pump();Thread.Sleep(15);}
  bad.Tick(one);bad.Send(new(1,"OK",bad.Id,1,one,false,"Tester"));bad.Send(new(13,"OK",bad.Id,2,new(200000,0,0,0),false,"Tester"));Flush();Check(room.Count==0,"code version bounds");
  using(var b=new Client(room.Port,"OK")){
   a.Tick(one);b.Tick(two);Flush();a.Tick(one);b.Tick(two);Flush();a.Tick(one);b.Tick(two);
   Check(a.Players.Any(m=>m.Car==two)&&b.Players.Any(m=>m.Car==one),"two clients position yaw");
   b.Send(new(13,"OK",b.Id,1,one,false,"Driver"));Flush();a.Tick(one);Flush();a.Tick(one);
   Check(a.Players.Single(m=>m.Id==b.Id).Car==two,"stale packet");
  }
  Flush();Check(room.Count==1,"leave");
  Thread.Sleep(6100);Flush();Check(room.Count==0,"timeout");
  a.Tick(one);Flush();Check(room.Count==1,"rejoin");
  bad.Send(new(13,"OK",bad.Id,3,one,false,"<b>"));Flush();Check(room.Count==1,"reject markup");
  var group=Enumerable.Range(0,8).Select(i=>new Client(room.Port,"OK",nickname:i==0?"\u0422\u0443\u043c\u0430\u043d":"driver")).ToArray();
  foreach(var c in group){c.Tick(two);Flush();}
  a.Tick(one);Flush();a.Tick(one);Flush();
  a.Tick(one);Flush();var list=a.Players;Console.WriteLine(string.Join(",",list.Select(m=>m.Nick)));
  Check(list.Length==8&&list.Any(m=>m.Nick=="\u0422\u0443\u043c\u0430\u043d")&&list.Select(m=>m.Nick).Distinct(StringComparer.OrdinalIgnoreCase).Count()==8,"8 slots unique names Cyrillic");
  Check(!list.Any(m=>m.Id==group[7].Id),"ninth blocked");
  group[0].Dispose();Flush();group[7].Tick(two);Flush();group[7].Tick(two);
  Check(group[7].Players.Any(m=>m.Id==group[7].Id),"slot reuse");
  foreach(var c in group.Skip(1))c.Dispose();
 }
}














