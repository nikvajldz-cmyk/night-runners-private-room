using UnityEngine;
using LocalRoom;
using System;
using System.IO;
using PlanetJem.Multiplayer;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 DuoFinish proof,pendingCrew;
 string witnessedKey="";
 float nextProof;
 static string DuoFolder=>Path.Combine(BepInEx.Paths.ConfigPath,"PrivateRoomCampaign");
 [HideFromIl2Cpp] void CaptureDuo(StoryBook book){
  if(book?.Joint==null||link.Silence>1200)return;
  if(stageHost==0&&stage!=null&&book.Driver!=link.Id&&book.Driver!=""){
   if(proof?.Key!=stage.Key)proof=DuoFinish.Start(book,stage);
  }
  RecordGuestFinish();
  if(proof!=null&&proof.Completed(book,stage)){
   proof.Save(DuoFolder);proof=null;nextProof=0;Toast("Дуэт • подтвердите победу в гараже через Сюжет → Вдвоём");
  }
 }
 void RecordGuestFinish(){
  if(stageHost!=0||stage?.Finished!=true||proof==null||witnessedKey==stage.Key)return;
  if(proof.Witness(DuoFolder,stage))witnessedKey=stage.Key;
 }
 bool CrewPanel(){
  var b=link.World?.Book;
  if(b?.Joint==null||!InCampaign)return false;
  if(Time.realtimeSinceStartup>=nextProof||pendingCrew?.Campaign!=null&&pendingCrew.Campaign!=b.Campaign){
   nextProof=Time.realtimeSinceStartup+1;
   try{pendingCrew=DuoFinish.Pending(DuoFolder,b);}catch(Exception){pendingCrew=null;}
  }
  var v=pendingCrew;if(v==null)return false;
  GUI.Label(new Rect(18,134,668,34),"Общая победа   •   "+teams[v.Team]);
  GUI.Label(new Rect(18,179,668,44),"Счётчик свержений увеличится на один. Игра сохранит личный прогресс.");
  string check="duo"+v.Key;
  if(GUI.Button(new Rect(18,250,662,38),armedYen==check?"Подтвердить запись в карьеру":"Засчитать победу в гараже")&&ConfirmMoney(check)){
   var g=GodConstant.Instance;
   if(!g||!source||!net||net.IsOnline||NetSystem.InSession||!CoopGarage(g)||g.quittingGame||link.Silence>850||link.State.Zone!=1023){Toast("Войдите в гараж в приватной кампании");return true;}
   try{
    var crew=(GodConstant.Race_Crews)v.Team;
    bool granted=v.Apply(DuoFolder,b,()=>g.GetCrewOverthrowCount(crew),()=>{g.AddCrewOverthrow(crew);g.saveGame();});
    Toast(granted?"Победа записана":"Счётчик изменился. Повтор заблокирован");
   }catch(Exception e){Debug.LogWarning("Duo progress "+e.GetType().Name);Toast("Проверьте счётчик побед в игре");}
   pendingCrew=null;
  }
  if(GUI.Button(new Rect(18,305,662,33),"Отложить на минуту")){pendingCrew=null;nextProof=Time.realtimeSinceStartup+60;}
  return true;
 }
}
