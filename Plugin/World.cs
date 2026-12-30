using System;
using System.Linq;
using UnityEngine;
using PlanetJem.Core;
using PlanetJem.Phone;
using PlanetJem.Races;
using LocalRoom;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 int lastSky=-1,lastPower=-1;
 GameClock clock;
 bool sharedTime,menu,weatherFault;
 string input="",selected="",notice="";
 int page,mode=int.TryParse(Environment.GetEnvironmentVariable("NR_ROOM_CLIMATE"),out var climate)&&climate is >=0 and <=2?climate:0,power=70,lastZone=-1;
 float nextClock,nextFind,noticeUntil;
 long chatSeen;
 long lastRound=-1;
 readonly System.Collections.Generic.HashSet<string> muted=new();
 bool hadInvite,leaderBefore;
 RaceRoute[] routes=Array.Empty<RaceRoute>();
 int routeIndex;float fromMetres,toMetres;
 [HideFromIl2Cpp] internal static bool Parking(GodConstant g){
  var w=g.floatingPoint_drivingScene;
  return w&&!w.leavingMeetspot&&((int)g.scene_currentType==GodConstant.Scene_currentType.MEETSPOT||w.IsInMeetspot);
 }
 float allowTravelAt;
 string lastResult="";
 bool phoneInbox,chatReady;
 void PhoneNote(string sender,string text){
  if(phoneInbox)try{PhoneController.SendText(text,sender,true,PhoneTextType.Generic);Debug.Log("PrivateRoom phone delivered");return;}
  catch(Exception e){phoneInbox=false;Debug.Log("PrivateRoom phone unavailable "+e.GetType().Name);}
  Toast(sender+": "+text);
 }
 void EndWorld(){StockSky("");ClearAmbient();RestorePower();
  chatSeen=0;chatReady=false;hadInvite=false;phoneInbox=false;
  if(sharedTime&&clock)clock.StopShared();sharedTime=false;CloseMenu();leaderBefore=false;lastZone=-1;
  if(lastSky>=0)RoomAddons.Weather?.Invoke(mode,power);lastSky=-1;
 }
 void PrepareWorld(GodConstant game,Transform t){
  var car=game.playerCar;
  int zone=CoopGarage(game)?1023:Parking(game)?Math.Clamp(2+(int)game.player_currentMeetspot,1,1024):0;
  if(lastZone!=zone){chosen.Clear();allowTravelAt=Time.realtimeSinceStartup+2; bays.Clear();checkBays=0;lastZone=zone;}
  if(zone==0&&(game.cinematic_playing||!car.canControl))allowTravelAt=Time.realtimeSinceStartup+1;
  float speed=car.rigid?car.rigid.linearVelocity.magnitude*3.6f:Math.Abs(car.speed);
  link.State=new Drive(zone,(car.lowBeamHeadLightsOn?1:0)|(car.highBeamHeadLightsOn?2:0),Math.Clamp((int)car.indicatorsOn,0,3),
   Math.Clamp((int)car.engineRPM,0,20000),Math.Clamp((int)(100*car.gasInput),0,100),Math.Clamp((int)(100*car.brakeInput),0,100),Math.Clamp(car.currentGear,-2,16),Math.Clamp((int)speed,0,600),
   zone==0&&speed>15&&(car.handbrakeInput>.4f||car.rigid&&Math.Abs(t.InverseTransformDirection(car.rigid.linearVelocity).x)>5),car.carLocal&&car.carLocal.lightParent&&car.carLocal.lightParent.NeonEnabled?Math.Clamp(car.carLocal.car_neonExtColorInt,-1,255):-1,car.rigid?Math.Clamp((int)car.rigid.mass,500,3500):1400);
  if(zone==0)link.State=WheelState(car,link.State);Mechanical(car);
  if(!clock&&Time.realtimeSinceStartup>nextFind){clock=UnityEngine.Object.FindObjectOfType<GameClock>();nextFind=Time.realtimeSinceStartup+4;}
  link.Ctl=link.Ctl with {Hours=clock?clock.NightHours:-1,Weather=mode,Power=power};
 }
 void ApplyWorld(){
  var w=link.World;if(w!=null)ImpactTick();
  StockSky(!InCampaign&&link.Silence<3000?w?.Sky??"":"");
  if(w==null){if(sharedTime&&clock)clock.StopShared();sharedTime=false;lastSky=-1;return;}

  leaderBefore=link.Race.Owner;
  var look=w.Compatible;
  bool follow=sharedWeather&&link.Silence<1100&&look!=null&&(!leaderBefore||look.Directed)&&look.Climate is >=0 and <=2;
  int sky=follow?look.Climate:mode,strength=follow?Math.Clamp(look.Strength,0,100):power;
  if(clock&&Time.realtimeSinceStartup>=nextClock){
   nextClock=Time.realtimeSinceStartup+.5f;
   if(!leaderBefore&&w.Hours>=0&&w.Hours<=24&&(!clock.IsShared||sharedTime)){clock.ShowShared(w.Hours);sharedTime=true;}
   else if(sharedTime){clock.StopShared();sharedTime=false;}
  }
  try{if(RoomAddons.Graphics&&RoomAddons.Weather!=null&&(sky!=lastSky||strength!=lastPower)){RoomAddons.Weather(sky,strength);lastSky=sky;lastPower=strength;}}catch(Exception ex){if(!weatherFault)Debug.LogWarning("Room weather disabled "+ex);weatherFault=true;RoomAddons.Weather=null;sharedWeather=false;} 
 }
 void Toast(string text){
  notice=text;noticeUntil=Time.realtimeSinceStartup+4;
  try{PhoneController.ShowToast("Private Room",text,3);}catch(Exception){Debug.Log(text);}
 }
 void RoomUIUpdate(){
  if(link.World==null)return;
  var pendingList=link.Access?.Pending;
  if(pendingList==null||pendingList.Length==0)announced="";
  else if(announced!=pendingList[^1].Token){
   announced=pendingList[^1].Token;Toast("F4 → Заявки: "+pendingList[^1].Name);
  }
  var messages=link.World.Chat;
  if(!chatReady){chatReady=true;chatSeen=messages.Length==0?0:messages[^1].Serial;}
  foreach(var msg in messages){
   if(msg.Serial<=chatSeen)continue;
   chatSeen=msg.Serial;
   if(msg.Nick!=nick&&!muted.Contains(msg.Nick))PhoneNote(msg.Nick,msg.Body);
  }
  bool invite=link.Race.Goal!=null&&link.Race.Results.Length==0;
  if(invite&&(!hadInvite||lastRound!=link.Race.Round)&&!link.Race.Owner&&(string.IsNullOrEmpty(link.Race.Rival)||link.Race.Rival==link.Id))PhoneNote("Private Room","F4 > Race > Ready / Decline "+link.World.Route);
  var result=link.Race.Results.FirstOrDefault([Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] (LocalRoom.Result x)=>x.Id==link.Id);
  if(result!=null&&result.Ms!=-2&&link.Race.EventId!=""&&lastResult!=link.Race.EventId){
   lastResult=link.Race.EventId;PhoneNote("Private Room",result.Ms<0?"DNF":("Finish "+(result.Ms*.001f).ToString("F3")+" s"));
  }
  lastRound=link.Race.Round;hadInvite=invite;
 }
 [HideFromIl2Cpp] void Jump(Member target){
  var game=GodConstant.Instance;
  if(!game||!game.playerCar||game.gameIsPaused||game.cinematic_playing||!game.floatingPoint_drivingScene||game.floatingPoint_drivingScene.leavingMeetspot||Parking(game)||(int)game.scene_currentType!=GodConstant.Scene_currentType.FREEROAM||!roadReady||lastZone!=0||Time.realtimeSinceStartup<allowTravelAt||link?.World==null||link.Silence>850){
   Toast("Дождитесь окончания выезда и загрузки дороги");return;
  }
  if(!source||!GodConstant.Instance.playerCar.canControl||target==null||target.Id==link.Id||target.State.Zone!=0||link.State.Zone!=0||target.State.Speed>1||link.State.Speed>1||GodConstant.Instance.playerCar.rigid&&GodConstant.Instance.playerCar.rigid.linearVelocity.magnitude>.3f||link.Race.Results.Any(x=>x.Ms==-2)){Toast("Stop both cars in free roam first");return;}
  var car=GodConstant.Instance.playerCar;
  var pos=Point(target.Car)-offset;
  if(!car.rigid||car.rigid.isKinematic||Vector3.Distance(source.position,pos)>700){Toast("Outside local road range");return;}
  var rot=Quaternion.Euler(0,target.Car.Yaw,0);
  foreach(float dist in new[]{8f,14f,20f,26f}){
   var drop=pos-rot*Vector3.forward*dist+Vector3.up*3;
   if(!Physics.Raycast(drop,Vector3.down,out RaycastHit hit,7,(1<<15)|(1<<17),(QueryTriggerInteraction)QueryTriggerInteraction.Ignore)||hit.normal.y<.8f)continue;
   var arrive=hit.point+Vector3.up*.65f;
   if(link.Players.Any(m=>m.Id!=link.Id&&m.State.Zone==0&&Vector3.Distance(Point(m.Car)-offset,arrive)<6))continue;
   if(Physics.CheckBox(arrive+Vector3.up*.5f,new Vector3(1.08f,.7f,2.6f),rot,~((1<<15)|(1<<17)),(QueryTriggerInteraction)QueryTriggerInteraction.Ignore))continue;
   car.rigid.linearVelocity=Vector3.zero;car.rigid.angularVelocity=Vector3.zero;
   car.rigid.position=arrive;car.rigid.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(rot*Vector3.forward,hit.normal),hit.normal);
   Toast("Joined "+target.Nick);return;
  }
  Toast("No clear road behind driver");
 }
 void ScanRoutes(){
  routes=UnityEngine.Resources.FindObjectsOfTypeAll<RaceRoute>().Where(r=>r&&r.HasBakedPath&&r.Length>100).GroupBy(r=>r.Id).Select(g=>g.First()).OrderBy(r=>{if(source&&r.TryGetWorldPose(0,out Vector3 at,out _))return Vector3.Distance(source.position,at);return float.MaxValue;}).ToArray();
  Debug.Log("PrivateRoom routes "+routes.Length);routeIndex=0;fromMetres=toMetres=0;Toast(routes.Length==0?"No baked courses. Mark finish, then mark start.":"Routes: "+routes.Length);
 }
 void InviteRoute(){
  if(routes.Length==0||!routes[routeIndex])return;
  var r=routes[routeIndex];
  float begin=InCampaign?0:fromMetres,finish=InCampaign||toMetres==0?r.Length-.2f:toMetres;
  if(link.State.Zone!=0||finish-begin<=100||finish>r.Length){Toast("Check road and finish >100 m");return;}
  if(!r.TryGetWorldPose(begin,out Vector3 start,out _)||Vector3.Distance(source.position,start)>45){Toast("Go to route start");return;}
  start+=offset;
  int n=Math.Clamp((int)((finish-begin)/100),2,32);
  var gates=new LocalRoom.Pose[n];
  for(int i=0;i<=n;i++){
   if(!r.TryGetWorldPose(begin+(finish-begin)*(i+1)/(n+1),out Vector3 at,out _))return;
   at+=offset;var pose=new LocalRoom.Pose(at.x,at.y,at.z,0);
   if(i<n)gates[i]=pose;else link.Ctl=link.Ctl with {Origin=new LocalRoom.Pose(start.x,start.y,start.z,0),End=pose,Gates=gates,Route="Route "+r.Id.Substring(0,Math.Min(6,r.Id.Length))+" "+(int)begin+"-"+(int)finish+"m"};
  }
  link.Command(13);
 }
}


