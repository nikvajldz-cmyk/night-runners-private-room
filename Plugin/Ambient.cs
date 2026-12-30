using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PlanetJem.Multiplayer;
using LocalRoom;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 RCC_CarControllerV3 motor;
 float baseTorque,limited;float lastLoss;
 void RestorePower(){
  if(motor&&Mathf.Approximately(motor.engineTorque,limited))motor.engineTorque=baseTorque;
  motor=null;lastLoss=0;
 }
 [HideFromIl2Cpp] void Mechanical(RCC_CarControllerV3 v){
  short Temp(float f)=>(short)(float.IsFinite(f)?Math.Clamp(f,-100,500):0);
  var d=v.carData;
  link.State=link.State with {Oil=Temp(v.engineHeatOil),Water=Temp(v.engineHeatWater),Tyre=d!=null?Temp(d.tire_temp):(short)0,Health=d!=null&&d.carEngine!=null?(short)Math.Clamp(d.carEngine.engineHealth*100f,0,10000):(short)0};
  var m=Array.Find(link.Players,[Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] (LocalRoom.Member x)=>x.Id==link.Id);
  float loss=link.Race?.Contact==true&&link.State.Zone==0&&link.Silence<900&&m!=null?Wear.From(m.Damage).Derate(v.engineHeatWater,Math.Abs(v.currentGear),Math.Abs(v.speed)):0;
  if(loss!=lastLoss){Debug.Log($"PrivateRoom power loss={loss} torque={v.engineTorque}");}if(motor!=v||loss==0)RestorePower();lastLoss=loss;
  if(loss<=0)return;
  if(!motor||!Mathf.Approximately(v.engineTorque,limited)){motor=v;baseTorque=v.engineTorque;}
  limited=baseTorque*(1-loss);v.engineTorque=limited;
 }
 sealed class Unit{
  public readonly List<Collider> solid=new();public readonly List<Renderer> muted=new();public readonly List<Light> lamps=new();public float surplus=-1,checkAt;
  public void Reveal(){
   surplus=-1;checkAt=0;
   foreach(var r in muted)if(r)r.forceRenderingOff=false;
   foreach(var l in lamps)if(l)l.enabled=true;
   foreach(var c in solid)if(c)c.enabled=true;solid.Clear();muted.Clear();lamps.Clear();
  }
  public void ParkOnly(float time){
   if(surplus<0){surplus=time;return;}
   if(time-surplus<.85f||time<checkAt||!root)return;
   checkAt=time+.4f;
   foreach(var c in root.GetComponentsInChildren<Collider>(true))if(c&&c.enabled&&!c.isTrigger){if(!solid.Contains(c))solid.Add(c);c.enabled=false;}
   foreach(var r in root.GetComponentsInChildren<Renderer>(true))if(r&&!r.forceRenderingOff){if(!muted.Contains(r))muted.Add(r);r.forceRenderingOff=true;}
   foreach(var l in root.GetComponentsInChildren<Light>(true))if(l&&l.enabled){if(!lamps.Contains(l))lamps.Add(l);l.enabled=false;}
  }
  public int person;public float retryConfig;public int captureAttempts;public byte[] encoded;public Transform root;public Animator anim;public bool rival;public int kind;
  public Vector3 home;public Quaternion original;public bool moved;public int binding;public Rigidbody body;public bool frozen;public Vector3 prev,target;public float sampleAt;public long packet;public Quaternion turn;
 }
 readonly List<Unit> units=new();
 float actorScan,send,logAt;int place=-1;
 [HideFromIl2Cpp] void RestoreUnit(Unit u){
  u.Reveal();if(!u.moved)return;u.moved=false;
  u.binding=0;u.sampleAt=0;u.packet=0;
  if(u.root&&u.root.gameObject.activeInHierarchy&&(place!=0||!u.rival)){u.root.position=u.home-offset;u.root.rotation=u.original;}
  if(u.frozen&&u.body){u.body.isKinematic=false;u.frozen=false;}
 }
 void RenderRivals(){
  if(place<0)return;
  float blend=1-Mathf.Exp(-18*Time.unscaledDeltaTime);
  foreach(var u in units)if(u.moved&&(place==0||!u.rival)&&u.root&&u.root.gameObject.activeInHierarchy){
   var ahead=Vector3.ClampMagnitude(u.target-u.prev,10f)*Mathf.Clamp01((Time.realtimeSinceStartup-u.sampleAt)/.13f);u.root.position=Vector3.Lerp(u.root.position,u.target+ahead-offset,blend);
   u.root.rotation=Quaternion.Slerp(u.root.rotation,u.turn,blend);
  }
 }
 void ClearAmbient(){ResetFleet();foreach(var u in units)RestoreUnit(u);units.Clear();actorScan=0;place=-1;}
 [HideFromIl2Cpp] void AmbientTick(float now,Transform player){
  link.SendCrowd=null;
  try{
   int zone=link.State.Zone;
   if(place!=zone||link.World==null){ClearAmbient();place=zone;if(link.World==null)return;}
   bool lead=link.World.TrafficOwner==link.Id;
   if(fleetOwner!=link.World.TrafficOwner){actorScan=0;ResetFleet();foreach(var old in units)RestoreUnit(old);fleetOwner=link.World.TrafficOwner;}
   if(now>=actorScan){
    var previous=units.ToArray();units.Clear();actorScan=now+1.8f;
    void Add(Transform t,int k,bool rival,Animator a){
     if(!t||t==player||t.IsChildOf(player)||!t.gameObject.activeInHierarchy||(player.position-t.position).sqrMagnitude>160000)return;
     var old=previous.FirstOrDefault(x=>x.root==t&&x.kind==k&&x.rival==rival);
     units.Add(old??new Unit{root=t,kind=k,rival=rival,anim=a});
    }
    if(lead&&nativeCar&&nativeId!=0&&nativeTeam==link.World.Book?.Active)
     Add(nativeCar.transform,(int)NetCars.ModelOf(nativeCar),true,null);
    foreach(var ai in UnityEngine.Object.FindObjectsOfType<car_AIRacer>()){
     if(!ai||!ai.rcc||units.Any(u=>u.root==ai.rcc.transform)||ai.rcc.isNetCar||ai.rcc==GodConstant.Instance.playerCar)continue;int before=units.Count;
     Add(ai.rcc.transform,(int)NetCars.ModelOf(ai.rcc),true,null);
     if(units.Count>before&&ai.aiRacer_prefab){int code=17;foreach(char ch in ai.aiRacer_prefab.name??"")code=unchecked(31*code+ch);var current=units[^1];if(current.person!=code){current.encoded=null;current.retryConfig=0;current.captureAttempts=0;}current.person=code;}
    }
    foreach(var a in UnityEngine.Object.FindObjectsOfType<character_animController>()){
     if(!a||a.transform.GetComponentInParent<RCC_CarControllerV3>())continue;
     int hash=17;foreach(char c in a.PoolEntryId??"")hash=unchecked(hash*31+c);
     Add(a.transform,hash,false,a.animator_local);
    }
    foreach(var u in previous)if(!units.Contains(u))RestoreUnit(u);
   }
   if(now<send)return;send=now+(link.World.Book?.Driver is {Length:>0}?.05f:.12f);
   foreach(var u in units)if((u.moved||u.surplus>=0)&&(!u.root||!u.root.gameObject.activeInHierarchy))RestoreUnit(u);var list=units.Where(u=>u.root&&u.root.gameObject.activeInHierarchy).OrderByDescending(u=>u.rival).ThenBy(u=>(u.root.position-player.position).sqrMagnitude).ToList();
   if(lead){
    foreach(var u in units)RestoreUnit(u);
    var records=new List<Actor>();int selected=cursorAI++%Math.Max(1,Math.Min(32,list.Count(v=>v.rival)));
    bool focusBoss=nativeId!=0&&link.World.Book?.Driver==link.Id;
    if(focusBoss)list=list.OrderByDescending(u=>u.root.GetInstanceID()==nativeId).ToList();
    foreach(var u in list.Take(32)){
     var t=u.root;var pos=t.position+offset;var r=t.eulerAngles;
     int anim=0;float phase=0;
     if(u.anim&&u.anim.isActiveAndEnabled&&u.anim.layerCount>0){
      var info=u.anim.GetCurrentAnimatorStateInfo(0);anim=info.fullPathHash;phase=Mathf.Repeat(info.normalizedTime,1);
     }
     var item=new Actor(u.rival,u.kind,new LocalRoom.Pose(pos.x,pos.y,pos.z,r.y,r.x,r.z),anim,phase,t.GetInstanceID());
     if(u.rival){
      var car=t.GetComponent<RCC_CarControllerV3>();
      if(car&&car.rigid&&zone==0){
       var vel=Vector3.ClampMagnitude(car.rigid.linearVelocity,200);
       item=item with{P=item.P with{Ms=Environment.TickCount64,Vx=vel.x,Vy=vel.y,Vz=vel.z,Steer=Math.Clamp(car.steerInput,-1f,1f)}};
      }
      item=item with {Person=u.person,Build=(focusBoss&&item.Id==nativeId||selected--==0)?AiConfig(u):null,Lamps=car?((car.lowBeamHeadLightsOn?1:0)|(car.highBeamHeadLightsOn?2:0)|(car.brakeInput>.2f?4:0)):0};
     }
     if(item.Valid())records.Add(item);
    }
    link.SendCrowd=records.ToArray();
   }else{
    foreach(var x in fleet.Values)x.wanted=false;
    if(link.Crowd!=null&&Environment.TickCount64-link.crowdTime<900)foreach(var a in link.Crowd){
     var p=Point(a.P)-offset;
     bool boss=link.World.Book?.Driver==link.World.TrafficOwner&&a.Rival&&a.Id==link.World.Book?.Peer?.RivalId&&a.Id!=0;
     var u=boss?null:list.Where(x=>x.rival==a.Rival&&x.kind==a.Kind&&(a.Person==0||a.Person==x.person)).OrderByDescending(x=>x.binding==a.Id).ThenBy(x=>(x.root.position-p).sqrMagnitude).FirstOrDefault();
     if(a.Rival&&(u==null||(u.root.position-p).sqrMagnitude>(zone==0?225:6400))&&(boss||(p-player.position).sqrMagnitude is >9 and <160000)){
      string key="npc/"+a.Id+"/"+a.Kind;
      if(!fleet.TryGetValue(key,out var proxy)&&fleet.Count<8)fleet[key]=proxy=new Replica();
      if(proxy!=null){proxy.wanted=true;proxy.record=a;proxy.donor=boss?null:units.Find(z=>z.rival&&z.kind==a.Kind&&z.root&&(a.Person==0||a.Person==z.person))?.root;if(a.Build!=null&&proxy.skin==null)proxy.skin=new Skin{Model=a.Kind,Version=1,Data=a.Build};}
      continue;
     }
     if(u==null||(p-player.position).sqrMagnitude<(a.Rival?9:2)|| (u.root.position-p).sqrMagnitude>6400)continue;
     if(u.rival){
      if(u.root==player||u.root.IsChildOf(player))continue;
      var v=u.root.GetComponent<RCC_CarControllerV3>();
      if(!v||v==GodConstant.Instance.playerCar)continue;
      var body=v.rigid;
      if(body&&!body.isKinematic){
       if(zone==0&&(u.root.position-p).sqrMagnitude>225)continue;
       u.body=body;u.frozen=true;body.isKinematic=true;
      }
     }
     u.Reveal();u.binding=a.Id;
     list.Remove(u);
     if(!u.moved){u.home=u.root.position+offset;u.original=u.root.rotation;u.moved=true;}
     if(u.packet==link.crowdSeq)continue;u.packet=link.crowdSeq;u.prev=u.sampleAt>0?u.target:p+offset;u.target=p+offset;u.sampleAt=Time.realtimeSinceStartup;u.turn=Quaternion.Euler(a.P.Pitch,a.P.Yaw,a.P.Roll);
     if(zone!=0&&u.rival||(u.root.position-p).sqrMagnitude>36){u.root.position=p;u.root.rotation=u.turn;}
     if(a.Anim!=0&&u.anim&&u.anim.isActiveAndEnabled&&u.anim.HasState(0,a.Anim)){
      var s=u.anim.GetCurrentAnimatorStateInfo(0);
      if(s.fullPathHash!=a.Anim||Math.Abs(Mathf.DeltaAngle(s.normalizedTime*360,a.Phase*360))>80)u.anim.Play(a.Anim,0,a.Phase);
     }
    }
    foreach(var key in fleet.Where(x=>!x.Value.wanted).Select(x=>x.Key).ToArray()){
     if(pending==key)CancelBuild();if(fleet[key].visual)UnityEngine.Object.Destroy(fleet[key].visual);if(fleet[key].ghost!=null)Drop(fleet[key].ghost);fleet.Remove(key);cooldowns.Remove(key);
    }
    bool steady=zone>0&&zone!=1024&&link.Crowd is {Length:>0 and <32}&&Environment.TickCount64-link.crowdTime<650;
    foreach(var u in list){
     if(u.moved)RestoreUnit(u);
     bool extra=steady&&u.root!=player&&!u.root.IsChildOf(player)&&link.Crowd.Any(a=>a.Rival==u.rival)&&units.Count(x=>x.moved&&x.rival==u.rival)+(u.rival?fleet.Values.Count(x=>x.ghost!=null||x.visual):0)==link.Crowd.Count(a=>a.Rival==u.rival);
     if(extra)u.ParkOnly(now);else u.Reveal();
    }
   }
   if(now>logAt){logAt=now+6;Debug.Log($"Room actors zone={zone} lead={lead} rivals={units.Count(u=>u.rival)} people={units.Count(u=>!u.rival)} received={link.Crowd?.Length} cars={units.Count(u=>u.moved&&u.rival)} pedestrians={units.Count(u=>u.moved&&!u.rival)} hidden={units.Count(u=>u.muted.Count!=0)} replicas={fleet.Values.Count(x=>x.ghost!=null||x.visual)} encoded={units.Count(u=>u.encoded is {Length:>0})}");}
  }catch(Exception e){if(now>logAt){Debug.LogWarning("Actors "+e);logAt=now+6;}}
 }
}


