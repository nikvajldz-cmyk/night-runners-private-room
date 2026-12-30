extern alias il;
using System.Linq;
using PlanetJem.Customization;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LocalRoom;
using System;
using UnityEngine;
using PlanetJem.Multiplayer;
using PlanetJem.Net;
public partial class Bridge{
 Replica shell;
 Transform berthCar;
 Vector3 berth,berthStart;
 Quaternion berthRotation;
 bool berthValid;
 float nextBerthScan;
 bool LocateBerth(Transform car){
  if(berthValid&&berthCar==car)return (berthStart-car.position).sqrMagnitude<.04f;
  if(Time.realtimeSinceStartup<nextBerthScan)return false;
  nextBerthScan=Time.realtimeSinceStartup+1.5f;
  berthValid=false;berthCar=car;berthStart=car.position;
  berthRotation=Quaternion.Euler(0,car.eulerAngles.y,0);
  if(!Physics.Raycast(car.position+Vector3.up*.3f,Vector3.down,out RaycastHit origin,2f,~0,(QueryTriggerInteraction)QueryTriggerInteraction.Ignore)||origin.transform.IsChildOf(car))origin=default;
  // Single Nanae interior: the usable cross bay is behind the work area.
  // Check floor and clearance in the loaded scene before reserving it.
  if((car.position-new Vector3(4.18f,.78f,-1f)).sqrMagnitude<.6f){
   var side=Quaternion.Euler(0,90,0);
   foreach(float z in new[]{2.38f,2.55f,2.15f})
   foreach(float x in new[]{-.7f,-1f,-.35f,-1.3f,0f}){
    if(!BayFloor(new Vector3(x,1.9f,z),2.5f,out var support)||support.normal.y<.99f||Mathf.Abs(support.point.y)>.2f)continue;
    var at=support.point;
    if(GarageBlocked(at,side,car)||!GroundedBay(at,side))continue;
    if(Physics.OverlapBox(at+Vector3.up*.98f,new Vector3(1.08f,.89f,2.58f),side,~0,(QueryTriggerInteraction)QueryTriggerInteraction.Ignore).Any(c=>c&&!c.name.StartsWith("AI_LOCATION_COLLIDER",StringComparison.Ordinal)))continue;
    berth=at+Vector3.up*Mathf.Clamp(car.position.y-at.y,0,.8f);
    berthRotation=side;berthValid=true;Debug.Log("Room garage cross bay "+berth);return true;
   }
  }
  var across=berthRotation;
  foreach(float angle in new[]{car.eulerAngles.y,Mathf.Round(car.eulerAngles.y/90)*90})
  foreach(float shift in new[]{0f,-.65f,.65f,-1.35f,1.35f,-2.4f,2.4f})
  foreach(float width in new[]{3.6f,-3.6f,3f,-3f,2.55f,-2.55f,4.6f,-4.6f}){
   berthRotation=Quaternion.Euler(0,angle,0);
   var point=car.position+across*new Vector3(width,0,shift);
   if(!BayFloor(point+Vector3.up*1.75f,3.5f,out RaycastHit hit)||hit.normal.y<.97f||Mathf.Abs(hit.point.y-point.y)>1||GarageBlocked(hit.point,berthRotation,car))continue;
   if(!GroundedBay(hit.point,berthRotation))continue;
   berth=hit.point+Vector3.up*(origin.collider?Mathf.Clamp(car.position.y-origin.point.y,0,.75f):Mathf.Clamp(car.position.y-hit.point.y,0,.65f));
   berthValid=true;Debug.Log("Room garage free bay "+width);return true;
  }
  return false;
 }
 static bool BayFloor(Vector3 point,float depth,out RaycastHit floor){
  floor=default;float best=depth+1;
  foreach(var hit in Physics.RaycastAll(point,Vector3.down,depth,~0,(QueryTriggerInteraction)QueryTriggerInteraction.Ignore)){
   if(hit.distance>=best||hit.transform.name.StartsWith("AI_LOCATION_COLLIDER",StringComparison.Ordinal))continue;
   floor=hit;best=hit.distance;
  }
  return best<=depth;
 }
 static bool GarageBlocked(Vector3 at,Quaternion q,Transform car){
  foreach(var c in Physics.OverlapBox(at+Vector3.up*.89f,new Vector3(.99f,.72f,2.18f),q,~0,(QueryTriggerInteraction)QueryTriggerInteraction.Ignore)){
   if(!c||c.transform.IsChildOf(car)||c.name.StartsWith("AI_LOCATION_COLLIDER",StringComparison.Ordinal))continue;
   return true;
  }
  return false;
 }
 static bool GroundedBay(Vector3 at,Quaternion q){
  for(int k=0;k<4;k++){
   var edge=at+q*new Vector3((k&1)==0?-.83f:.83f,.5f,k<2?-1.94f:1.94f);
   if(!BayFloor(edge,1f,out RaycastHit floor)||floor.normal.y<.97f||Mathf.Abs(floor.point.y-at.y)>.14f)return false;
  }
  return true;
 }
 static void ParkBody(GameObject obj){
  var rb=obj.GetComponent<Rigidbody>()??obj.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
  var box=obj.GetComponent<BoxCollider>()??obj.AddComponent<BoxCollider>();
  box.size=new Vector3(1.72f,1.15f,4.05f);box.center=new Vector3(0,.64f,0);
  box.isTrigger=false;rb.detectCollisions=true;
 }
 string shellKey="";
 float nextShell;
 readonly System.Collections.Generic.List<Material> shellPaint=new();
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
 void ApplyShellPaint(Replica r,RCC_CarControllerV3 donor,Skin skin){
  if(!donor.carLocal||skin?.Data is not {Length:>=41} d||d[6]!=13||d[3]!=skin.Model)return;
  int len=d[0]+256*d[1];if(len<1||len>908||d.Length<40+len||!System.Security.Cryptography.SHA256.HashData(d.AsSpan(0,d.Length-32)).AsSpan().SequenceEqual(d.AsSpan(d.Length-32)))return;
  var raw=new Il2CppStructArray<byte>(len);
  for(int i=0;i<len;i++)raw[i]=d[i+8];
  var reader=new NetReader(new il::Il2CppSystem.ReadOnlySpan<byte>(raw));
  var build=new NetCarBuild();
  if(!NetCarBuild.TryRead(ref reader,build)||reader.Failed||reader.Remaining!=0)return;
  var cfg=NetCarBuilds.ToConfig(build,(car_carOrigin.ModelType)skin.Model);
  if(cfg?.Paint==null)return;
  var cc=donor.carLocal;
  var originals=new[]{cc.carPaint_cache,cc.carPaint_secondCache,cc.rimPaint_frontCache,cc.rimPaint_rearCache};
  var paint=new[]{cfg.Paint.Main,cfg.Paint.Secondary,cfg.Paint.RimFront,cfg.Paint.RimRear};
  var replacements=new Material[4];
  int count=0;
  foreach(var mesh in r.visual.GetComponentsInChildren<MeshRenderer>(true)){
   var mats=mesh.sharedMaterials;bool changed=false;
   for(int i=0;i<mats.Length;i++){
    if(!mats[i])continue;
    for(int j=0;j<4;j++){
     if(!originals[j]||mats[i]!=originals[j]||paint[j]==null)continue;
     if(!replacements[j]){
      replacements[j]=new Material(originals[j]);shellPaint.Add(replacements[j]);
      CarPaintCustomizer.ApplyPaint(paint[j],replacements[j]);
     }
     mats[i]=replacements[j];count++;changed=true;break;
    }
   }
   if(changed)mesh.sharedMaterials=mats;
  }
  Debug.Log("Room garage remote paint slots="+count);
 }
 void ClearGarageShell(){
  foreach(var mat in shellPaint)if(mat)UnityEngine.Object.Destroy(mat);
  shellPaint.Clear();
  if(shell!=null&&shell.visual)UnityEngine.Object.Destroy(shell.visual);
  shell=null;shellKey="";nextShell=0;
 }
 void GarageShell(Transform car){
  if(link.State.Zone!=1023||!SameGarage()){berthValid=false;if(shell!=null)ClearGarageShell();return;}
  if(Time.realtimeSinceStartup<nextShell)return;
  nextShell=Time.realtimeSinceStartup+.5f;
  var other=Array.Find(link.Players,[Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] (LocalRoom.Member m)=>m.Id!=link.Id&&m.State.Zone==1023&&m.Model>0);
  if(other==null||ghosts.ContainsKey(other.Id)||!LocateBerth(car)){ClearGarageShell();return;}
  link.Skins.TryGetValue(other.Id,out var paintSkin);
  if(paintSkin?.Model!=other.Model||paintSkin?.Version!=other.Revision)paintSkin=null;
  string key=other.Id+"-"+other.Model+"-"+other.Revision+"-"+(paintSkin!=null);
  if(shellKey==key&&shell!=null&&shell.visual)return;
  ClearGarageShell();nextShell=Time.realtimeSinceStartup+1;
  foreach(var donor in UnityEngine.Object.FindObjectsOfType<RCC_CarControllerV3>()){
   try{
    if(!donor||!donor.gameObject.activeInHierarchy||(int)NetCars.ModelOf(donor)!=other.Model)continue;
    var r=new Replica{donor=donor.transform};
    var pos=berth;
    CopyShell(r,pos,berthRotation,Vector3.zero);
    if(r.visual){shell=r;shellKey=key;r.visual.name="Room garage display";ParkBody(r.visual);try{ApplyShellPaint(r,donor,paintSkin);}catch(Exception err){Debug.LogWarning("Garage paint "+err.Message);}Debug.Log("Room garage shell model "+other.Model+" physical="+r.visual.GetComponent<Rigidbody>().detectCollisions);return;}
   }catch(Exception e){Debug.LogWarning("Room garage display "+e.Message);}
  }
 }
}




