using System;
using System.IO;
using UnityEngine;
using LocalRoom;
using PlanetJem.Multiplayer;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 string yenText="",yenStatus="",armedYen="";
 float yenUntil;string waitingToken;
 bool ConfirmMoney(string key){
  float now=Time.realtimeSinceStartup;
  if(armedYen==key&&now<yenUntil){armedYen="";return true;}
  armedYen=key;yenUntil=now+6;return false;
 }
 static string ReceiptDir=>Path.Combine(BepInEx.Paths.ConfigPath,"PrivateRoomYen");
 [HideFromIl2Cpp] void SendMoney(int action,string token,string dest="",int yen=0){
  if(!InCampaign)return;var prev=link.Ctl;link.Ctl=new LocalRoom.Control(Target:dest,Ticket:token,Yen:yen);
  link.Command(action);link.Ctl=prev;armedYen="";
 }
 [HideFromIl2Cpp] bool ApplyYen(YenSlip slip){
  var g=GodConstant.Instance;
  if(!InCampaign||!g||!net||net.IsOnline||NetSystem.InSession||g.gameIsPaused||g.quittingGame||!source||!confirmed||link?.Race==null||link.Silence>1000||link.State.Zone==1024||link.State.Speed!=0||Array.Exists(link.Race.Results,r=>r.Ms==-2)||!g.playerCar||g.playerCar.rigid&&g.playerCar.rigid.linearVelocity.magnitude>.3f){
   yenStatus="Остановитесь вне гонки и проверьте связь";return false;
  }
  try{
   bool applied=YenReceipt.Apply(ReceiptDir,slip,()=>g.player_Money,delta=>g.changeMoneyRep(delta,0f,default,0f,0,0));
   if(!applied){yenStatus=YenReceipt.Started(ReceiptDir,slip)?"Сумма не подтверждена. Повторная операция заблокирована":"Проверьте баланс";return false;}
   waitingToken=slip.Token;yenStatus="Баланс изменён. Ждём подтверждение сервера";return true;
  }catch(Exception e){yenStatus="Ошибка операции. Проверьте журнал";Debug.LogWarning("Yen "+e.GetType().Name);return false;}
 }
 void MoneyPanel(){
  bool Btn(int x,int y,int w,string t)=>GUI.Button(new Rect(x,y,w,33),t);
  void Row(int y,string t)=>GUI.Label(new Rect(22,y,665,29),t);
  var game=GodConstant.Instance;var w=link.World;var slip=w.Payment;
  if(waitingToken!=null&&slip==null&&link.Silence<1000){yenStatus="Перевод закрыт сервером. Проверьте баланс.";waitingToken=null;}
  if(Time.realtimeSinceStartup>=yenUntil)armedYen="";
  Row(80,"Иены карьеры     •     Ваш баланс  ¥ "+(game?game.player_Money.ToString("N0"):"—"));
  if(slip==null){
   var who=Array.Find(link.Players,[Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] (LocalRoom.Member x)=>x.Id==selected&&x.Id!=link.Id);
   if(who==null){Row(352,w.PayError??yenStatus);Row(137,"Откройте Drivers и нажмите ¥ рядом с игроком");if(Btn(22,194,320,"Выбрать игрока"))tab=0;return;}
   Row(119,"Кому     "+who.Nick+"           Сумма     ¥ "+(yenText==""?"0":yenText));
   for(int i=0;i<10;i++)if(Btn(22+i%5*131,164+i/5*41,124,i.ToString())&&yenText.Length<8&&(i!=0||yenText!="")){yenText+=i;armedYen="";}
   if(Btn(22,250,318,"Стереть цифру")&&yenText!="")yenText=yenText.Substring(0,yenText.Length-1);
   if(Btn(351,250,318,"Очистить"))yenText="";
   if(Btn(22,302,647,"Предложить перевод")){
    if(!game||!int.TryParse(yenText,out int amount)||amount<1||amount>game.player_Money)yenStatus="Проверьте сумму";
    else{SendMoney(23,Guid.NewGuid().ToString("N"),who.Id,amount);yenText="";yenStatus="Предложение отправлено";}
   }
  }else{
   if(!Guid.TryParseExact(slip.Token,"N",out _)||slip.Amount is <1 or >99999999||!Member.Valid(slip.Other)){Row(150,"Ошибка данных перевода");return;}
   Row(124,(slip.Sender?"Кому    ":"От кого    ")+slip.Other+"      ¥ "+slip.Amount.ToString("N0")+(slip.Online?"":"     вне сети"));
   Row(166,"Номер    "+slip.Token.Substring(0,10));
   if(slip.Stage==1){
    if(slip.Sender)Row(220,"Ожидаем согласия получателя. Списания ещё нет.");
    else if(Btn(22,207,645,"Принять предложение"))SendMoney(24,slip.Token);
    if(Btn(22,262,645,"Отменить")){SendMoney(27,slip.Token);yenStatus="Отмена запрошена";}
   }else if(slip.Stage==2&&slip.Sender||slip.Stage==3&&!slip.Sender){
    bool started=YenReceipt.Started(ReceiptDir,slip);
    string key=slip.Token+slip.Amount+slip.Sender+slip.Other;
    string title=started?"Повторить подтверждение без изменения баланса":(armedYen==key?"Подтвердить  ":"")+(slip.Sender?"Списать  ":"Зачислить  ")+"¥ "+slip.Amount.ToString("N0");
    if(Btn(22,207,645,title)&&(started||ConfirmMoney(key))&&ApplyYen(slip))SendMoney(slip.Sender?25:26,slip.Token);
    if(!started&&slip.Sender&&Btn(22,262,645,"Отменить до списания"))SendMoney(27,slip.Token);
   }else Row(221,slip.Sender?"Иены списаны. Ждём получения.":"Ожидаем списания у отправителя");
  }
  Row(352,w.PayError??yenStatus);Row(386,"Для изменения баланса остановитесь вне гонки. Только доверенная комната.");
 }
}
