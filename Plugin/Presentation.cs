extern alias il;
using UnityEngine;
using System;
using LocalRoom;
using Il2CppInterop.Runtime.Attributes;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;
public partial class Bridge {
 [HideFromIl2Cpp] static bool CatalogMatch(int model,int chassis,bool roof){
  var catalog=PlanetJem.Core.GameMaster.CarOrigins;
  if(catalog==null||catalog.entries_==null)return true;
  var rows=catalog.entries_;bool body=false;
  for(int i=0;i<rows.Count;i++){
   var row=rows[i];if(row==null||row.AiOnly)continue;
   var data=row.Data;
   if(data==null||(int)data.Model!=model||(int)data.Chassis!=chassis)continue;
   if(data.HasSunroof==roof)return true;
   body=true;
  }
  return body;
 }
 [HideFromIl2Cpp] static void SampleMotion(RoomMotion m,LocalRoom.Pose pose,Vector3 p,Quaternion r,bool parked){
  m.Sample(pose.Ms*.001,new V(p.x,p.y,p.z),new V(pose.Vx,pose.Vy,pose.Vz),new Q(r.x,r.y,r.z,r.w),Time.realtimeSinceStartup,parked);
  m.Render(Time.unscaledDeltaTime);
 }
 [HideFromIl2Cpp] static Vector3 ToPosition(RoomMotion m)=>new Vector3(m.Position.X,m.Position.Y,m.Position.Z);
 [HideFromIl2Cpp] static Quaternion ToRotation(RoomMotion m)=>new Quaternion(m.Rotation.X,m.Rotation.Y,m.Rotation.Z,m.Rotation.W);
 bool wheelFailed,wheelLogged;
 [HideFromIl2Cpp] LocalRoom.Drive WheelState(RCC_CarControllerV3 car,LocalRoom.Drive d){
  if(wheelFailed)return d;
  try{
   var a=car.FrontLeftWheelCollider;var b=car.FrontRightWheelCollider;var c=car.RearLeftWheelCollider;var f=car.RearRightWheelCollider;
   if(!a||!b||!c||!f||!a.wheelCollider||!b.wheelCollider)return d;
   static ulong Pack(float x)=>unchecked((ushort)(short)Mathf.RoundToInt(Mathf.Clamp(x,-16000,16000)));
   var rpm=Pack(a.WC_RPM)|(Pack(b.WC_RPM)<<16)|(Pack(c.WC_RPM)<<32)|(Pack(f.WC_RPM)<<48);
   static short Angle(float x)=>(short)Mathf.RoundToInt(Mathf.Clamp(x*10,-850,850));
   if(!wheelLogged&&rpm!=0){wheelLogged=true;Debug.Log("PrivateRoom live wheel telemetry "+rpm);}
   return d with {Measured=true,Wheels=rpm,Left=Angle(a.wheelCollider.steerAngle),Right=Angle(b.wheelCollider.steerAngle)};
  }catch(Exception ex){wheelFailed=true;Debug.LogWarning("Wheel telemetry unavailable "+ex.Message);return d;}
 }
 [HideFromIl2Cpp] void AnimateWheels(Ghost g,LocalRoom.Pose pose,LocalRoom.Drive d){
  if(!g.built||(g.pos-offset-source.position).sqrMagnitude>14400)return;
  try{
   if(g.wheels==null){
    var v=g.built;
    var list=new[]{v.FrontLeftWheelCollider,v.FrontRightWheelCollider,v.RearLeftWheelCollider,v.RearRightWheelCollider};
    g.wheels=new Transform[4];g.rest=new Quaternion[4];
    for(int i=0;i<4;i++){
     var w=list[i]?list[i].wheelModel:null;
     if(!w||w==v.transform||!w.IsChildOf(v.transform))continue;
     g.wheels[i]=w;g.rest[i]=w.localRotation;
    }
   }
   float dt=Time.unscaledDeltaTime;
   float longitudinal=Vector3.Dot(new Vector3(pose.Vx,pose.Vy,pose.Vz),g.rot*Vector3.forward);
   float k=1-Mathf.Exp(-23*dt);
   g.steer=Mathf.Lerp(g.steer,d.Measured?d.Left*.1f:pose.Steer*32,k);
   g.otherSteer=Mathf.Lerp(g.otherSteer,d.Measured?d.Right*.1f:pose.Steer*32,k);
   for(int i=0;i<g.wheels.Length;i++)if(g.wheels[i]){
    if(g.centers!=null){
     var hub=g.wheels[i];var target=g.built.transform.TransformPoint(g.centers[i]);
     if((hub.position-target).sqrMagnitude<.16f)hub.position=target;
    }
    float rate=d.Measured?unchecked((short)(d.Wheels>>(16*i)))*6f:longitudinal*57.29578f/.32f;
    g.spin[i]=(g.spin[i]+rate*dt)%360;
    float tilt=link.Race?.Contact==true?g.wear.Camber(i):0;g.wheels[i].localRotation=Quaternion.Euler(0,i==0?g.steer:i==1?g.otherSteer:0,tilt)*Quaternion.Euler(g.spin[i],0,0)*g.rest[i];
   }
  }catch(Exception e){g.wheels=Array.Empty<Transform>();Debug.LogWarning("PrivateRoom wheels "+e.Message);}
 }
}
