using System;
using UnityEngine;
using PlanetJem.Replay;
using LocalRoom;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 [HideFromIl2Cpp] static byte[] CaptureCenters(RCC_CarControllerV3 c){
  try{
   var wheels=new[]{c.FrontLeftWheelCollider,c.FrontRightWheelCollider,c.RearLeftWheelCollider,c.RearRightWheelCollider};
   var bytes=new byte[24];
   for(int i=0;i<4;i++){
    if(!wheels[i]||!wheels[i].wheelModel)return Array.Empty<byte>();
    var p=c.transform.InverseTransformPoint(wheels[i].wheelModel.position);
    if(!(p.sqrMagnitude<36))return Array.Empty<byte>();
    for(int j=0;j<3;j++)BitConverter.TryWriteBytes(bytes.AsSpan(i*6+j*2,2),(short)Mathf.RoundToInt((j==0?p.x:j==1?p.y:p.z)*1000));
   }
   return bytes;
  }catch{return Array.Empty<byte>();}
 }
 [HideFromIl2Cpp] static Vector3[] ReadCenters(byte[] d){
  if(d[7]!=2)return null;int at=8+d[0]+256*d[1];
  if(at+56>d.Length)return null;
  var a=new Vector3[4];for(int i=0;i<4;i++,at+=6)a[i]=new Vector3(BitConverter.ToInt16(d,at),BitConverter.ToInt16(d,at+2),BitConverter.ToInt16(d,at+4))*.001f;
  return a;
 }
 ReplayController replayView;float scanReplay;
 bool InPicture(float now){
  if(!replayView&&now>=scanReplay){scanReplay=now+.5f;replayView=UnityEngine.Object.FindObjectOfType<ReplayController>();}
  return replayView&&replayView.photomodeSession_!=null&&replayView.photomodeSession_.IsActive;
 }
 void HoldPicture(float now){
  transitionUntil=now+30;
  if(now<next)return;
  next=now+.05f;
  link.Tick(lastPose with {Ms=Environment.TickCount64,Vx=0,Vy=0,Vz=0});
  LoginFrame(now);
  foreach(var entry in ghosts){
   var g=entry.Value;
   if(!g.root||!g.built)continue;
   bool inFrame=Array.Exists(link.Players,m=>m.Id==entry.Key&&m.State.Zone==link.State.Zone&&m.State.Zone!=1024&&(m.State.Zone==0||bays.ContainsKey(entry.Key)));
   if(g.root.activeSelf!=inFrame)g.root.SetActive(inFrame);
   if(!inFrame)continue;
   if(!g.built.gameObject.activeSelf)g.built.gameObject.SetActive(true);
  }
 }
}
