using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
public partial class Bridge {
 readonly Dictionary<string,Vector3> bays=new();
 float checkBays;
 bool InCampaign=>coopMode&&confirmed&&link?.World?.Mission!=null;
 static bool coopMode=Opt("COOP");
 bool SameGarage(){
  var book=link?.World?.Book;
  return InCampaign&&link.Silence<1400&&book?.Joint!=null&&book.Mine?.House is >0&&book.Mine.House==book.Peer?.House;
 }
 static bool CoopGarage(GodConstant game)=>coopMode&&(int)game.scene_currentType==GodConstant.Scene_currentType.GARAGE;
 // Only reposition remote visuals if the game put multiple cars in one bay.
 void RefreshBays(Transform car){
  if(Time.realtimeSinceStartup<checkBays)return;
  checkBays=Time.realtimeSinceStartup+.65f;
  bays.Clear();
  if(link.State.Zone==1023){if(!SameGarage()||!LocateBerth(car))return;foreach(var m in link.Players)if(m.Id!=link.Id&&m.State.Zone==1023)bays[m.Id]=berth+offset;return;}
  LocalRoom.Member self=null;foreach(var member in link.Players)if(member.Id==link.Id){self=member;break;}
  if(self?.Bay==null)return;
  var origin=car.position-Point(self.Bay);
  foreach(var m in link.Players.OrderBy(a=>a.Id,StringComparer.Ordinal)){
   if(m.Id==link.Id||m.State.Zone!=link.State.Zone)continue;
   if(m.Bay==null)continue;
   Vector3 at=Point(m.Car)-offset;
   if(Vector3.Distance(at,car.position)>200)continue;
   Vector3 p=Point(m.Bay)+origin;
  
   var q=Quaternion.Euler(0,m.Car.Yaw,0);
   const int road=(1<<15)|(1<<17);
   var side=q*Vector3.right;
   for(int j=0;j<=6;j++){
    var candidate=p+side*(2.85f*((j+1)/2)*(j%2==0?-1:1));
    if((candidate-car.position).sqrMagnitude<6.76f||bays.Values.Any(other=>(candidate+offset-other).sqrMagnitude<6.76f))continue;
    bool surface=Physics.Raycast(candidate+Vector3.up*2,Vector3.down,out RaycastHit hit,3,road,(QueryTriggerInteraction)QueryTriggerInteraction.Ignore);
    if(!surface&&j!=0)continue;
    if(surface&&(hit.normal.y<.93f||Mathf.Abs(hit.point.y-candidate.y)>1))continue;
    var floor=surface?hit.point:candidate;
    if(OccupiedBay(floor,q,car))continue;
    candidate.y=floor.y+Mathf.Clamp(p.y-floor.y,0,.6f);
    bays[m.Id]=candidate+offset;break;
   }
  }
 }
}

