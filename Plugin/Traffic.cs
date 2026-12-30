extern alias il;
using System;
using System.Collections.Generic;
using UnityEngine;
using LocalRoom;
using PlanetJem.Roads.Traffic;
public partial class Bridge{
 TrafficCoordinator managed;
 bool wasEnabled;
 readonly Dictionary<int,Traffic> previousTraffic=new();
 readonly Dictionary<int,Traffic> chosen=new();
 readonly Dictionary<int,RemoteRoadContact> floors=new();
 readonly Dictionary<int,RoomMotion> paths=new();
 Traffic[] received;
 int missingPool,tooFar,occupiedSpawn,failedRent;
 float receivedAt;
 string trafficOwner;
 float trafficRetry,reportAt,spawnAt,diagnoseAt;

 readonly Dictionary<int,TrafficVehicle> replicas=new();
 readonly Dictionary<int,Unit> noMesh=new();
 sealed class ViewCheck{public readonly List<Renderer> renderers=new();public float next;}
 readonly Dictionary<int,ViewCheck> views=new();
 readonly List<int> oldIds=new(20);
 void ReleaseMask(int id){
  if(noMesh.Remove(id,out var u))u.Reveal();
  views.Remove(id);
 }
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
 void Visibility(int id, TrafficVehicle v,float now){
  if(!views.TryGetValue(id,out var view))views[id]=view=new ViewCheck();
  bool refresh=now>=view.next;
  if(refresh){
   view.next=now+.55f;view.renderers.Clear();
   foreach(var r in v.GetComponentsInChildren<Renderer>(true))
    if(r&&(r.TryCast<MeshRenderer>()!=null||r.TryCast<SkinnedMeshRenderer>()!=null)&&r.bounds.size.sqrMagnitude>.1f)view.renderers.Add(r);
  }
  foreach(var r in view.renderers){
   if(!r||!r.enabled||!r.gameObject.activeInHierarchy||r.forceRenderingOff)continue;
   if(noMesh.Remove(id,out var hidden))hidden.Reveal();
   return;
  }
  if(!noMesh.TryGetValue(id,out var mask)){
   mask=new Unit{root=v.transform};noMesh[id]=mask;refresh=true;
  }
  if(refresh){
   foreach(var col in v.GetComponentsInChildren<Collider>(true))if(col&&col.enabled&&!col.isTrigger){if(!mask.solid.Contains(col))mask.solid.Add(col);col.enabled=false;}
  }foreach(var col in mask.solid)if(col&&col.enabled)col.enabled=false;
 }
 void ResetMasks(){
  views.Clear();
  foreach(var unit in noMesh.Values)unit.Reveal();noMesh.Clear();
 }
 void RestoreTraffic(){
  ResetMasks();
  if(managed){
   foreach(var v in replicas.Values)if(v&&v.IsRented&&v.IsNetDriven)managed.RecycleVehicle(v);
   if(!wasEnabled)managed.SetTrafficEnabled(false,false);
  }
  floors.Clear();paths.Clear();previousTraffic.Clear();received=null;receivedAt=0;replicas.Clear();managed=null;wasEnabled=false;
 }
 void TickTraffic(){
  link.Outgoing=null;
  if(Time.realtimeSinceStartup<trafficRetry)return;
  try{UpdateTraffic();}
  catch(Exception ex){
   trafficRetry=Time.realtimeSinceStartup+3;
   Debug.LogWarning("PrivateRoom traffic retry: "+ex.ToString());
   RestoreTraffic();
  }
 }
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] bool Occupied(LocalRoom.Pose at,bool self){
  if(self&&source){
   var here=source.position+offset;
   if(RoadSpace.Overlap(at,new LocalRoom.Pose(here.x,here.y,here.z,source.eulerAngles.y)))return true;
  }
  foreach(var player in link.Players){
   if(player.Id==link.Id||player.State.Zone!=0)continue;
   if(RoadSpace.Overlap(at,player.Car))return true;
   if(ghosts.TryGetValue(player.Id,out var ghost)&&RoadSpace.Overlap(at,new LocalRoom.Pose(ghost.pos.x,ghost.pos.y,ghost.pos.z,player.Car.Yaw)))return true;
  }
  return false;
 }
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] float pDistance(LocalRoom.Pose p)=>Vector3.Distance(Point(p)-offset,source.position);
 void RenderTraffic(){
  if(Time.realtimeSinceStartup>=reportAt&&link.World!=null){
   reportAt=Time.realtimeSinceStartup+5;
   Debug.Log("PrivateRoom 190 owner="+(link.World.TrafficOwner==link.Id)+" zone="+link.State.Zone+" members="+link.Players.Length+" models="+ghosts.Count+" tx="+(link.Outgoing?.Length??0)+" rx="+link.Cars.Length+" fresh="+link.TrafficFresh+" rented="+replicas.Count+" pool="+missingPool+" range="+tooFar+" occupied="+occupiedSpawn+" spawn="+failedRent);
  }
  if(!managed||!link.TrafficFresh)return;
  try{
   foreach(var pair in replicas){
    var v=pair.Value;
    if(!v||!v.IsRented||!v.IsNetDriven||!previousTraffic.TryGetValue(pair.Key,out var a)||!paths.TryGetValue(pair.Key,out var path))continue;
    Visibility(pair.Key,v,Time.realtimeSinceStartup);
    SampleMotion(path,a.P,Point(a.P),Quaternion.Euler(a.P.Pitch,a.P.Yaw,a.P.Roll),false);
    var q=ToRotation(path);
    if(!floors.TryGetValue(pair.Key,out var floor))floors[pair.Key]=floor=new RemoteRoadContact();
    RoomTrafficApi.Drive(v,floor.Place(v,ToPosition(path)-offset),q,q*Vector3.forward*a.Speed,a.Speed,Math.Clamp(Time.unscaledDeltaTime,.001f,.1f));
   }
  }catch(Exception e){Debug.LogWarning("PrivateRoom traffic view "+e.ToString());trafficRetry=Time.realtimeSinceStartup+3;RestoreTraffic();}
 }
 void UpdateTraffic(){
  var c=TrafficCoordinator.Instance;
  if(link.World!=null&&Array.Exists(link.Players,[Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] (LocalRoom.Member m)=>m.Id==link.Id&&m.State.Zone!=0)){chosen.Clear();RestoreTraffic();return;}
  if(!c||!c.TrafficPool||link.World==null){RestoreTraffic();return;}
  if(trafficOwner!=link.World.TrafficOwner){RestoreTraffic();chosen.Clear();trafficOwner=link.World.TrafficOwner;}
  if(trafficOwner==link.Id){
   RestoreTraffic();
   var recycle=new List<TrafficVehicle>();var cars=new List<Traffic>();var ranks=new List<float>();
   var list=c.ActiveVehicles;var count=list.Cast<il::Il2CppSystem.Collections.Generic.IReadOnlyCollection<TrafficVehicle>>().Count;
   for(int i=0;i<count;i++){
    var v=list[i];if(!v||!v.Driver||v.IsNetDriven||!v.IsRented)continue;
    var d=v.Driver;var p=v.transform.position+offset;var e=v.transform.eulerAngles;
    if(!c.TrafficPool.TryGetEntryIndex(v.PoolEntryId,out int index))continue;var velocity=v.transform.forward*d.SpeedMps;var data=new Traffic(v.GetInstanceID(),index,d.Seed,d.LaneIndex,d.Distance,d.SpeedMps,new LocalRoom.Pose(p.x,p.y,p.z,e.y,e.x,e.z,Environment.TickCount64,velocity.x,velocity.y,velocity.z),v.PoolEntryId);
    if(!data.Valid())continue;
    bool existing=chosen.TryGetValue(data.Id,out var oldCar)&&oldCar.Entry==data.Entry&&oldCar.Pool==data.Pool&&oldCar.Seed==data.Seed&&Vector3.Distance(Point(oldCar.P),p)<45;
    if(!existing&&Occupied(data.P,false)){recycle.Add(v);continue;}
    float dist=Vector3.Distance(p,source.position+offset);
    foreach(var member in link.Players)if(member.State.Zone==0)dist=Math.Min(dist,Vector3.Distance(p,Point(member.Car)));
    if(existing)dist-=28;
    int slot=ranks.BinarySearch(dist);if(slot<0)slot=~slot;
    if(slot>=16)continue;
    ranks.Insert(slot,dist);cars.Insert(slot,data);
    if(cars.Count>16){cars.RemoveAt(16);ranks.RemoveAt(16);}
   }
   float tick=Time.realtimeSinceStartup;
   if(tick>=diagnoseAt){diagnoseAt=tick+2;Debug.Log($"Room stream active={count} eligible={cars.Count} overlap={recycle.Count} wanted={c.EffectiveDesiredNearby} enabled={c.IsTrafficEnabled}");}
   if(count<Math.Min(16,c.EffectiveDesiredNearby)&&tick>=spawnAt&&c.IsTrafficEnabled&&!c.IsTrafficHeld&&!c.IsTrafficFrozen&&c.EffectiveDesiredNearby>0){
    spawnAt=tick+2;
    try{Debug.Log("Room stream refill "+c.TrySpawnTraffic(false));}catch(Exception err){Debug.LogWarning("Traffic refill "+err.Message);spawnAt=tick+30;}
   }
   foreach(var blocked in recycle)if(blocked&&blocked.IsRented)c.RecycleVehicle(blocked);
   chosen.Clear();foreach(var car in cars)chosen[car.Id]=car;link.Outgoing=cars.ToArray();return;
  }
  link.Outgoing=null;
  if(string.IsNullOrEmpty(trafficOwner)){RestoreTraffic();return;}
  if(managed!=c){RestoreTraffic();managed=c;wasEnabled=c.IsTrafficEnabled;if(!wasEnabled)c.SetTrafficEnabled(true,false);}
  if(link.TrafficFresh){
   var live=c.ActiveVehicles;
   var countLocal=live.Cast<il::Il2CppSystem.Collections.Generic.IReadOnlyCollection<TrafficVehicle>>().Count;
   for(int i=countLocal-1;i>=0;i--){
    var npc=live[i];
    if(npc&&npc.IsRented&&!npc.IsNetDriven)c.RecycleVehicle(npc);
   }
  }
  if(link.TrafficFresh&&ReferenceEquals(received,link.Cars))return;
  if(!link.TrafficFresh){
   ResetMasks();
   foreach(var old in replicas.Values)if(old&&old.IsRented&&old.IsNetDriven)c.RecycleVehicle(old);
   replicas.Clear();floors.Clear();paths.Clear();previousTraffic.Clear();received=null;receivedAt=0;return;
  }
  if(ReferenceEquals(received,link.Cars))return;
  received=link.Cars;missingPool=tooFar=occupiedSpawn=failedRent=0;
  float now=Time.realtimeSinceStartup;
  float elapsed=receivedAt==0?.05f:Math.Clamp(now-receivedAt,.015f,.15f);receivedAt=now;
  oldIds.Clear();oldIds.AddRange(replicas.Keys);
  foreach(int id in oldIds){
   var old=replicas[id];
   if(old&&old.IsRented&&old.IsNetDriven&&previousTraffic.TryGetValue(id,out var prior)&&Array.Exists(link.Cars,t=>t.Id==id&&t.Entry==prior.Entry&&t.Pool==prior.Pool&&t.Seed==prior.Seed&&Vector3.Distance(Point(prior.P),Point(t.P))<45))continue;
   ReleaseMask(id);
   if(old&&old.IsRented&&old.IsNetDriven)c.RecycleVehicle(old);
   replicas.Remove(id);floors.Remove(id);paths.Remove(id);previousTraffic.Remove(id);
  }
  foreach(var a in link.Cars){
   int entry=a.Entry;
   if(!string.IsNullOrEmpty(a.Pool)&&!c.TrafficPool.TryGetEntryIndex(a.Pool,out entry)){missingPool++;continue;}
   if(entry<0||entry>=c.TrafficPool.EntryCount){missingPool++;continue;}
   bool known=replicas.ContainsKey(a.Id),farAway=pDistance(a.P)>(known?650:560);
   if(farAway||(!known&&Occupied(a.P,true))){
    if(farAway)tooFar++;else occupiedSpawn++;
    ReleaseMask(a.Id);
    if(replicas.Remove(a.Id,out var blocked)&&blocked&&blocked.IsRented&&blocked.IsNetDriven)c.RecycleVehicle(blocked);
    floors.Remove(a.Id);paths.Remove(a.Id);previousTraffic.Remove(a.Id);continue;
   }
   var p=Point(a.P)-offset;var q=Quaternion.Euler(a.P.Pitch,a.P.Yaw,a.P.Roll);
   if(!replicas.TryGetValue(a.Id,out var v)){
    v=RoomTrafficApi.Spawn(c,entry,a.Seed,a.Lane,a.Distance,a.Speed,p,q);if(!v){failedRent++;continue;}
    v.SetNetDriven(true);if(!v.gameObject.activeSelf)v.gameObject.SetActive(true);replicas[a.Id]=v;
   }
   if(v.IsRented&&v.IsNetDriven&&!v.gameObject.activeSelf)v.gameObject.SetActive(true);
   Visibility(a.Id,v,now);
   previousTraffic[a.Id]=a;
   if(!paths.ContainsKey(a.Id))paths[a.Id]=new RoomMotion();
  }
 }
}







