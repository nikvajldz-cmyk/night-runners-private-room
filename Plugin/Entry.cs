using System;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
using PlanetJem.Multiplayer;
using LocalRoom;
[BepInPlugin("nr.privateroom","Private Room Preview","0.27.1")]
public class Entry:BasePlugin{
 public override void Load(){
  AddComponent<RoomPluginReport>();
  if(Environment.GetEnvironmentVariable("NR_ROOM_VANILLA")=="0")AddComponent<PrivateRoomAudio.StockAudio>();
  if(Environment.GetEnvironmentVariable("NR_ROOM_SOLO")=="1")return;
  if(Config.Bind("Official","Panel",false,"F6 in an existing official session only").Value)AddComponent<OfficialPanel>(); 
  bool enabled=Config.Bind("Room","Enabled",false,"Offline preview only").Value;
  Bridge.maxVisible=Math.Clamp(Config.Bind("Room","MaxVisible",12,"Maximum simultaneous remote 3D cars, 1..31").Value,1,31);
  Bridge.local=Config.Bind("Room","Local","127.0.0.1","Local IPv4").Value;
  Bridge.remote=Config.Bind("Room","Host","127.0.0.1","Host IPv4").Value;
  Bridge.nick=Config.Bind("Room","Nickname","Driver","1-16 letters RU/EN, digits, - or _").Value.Trim();
  Bridge.career=Config.Bind("Room","OfflineRewards",false,"Optional local profile payouts, manual confirmation").Value;
  Bridge.backup=Config.Bind("Room","Backup","","Trusted standby IPv4").Value.Trim();
  Bridge.key=Config.Bind("Room","Code","","Temporary code").Value;
  Bridge.autoLogin=enabled&&Bridge.key.Length==12&&Bridge.remote==Bridge.local;AddComponent<Bridge>();
  Log.LogInfo("F4 room login available");
 }
}
public partial class Bridge:MonoBehaviour{
 internal static bool career;
 readonly CareerTicket ticket=new();
 float confirmUntil;
 void Claim(){
  if(!InCampaign||!career||!net||net.IsOnline||NetSystem.InSession||!source||link==null||link.Race==null||Array.Exists(link.Race.Results,r=>r.Ms==-2)||link.State.Speed!=0)return;
  if(Time.realtimeSinceStartup>=confirmUntil){confirmUntil=Time.realtimeSinceStartup+5;return;}
  confirmUntil=0;
  try{
   var game=GodConstant.Instance;
   if(!game||game.quittingGame||game.gameIsPaused)return;
   var dir=System.IO.Path.Combine(BepInEx.Paths.ConfigPath,"PrivateRoomReceipts");
   bool paid=ticket.Consume(dir,(cash,rep)=>game.changeMoneyRep(cash,rep,default,0f,0,0));
   Toast(paid?"Local reward submitted":"Already claimed");
  }catch(Exception e){Toast("Check reward log");Console.WriteLine("PrivateRoom reward "+e.Message);}
 }
 internal static int maxVisible;
 internal static string local,remote,key,nick,backup;
 Client link;NetSystem net;float next,scan;
 public Bridge(IntPtr p):base(p){}
 readonly RoomDents localDents=new();
 sealed class Ghost{
  public readonly RoomDents dents=new();
  public GameObject root;public Rigidbody body;public Wear wear;public int version,model; public Texture2D skin;public RCC_CarControllerV3 built;
  public Vector3[] centers;public Transform[] wheels;public Quaternion[] rest;public float[] spin=new float[4];public float steer,otherSteer;public float lastVisual;public int neon=-99;public bool smoke;public Vector3 pos;public readonly RoomMotion motion=new();
  public Quaternion rot;
 }
 readonly System.Collections.Generic.Dictionary<string,Ghost> ghosts=new();
 Transform source;
 Vector3 offset;
 static Vector3 Point(LocalRoom.Pose p)=>new Vector3(p.X,p.Y,p.Z);
 void ClearCars(){ClearGarageShell();RestoreLot();localDents.Reset();CancelBuild();
  foreach(var g in ghosts.Values)Drop(g);
  ghosts.Clear();cooldowns.Clear();bays.Clear();checkBays=0;
 }
 public void OnDisable(){StopStage();captions=false;phoneRoom=null;ClearNative();ResetExtras();StopSpare();CloseMenu();lastHit=0;lastRound=-1;chatSeen=0;hadInvite=false;EndWorld();RestoreTraffic();uploaded=false;ClearCars();link?.Dispose();link=null;}
 void Sync(Transform car){
  GarageShell(car);
  if(link.State.Zone!=0)RefreshBays(car);
  else if(bays.Count!=0)bays.Clear();
  foreach(var id in new System.Collections.Generic.List<string>(ghosts.Keys)){
   if(ghosts[id].root&&Array.Exists(link.Players,m=>m.Id==id&&(m.State.Zone==1024||m.State.Zone!=link.State.Zone||link.State.Zone!=0&&!bays.ContainsKey(id)))){
    ghosts[id].root.SetActive(false);continue;
   }
   if((link.State.Zone==0||bays.ContainsKey(id))&&Array.Exists(link.Players,m=>m.Id==id && m.State.Zone==link.State.Zone && (m.State.Zone!=0||Vector3.Distance(Point(m.Car)-offset,car.position)<RoomMotion.Unload)))continue;
   Drop(ghosts[id]);ghosts.Remove(id);
  }
  if(pending!=null&&Time.realtimeSinceStartup>deadline){
   cooldowns[pending]=Time.realtimeSinceStartup+8;
   Debug.LogWarning("PrivateRoom spawn timed out, completed="+completed);
  }
  if(pending!=null&&!pending.StartsWith("npc/")&&(!link.Skins.TryGetValue(pending,out var activeSkin)||activeSkin.Version!=pendingVersion||Time.realtimeSinceStartup>deadline||!Array.Exists(link.Players,m=>m.Id==pending&&(m.Model==0||m.Model==activeSkin.Model&&m.Revision==pendingVersion)&&m.State.Zone==link.State.Zone&&(m.State.Zone!=0||Vector3.Distance(Point(m.Car)-offset,car.position)<RoomMotion.Unload))))CancelBuild();
  bool created=false;
  foreach(var m in link.Players){
   if(m.Id==link.Id){localDents.Apply(car,m.Damage);continue;}
   if(m.State.Zone!=link.State.Zone)continue;
   var p=Point(m.Car);if(m.State.Zone!=0&&!bays.TryGetValue(m.Id,out p))continue;var q=link.State.Zone==1023?berthRotation:Quaternion.Euler(m.Car.Pitch,m.Car.Yaw,m.Car.Roll);
   ghosts.TryGetValue(m.Id,out var g);
   if(g!=null&&(!g.root||!g.built||!g.body||m.Model!=0&&m.Model!=g.model)){Drop(g);ghosts.Remove(m.Id);g=null;}
   if(!created&&link.Skins.TryGetValue(m.Id,out var skin)&&skin.Data!=null&&(m.Model==0||m.Model==skin.Model&&m.Revision==skin.Version)&&
      (g==null||g.version!=skin.Version||g.model!=skin.Model)&&(g!=null||ghosts.Count<maxVisible)&&
      Vector3.Distance(p-offset,car.position)<=RoomMotion.Load&&(pending==null||pending==m.Id)){
    try{
     var replacement=BuildRemote(m.Id,skin,p,q);
     if(replacement!=null){
      if(g!=null)Drop(g);
      ghosts[m.Id]=g=replacement;created=true;cooldowns.Remove(m.Id);
     }
    }catch(Exception err){
     cooldowns[m.Id]=Time.realtimeSinceStartup+8;
     Debug.LogWarning("PrivateRoom model "+skin.Model+" retry: "+err.Message);
     CancelBuild();
    }
   }
   if(g==null)continue;
   if(!g.root.activeSelf)g.root.SetActive(true);
   SampleMotion(g.motion,m.Car,p,q,m.State.Zone!=0);
   g.pos=ToPosition(g.motion);g.rot=ToRotation(g.motion);
   g.wear=Wear.From(m.Damage);AnimateWheels(g,m.Car,m.State);
   g.dents.Apply(g.root.transform,m.Damage);Visuals(g,m);MoveRemote(g);if(link.State.Zone==1023)ParkBody(g.root);else if(g.body.detectCollisions){g.body.detectCollisions=false;g.root.GetComponent<BoxCollider>().isTrigger=true;}
  }
 }
 readonly PositionGate gate=new();float transitionUntil; LocalRoom.Pose lastPose;
 public void Update(){
  RoomAddons.BlockDelete=menu;KeepCursor();float now=Time.realtimeSinceStartup;
  if(!initialized)InitLogin();Browse(now);roadReady=false;
  try{
   if(!net && now>=scan){net=UnityEngine.Object.FindObjectOfType<NetSystem>();scan=now+2;}
   var g=GodConstant.Instance;
   if(!g||g.quittingGame||!net||net.IsOnline||NetSystem.InSession){if(link!=null)OnDisable();return;}
   if(confirmed&&link!=null&&lastPose!=null&&(InPicture(now)||(g.gameIsPaused&&g.playerCar&&((int)g.scene_currentType==GodConstant.Scene_currentType.FREEROAM||CoopGarage(g)||Parking(g))))){HoldPicture(now);return;}
   if(!g.playerCar||g.gameIsPaused||
      ((int)g.scene_currentType!=GodConstant.Scene_currentType.FREEROAM&&!Parking(g)&&!CoopGarage(g))){
    if(link!=null&&confirmed&&lastPose!=null&&((int)g.scene_currentType==GodConstant.Scene_currentType.STORAGE||(int)g.scene_currentType==GodConstant.Scene_currentType.GARAGE||g.gameIsPaused&&(int)g.scene_currentType==GodConstant.Scene_currentType.FREEROAM))transitionUntil=now+30;
    if(link!=null&&confirmed&&lastPose!=null&&now<transitionUntil){
     if(link.State.Zone!=1024){RestoreTraffic();chosen.Clear();ClearCars();lastZone=1024;allowTravelAt=now+2;}
     if(now>=next){next=now+.05f;link.SendCrowd=null;RestorePower();ClearAmbient();link.Outgoing=null;link.State=new LocalRoom.Drive(Zone:1024);
      link.Tick(lastPose with {Ms=Environment.TickCount64,Vx=0,Vy=0,Vz=0});LoginFrame(now);}
    }else if(link!=null)OnDisable();
    return;
   }
   transitionUntil=now+30;
   roadReady=true;if(!connecting)return;
   var origin=PlanetJem.Core.FloatingOrigin.FloatingOriginManager.Instance;
   if(origin!=null && origin.IsShifting)return;
   offset=RoomOrigin.Read(origin);
   var car=g.playerCar.transform;
   if(source!=car){ClearCars();uploaded=false;source=car;}
   if(now>=next){
    next=now-next>1f/30?now+1f/30:next+1f/30;
    var p=car.position+offset;var e=car.eulerAngles;
    if(link==null)lastReply=now;
    if(link==null){link=new Client(RoomLogin.Port,key,local,remote,nick){Backup=backup,AutoStandby=true,Apply=local!=remote};link.Profile(System.IO.Path.Combine(BepInEx.Paths.ConfigPath,"PrivateRoom.rider"));}
    if(confirmed && now>=uploadTime){try{Publish(g.playerCar);}catch(Exception ex){Debug.LogWarning("Build retry: "+ex.Message);}}
    PrepareWorld(g,car);if(link.State.Zone==0){RestoreLot();TickTraffic();}else if(link.State.Zone==1023){link.Outgoing=null;RestoreTraffic();RestoreLot();}else {RestoreTraffic();TickLot();}
    var velocity=g.playerCar.rigid?Vector3.ClampMagnitude(g.playerCar.rigid.linearVelocity,200):Vector3.zero;
    StoryTick(g,now);Extras(now);AmbientTick(now,car);link.Tick(lastPose=gate.Check(new LocalRoom.Pose(p.x,p.y,p.z,e.y,e.x,e.z,Environment.TickCount64,velocity.x,velocity.y,velocity.z,Math.Clamp(g.playerCar.steerInput,-1f,1f)),link.State.Zone));LoginFrame(now);
   }
   if(link!=null&&link.MovedTo!=""&&remote!=link.MovedTo){remote=link.MovedTo;lastHit=0;ClearCars();RestoreTraffic();Toast("Room transferred");}
   if(link!=null){SpareTick(now);if(InCampaign&&career)ticket.Watch(link.Race,link.Id);ApplyWorld();Sync(car);RenderTraffic();RenderRivals();RenderFleet();RoomUIUpdate();}
  }catch(Exception ex){Disconnect("Ошибка входа. Проверьте Radmin VPN и повторите.",menu);next=now+3;System.Console.WriteLine("PrivateRoom "+ex.Message);}
 }
 public void OnGUI(){
  if(!initialized)return;
  if(net&&(net.IsOnline||NetSystem.InSession)){if(menu)CloseMenu();return;}
  if(menu){
   try{ShowPanel();}
   finally{
    var ev=Event.current;
    if(ev.isKey||ev.isMouse||(int)ev.type==EventType.ScrollWheel)ev.Use();
   }
   return;
  }
  var pauseGame=GodConstant.Instance;
  if(pauseGame&&pauseGame.gameIsPaused)return;
  if(ShowPanel())return;
  if(InCampaign)StageHud();bool captionDrawn=InCampaign&&PeerLine();
  if(link==null||!source)return;
  var cam=Camera.main;if(!cam)return;
  var race=link.Race;
  if(race!=null && (int)Event.current.type==EventType.KeyDown){
   int cmd=(int)Event.current.keyCode switch{KeyCode.Keypad1=>1,KeyCode.Keypad2=>2,KeyCode.Keypad3=>3,KeyCode.Keypad4=>4,KeyCode.Keypad5=>5,KeyCode.Keypad6=>6,KeyCode.Keypad7=>7,KeyCode.Keypad8=>8,KeyCode.Keypad9=>9,KeyCode.Keypad0=>10,_=>0};
   if(cmd==10){Disconnect("",false);return;}if(cmd!=0){link.Command(cmd);Event.current.Use();}
  }
  int y=captionDrawn?Math.Max(65,(int)(Screen.height*.12f)+84):65;
  void Row(string s){GUI.Label(new Rect(12,y,390,23),s);y+=21;}
  if(!verboseOverlay)Row("F4    "+link.Players.Length+" / "+(link.World?.Limit??8));else Row("Private room "+link.Players.Length+"/"+(race==null?32:link.World.Limit)+"  F4 | cars "+ghosts.Count+" | traffic "+(link.World?.TrafficOwner==link.Id?link.Outgoing?.Length:replicas.Count));
  if(race==null){Row("Waiting for host");return;}
  if(link.Access?.Pending.Length>0)Row("F4 → Заявки: "+link.Access.Pending.Length);
  if(!uploaded)Row("Waiting for local car build");
  else if(pending!=null)Row("Building remote car...");
  else if(link.Players.Length>1 && ghosts.Count==0)Row("Remote builds: "+link.Skins.Count+" | check distance / readiness");
  if(verboseOverlay&&race.Owner)Row("Num 1 finish  2 start  3 reset  7 contact");
  if(RoomImpact.Hits>0 && Time.realtimeSinceStartup-RoomImpact.At<3)Row("Contact "+RoomImpact.Speed.ToString("F0")+" km/h");
  var st=link.Stats;
  var self=Array.Find(link.Players,m=>m.Id==link.Id);if(self!=null&&self.Damage!=0)Row($"Power loss {lastLoss:P0}  Water {self.State.Water} Oil {self.State.Oil}  {Wear.From(self.Damage).Summary()}");
  if(verboseOverlay)Row($"Credits {st.Balance} | Rep {st.Rep} | Wins {st.Wins}/{st.Starts}");
  if(verboseOverlay)Row("Num 4 bet "+link.World.Stake+" "+(st.Bet?"ON":"OFF")+" | Pot "+st.Pool);
  if(verboseOverlay)Row("Num 5 accept   6 decline/quit | Contact "+(race.Contact?"ON":"OFF"));
  if(verboseOverlay)Row("Num 8 vote contact | "+race.Votes+" votes | 9 trial | 0 leave");
  if(race.Goal!=null&&(race.Owner||string.IsNullOrEmpty(race.Rival)||race.Rival==link.Id||Array.Exists(race.Results,x=>x.Id==link.Id))){
   var goal=Point(race.Next??race.Goal)-offset;string title=race.Next==null?"FINISH":"CP "+(race.Index+1)+"/"+race.Total;
   var v=cam.WorldToScreenPoint(goal+Vector3.up*2);
   if(v.z>0)GUI.Label(new Rect(v.x,Screen.height-v.y,160,25),title);
   Row(title+" "+(int)Vector3.Distance(source.position,goal)+" m");
   if(race.Results.Length==0)Row("Invitation: Num 5 join / 6 decline");
   if(!InCampaign&&race.Rule==2&&Array.Exists(race.Results,x=>x.Id==link.Id&&x.Ms==-2))Row("HP "+race.Health+" / Rival "+race.OtherHealth);
   if(race.Countdown>0)Row("START "+(race.Countdown+999)/1000);
  }
  foreach(var m in link.Players){
   if(m.Id!=link.Id&&m.State.Zone!=link.State.Zone)continue;
   var result=Array.Find(race.Results,r=>r.Id==m.Id);
   string status=result==null?(Array.IndexOf(race.Ready,m.Id)>=0?" ready":""):result.Ms==-1?" DNF":result.Ms==-2?" racing":" "+(result.Ms*.001f).ToString("F3")+" s";
   if((verboseOverlay||result!=null)&&y<Screen.height-50)Row((m.Id==link.Id?"> ":"")+m.Nick+status);
   if(m.Id==link.Id||m.State.Zone!=link.State.Zone)continue;
   if(!ghosts.ContainsKey(m.Id)&&(m.State.Zone!=0||Vector3.Distance(Point(m.Car)-offset,source.position)>RoomMotion.Load))continue;
   if(!ghosts.TryGetValue(m.Id,out var ghost)||!ghost.root||!ghost.root.activeInHierarchy)continue;var p=ghost.pos;
   var v=cam.WorldToScreenPoint(p-offset+Vector3.up*2);
   if(v.z>0)GUI.Label(new Rect(v.x,Screen.height-v.y,260,25),m.Nick);
  }
 }
}







