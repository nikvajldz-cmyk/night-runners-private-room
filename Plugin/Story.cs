using System;
using UnityEngine;
using LocalRoom;
using PlanetJem.Tutorials;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 static readonly string[] scenes={"—","Ставка на встрече","Кредитор","Всё или ничего","Вызов босса","После гонки с боссом","Договорная гонка","Итог договорной гонки","Вызов гонщика","Начало атаки","Атака на парковку","Поражение в защите","Победа в защите","Начало игры","Изъятие машины","Знакомство с кредитором","Предложение подарка","Покупка гаража","Награда команды","Уход из команды","Гонка игрока","Награда престижа"};
 bool captions;
 bool PeerLine(){
  var s=link.World?.Book?.Peer;
  if(!captions||link.Silence>850||s==null||!s.Captions||s.Phone<1||s.Phone>=scenes.Length||string.IsNullOrEmpty(s.Line)||!s.Valid())return false;
  float width=Math.Min(680,Screen.width*.82f);
  GUI.Box(new Rect((Screen.width-width)/2,Screen.height*.12f,width,76),scenes[s.Phone]+"   /   "+(s.Answer?"Напарник":"Собеседник"));
  GUI.Label(new Rect((Screen.width-width)/2+12,Screen.height*.12f+23,width-24,50),s.Line);return true;
 }
 Client phoneRoom;int seenScenes;
 int storyPage;float nextStory,fastAt;bool storyError;
 static readonly string[] teams={"—","South Ward Collective","G Company","Club Midnight","South Bay Collective","Endless Appeal","Distant Lights","Illegal Tender Tuning","The Connection","Human Traffik","Rival Dealers","Club Velvet","Shadow Profits Racing","High Factory Tuning"};
 static readonly string[] houses={"","South Kiba","Nanae Falls","","","Nagamine Double","Nagamine Quad","Nagamine Luxury","Takane Brutal","OI Round","OI Luxury","OI Parking"};
 static readonly string[] tasks={"Первая гонка","Третья гонка","Управляемость","Охлаждение","Гонка на дистанцию","Босс без миникарты","Повтор","Выезд из гаража","Передачи","Закись азота","Меню авто"};
 [HideFromIl2Cpp] void StoryTick(GodConstant g,float now){
  if(!coopMode||link.World?.Mission==null||!confirmed){link.Story=null;ClearNative();if(stage!=null||stageHint.Length>0)StopStage();return;}
  try{CaptureDuo(link.World.Book);}catch(Exception err){proof=null;Debug.LogWarning("Duo receipt "+err.GetType().Name);}
  PairTick(g,now);TickStage(g,now);
  if(now>=fastAt&&link.Story!=null){
   fastAt=now+.10f;
   try{
    var c=PlanetJem.Phone.PhoneController.Current?.currentCall_;
    int id=c!=null&&c.Connected&&!c.TornDown?(int)c.Type:0;
    if(id<1||id>21)id=0;
    if(id>0)seenScenes|=1<<(id-1);
    string msg="";
    if(id>0&&captions&&link.World?.Book?.Peer?.Captions==true){
     string raw=c.LastLineText??"";
     msg=System.Text.RegularExpressions.Regex.Replace(raw.Length>1024?raw.Substring(0,1024):raw,@"<[^>]*>|[<>\p{Cc}]"," ");
     if(msg.Length>160)msg=msg.Substring(0,159)+"…";
    }
    if(link.World?.Book?.Active>0)ReadNativeRace(g);
    link.Story=link.Story with{Line=msg,Phone=id,Answer=id>0&&c.LastLineByPlayer,Calls=seenScenes,Captions=captions,Battle=nativeTeam,RivalId=nativeId,SeenRival=SeenBoss(),Run=stage,Pair=pairState,Prize=roomPrize};
   }catch(Exception){link.Story=link.Story with{Phone=0,Line=""};}
  }
  if(now<nextStory){if(link.Story!=null&&link.Story.Run!=stage)link.Story=link.Story with{Run=stage};return;}nextStory=now+1;
  try{
   int t=0,h=0,q=0,full=0,sub=0;var counts=new int[13];
   var beaten=g.racers_wonAgainst;
   if(beaten!=null)for(int i=0;i<beaten.Count;i++){
    var r=beaten[i];if(!r)continue;int team=(int)r.characterCrew;if(team<1||team>13)continue;
    if((int)r.aiRacer_bossType==2)full|=1<<(team-1);
    if((int)r.aiRacer_bossType==1)sub|=1<<(team-1);
   }
   for(int i=1;i<=13;i++)if((counts[i-1]=g.GetCrewOverthrowCount((GodConstant.Race_Crews)i))>0)t|=1<<(i-1);
   var list=g.owned_homeGarages;if(list==null){link.Story=null;return;}
   for(int i=0;i<list.Count;i++){int n=(int)list[i];if(n is 1 or 2 or >=5 and <=11)h|=1<<n;}
   var data=TutorialSystem.service_?.progress_;
   if(data==null){link.Story=null;return;}
   var ids=new[]{TutorialIds.FIRST_RACE_REMINDER,TutorialIds.THIRD_RACE_REMINDER,TutorialIds.HANDLING_BEFORE_POWER,TutorialIds.COOLDOWN_BEFORE_RACE,TutorialIds.DISTANCE_BATTLE,TutorialIds.BOSS_RACE_NO_MINIMAP,TutorialIds.REPLAY_CONTROLS,TutorialIds.GARAGE_EXIT_THROTTLE_HINT,TutorialIds.GEAR_SHIFTING,TutorialIds.NITROUS,TutorialIds.CAR_MENU};
   for(int i=0;i<ids.Length;i++)if(TutorialSystem.IsCompleted(ids[i]))q|=1<<i;
   int f=(g.player_hasCompletedIntro?1:0)|(g.player_hasRepayedTheirDebt?2:0)|(g.unlockProgressCompleted?4:0)|(data.OnboardingCompleted?8:0)|(data.StarterMoneyFound?16:0)|(data.LoanSharkIntroductionCompleted?32:0);
   if(phoneRoom!=link){phoneRoom=link;seenScenes=0;}
   var call=PlanetJem.Phone.PhoneController.Current?.currentCall_;
   int phone=call!=null&&call.Connected&&!call.TornDown?(int)call.Type:0;
   if(phone is >0 and <=21)seenScenes|=1<<(phone-1);else phone=0;
   ReadNativeRace(g);
   int home=CoopGarage(g)&&g.currenthomegarage?(int)g.currenthomegarage.houseSaveID:0;
   string line="";
   if(captions&&phone>0&&link.World?.Book?.Peer?.Captions==true){
    var raw=call.LastLineText??"";
    line=System.Text.RegularExpressions.Regex.Replace(raw.Length>1024?raw.Substring(0,1024):raw,"<[^>]*>|[<>\\p{Cc}]"," ");
    if(line.Length>160)line=line.Substring(0,159)+"…";
   }
   link.Story=new Chapter(t,h,q,f,g.player_raceRecordWins,g.player_gameRep,(int)g.player_raceCrew,Math.Max(0,g.player_RepCrewHighestMilestoneReached),g.targetBoss?(int)g.targetBoss.characterCrew:0,g.unlocks_all?.Count??0,g.allOwnedCars?.Count??0,counts,full,sub,seenScenes,phone,nativeTeam,nativeId,nativeWins,nativeLosses,SeenBoss(),home,captions,line,phone>0&&call.LastLineByPlayer,stage,pairState,roomPrize);
   if(!link.Story.Valid())link.Story=null;
  }catch(Exception ex){link.Story=null;if(!storyError){storyError=true;Debug.LogWarning("Story read "+ex);}}
 }
 [HideFromIl2Cpp] string Boss(Chapter c,int bit)=>c==null?"…":(c.Bosses&bit)!=0?((c.Subs&bit)!=0?"оба":"босс"):(c.Subs&bit)!=0?"зам.":"—";
 [HideFromIl2Cpp] void Vote(int n){var old=link.Ctl;link.Ctl=new LocalRoom.Control(Objective:n);link.Command(28);link.Ctl=old;}
 void ShowStory(){
  var s=link.World.Book;
  void Row(int n,string text)=>GUI.Label(new Rect(18,119+n*23,675,25),text);
  var tabs=new[]{"Прогресс","Команды","Гаражи","Обучение","Боссы","Цель","Звонки","Вдвоём"};
  for(int i=0;i<8;i++)if(GUI.Button(new Rect(18+i*84,82,82,30),tabs[i]))storyPage=i;
  if(s?.Mine==null){Row(0,s?.Note==""?"Загрузка карьеры":s?.Note??"Ожидаем данные");return;}
  var a=s.Mine;var b=s.Peer;var j=s.Joint;
  int line=0;
  string Mark(bool? value)=>value==true?"да":value==false?"—":"…";
  void Item(string label,object x,object y,object z){
   int y0=119+23*line++;void Cell(int px,int width,string v)=>GUI.Label(new Rect(px,y0,width,25),v);
   Cell(18,312,label);Cell(332,115,x?.ToString()??"…");Cell(451,115,y?.ToString()??"…");Cell(570,115,z?.ToString()??"…");
  }
  if(storyPage!=5&&storyPage!=7)Item("Карьера   /   "+s.Revision,"Вы","Напарник","Оба");
  void Bits(string title,int bit,int x,int? y,int? z)=>Item(title,Mark((x&bit)>0),Mark(y==null?null:(y&bit)>0),Mark(z==null?null:(z&bit)>0));
  if(storyPage==0){
   var flags=new[]{"Введение","Долг погашен","Открытия завершены","Обучение пройдено","Стартовые деньги","Встреча с кредитором"};
   for(int i=0;i<flags.Length;i++)Bits(flags[i],1<<i,a.Flags,b?.Flags,j?.Flags);
   Item("Победы",a.Wins,b?.Wins,j?.Wins);Item("Репутация",a.Rep,b?.Rep,j?.Rep);Item("Этап команды",a.Rank,b?.Rank,j?.Rank);
   Item("Машины",a.Vehicles,b?.Vehicles,j?.Vehicles);Item("Открытия",a.Parts,b?.Parts,j?.Parts);
   Row(12,"Цель босса     "+teams[a.Goal]+"   /   "+(b==null?"…":teams[b.Goal]));
  }
  if(storyPage==1)for(int i=1;i<=13;i++)Bits(teams[i],1<<(i-1),a.Teams,b?.Teams,j?.Teams);
  if(storyPage==2)for(int i=1;i<houses.Length;i++)if(houses[i]!="")Bits(((s.Funded&(1<<i))!=0?"¥ ":"")+((s.Visited&(1<<i))!=0?"✓  ":"")+houses[i],1<<i,a.Houses,b?.Houses,j?.Houses);
  if(storyPage==7){PairPanel();return;}
  if(storyPage==2){
   Row(11,"Сейчас    "+houses[a.House]+"   /   "+(b==null?"…":houses[b.House]));
   Row(12,b!=null&&a.House>0&&b.House>0&&a.House!=b.House?"Разные гаражи. Для встречи войдите в один и тот же гараж.":"✓  Вместе посетили   /   ¥  Совместно оплатили");HouseKeys(s);return;
  }
  if(storyPage==3)for(int i=0;i<tasks.Length;i++)Bits(tasks[i],1<<i,a.Tasks,b?.Tasks,j?.Tasks);
  if(storyPage==4){

   for(int i=1;i<=13;i++){int bit=1<<(i-1);Item(teams[i],Boss(a,bit),Boss(b,bit),Boss(j,bit));}
  }
  if(storyPage==5){
   Row(1,s.Active>0?"Свергните "+teams[s.Active]+"   •   вы "+Mark(s.Won)+"   напарник "+Mark(s.OtherWon):"Выберите одну команду вдвоём. Считаются новые свержения.");
   if(s.Driver!=""){var owner=s.Driver==link.Id?a:b;if(owner!=null)Row(2,(s.Driver==link.Id?"Ваш заезд":"Заезд напарника")+"   •   Раунды "+owner.RoundsWon+" / "+owner.RoundsLost);}
   else Row(2,"Ваш выбор    "+teams[s.Vote]+"    /    Напарник    "+teams[s.OtherVote]);

   for(int i=1;i<=13;i++){
    bool done=(s.Done&(1<<(i-1)))!=0;
    if(GUI.Button(new Rect(18+(i-1)%2*336,190+(i-1)/2*34,329,31),((s.PaidWins&(1<<(i-1)))!=0?"¥ Дуэт ": (s.JointWins&(1<<(i-1)))!=0?"Дуэт   ":done?"OK   ":s.Active==i?"•   ":"")+teams[i])&&!done&&s.Active==0)Vote(i);
   }
   if(GUI.Button(new Rect(354,394,329,31),s.Active==0?"Снять голос":"Остановить общую цель"))Vote(0);
  }
  if(storyPage==6||storyPage==8){
   for(int i=storyPage==6?1:12;i<=(storyPage==6?11:21);i++)Bits(scenes[i],1<<(i-1),a.Calls,b?.Calls,j?.Calls);
   if(GUI.Button(new Rect(18,402,185,30),storyPage==6?"Далее  →":"←  Назад"))storyPage=storyPage==6?8:6;
   GUI.Label(new Rect(214,405,460,26),"Сейчас    "+scenes[a.Phone]+"  /  "+(b==null?"…":scenes[b.Phone]));
  }
  if(storyPage>=6){
   if(GUI.Button(new Rect(18,436,671,31),captions?"Передача реплик включена   /   Отключить":"Делиться репликами игры с напарником через хост   /   Включить"))captions=!captions;
   return;
  }
  Row(14,string.IsNullOrEmpty(s.Note)?"Сверка двух профилей   /   имущество остаётся у владельца":s.Note);
 }
}


