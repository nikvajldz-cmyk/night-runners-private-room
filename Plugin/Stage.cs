using System;
using System.IO;
using System.Linq;
using UnityEngine;
using LocalRoom;
using PlanetJem.Races;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 RaceCheckpointProgress teammateProgress;
 RunState stage; string stageHint="",savedCampaign="";int savedRev;
 float findStageAt,lastTick,retain,stageFault;
 int stageHost,roundIndex;
 void StopStage(){
  var old=teammateProgress;teammateProgress=null;
  stage=null;stageHost=0;stageHint="";findStageAt=lastTick=retain=0;
  try{old?.Stop();}catch(Exception){}
 }
 [HideFromIl2Cpp] void TickStage(GodConstant g,float now){
  var book=link.World?.Book;
  if(book?.Joint!=null&&now>=stageFault&&(book.Campaign!=savedCampaign||book.Revision!=savedRev)){
   try{
    var folder=Path.Combine(BepInEx.Paths.ConfigPath,"PrivateRoomCampaign");
    if(CampaignMirror.Save(folder,book)){savedCampaign=book.Campaign;savedRev=book.Revision;}
    else{stageFault=now+10;Toast("Версия кампании не совпала с локальным журналом");}
   }catch(Exception e){stageFault=now+10;Debug.LogWarning("Campaign save "+e.GetType().Name);Toast("Ошибка записи прогресса комнаты");}
  }
  if(book==null||book.Active==0||link.State.Zone!=0||link.Silence>1500){if(stage!=null||stageHint!="")StopStage();return;}
  try{
   var scene=g.floatingPoint_drivingScene;
   var h=scene?scene.race_activeRaceHost:null;
   if(h&&h.IsBossRace&&!g.race_isPvp){
    var track=h.Checkpoints;var prog=h.session_?.PlayerProgress;
    if(!track||prog==null||!Guid.TryParse(track.Id,out var tid)||prog.Total<=0){stageHint="Ожидание контрольных точек";return;}
    int phase=(int)h.Phase;
    if(phase<1||phase>7)return;
    int instance=h.GetInstanceID();
    if(stage==null||stageHost!=instance||roundIndex!=h.roundCurrent_||phase<=3&&stage.Phase>=4){
     StopStage();stageHost=instance;roundIndex=h.roundCurrent_;
     stage=new RunState(Guid.NewGuid().ToString("N"),tid.ToString("N"),phase,Math.Max(1,h.Laps),0,prog.Total,false,false);
    }
    bool won=phase>=4&&(prog.IsFinished||stage.Finished);
    stage=stage with {Phase=phase,Passed=won?prog.Total:prog.Crossed,Finished=won,Missed=!won&&prog.HasMissed};
    retain=now+15;return;
   }
   if(stageHost!=0){if(now>retain)StopStage();return;}
   var lead=book.Peer?.Run;
   if(book.Driver==""||book.Driver==link.Id||lead==null||!lead.Valid()){
    if(now>retain&&stage!=null)StopStage();return;
   }
   if(stage!=null&&stage.Key!=lead.Key)StopStage();
   if(teammateProgress==null){
    if(now<findStageAt)return;findStageAt=now+2;
    if(lead.Passed!=0||lead.Finished){stageHint="Пропущен старт. Дождитесь нового заезда";return;}
    var start=g.playerCar.transform.position;
    RaceCheckpoints track=null;float best=float.MaxValue;
    foreach(var candidate in Resources.FindObjectsOfTypeAll<RaceCheckpoints>()){
     if(!candidate||!Guid.TryParse(candidate.Id,out var tid)||tid.ToString("N")!=lead.Route||!candidate.Route||!candidate.Route.TryGetWorldPose(0,out var at,out _))continue;
     float dist=Vector3.Distance(start,at);if(dist<best){best=dist;track=candidate;}
    }
    if(!track){stageHint="Маршрут напарника пока не загружен";return;}
    if(best>150){stageHint="До старта "+Mathf.RoundToInt(best)+" м. Подъедьте ближе";return;}
    var progress=new RaceCheckpointProgress();
    if(!RouteRunner.Begin(progress,track,lead.Laps,start)||progress.Total!=lead.Total){progress.Stop();stageHint="Различаются контрольные точки";return;}
    teammateProgress=progress;stage=lead with {Passed=0,Finished=false,Missed=false};
    lastTick=now;stageHint="";
   }
   retain=now+6;
   if(!stage.Finished&&lead.Phase>=4){
    RouteRunner.Tick(teammateProgress,g.playerCar.transform.position,Mathf.Clamp(now-lastTick,.001f,.15f));
    bool done=teammateProgress.IsFinished;
    stage=stage with{Passed=done?lead.Total:teammateProgress.Crossed,Finished=done,Missed=!done&&teammateProgress.HasMissed,Phase=lead.Phase};
   }else stage=stage with{Phase=lead.Phase};
   RecordGuestFinish();
   lastTick=now;
  }catch(Exception ex){StopStage();findStageAt=now+5;stageHint="Ошибка маршрута";if(now>=stageFault){stageFault=now+5;Debug.LogWarning("Race progress "+ex);}}
 }
 void StageHud(){
  if(link.World?.Book?.Active is not >0)return;
  string Progress(RunState p)=>p==null?"…":p.Finished?"Финиш":p.Missed?"Пропуск":p.Passed+"/"+p.Total;
  var text=stage==null?stageHint:(stage.Phase<4?"На старт":"Босс")+"     Вы "+Progress(stage)+"    Напарник "+Progress(link.World.Book.Peer?.Run);
  if(text!="")GUI.Box(new Rect(Math.Max(0,Screen.width*.5f-180),8,360,31),text);
 }
}


