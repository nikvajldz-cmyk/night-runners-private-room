using System;
using UnityEngine;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 RCC_CarControllerV3 nativeCar;
 int nativeTeam,nativeId,nativeWins,nativeLosses;
 int SeenBoss(){
  if(link.World?.Book?.Driver!=link.World?.TrafficOwner||link.World?.Book?.Peer==null||Environment.TickCount64-link.crowdTime>700)return 0;
  int id=link.World.Book.Peer.RivalId;
  if(id==0)return 0;
  foreach(var x in fleet.Values)if(x.wanted&&x.record?.Id==id&&x.ghost!=null&&x.ghost.root&&x.ghost.root.activeInHierarchy&&x.ghost.built&&x.ghost.built.gameObject.activeInHierarchy)return id;
  return 0;
 }
 void ClearNative(){if(nativeId!=0)actorScan=0;nativeCar=null;nativeTeam=nativeId=nativeWins=nativeLosses=0;}
 [HideFromIl2Cpp] void ReadNativeRace(GodConstant g){
  try{
   var scene=g.floatingPoint_drivingScene;
   var race=scene?scene.race_activeRace:null;
   if(race==null||!race.IsBossRace||g.race_isPvp||race.PlayerCar!=g.playerCar){ClearNative();return;}
   var rivals=race.Opponents;
   if(rivals==null){ClearNative();return;}
   var car=rivals[0];
   if(!car||car==g.playerCar||car.isNetCar){ClearNative();return;}
   var ai=car.GetComponent<car_AIRacer>();
   var who=ai&&ai.aiRacer_prefab?ai.aiRacer_prefab:g.targetBoss;
   if(!who||(int)who.characterCrew is <1 or >13){ClearNative();return;}
   nativeTeam=(int)who.characterCrew;
   nativeWins=race.RoundWins;nativeLosses=race.RoundLosses;
   if(nativeCar!=car){nativeCar=car;nativeId=car.transform.GetInstanceID();actorScan=0;Debug.Log("Private room boss race crew "+nativeTeam);}
  }catch(Exception e){if(nativeId!=0)Debug.LogWarning("Boss read "+e.GetType().Name);ClearNative();}
 }
}


