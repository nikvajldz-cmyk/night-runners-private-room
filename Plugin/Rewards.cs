using System;
using System.IO;
using UnityEngine;
using PlanetJem.Multiplayer;
using LocalRoom;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 string prizeRun="",lastGuestFinish="",prizeCampaign="",acceptedRace="";
 int prizeBase=-1,grantTeam,grantMask,guestTeam;
 float reportUntil,sendUntil,guestUntil,checkPrize;
 float scanClaims;
 readonly System.Collections.Generic.HashSet<int> postponed=new();
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] void RecoverPrize(StoryBook book,float now){
  if(grantMask!=0||now<scanClaims||book.FinishKeys?.Length!=13||book.PrizeBits?.Length!=13||book.JointWins==0||link.State.Zone!=1023)return;
  scanClaims=now+3;
  for(int n=0;n<13;n++){
   int mask=book.PrizeBits[n];
   if(mask is <1 or >7||(book.JointWins&(1<<n))==0||!Guid.TryParseExact(book.FinishKeys[n],"N",out _))continue;
   int team=n+1;
   var file=DuoFinish.ProofPath(DuoFolder,book.Campaign,team);
   if(!File.Exists(file))continue;
   var proof=System.Text.Json.JsonSerializer.Deserialize<DuoFinish>(File.ReadAllBytes(file));
   if(proof?.Campaign!=book.Campaign||proof.Team!=team||proof.Key!=book.FinishKeys[n])continue;
   var dir=Path.Combine(BepInEx.Paths.ConfigPath,"PrivateRoomPrizes");
   for(int bit=1;bit<=4;bit*=2)if(postponed.Contains(team*8+bit)||File.Exists(Path.Combine(dir,book.Campaign+"-"+team+"-"+bit+".receipt")))mask&=~bit;
   if(mask==0)continue;
   grantTeam=team;grantMask=mask;acceptedRace=proof.Key;
   Toast("Сохранённая награда • Сюжет → Вдвоём");return;
  }
 }
 int ReadPrizes(){
  var g=GodConstant.Instance;
  return (g.HasFreeCustomizationReward()?1:0)|(g.HasFreeEngineSwapReward()?2:0)|(g.HasFreeRaceRestartReward()?4:0);
 }
 void GivePrize(int bit){
  var g=GodConstant.Instance;
  if(bit==1)g.GrantFreeCustomizationReward();else if(bit==2)g.GrantFreeEngineSwapReward();else if(bit==4)g.GrantFreeRaceRestartReward();
  if((ReadPrizes()&bit)!=0)g.saveGame();
 }
 [HideFromIl2Cpp] void Prizes(StoryBook book,int wins,float now){
  if(prizeCampaign!=book.Campaign){
   postponed.Clear();scanClaims=0;prizeCampaign=book.Campaign;prizeRun=lastGuestFinish=acceptedRace="";grantMask=grantTeam=guestTeam=0;roomPrize=null;sendUntil=guestUntil=reportUntil=0;prizeBase=-1;
  }
  if(stage!=null&&stageHost!=0&&stage.Phase<=4&&prizeRun!=stage.Key){
   roomPrize=null;prizeRun=stage.Key;prizeBase=-1;reportUntil=0;prizeBase=ReadPrizes();
  }
  if(stage!=null&&stageHost==0&&stage.Finished&&book.Driver!=link.Id&&book.Peer?.Run?.Key==stage.Key&&(book.Active>0||wins!=0)){
   lastGuestFinish=stage.Key;guestUntil=now+40;guestTeam=book.Active>0?book.Active:System.Numerics.BitOperations.TrailingZeroCount((uint)wins)+1;
  }
  if(wins!=0&&stageHost!=0&&stage?.Finished==true&&stage.Key==prizeRun&&prizeBase>=0)reportUntil=now+30;
  if(now<reportUntil&&now>=checkPrize){
   checkPrize=now+.5f;
   int earned=DuoPrize.New(prizeBase,ReadPrizes(),true,true);
   if(earned!=0){roomPrize=new Earned(prizeRun,earned);sendUntil=now+10;reportUntil=0;}
  }
  if(now>=sendUntil)roomPrize=null;
  RecoverPrize(book,now);
  var item=book.Peer?.Prize;
  if(item!=null&&item.Key==lastGuestFinish&&guestTeam>0&&now<guestUntil&&(book.JointWins&(1<<(guestTeam-1)))!=0&&acceptedRace!=item.Key){
   acceptedRace=item.Key;grantMask=item.Mask;grantTeam=guestTeam;
   Toast("Награда дуэта • F4 → Сюжет → Вдвоём");
  }
 }
 Earned roomPrize;
 bool PrizeUi(){
  if(grantMask==0||link.World?.Book?.Campaign!=prizeCampaign||!InCampaign)return false;
  int bit=grantMask&-grantMask;
  string name=bit==1?"Кастомизация":bit==2?"Замена двигателя":"Рестарт гонки";
  GUI.Label(new Rect(18,128,670,40),"Награда дуэта   •   "+teams[grantTeam]+"   •   "+name);
  GUI.Label(new Rect(18,175,670,50),"В гараже можно принять награду в личную карьеру. Действие меняет сейв.");
  if(GUI.Button(new Rect(18,250,660,37),armedYen=="reward"+bit?"Подтвердить получение":"Получить в гараже")&&ConfirmMoney("reward"+bit)){
   var g=GodConstant.Instance;
   if(!g||!net||net.IsOnline||NetSystem.InSession||!confirmed||!CoopGarage(g)||g.quittingGame||link.Silence>850){Toast("Нужен гараж в приватной карьере");return true;}
   try{
    var dir=Path.Combine(BepInEx.Paths.ConfigPath,"PrivateRoomPrizes");
    if(DuoPrize.Issue(dir,prizeCampaign,grantTeam,bit,ReadPrizes,GivePrize)){grantMask&=~bit;Toast("Получено • "+name);}
    else Toast("Награда уже есть или операция не подтверждена");
   }catch(Exception e){Debug.LogWarning("Duo reward "+e.GetType().Name);Toast("Проверьте выдачу в игре");}
  }
  if(GUI.Button(new Rect(18,310,660,34),"Отложить до следующего входа")){postponed.Add(grantTeam*8+bit);grantMask&=~bit;}
  return true;
 }
}

