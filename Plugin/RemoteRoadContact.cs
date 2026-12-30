using UnityEngine;
using System;
using PlanetJem.Roads.Traffic;
internal sealed class RemoteRoadContact {
 float clearance,check,correction;
 bool measured;
 internal Vector3 Place(TrafficVehicle car,Vector3 p){
  float now=Time.realtimeSinceStartup;
  if(now>=check){
   check=now+.12f;
   if(!measured){
    float bottom=float.PositiveInfinity;
    foreach(var r in car.GetComponentsInChildren<MeshRenderer>(false)){
     if(!r.enabled)continue;
     var b=r.bounds;
     if(b.size.y<.09f||b.size.y>4||b.size.x>12||b.size.z>12)continue;
     bottom=Math.Min(bottom,b.min.y);
    }
    float h=car.transform.position.y-bottom;
    if(!float.IsFinite(h)||h< -1||h>2)return p;
    measured=true;clearance=h;
    Debug.Log("Room road pivot "+h);
   }
   correction=0;
   if(Physics.Raycast(p+Vector3.up*2,Vector3.down,out RaycastHit hit,4,(1<<15)|(1<<17),(QueryTriggerInteraction)QueryTriggerInteraction.Ignore)&&hit.normal.y>.8f){
    float delta=hit.point.y+clearance-p.y;
    if(Math.Abs(delta)>.085f&&Math.Abs(delta)<1.8f)correction=delta;
   }
  }
  p.y+=correction;return p;
 }
}

