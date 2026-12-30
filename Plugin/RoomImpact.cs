using System;
using LocalRoom;
using UnityEngine;
using Il2CppInterop.Runtime.Attributes;
internal static class RoomImpact{
 public static float At=-30,Speed;public static int Hits;
}
public partial class Bridge{
 long lastHit;
 void ImpactTick(){
  var h=link.Hit;
  if(h==null||h.Id<=lastHit||link.Race?.Contact!=true||link.State.Zone!=0)return;
  lastHit=h.Id;
  float m=h.X*h.X+h.Z*h.Z;
  if(!float.IsFinite(m)||m>64.1f)return;
  var car=GodConstant.Instance.playerCar;
  if(!car.rigid||car.rigid.isKinematic)return;
  if(!float.IsFinite(h.ArmX)||!float.IsFinite(h.ArmZ))return;
  var lever=Vector3.ClampMagnitude(new Vector3(h.ArmX,0,h.ArmZ),1.65f);
  car.rigid.AddForceAtPosition(new Vector3(h.X,0,h.Z),car.rigid.worldCenterOfMass+lever,(ForceMode)ForceMode.VelocityChange);
  RoomImpact.At=Time.realtimeSinceStartup;RoomImpact.Hits++;RoomImpact.Speed=MathF.Sqrt(m)*3.6f;
 }
 [HideFromIl2Cpp] void Visuals(Ghost g,Member m){
  var v=g.built;if(!v||g.lastVisual>Time.realtimeSinceStartup)return;
  g.lastVisual=Time.realtimeSinceStartup+.048f;
  var s=m.State;v.engineHeatOil=s.Oil;v.engineHeatWater=s.Water;
  bool light=link.Race?.Contact!=true||Wear.From(m.Damage).Engine<3||(Time.unscaledTime%1.7f)>.12f;v.lowBeamHeadLightsOn=light&&(s.Lamps&1)!=0;v.highBeamHeadLightsOn=light&&(s.Lamps&2)!=0;
  v.indicatorsOn=(RCC_CarControllerV3.IndicatorsOn)s.Indicator;
  v.brakeInput=s.Brake*.01f;v.gasInput=s.Gas*.01f;v.aiRacer_soundThrottle=s.Gas>5;
  v.engineRPM=v.aiRacer_engineRPM=s.Rpm;v.currentGear=s.Gear;
  if(g.smoke!=s.Smoke){g.smoke=s.Smoke;v.PreviewSmokeParticle(s.Smoke);}
  if(v.carLocal){
   v.carLocal.ReplaySyncExhaustOperatingState(s.Rpm,s.Speed);
   var l=v.carLocal.lightParent;
   if(l){
    if(l.HasNeon&&g.neon!=s.Neon){g.neon=s.Neon;l.NeonEnabled=s.Neon>=0;if(s.Neon>=0)l.ApplyNeonIndices(s.Neon,v.carLocal.car_neonIntColorInt);}
    l.ApplyReplayIndicators(s.Indicator!=0&&Time.unscaledTime%1<.5f);
   }
  }
 }
}
