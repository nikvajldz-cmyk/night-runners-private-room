extern alias il;
using System;
using System.Collections.Generic;
using LocalRoom;
using UnityEngine;
using PlanetJem.Multiplayer;
using PlanetJem.Net;
using PlanetJem.Customization;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using U=UnityEngine.Object;
public partial class Bridge {
 bool uploaded;
 byte[] previousBuild;
 uint lastTextureUpdate;
 int previousModel,previousTexture,previousFinish,previousVariant=-1;
 readonly Dictionary<string,float> cooldowns=new();
 float uploadTime,deadline;
 GameObject anchor;
 string pending;
 Texture2D pendingTexture;
 readonly HashSet<int> existing=new();
 int sequence;
 GameObject output;
 bool completed;
 float readyAt;
 [HideFromIl2Cpp] System.Collections.IEnumerator AwaitCar(CarParent owner,il::Il2CppSystem.Collections.IEnumerator job,int token){
  yield return job;
  if(token!=sequence||!owner)yield break;
  completed=true;readyAt=Time.realtimeSinceStartup;
  output=owner.NetCarSpawn_result;
  Debug.Log($"PrivateRoom spawn model result={output!=null} failed={owner.NetCarSpawn_failed} unresolved={owner.NetCarSpawn_unresolved} interrupted={owner.NetCarSpawn_interrupted}");
 }
 int pendingVersion,finish;
 static byte[] Thumbnail(Texture input){
  var raw=ReadImage(input,256);
  var packed=RoomImage.Encode(raw);
  return packed??ReadImage(input,128);
 }
 static byte[] ReadImage(Texture input,int size){
  var rt=RenderTexture.GetTemporary(size,size,0);
  var prev=RenderTexture.active;
  var temp=new Texture2D(size,size,(TextureFormat)TextureFormat.RGBA32,false);
  try{
   Graphics.Blit(input,rt);RenderTexture.active=rt;
   temp.ReadPixels(new Rect(0,0,size,size),0,0);temp.Apply();
   var colors=temp.GetPixels32();var b=new byte[size*size*4];
   for(int i=0;i<size*size;i++){var c=colors[i];b[4*i]=c.r;b[4*i+1]=c.g;b[4*i+2]=c.b;b[4*i+3]=c.a;}
   return b;
  }finally{RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);U.Destroy(temp);}
 }
 void Publish(RCC_CarControllerV3 car){
  if(Time.realtimeSinceStartup<uploadTime)return;
  uploadTime=Time.realtimeSinceStartup+3;
  var model=(int)NetCars.ModelOf(car);
  var b=new NetCarBuild();
  var bytes=NetCars.EncodeBuild(car,b,new NetWriter(1024));
  if(bytes==null||bytes.Length<1||bytes.Length>908||model<=0||model>84){
   if(!NetCarBuilds.TryCapture(car,out var cfg,out float mass,out int cage)||cfg==null)return;
   model=(int)cfg.Model;
   if(!NetCarBuilds.TryWrite(cfg,mass,cage,b))return;
   var serialized=new NetWriter(1024);b.Write(serialized);
   bytes=new Il2CppStructArray<byte>(serialized.Length);
   for(int i=0;i<bytes.Length;i++)bytes[i]=serialized.Data[i];
  }
  if(model<=0||model>84||bytes.Length<1||bytes.Length>908)return;
  var cc=car.carLocal;
  var origin=cc?cc.carOrigin:null;
  int chassis=origin?(int)origin.chassisType:-1;
  bool roof=origin&&origin.hasSunroof;
  int variant=(chassis+1)*2+(roof?1:0);
  var texture=cc && cc.carPaint_hasLiveryEquipped?cc.car_liveryTexture:null;
  int textureId=texture?texture.GetInstanceID():0,paint=cc?(int)cc.carPaint_liveryMaterial:0;
  var encoded=(byte[])bytes;
  uint update=texture?texture.updateCount:0;
  if(uploaded&&lastTextureUpdate==update&&variant==previousVariant&&model==previousModel&&textureId==previousTexture&&paint==previousFinish&&encoded.AsSpan().SequenceEqual(previousBuild))return;
  byte[] tex=Array.Empty<byte>();
  if(texture)try{tex=Thumbnail(texture);}catch(Exception err){Debug.LogWarning("PrivateRoom thumbnail skipped: "+err.Message);}
  byte[] fit=CaptureCenters(car);
  byte[] data=new byte[8+bytes.Length+fit.Length+tex.Length+32];
  data[0]=(byte)bytes.Length;data[1]=(byte)(bytes.Length>>8);data[2]=cc?(byte)cc.carPaint_liveryMaterial:(byte)0;
  for(int i=0;i<bytes.Length;i++)data[8+i]=bytes[i];
  data[3]=(byte)model;data[4]=(byte)(chassis+1);data[5]=(byte)(roof?1:0);
  data[6]=13;data[7]=(byte)(fit.Length==0?1:2);
  fit.CopyTo(data,8+bytes.Length);tex.CopyTo(data,8+bytes.Length+fit.Length);
  System.Security.Cryptography.SHA256.HashData(data.AsSpan(0,data.Length-32)).CopyTo(data,data.Length-32);
  lastTextureUpdate=update;previousVariant=variant;
  link.SetCar(model,data);previousBuild=encoded;previousModel=model;previousTexture=textureId;previousFinish=paint;uploaded=true;
 }
 [HideFromIl2Cpp] void Drop(Ghost g){g.dents.Reset();
  if(g.root){g.root.SetActive(false);U.Destroy(g.root);}if(g.skin)U.Destroy(g.skin);
 }
 void CancelBuild(){
  sequence++;output=null;completed=false;
  if(anchor)U.Destroy(anchor);if(pendingTexture)U.Destroy(pendingTexture);
  anchor=null;pendingTexture=null;pending=null;
 }
 [HideFromIl2Cpp] Ghost BuildRemote(string id,Skin skin,Vector3 p,Quaternion q){
  float now=Time.realtimeSinceStartup;
  if(pending!=null){
   if(!anchor||now>deadline||!link.Skins.ContainsKey(pending)&&!fleet.ContainsKey(pending)){cooldowns[id]=now+4;CancelBuild();return null;}
   if(pending!=id)return null;
   if(!completed)return null;
   var vehicle=output?output.GetComponentInChildren<RCC_CarControllerV3>(true):null;
   if(!vehicle&&output)vehicle=output.GetComponentInParent<RCC_CarControllerV3>(true);
   if(!vehicle)vehicle=anchor.GetComponentInChildren<RCC_CarControllerV3>(true);
   if(!vehicle||vehicle==GodConstant.Instance.playerCar||existing.Contains(vehicle.GetInstanceID())){
    if(now-readyAt<1)return null;
    Debug.LogWarning("PrivateRoom: missing or stale spawn result for model "+skin.Model);
    cooldowns[id]=now+4;CancelBuild();return null;
   }
   if(!NetCars.IsSpawnFinished(vehicle)&&now-readyAt<1.5f)return null;
   if(!vehicle.GetComponentInChildren<Renderer>(true))return null;
   int actual=(int)NetCars.ModelOf(vehicle);
   if(actual!=skin.Model&&NetCarBuilds.TryCapture(vehicle,out var captured,out _,out _)&&captured!=null)actual=(int)captured.Model;
   var remoteOrigin=vehicle.carLocal?vehicle.carLocal.carOrigin:null;
   bool wrongBody=skin.Data[4]>0&&remoteOrigin&&(int)remoteOrigin.chassisType!=skin.Data[4]-1;
   bool wrongRoof=skin.Data[4]>0&&remoteOrigin&&remoteOrigin.hasSunroof!=(skin.Data[5]!=0);
   if(actual!=skin.Model||wrongBody||wrongRoof){
    if(now-readyAt<1.5f)return null;
    Debug.LogWarning($"PrivateRoom rejected spawn expected={skin.Model} actual={actual} rev={skin.Version}");
    if(vehicle.isNetCar&&!vehicle.transform.IsChildOf(anchor.transform))U.Destroy(vehicle.gameObject);
    cooldowns[id]=now+2;CancelBuild();return null;
   }
   vehicle.MarkAsNetCar();
   if(vehicle.carLocal&&skin.Data[4]>0&&vehicle.carLocal.carOrigin)Debug.Log($"Room variant verified {actual}/{(int)vehicle.carLocal.carOrigin.chassisType} roof={vehicle.carLocal.carOrigin.hasSunroof}");
   if(pendingTexture&&vehicle.carLocal)try{CarPaintCustomizer.SetLivery(vehicle.carLocal,pendingTexture,(LiveryMaterial)finish,null);}
   catch(Exception err){Debug.LogWarning("PrivateRoom livery skipped: "+err.Message);}
   foreach(var col in vehicle.GetComponentsInChildren<Collider>(true))col.enabled=false;
   foreach(var rb in vehicle.GetComponentsInChildren<Rigidbody>(true)){rb.isKinematic=true;rb.detectCollisions=false;}
   vehicle.enabled=false;
   var root=new GameObject("Room remote");root.transform.SetPositionAndRotation(p-offset,q);
   vehicle.transform.SetParent(root.transform,false);vehicle.transform.localPosition=Vector3.zero;vehicle.transform.localRotation=Quaternion.identity;
   var body=root.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
   var box=root.AddComponent<BoxCollider>();box.isTrigger=true;box.size=new Vector3(1.73f,1.12f,4.12f);box.center=new Vector3(0,.62f,0);body.detectCollisions=false;
   var result=new Ghost{centers=ReadCenters(skin.Data),root=root,pos=p,rot=q,body=body,model=skin.Model,version=pendingVersion,skin=pendingTexture,built=vehicle};
   vehicle.gameObject.SetActive(true);pendingTexture=null;CancelBuild();Debug.Log($"Room fit centers={result.centers?.Length}");Debug.Log($"Room built model {skin.Model} chassis={skin.Data[4]-1} roof={skin.Data[5]} paint={skin.Data[2]} texture={(bool)result.skin}");return result;
  }
  var parent=GodConstant.Instance.carParent;
  if((cooldowns.TryGetValue(id,out var until)&&now<until)||!parent||!parent.CanBuildNetCar)return null;
  cooldowns[id]=now+5;
  if(skin.Model<1||skin.Model>84)return null;
  var d=skin.Data;if(d.Length<41||d[6]!=13||(d[7]!=1&&d[7]!=2)||d[3]!=skin.Model||d[4]>57||d[5]>1)return null;
  if(!System.Security.Cryptography.SHA256.HashData(d.AsSpan(0,d.Length-32)).AsSpan().SequenceEqual(d.AsSpan(d.Length-32)))return null;
  int extra=d[7]==2?24:0;int n=d[0]+256*d[1];if(n<1||n>908||d.Length<40+n+extra||d.Length>96040+n+extra)return null;
  var raw=new Il2CppStructArray<byte>(n);for(int i=0;i<n;i++)raw[i]=d[i+8];
  var reader=new NetReader(new il::Il2CppSystem.ReadOnlySpan<byte>(raw));
  var build=new NetCarBuild();
  if(!NetCarBuild.TryRead(ref reader,build)||reader.Failed||reader.Remaining!=0)return null;
  var config=NetCarBuilds.ToConfig(build,(car_carOrigin.ModelType)skin.Model);
  if(config==null||(int)config.Model!=skin.Model){Debug.LogWarning("PrivateRoom missing config for model "+skin.Model);return null;}
  if(d[4]>0){
   if(!CatalogMatch(skin.Model,d[4]-1,d[5]!=0)){Debug.LogWarning("PrivateRoom missing catalog variant "+skin.Model);return null;}
   config.Chassis=(car_carOrigin.ChassisType)(d[4]-1);var shell=config.Body;shell.HasSunroofChassis=d[5]!=0;config.Body=shell;
  }
  if(d.Length>40+n+extra){
   var pixels=RoomImage.Decode(d.AsSpan(n+8+extra,d.Length-40-n-extra));
   if(pixels==null)return null;
   int size=pixels.Length==65536?128:256;
   var colors=new Color32[size*size];
   for(int i=0;i<colors.Length;i++){int k=i*4;colors[i]=new Color32(pixels[k],pixels[k+1],pixels[k+2],pixels[k+3]);}
   pendingTexture=new Texture2D(size,size,(TextureFormat)TextureFormat.RGBA32,true);
   pendingTexture.SetPixels32(colors);pendingTexture.Apply(true,false);
  }
  existing.Clear();foreach(var obj in U.FindObjectsOfType<RCC_CarControllerV3>())existing.Add(obj.GetInstanceID());
  anchor=new GameObject("Private build");anchor.transform.SetPositionAndRotation(p-offset+Vector3.down*40f,q);
  finish=d[2]<=7?d[2]:0;pendingVersion=skin.Version;pending=id;deadline=now+20;
  var job=parent.NetCarSpawn(config,NetCarBuilds.ValidMass(build.Mass),NetCarBuilds.RollCageOf(build),0,anchor.transform);
  BepInEx.Unity.IL2CPP.Utils.MonoBehaviourExtensions.StartCoroutine(this,AwaitCar(parent,job,++sequence));
  return null;
 }
 [HideFromIl2Cpp] void MoveRemote(Ghost g){
  var target=g.pos-offset;var rb=g.body;
  if(!rb.isKinematic)rb.isKinematic=true;
  bool jump=g.motion.Snap||Vector3.Distance(rb.position,target)>8;
  if(jump){rb.detectCollisions=false;rb.position=target;rb.rotation=g.rot;}
  var v=g.built;
  if(v&&v.transform.parent==g.root.transform){
   if(!v.gameObject.activeSelf)v.gameObject.SetActive(true);
   if(v.enabled)v.enabled=false;
   if(v.rigid&&!v.rigid.isKinematic){v.rigid.isKinematic=true;v.rigid.detectCollisions=false;}
   if(v.transform.localPosition.sqrMagnitude>.0001f||Quaternion.Angle(v.transform.localRotation,Quaternion.identity)>1){
    v.transform.localPosition=Vector3.zero;v.transform.localRotation=Quaternion.identity;
   }
  }

  g.root.transform.SetPositionAndRotation(target,g.rot);
 }
}




