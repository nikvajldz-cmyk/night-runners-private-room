using System;
using System.Linq;
using System.Collections.Generic;
using LocalRoom;
partial class Room{
 readonly Dictionary<string,string[]> received=new();
 readonly Dictionary<string,Drive> states=new();
 readonly Dictionary<string,long> seen=new(),lastChat=new();
 readonly Queue<Message> chat=new();
 long restoreWorld;
 bool preferPromoted;string leader="",route="";
 long chatNumber;
 float hours=-1;
 int weather=-1,power=0;
 int limit;
 static string Clean(string s,int max)=>new string((s??"").Where(c=>!char.IsControl(c)&&!char.IsSurrogate(c)&&c!='<'&&c!='>').Take(max).ToArray()).Trim();
 bool Social(Request r,string name,long now){
  foreach(var id in states.Keys.Where(x=>!peers.ContainsKey(x)).ToArray()){received.Remove(id);states.Remove(id);seen.Remove(id);lastChat.Remove(id);}
  received[r.Id]=r.Have!=null&&r.Have.Length<=32?r.Have:Array.Empty<string>();
  states[r.Id]=r.State??new Drive();
  if(preferPromoted&&peers[r.Id].port.Address.Equals(local)){leader=r.Id;preferPromoted=false;}if(!peers.ContainsKey(leader)){
   leader=peers.FirstOrDefault(x=>x.Value.port.Address.Equals(local)).Key??peers.Keys.First();
   if(now>=restoreWorld){hours=-1;weather=-1;}
  }
  var ctl=r.Ctl??new Control();
  Register(r,now);bool owner=leader==r.Id;
  if(owner&&now>=restoreWorld){
   hours=ctl.Hours>=0&&ctl.Hours<=24?ctl.Hours:-1;
   weather=ctl.Weather is >=0 and <=2?ctl.Weather:-1;power=Math.Clamp(ctl.Power,0,100);
  }
  if(r.Serial>seen.GetValueOrDefault(r.Id)){
   seen[r.Id]=r.Serial;
   if(r.Action==11&&now-lastChat.GetValueOrDefault(r.Id,-500)>=500){
    var text=Clean(ctl.Text,96);
    if(text.Length>0){chat.Enqueue(new(++chatNumber,name,text));lastChat[r.Id]=now;while(chat.Count>8)chat.Dequeue();}
   }
   if(owner&&!sprint.Running&&r.Action==12&&ctl.Target!=null&&peers.ContainsKey(ctl.Target)&&ctl.Target!=r.Id){
    leader=ctl.Target;owner=false;hours=-1;weather=-1;
   }
   if(owner&&!sprint.Running&&r.Action==13&&ctl.End?.Valid()==true)route=Clean(ctl.Route,48);
   if(owner&&(r.Action==1&&!sprint.Running||r.Action==3))route="";
  }
  return owner;
 }
 readonly Dictionary<string,string> zones=new();
 void GroupTraffic(long now){
  zones.Clear();
  foreach(var pair in peers.OrderByDescending(p=>journey!=null&&p.Key==driver&&now-lastDuel<1700).ThenByDescending(p=>p.Key==leader).ThenBy(p=>p.Key,StringComparer.Ordinal)){
   var id=pair.Key;
   if(states[id].Zone==1024||now-pair.Value.time>=700)continue;
   if(states[id].Zone!=0){
    zones[id]=zones.Keys.FirstOrDefault(k=>states[k].Zone==states[id].Zone)??id;continue;
   }
   var a=pair.Value.pose;string root=id;float best=420*420;
   foreach(var owner in zones){
    if(states[owner.Key].Zone!=0||owner.Value!=owner.Key)continue;
    var b=peers[owner.Key].pose;float dx=a.X-b.X,dz=a.Z-b.Z;
    float d=dx*dx+dz*dz;if(d<best){root=owner.Key;best=d;}
   }
   zones[id]=root;
  }
 }
 string TrafficOwner(string id)=>zones.TryGetValue(id,out var root)?root:"";
 Shared World(string id)=>new(leader,chat.ToArray(),hours,weather,power,route,limit,sprint.league.stake,TrafficOwner(id),ActiveReserve(),automatic&&reserve!=null&&peers[id].port.Address.Equals(reserve),Compatible(id));
}
