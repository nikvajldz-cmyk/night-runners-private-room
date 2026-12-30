using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using LocalRoom;
partial class Room {
 record Waiting(IPEndPoint Endpoint,string Client,Applicant Card,long Seen,long Created);
 readonly Dictionary<IPAddress,Waiting> waiting=new();
 readonly Dictionary<IPAddress,long> blocked=new();
 readonly Dictionary<IPAddress,Applicant> accepted=new();
 readonly Dictionary<string,long> decisions=new();
 bool Trusted(IPAddress ip)=>allowed.Contains(ip)||accepted.ContainsKey(ip);
 void Sweep(long now){
  if(locked)waiting.Clear();
  foreach(var ip in waiting.Where(k=>now-k.Value.Seen>6000||Trusted(k.Key)).Select(k=>k.Key).ToArray())waiting.Remove(ip);
  foreach(var ip in blocked.Where(k=>k.Value<=now).Select(k=>k.Key).ToArray())blocked.Remove(ip);
  foreach(var id in decisions.Keys.Where(x=>!peers.ContainsKey(x)).ToArray())decisions.Remove(id);
 }
 void ApplyForEntry(Request r,IPEndPoint ep,long now){
  var ip=ep.Address;
  if(!single||!r.Apply||peers.ContainsKey(r.Id)||!Member.Valid(r.Nick))return;
  waiting.TryGetValue(ip,out var w);
  if(r.Leave){if(w?.Client==r.Id&&w.Endpoint.Equals(ep))waiting.Remove(ip);return;}
  void Tell(int status){
   var reply=System.Text.Encoding.ASCII.GetBytes("~"+status+r.Id);
   socket.Send(reply,reply.Length,ep);
  }
  if(locked){waiting.Remove(ip);Tell(2);return;}
  if(blocked.ContainsKey(ip)){Tell(2);return;}
  if(peers.Count>=limit||accepted.Count>=31){Tell(3);return;}
  if(w==null){
   if(waiting.Count>=32){Tell(3);return;}
   w=new(ep,r.Id,new Applicant(Guid.NewGuid().ToString("N"),r.Nick,ip.ToString()),now,now);
  }
  if(w.Client!=r.Id||!w.Endpoint.Equals(ep)||w.Card.Name!=r.Nick){Tell(4);return;}
  if(now-w.Created>120000){waiting.Remove(ip);Tell(5);return;}
  waiting[ip]=w with {Seen=now};Tell(1);
 }
 AccessList Moderate(Request r,IPEndPoint ep,long now){
  if(!single||(!ep.Address.Equals(local)&&r.Id!=leader))return null;
  if(r.Serial>decisions.GetValueOrDefault(r.Id)){
   decisions[r.Id]=r.Serial;
   var target=r.Ctl?.Target;
   if(r.Action is 16 or 17){
    var item=waiting.Values.FirstOrDefault(w=>w.Card.Token==target);
    if(item!=null){
     var ip=item.Endpoint.Address;waiting.Remove(ip);
     if(r.Action==16&&accepted.Count<31)accepted[ip]=item.Card;
     else if(blocked.Count<128)blocked[ip]=now+30000;
    }
   }
   if(r.Action==18){
    var ip=accepted.FirstOrDefault(x=>x.Value.Token==target).Key;
    if(ip!=null&&!ep.Address.Equals(ip)){
     accepted.Remove(ip);blocked[ip]=now+30000;
     foreach(var id in peers.Where(x=>x.Value.port.Address.Equals(ip)).Select(x=>x.Key).ToArray())peers.Remove(id);
    }
   }
  }
  return new(waiting.Values.OrderBy(w=>w.Created).Select(w=>w.Card).ToArray(),accepted.Values.ToArray());
 }
 static void ApprovalTest(){
  var a="127.0.0.1";var b="127.0.0.2";var c="127.0.0.3";
  using var server=new Room(0,"OK",a,c);
  using(var search=new RoomBrowser(b,server.Port)){
   search.Tick();Thread.Sleep(20);server.Pump();Thread.Sleep(20);search.Tick();
   if(search.Visible(Environment.TickCount64).Single()!=a||!search.Matches(a,"OK")||search.Matches(a,"wrong")||search.Visible(Environment.TickCount64+6000).Length!=0)throw new Exception("search");
   if(!RoomInvite.Split(RoomInvite.Create("26.1.2.3","FEDCBA987654"),out var addr,out var code)||addr!="26.1.2.3"||code!="FEDCBA987654")throw new Exception("invite");
   Console.WriteLine("PASS room search over loopback, proof, expiry, portable invite");
  }
  using var host=new Client(server.Port,"OK",a,a,"Host");
  var guest=new Client(server.Port,"OK",b,a,"Туман"){Apply=true};
  using var other=new Client(server.Port,"OK",c,a,"Other");
  var pos=new Pose(0,0,0,0);
  void Step(){for(int i=0;i<6;i++){host.Tick(pos);guest.Tick(pos);other.Tick(pos);Thread.Sleep(6);server.Pump();Thread.Sleep(6);}}
  using(var bad=new Client(server.Port,"BAD",b,a,"Bad"){Apply=true}){bad.Tick(pos);Thread.Sleep(10);server.Pump();if(server.waiting.Count!=0)throw new Exception("code");}
  Step();
  if(server.Count!=2||guest.World!=null||guest.Players.Length!=0||guest.Admission!=1||other.Access!=null||host.Access.Pending.Length!=1)throw new Exception("privacy");
  var card=host.Access.Pending.Single();
  void Decide(Client client,int action){client.Ctl=new Control(Target:card.Token);client.Command(action);Step();}
  Decide(other,16);if(guest.World!=null)throw new Exception("non-host");
  Decide(host,17);if(guest.Admission!=2||host.Access.Pending.Length!=0)throw new Exception("refusal");
  server.blocked.Clear();Step();Decide(host,16);if(guest.World!=null)throw new Exception("stale approval");
  card=host.Access.Pending.Single();Decide(host,16);
  if(guest.World==null||server.Count!=3||host.Access.Approved.Length!=1||guest.Access!=null)throw new Exception("accept");
  server.SetPeers(new[]{c});Step();
  if(guest.World==null||server.Count!=3)throw new Exception("approval lost on reload");
  host.Ctl=new Control(Target:other.Id);host.Command(12);Step();
  if(server.leader!=other.Id||other.Access==null||guest.Access!=null)throw new Exception("transferred approvals");
  other.Ctl=new Control(Target:host.Id);other.Command(12);Step();
  if(server.leader!=host.Id||other.Access!=null)throw new Exception("returned approvals");
  Console.WriteLine("PASS F4 approvals follow leader handoff");
  Decide(host,18);if(server.Count!=2||guest.Admission!=2)throw new Exception("revoke");
  server.blocked.Clear();Step();
  guest.Dispose();Thread.Sleep(20);server.Pump();
  if(server.waiting.Count!=0)throw new Exception("cancel");
  Console.WriteLine("PASS cancel pending request and preserve approvals on reload");
  Console.WriteLine("PASS private requests, wrong code, host-only decisions, decline, stale request, approval and revocation");
 }
}


