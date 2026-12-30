using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LocalRoom;
using UnityEngine;
using PlanetJem.Multiplayer;
using PlanetJem.Net;
using System.Linq;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 sealed class Replica{public Transform donor;public GameObject visual;public Skin skin;public Ghost ghost;public Actor record;public bool wanted;public float at;}
 readonly Dictionary<string,Replica> fleet=new();
 string fleetOwner="";
 int cursorAI;
 void ResetFleet(){
  if(pending?.StartsWith("npc/")==true)CancelBuild();
  foreach(var x in fleet){if(x.Value.visual)UnityEngine.Object.Destroy(x.Value.visual);if(x.Value.ghost!=null)Drop(x.Value.ghost);cooldowns.Remove(x.Key);}
  fleet.Clear();
 }
 [HideFromIl2Cpp] byte[] AiConfig(Unit u){
  if(u.encoded!=null)return u.encoded;
  float now=Time.realtimeSinceStartup;
  if(now<u.retryConfig)return null;
  u.retryConfig=now+Math.Min(12f,.5f*(1<<Math.Min(5,u.captureAttempts++)));
  try{
   var v=u.root.GetComponent<RCC_CarControllerV3>();
   if(!v)return null;
   var bytes=NetCars.EncodeBuild(v,new NetCarBuild(),new NetWriter(1024));
   if(bytes==null||bytes.Length is <1 or >908){
    var b=new NetCarBuild();
    if(!NetCarBuilds.TryCapture(v,out var cfg,out var mass,out var cage)||cfg==null||!NetCarBuilds.TryWrite(cfg,mass,cage,b)){if(u.captureAttempts==1)Debug.Log("Room racer config unavailable "+u.kind);return null;}
    var w=new NetWriter(1024);b.Write(w);if(w.Length is <1 or >908)return null;
    bytes=new Il2CppStructArray<byte>(w.Length);for(int i=0;i<w.Length;i++)bytes[i]=w.Data[i];
   }
   var d=new byte[bytes.Length+40];d[0]=(byte)bytes.Length;d[1]=(byte)(bytes.Length>>8);
   d[3]=(byte)u.kind;if(v.carLocal&&v.carLocal.carOrigin){d[4]=(byte)(1+(int)v.carLocal.carOrigin.chassisType);d[5]=(byte)(v.carLocal.carOrigin.hasSunroof?1:0);}d[6]=13;d[7]=1;
   for(int j=0;j<bytes.Length;j++)d[8+j]=bytes[j];
   System.Security.Cryptography.SHA256.HashData(d.AsSpan(0,d.Length-32)).CopyTo(d,d.Length-32);
   return u.encoded=d;
  }catch(Exception ex){if(u.captureAttempts==1)Debug.LogWarning("Room racer build "+ex.Message);return null;}
 }
 static void CopyShell(Replica r,Vector3 p,Quaternion q,Vector3 offset){
    var root=new GameObject("Room visual rival");int meshes=0;
    try{
     root.transform.SetPositionAndRotation(p-offset,q);
     foreach(var mesh in r.donor.GetComponentsInChildren<MeshFilter>(false)){
      var renderer=mesh.GetComponent<MeshRenderer>();if(!renderer||!renderer.enabled||!mesh.sharedMesh)continue;
      var child=new GameObject("Rival part");child.layer=mesh.gameObject.layer;child.transform.SetParent(root.transform,false);
      child.transform.localPosition=r.donor.InverseTransformPoint(mesh.transform.position);
      child.transform.localRotation=Quaternion.Inverse(r.donor.rotation)*mesh.transform.rotation;
      child.transform.localScale=mesh.transform.lossyScale;child.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;child.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
      if(++meshes>=192)break;
     }
     if(meshes>0)r.visual=root;
    }finally{if(!r.visual)UnityEngine.Object.Destroy(root);}
 }
 void RenderFleet(){
  if(fleet.Count==0)return;
  foreach(var entry in fleet){
   var r=entry.Value;var id=entry.Key;
   if(!r.wanted)continue;
   var a=r.record;var p=Point(a.P);var q=Quaternion.Euler(a.P.Pitch,a.P.Yaw,a.P.Roll);
   if(!r.visual&&r.skin==null&&r.donor&&r.ghost==null&&pending!=id){
    CopyShell(r,p,q,offset);
   }
   if(r.visual){r.visual.transform.SetPositionAndRotation(p-offset,q);continue;}
   if(r.skin==null)continue;
   if(r.ghost==null&&(pending==null||pending==id)&&Time.realtimeSinceStartup>=r.at){
    try{r.ghost=BuildRemote(id,r.skin,p,q);if(r.ghost!=null)r.ghost.root.name="Room rival";}
    catch(Exception err){CancelBuild();r.at=Time.realtimeSinceStartup+10;Debug.LogWarning("Room NPC "+err.Message);}
   }
   var g=r.ghost;if(g==null)continue;
   if(!g.root||!g.body||!g.built){Drop(g);r.ghost=null;continue;}
   if(a.P.Ms>0&&link.World?.Book?.Peer?.RivalId==a.Id){
    SampleMotion(g.motion,a.P,p,q,false);g.pos=ToPosition(g.motion);g.rot=ToRotation(g.motion);
    AnimateWheels(g,a.P,new Drive(Speed:(int)Math.Min(650,3.6*Math.Sqrt(a.P.Vx*a.P.Vx+a.P.Vz*a.P.Vz))));
   }else{var k=1-Mathf.Exp(-17*Time.unscaledDeltaTime);g.pos=Vector3.Lerp(g.pos,p,k);g.rot=Quaternion.Slerp(g.rot,q,k);}
   MoveRemote(g);
   if(a.Id==link.World?.Book?.Peer?.RivalId)BossContact(g,a);
   g.built.lowBeamHeadLightsOn=(a.Lamps&1)!=0;g.built.highBeamHeadLightsOn=(a.Lamps&2)!=0;g.built.brakeInput=(a.Lamps&4)==0?0:1;
  }
 }
}

