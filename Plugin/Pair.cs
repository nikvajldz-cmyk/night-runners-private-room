extern alias il;using UnityEngine;
using System;
using LocalRoom;
using PlanetJem.Phone;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 PairAction pairState;
 string pairId="",discarded="",raceKey="";
 float nextPair,hitAfter;
 int cashStart,previousWins;
 IntPtr promptHandle;
 bool proposing;
 float submittedUntil;
 static string PromptId(string text){
  if(string.IsNullOrWhiteSpace(text)||text.Length>4096)return "";
  return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));
 }
 bool CopyReady(){
  var p=pairState;
  if(p?.Kind!=1||!p.Reply||!captions||p.Prompt=="")return false;
  var ph=PhoneController.Current;var call=ph?.currentCall_;
  return call!=null&&call.Connected&&!call.TornDown&&(int)call.Type==p.Item&&ph.IsCallPromptOpen&&ph.callPrompt_!=null&&!ph.callPrompt_.Exited&&p.CanConfirmCopy(link.World?.Book?.Peer?.Pair,PromptId(call.LastLineText));
 }
 [HideFromIl2Cpp] void PairTick(GodConstant g,float now){
  var book=link.World?.Book;
  if(book?.Joint==null||link.Silence>1200){pairState=null;promptHandle=IntPtr.Zero;raceKey="";proposing=false;return;}
  if(pairId!=book.Campaign){pairId=book.Campaign;previousWins=book.JointWins;raceKey=discarded="";pairState=null;proposing=false;promptHandle=IntPtr.Zero;}
  if(stageHost!=0&&stage?.Phase==4&&link.Race?.Contact==true&&book.Driver==link.Id&&nativeCar&&nativeCar.rigid&&!nativeCar.rigid.isKinematic&&book.Peer?.SeenRival==nativeId&&book.Peer?.Run?.Key==stage.Key&&now>=hitAfter&&link.Silence<300){
   var peer=Array.Find(link.Players,[Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] (LocalRoom.Member x)=>x.Id!=link.Id&&x.State.Zone==0);
   if(peer!=null){
    var delta=Point(peer.Car)-offset-nativeCar.transform.position;
    var velocity=new Vector3(peer.Car.Vx,peer.Car.Vy,peer.Car.Vz);
    ApplyBossImpact(nativeCar.rigid,delta,nativeCar.transform.rotation,nativeCar.rigid.linearVelocity-velocity,-1);
   }
  }
  if(now<nextPair&&previousWins==book.JointWins)return;nextPair=now+.1f;
  var other=book.Peer?.Pair;
  if(!proposing&&pairState?.Kind==1&&!captions)pairState=null;
  if(proposing&&other!=null&&!other.Reply&&pairState!=null&&String.CompareOrdinal(other.Key,pairState.Key)<0){pairState=null;proposing=false;}
  if(!proposing&&!Equals(other?.Key,pairState?.Key))pairState=null;
  if(stageHost!=0&&stage!=null&&stage.Key!=raceKey&&stage.Phase<=4){raceKey=stage.Key;cashStart=g.player_Money;}
  int newWin=book.JointWins&~previousWins;previousWins=book.JointWins;
  try{Prizes(book,newWin,now);}catch(Exception ex){Debug.LogWarning("Room prize "+ex.GetType().Name);}
  if(newWin!=0&&raceKey!=""&&stage?.Key==raceKey){
   long change=(long)g.player_Money-cashStart;
   if(change>1&&change<=199999998){pairState=new PairAction(raceKey,3,System.Numerics.BitOperations.TrailingZeroCount((uint)newWin)+1,(int)change);proposing=true;Toast("F4 • Вдвоём • Можно разделить прирост баланса");}
   raceKey="";
  }
  if(pairState?.Submitted==true){
   if(now<submittedUntil&&captions&&book.Peer?.Captions==true&&other!=null&&pairState.Agreed(other))return;
   pairState=null;proposing=false;promptHandle=IntPtr.Zero;
  }
  try{
   var phone=PhoneController.Current;
   var prompt=phone!=null&&phone.IsCallPromptOpen?phone.callPrompt_:null;
   if(prompt==null||!captions||book.Peer?.Captions!=true){
    if(proposing&&pairState?.Kind==1){pairState=null;proposing=false;}
    promptHandle=IntPtr.Zero;
   }else if(promptHandle!=prompt.Pointer&&phone.currentCall_!=null&&pairState==null){
    var labels="";
    if((int)prompt.Kind==PhoneController.CallPromptKind.YesNo)labels="Да|Нет";
    if((int)prompt.Kind==PhoneController.CallPromptKind.Pick&&prompt.Pick!=null){
     var opts=prompt.Pick.Options;
     int size=opts==null?0:opts.Cast<il::Il2CppSystem.Collections.Generic.IReadOnlyCollection<string>>().Count;if(size>=2&&size<=6){
      for(int i=0;i<size;i++){
       string label=OptionText(opts[i]);
       labels+=(i==0?"":"|")+label;
      }
     }
    }
    if(labels!=""){
     var offer=new PairAction(Guid.NewGuid().ToString("N"),1,(int)phone.currentCall_.Type,labels.Split('|').Length,0,labels,Prompt:PromptId(phone.currentCall_.LastLineText));
     if(offer.Valid()){promptHandle=prompt.Pointer;pairState=offer;proposing=true;Toast("Выберите ответ в F4 • Сюжет • Вдвоём");}
    }
   }
   if(pairState==null&&other==null&&phone!=null&&PhoneController.IsViewingHouse&&phone.viewedHouseInfo_!=null){
    var offer=new PairAction(Guid.NewGuid().ToString("N"),2,(int)phone.viewedHouseId_,phone.viewedHouseInfo_.buyHouse_cost);
    if(offer.Valid()&&(book.Mine.Houses&(1<<offer.Item))==0&&discarded!="home"+offer.Item){pairState=offer;proposing=true;}
   }
   if(phone!=null&&!PhoneController.IsViewingHouse&&discarded.StartsWith("home"))discarded="";
  }catch(Exception e){nextPair=now+2;Debug.LogWarning("Room choice "+e.GetType().Name);}
  if(pairState==null&&other!=null&&!other.Reply&&other.Valid()&&other.Key!=discarded&&(other.Kind!=1||captions&&book.Peer.Captions)){
   if(other.Submitted)return;pairState=other with{Choice=0,Reply=true};proposing=false;Toast("Предложение напарника • F4 → Сюжет → Вдвоём");
  }
 }
 [HideFromIl2Cpp] void SubmitChoice(PairAction local){
  var peer=link?.World?.Book?.Peer;
  if(local.Submitted||!InCampaign||!captions||peer?.Captions!=true||!local.Agreed(peer.Pair)||(local.Reply?!CopyReady():!proposing)||link.Silence>500||!net||net.IsOnline||PlanetJem.Multiplayer.NetSystem.InSession)return;
  try{
   var ph=PhoneController.Current;var current=ph?.currentCall_;var prompt=ph?.callPrompt_;
   if(current==null||!current.Connected||current.TornDown||(int)current.Type!=local.Item||prompt==null||(!local.Reply&&prompt.Pointer!=promptHandle)||!ph.IsCallPromptOpen||prompt.Exited)return;
   int answer=local.Choice-1;
   if((int)prompt.Kind==PhoneController.CallPromptKind.YesNo&&local.Options=="Да|Нет"){
    if(answer==0&&!prompt.Question.YesEnabled){Toast("Игра не разрешает ответ «Да»");return;}
    answer=answer==0?PhoneAnswer.Yes:PhoneAnswer.No;
   }else if((int)prompt.Kind==PhoneController.CallPromptKind.Pick&&prompt.Pick!=null){
    var opts=prompt.Pick.Options;
    if(opts==null||opts.Cast<il::Il2CppSystem.Collections.Generic.IReadOnlyCollection<string>>().Count!=local.Value)return;
    for(int i=0;i<local.Value;i++)if(OptionText(opts[i])!=local.Options.Split('|')[i])return;
   }else return;
   if(local.Prompt!=""&&PromptId(current.LastLineText)!=local.Prompt){Toast("Вопрос уже изменился");return;}
   ph.ResolveCallPrompt(prompt,answer);
   if(!local.Reply&&local.Prompt!=""){pairState=local with{Submitted=true};submittedUntil=Time.realtimeSinceStartup+12;}
   else{discarded=local.Key;pairState=null;proposing=false;}
   Toast("Ответ отправлен в игру");
  }catch(Exception e){Debug.LogWarning("Room reply "+e.GetType().Name);Toast("Проверьте состояние звонка в телефоне");}
 }
 static string OptionText(string raw){
  string label=System.Text.RegularExpressions.Regex.Replace(raw??"",@"<[^>]*>|[<>\p{Cc}|]"," ");
  return label.Length>38?label.Substring(0,37)+"…":label;
 }
 void PairPanel(){
  if(CrewPanel()||PrizeUi())return;
  var p=pairState;var other=link.World.Book.Peer?.Pair;
  void Label(int y,string t)=>GUI.Label(new Rect(18,y,670,28),t);
  if(p==null){Label(138,"Нет предложений. Откройте просмотр дома или разговор с выбором.");Label(174,"Для реплик оба включите передачу на вкладке «Звонки».");return;}
  bool match=p.Same(other),agree=p.Agreed(other);
  Label(122,p.Kind==1?"Выбор ответа   •   "+scenes[p.Item]:p.Kind==2?"Гараж   •   "+houses[p.Item]+"    ¥ "+p.Value.ToString("N0"):"После победы   •   прирост баланса ¥ "+p.Value.ToString("N0"));
  if(p.Kind==1){
   if(p.Submitted){Label(175,"Ответ принят. Ожидаем подтверждения на втором телефоне.");return;}
   if(agree&&p.Reply&&other.Submitted){
    if(CopyReady()){
     Label(174,"Совпадает вопрос на вашем телефоне. Напарник уже ответил.");
     if(GUI.Button(new Rect(18,223,665,40),"Подтвердить у себя   •   "+p.Options.Split('|')[p.Choice-1]))SubmitChoice(p);
    }else Label(176,"Напарник ответил. Совпадающего вопроса на вашем телефоне нет.");
    return;
   }
   var labels=p.Options.Split('|');
   for(int i=0;i<labels.Length;i++)if(GUI.Button(new Rect(18,154+i*36,668,33),(p.Choice==i+1?"✓  ":"")+(match&&other.Choice==i+1?"[напарник] ":"")+labels[i]))pairState=p with{Choice=i+1};
   if(agree&&proposing){
    if(GUI.Button(new Rect(18,374,665,38),"Отправить согласованный ответ в игру   •   "+p.Choice))SubmitChoice(p);
   }else Label(378,agree?"Согласовано. Ожидаем подтверждение инициатора.":"Выберите одинаковый ответ до завершения звонка.");
  }else{
   int amount=p.Value/2;bool sender=p.Kind==2?!proposing:proposing;
   Label(158,(sender?"Ваш взнос":"Взнос напарника")+"   ¥ "+amount.ToString("N0"));
   Label(195,p.Kind==2?"Инициатор покупает дом. Вкладчик оформляет долю в «Гаражи».":"Учитывается изменение баланса за заезд, включая другие поступления.");
   if(GUI.Button(new Rect(18,245,665,34),p.Choice==1?"Согласие отправлено":"Согласиться"))pairState=p with{Choice=1};
   if(agree&&sender&&GUI.Button(new Rect(18,291,665,34),"Предложить перевод в ¥")){
    var peer=Array.Find(link.Players,[Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] (LocalRoom.Member m)=>m.Id!=link.Id);
    if(peer!=null){try{RegisterContribution(p,peer.Nick,amount);}catch(Exception){Toast("Ошибка сохранения квитанции");return;}SendMoney(23,p.Key,peer.Id,amount);tab=7;selected=peer.Id;yenText="";}
   }
   Label(350,agree?"Согласовано. Подтвердите перевод отдельно.":"Ожидается согласие обоих.");
  }
  if(GUI.Button(new Rect(18,426,665,32),"Закрыть предложение")){discarded=proposing&&p.Kind==2?"home"+p.Item:p.Key;pairState=null;proposing=false;}
 }
 [HideFromIl2Cpp] void BossContact(Ghost ghost,Actor a){
  if(!InCampaign||link.World?.Book?.Peer?.Run?.Key!=stage?.Key||link.Race?.Contact!=true||stage?.Phase!=4||link.Silence>300||Time.realtimeSinceStartup<hitAfter||SeenBoss()!=a.Id||!ghost.built||!ghost.root.activeInHierarchy)return;
  var car=GodConstant.Instance.playerCar;if(!car||!car.rigid||car.rigid.isKinematic)return;
  var diff=car.transform.position-ghost.root.transform.position;
  ApplyBossImpact(car.rigid,diff,ghost.root.transform.rotation,new Vector3(a.P.Vx,a.P.Vy,a.P.Vz)-car.rigid.linearVelocity,1);
 }
 [HideFromIl2Cpp] void ApplyBossImpact(Rigidbody target,Vector3 diff,Quaternion rot,Vector3 relative,float sign){
  var local=Quaternion.Inverse(rot)*diff;
  if(Math.Abs(local.y)>1.1f||Math.Abs(local.x)>1.8f||Math.Abs(local.z)>4.15f||diff.sqrMagnitude<.25f)return;
  var normal=rot*(Math.Abs(local.x)/1.8f>Math.Abs(local.z)/4.15f?Vector3.right*Mathf.Sign(local.x):Vector3.forward*Mathf.Sign(local.z));

  float closing=Vector3.Dot(relative,normal);if(!float.IsFinite(closing)||closing<.5f)return;
  hitAfter=Time.realtimeSinceStartup+.26f;
  target.AddForceAtPosition(normal*(sign*Math.Min(5,closing*.55f)),target.worldCenterOfMass-Vector3.ClampMagnitude(diff*.5f,1.6f)*sign,(ForceMode)ForceMode.VelocityChange);
 }
}





