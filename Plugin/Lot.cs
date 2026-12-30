using UnityEngine;
using System;
using System.Linq;
using System.Collections.Generic;
using PlanetJem.Roads.Traffic;
using LocalRoom;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 readonly Dictionary<int,(TrafficParkedCar obj,Vector3 pos,Quaternion rotation,string pool)> parked=new();
 int lotZone=-1;
 Traffic[] lotSnapshot;
 float lotAt,lotRetry,lotReport;
 string lotOwner="";
 [HideFromIl2Cpp] bool OccupiedBay(Vector3 floor,Quaternion rotation,Transform car){
  foreach(var c in Physics.OverlapBox(floor+Vector3.up*.97f,new Vector3(1,.68f,2.21f),rotation,~0,(QueryTriggerInteraction)QueryTriggerInteraction.Ignore)){
   if(!c||c.transform.IsChildOf(car)||c.bounds.max.y<floor.y+.32f)continue;
   var rb=c.attachedRigidbody;
   if(rb||c.bounds.size.y>.8f&&c.bounds.size.x<25&&c.bounds.size.z<25)return true;
  }
  return false;
 }
 readonly Dictionary<int,Unit> spareLot=new();
 void RestoreLot(){
  lotSnapshot=null;
  foreach(var v in spareLot.Values)v.Reveal();spareLot.Clear();
  if(lotZone<0&&parked.Count==0)return;
  foreach(var v in parked.Values)try{
   if(!v.obj||!v.obj.IsRented||v.obj.PoolEntryId!=v.pool||!v.obj.IsNetDriven)continue;
   RoomTrafficApi.Park(v.obj,v.pos-offset,v.rotation);RoomTrafficApi.Release(v.obj);
  }catch(Exception err){Debug.LogWarning("Lot restore "+err.Message);}
  parked.Clear();lotZone=-1;lotOwner="";lotAt=0;
 }
 void TickLot(){
  link.Outgoing=null;
  if(Time.realtimeSinceStartup<lotRetry)return;var w=link.World;
  if(w==null||Array.Exists(link.Players,[Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] (LocalRoom.Member m)=>m.Id==link.Id&&m.State.Zone!=link.State.Zone)||link.State.Zone==1024||string.IsNullOrEmpty(w.TrafficOwner)){RestoreLot();return;}
  if(lotZone!=link.State.Zone||lotOwner!=w.TrafficOwner){RestoreLot();lotZone=link.State.Zone;lotOwner=w.TrafficOwner;}
  if(Time.realtimeSinceStartup<lotAt){if(lotOwner==link.Id)link.Outgoing=lotSnapshot;return;}
  lotAt=Time.realtimeSinceStartup+.32f;
  try{
   var list=TrafficParkedCar.rentedCars_;if(list==null||!source)return;
   var cars=new List<TrafficParkedCar>();
   for(int i=0;i<list.Count;i++){
    var v=list[i];if(!v||!v.IsRented||!v.gameObject.activeInHierarchy||string.IsNullOrEmpty(v.PoolEntryId)||v.IsWaitingForGround||v.IsFlipped)continue;
    if((v.transform.position-source.position).sqrMagnitude<10000)cars.Add(v);
   }
   if(lotOwner==link.Id){
    lotSnapshot=link.Outgoing=cars.OrderBy(v=>(v.transform.position-source.position).sqrMagnitude).Take(48).Select([Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] (TrafficParkedCar v)=>{
     var p=v.transform.position+offset;var r=v.transform.eulerAngles;
     return new Traffic(v.GetInstanceID(),0,0,0,0,0,new LocalRoom.Pose(p.x,p.y,p.z,r.y,r.x,r.z,Environment.TickCount64),v.PoolEntryId);
    }).ToArray();
    if(Time.realtimeSinceStartup>lotReport){Debug.Log("Room parked candidates "+cars.Count);lotReport=Time.realtimeSinceStartup+3;}
    return;
   }
   if(!link.TrafficFresh){if(parked.Count>0||spareLot.Count>0)RestoreLot();return;}
   if(parked.Any(pair=>!pair.Value.obj||!pair.Value.obj.IsRented||pair.Value.obj.PoolEntryId!=pair.Value.pool||!pair.Value.obj.gameObject.activeInHierarchy||!link.Cars.Any(a=>a.Id==pair.Key&&a.Pool==pair.Value.pool))){RestoreLot();return;}
   var visible=new HashSet<int>();
   int placed=0;foreach(var v in link.Cars){
    var at=Point(v.P)-offset;
    if((at-source.position).sqrMagnitude>10000||link.Players.Any(m=>m.State.Zone==lotZone&&RoadSpace.Overlap(m.Car,v.P)))continue;
    if(!parked.TryGetValue(v.Id,out var item)){
     var obj=cars.Where(o=>!o.IsNetDriven&&o.PoolEntryId==v.Pool&&!parked.Values.Any(a=>a.obj==o)).OrderBy(o=>(o.transform.position-at).sqrMagnitude).FirstOrDefault();
     if(!obj)continue;

     item=(obj,obj.transform.position+offset,obj.transform.rotation,obj.PoolEntryId);parked[v.Id]=item;
    }
    if(!item.obj||!item.obj.IsRented||v.Pool!=item.pool||item.obj.PoolEntryId!=item.pool)continue;
    if((item.obj.transform.position-at).sqrMagnitude>1&&OccupiedBay(at,Quaternion.Euler(0,v.P.Yaw,0),item.obj.transform))continue;
    RoomTrafficApi.Park(item.obj,at,Quaternion.Euler(v.P.Pitch,v.P.Yaw,v.P.Roll));
    int shown=item.obj.GetInstanceID();visible.Add(shown);
    if(spareLot.Remove(shown,out var selectedLot))selectedLot.Reveal();
    placed++;
   }
   var keep=new HashSet<int>();
   foreach(var obj in cars){
    if(visible.Contains(obj.GetInstanceID()))continue;
    int key=obj.GetInstanceID();keep.Add(key);
    if(!spareLot.TryGetValue(key,out var unit))spareLot[key]=unit=new Unit{root=obj.transform};
    unit.ParkOnly(Time.realtimeSinceStartup);
   }
   foreach(var key in spareLot.Keys.Where(x=>!keep.Contains(x)).ToArray()){spareLot[key].Reveal();spareLot.Remove(key);}
   if(Time.realtimeSinceStartup>lotReport){Debug.Log("Room lot received "+link.Cars.Length+" matched "+parked.Count+" placed "+placed);lotReport=Time.realtimeSinceStartup+3;}
  }catch(Exception e){lotRetry=Time.realtimeSinceStartup+6;RestoreLot();Debug.LogWarning("Room lot unavailable "+e.ToString());}
 }
}
