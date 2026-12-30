using System;
using System.Linq;
using LocalRoom;
using UnityEngine;
using PlanetJem.Phone;
public partial class Bridge{
 bool oldVisible;
 CursorLockMode oldLock;
 int tab,scorePage,accessPage;
 bool showAccepted,verboseOverlay;
 string revokeToken="",announced="";
 void CloseMenu(){if(link!=null)link.Ranking=-1;
  if(!menu)return;
  focus=0;selectAll=false;showKey=false;StopSearch();menu=false;ReleaseCursor();Cursor.lockState=oldLock;Cursor.visible=oldVisible;
 }
 void Say(){
  var text=input.Trim();if(text.Length==0)return;
  link.Ctl=link.Ctl with {Text=text};link.Command(11);input="";
 }
 bool ShowPanel(){
  KeepCursor();var ev=Event.current;
  if((int)ev.type==EventType.KeyDown){
   if(RoomAddons.Graphics&&menu&&link?.World!=null&&focus==0&&(int)ev.keyCode==KeyCode.Delete){tab=tab is 4 or 6?0:6;ev.Use();return true;}if((int)ev.keyCode==KeyCode.F4){
    if(menu)CloseMenu();else OpenRoomMenu();
    ev.Use();return true;
   }
   if(menu&&link?.World==null&&!connecting&&(int)ev.keyCode==KeyCode.Tab){
     focus=focus==1&&manual?2:focus==3?1:3;caret=focus==1?editName.Length:focus==2?editHost.Length:editCode.Length;selectAll=true;ev.Use();return true;
    }
    if(menu&&(int)ev.keyCode==KeyCode.Escape){CloseMenu();ev.Use();return true;}
   if(menu&&link?.World!=null&&tab==1&&((int)ev.keyCode==KeyCode.Return||(int)ev.keyCode==KeyCode.KeypadEnter)){Say();focus=4;caret=0;ev.Use();return true;}
  }
  if(link?.World==null)return menu&&DrawLogin();
  var world=link.World;var race=link.Race;
  if(!menu){
   if(world!=null&&PhoneController.IsRaised){
    bool invited=race.Goal!=null&&race.Results.Length==0&&!race.Owner&&(string.IsNullOrEmpty(race.Rival)||race.Rival==link.Id);
    if(invited&&(int)ev.type==EventType.KeyDown&&((int)ev.keyCode==KeyCode.Y||(int)ev.keyCode==KeyCode.N)){
     link.Command((int)ev.keyCode==KeyCode.Y?5:6);ev.Use();return true;
    }
    if((int)ev.type==EventType.KeyDown&&((int)ev.keyCode==KeyCode.F2||(int)ev.keyCode==KeyCode.F3)){
     tab=(int)ev.keyCode==KeyCode.F2?1:2;OpenRoomMenu();ev.Use();return true;
    }
    GUI.Box(new Rect(18,Screen.height-98,320,84),"PRIVATE ROOM   "+link.Players.Length+"/"+world.Limit+"   F4\nF2 Chat     F3 Race\n"+(invited?(Array.IndexOf(race.Ready,link.Id)>=0?"Ready    N withdraw":"Race   Y accept / N decline"):"Open drivers and chat"));}
   return false;
  }
  var prev=GUI.matrix;
  float scale=Mathf.Min(1.65f,Mathf.Min(Screen.width/720f,Screen.height/492f));
  GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-710*scale)/2,(Screen.height-480*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
  try{
   bool Btn(int x,int y,int w,string text)=>GUI.Button(new Rect(x,y,w,29),text);
   void Label(int x,int y,int w,string text)=>GUI.Label(new Rect(x,y,w,27),text);
   GUI.Box(new Rect(0,0,710,480),"");GUI.Box(new Rect(0,0,710,480),"");   GUI.Box(new Rect(0,0,710,480),(world?.Mission==null?"МП":"Кампания")+" • "+link.Players.Length+" • "+link.ResponseMs+" ms");
   if(InCampaign&&Btn(132,4,70,world?.Payment!=null?"¥ !":"¥")){tab=7;focus=0;}if(tab==6&&!HasTools)tab=4;if(Btn(6,4,124,tab is 6 or 4?"Назад":RoomAddons.Graphics?"Del  Настройки":HasTools?"Моды":"Диагностика")){tab=tab is 6 or 4?0:HasTools?6:4;focus=0;}if(Btn(510,4,130,ownHost==null?"Сменить":"Закрыть хост")){Disconnect("",true);return true;}
   if(Btn(646,4,54,"X")){CloseMenu();return true;}
   var access=link.Access;
   if(access==null&&tab==5)tab=0;
   bool settings=tab is 4 or 6;
   var pagesTop=settings?(HasTools?new[]{6,4}:new[]{4}):access==null?new[]{0,1,2,3}:new[]{0,1,2,3,5};
   if(!settings&&world?.Top!=null)pagesTop=pagesTop.Append(9).ToArray();
   if(tab==9&&world?.Top==null)tab=0;
   int span=682/pagesTop.Length;
   for(int i=0;i<pagesTop.Length;i++){
    int pageId=pagesTop[i];
    string text=pageId switch{0=>settings?"← Игроки":"Игроки",1=>"Чат",2=>"Гонки",3=>"Сервер",4=>"Диагностика",9=>"Топ",5=>"Заявки  "+access.Pending.Length,_=>RoomAddons.Graphics?"Графика и моды":"Моды"};
    if(Btn(14+i*span,39,span-5,(tab==pageId?"• ":"")+text)){tab=pageId;focus=pageId==1?4:0;caret=input.Length;selectAll=false;showAccepted=false;accessPage=0;revokeToken="";}
   }
   if(tab!=9)link.Ranking=-1;
   if(tab==9){
    var b=world.Top;
    if(link.Ranking<0)link.Ranking=0;
    if(b.Page<0)return true;
    if(Btn(15,78,65,"<"))link.Ranking=(b.Page+b.Total-1)%b.Total;
    if(Btn(620,78,65,">"))link.Ranking=(b.Page+1)%b.Total;
    Label(95,78,515,(b.Page+1)+"/"+b.Total+"   "+(b.Page==0?"Победы":b.Page==1?"Финиши":b.Track));
    Label(24,112,280,"Игрок");Label(305,112,110,"Победы");Label(420,112,110,"Финиши");Label(534,112,144,"Рекорд");
    int row=0;
    foreach(var d in b.Rows.Take(8)){int ry=143+row*31;Label(24,ry,270,(++row)+".  "+d.Name);Label(305,ry,105,d.Wins.ToString());Label(420,ry,100,d.Count.ToString());Label(534,ry,150,d.Ms==0?"—":TimeSpan.FromMilliseconds(d.Ms).ToString(@"mm\:ss\.fff"));}
    if(row==0)Label(24,160,600,"Пока нет завершённых гонок между игроками");
    return true;
   }
   if(tab==5&&access!=null){
    if(Btn(16,82,331,"Ожидают  "+access.Pending.Length)){showAccepted=false;accessPage=0;}
    if(Btn(355,82,333,"Допущены  "+access.Approved.Length)){showAccepted=true;accessPage=0;revokeToken="";}
    var rows=showAccepted?access.Approved:access.Pending;
    int pages=Math.Max(1,(rows.Length+6)/7);
    accessPage=Math.Clamp(accessPage,0,pages-1);
    if(rows.Length==0)Label(28,165,650,showAccepted?"Нет выданных разрешений":"Нет новых заявок");
    for(int i=0;i<7&&accessPage*7+i<rows.Length;i++){
     var row=rows[accessPage*7+i];int y=124+i*36;
     Label(20,y,196,row.Name);Label(219,y,192,row.Address);
     int cmd=0;
     if(showAccepted){
      if(Btn(416,y,272,revokeToken==row.Token?"Подтвердить отключение":"Отозвать доступ")){
       if(revokeToken==row.Token){cmd=18;revokeToken="";}else revokeToken=row.Token;
      }
     }else{
      if(Btn(416,y,130,"Принять"))cmd=16;
      if(Btn(554,y,134,"Отклонить"))cmd=17;
     }
     if(cmd!=0){link.Ctl=link.Ctl with {Target=row.Token};link.Command(cmd);}
    }
    if(Btn(16,388,70,"<"))accessPage=Math.Max(0,accessPage-1);
    if(Btn(94,388,70,">"))accessPage=Math.Min(pages-1,accessPage+1);
    Label(180,390,490,(accessPage+1)+" / "+pages+"    Доступ по IP до перезапуска сервера");
   }
   if(world==null){Label(18,100,650,"Waiting for the room host");return true;}
   if(!InCampaign&&(tab==7||tab==8))tab=0;
   if(InCampaign&&Btn(427,4,79,"Сюжет")){tab=8;focus=0;}
   if(tab==8&&world.Mission!=null){ShowStory();return true;}
   if(tab==7){MoneyPanel();return true;}if(tab==6){ExtrasPanel();return true;}if(tab==0){
    var players=link.Players;
    page=Math.Min(page,Math.Max(0,(players.Length-1)/8));
    for(int i=0;i<8&&i+8*page<players.Length;i++){
     var m=players[i+8*page];int y=78+i*37;
     string zone=m.State.Zone==0?"Трасса":m.State.Zone==1023?"Гараж":m.State.Zone==1024?"Загрузка":"PA "+m.State.Zone;
     if(Btn(16,y,310,(selected==m.Id?"> ":"")+(m.Id==world.Leader?"[HOST] ":"")+m.Nick+"    "+zone))selected=m.Id;
     Label(332,y,130,m.State.Speed+" km/h  "+(m.State.Zone==link.State.Zone?(int)Vector3.Distance(Point(m.Car)-offset,source.position)+"m":""));
    
     if(m.Id!=link.Id&&Btn(470,y,48,"Join"))Jump(m);if(InCampaign&&m.Id!=link.Id&&Btn(520,y,38,"¥")){selected=m.Id;tab=7;focus=0;yenText="";}
     if(race.Owner&&m.Id!=link.Id&&Btn(562,y,130,selected==m.Id?"Give lead":"Select")){
      if(selected==m.Id){link.Ctl=link.Ctl with {Target=m.Id};link.Command(12);selected="";}else selected=m.Id;
     }
    }
    if(players.Length>8&&Btn(16,384,86,"<"))page=Math.Max(0,page-1);
    if(players.Length>8&&Btn(110,384,86,">"))page=Math.Min((players.Length-1)/8,page+1);
    var target=Array.Find(players,m=>m.Id==selected&&m.Id!=link.Id);
    if(target!=null){
     if(Btn(210,384,130,muted.Contains(target.Nick)?"Unmute":"Mute chat")&&!muted.Remove(target.Nick))muted.Add(target.Nick);
     if(race.Owner&&race.Goal!=null&&!race.Results.Any(r=>r.Ms==-2)){
      if(Btn(350,384,158,"Invite only this car")){link.Ctl=link.Ctl with {Target=target.Id};link.Command(15);}
      if(Btn(516,384,166,"Invite everyone")){link.Ctl=link.Ctl with {Target=""};link.Command(15);}
     }
    }else if(access!=null){if(Btn(210,384,460,"Скопировать приглашение в комнату"))CopyInvite();}else Label(210,387,460,"Выберите игрока для приглашения в гонку");
   }
   if(tab==1){
    int y=82;
    foreach(var msg in world.Chat){if(muted.Contains(msg.Nick))continue;Label(18,y,670,msg.Nick+"    "+msg.Body);y+=36;}
    input=Field(new Rect(18,378,550,31),input,96,4);
    if(Btn(580,378,110,"Send"))Say();
   }
   if(tab==2){
    Label(18,78,660,"Route: "+(string.IsNullOrEmpty(world.Route)?"Custom sprint":world.Route)+"     Stake: "+world.Stake+"     Pot: "+link.Stats.Pool);
    bool readyHere=Array.IndexOf(race.Ready,link.Id)>=0;
    if(Btn(18,112,150,readyHere?"Ready OK":race.Goal==null?"Wait for finish":"Ready")){if(race.Goal!=null)link.Command(5);else Toast("Leader must mark finish first");}
    if(!race.Owner)Label(18,155,660,race.Goal==null?"Waiting for leader to set finish":race.GridPoint==null?"Press Ready and join leader on road":"Start: "+(int)Vector3.Distance(source.position+offset,Point(race.GridPoint))+" m   |   Join within 15 m");
    if(Btn(176,112,150,"Decline / DNF"))link.Command(6);
    if(Btn(336,112,160,"Bet "+(link.Stats.Bet?"ON":"OFF")))link.Command(4);
    if(!InCampaign){
     string ruleName=race.Rule==1?"Драг":race.Rule==2?"Выживание":"Маршрут";
     if(race.Owner){if(Btn(504,112,184,ruleName+"  ›"))link.Command(31);}
     else Label(504,112,184,ruleName);
     if(!string.IsNullOrEmpty(race.Notice))Label(18,361,665,race.Notice);
    }
    if(race.Owner){
     if(Btn(18,156,142,"Scan routes"))ScanRoutes();
     if(routes.Length>0&&routes[routeIndex]){
      var r=routes[routeIndex];
      if(Btn(169,156,340,"Трасса "+(routeIndex+1)+"/"+routes.Length+"   "+(int)r.Length+" m  >")){routeIndex=(routeIndex+1)%routes.Length;fromMetres=toMetres=0;}
      if(Btn(520,156,168,"Invite route"))InviteRoute();
      if(!InCampaign){
       if(Btn(18,191,170,"Старт "+(int)fromMetres+" м")){fromMetres=fromMetres+50<r.Length-101?fromMetres+50:0;if(toMetres<=fromMetres+100)toMetres=0;}
       if(Btn(193,191,175,"Финиш "+(toMetres==0?"конец":(int)toMetres+" м")))toMetres=toMetres<=fromMetres+100?fromMetres+150:toMetres+50;
       if(toMetres>=r.Length)toMetres=0;
      }
      if(r.TryGetWorldPose(fromMetres,out Vector3 at,out _))Label(378,190,300,"До старта "+(int)Vector3.Distance(at,source.position)+" м");
     }else Label(174,157,480,"No routes? Mark finish first, then drive >100 m");
     if(Btn(18,228,151,"Mark finish"))link.Command(1);
     if(race.Total==0&&Btn(177,228,130,"Mark start")){
      if(race.Goal==null||link.State.Zone!=0||Vector3.Distance(source.position+offset,Point(race.Goal))<=100)Toast("Set finish first, drive >100 m on road");else link.Command(21);
     }
     if(Btn(311,228,100,"Start 5s")){if(race.Ready.Length<2||link.State.Zone!=0)Toast("Two ready drivers on road within 15 m");else link.Command(2);}
     if(Btn(415,228,92,"Reset"))link.Command(3);
     if(Btn(511,228,172,"Change stake"))link.Command(14);
    }
    Label(18,264,660,(string.IsNullOrEmpty(race.Rival)?"Open race":"Duel / "+Array.Find(link.Players,m=>m.Id==race.Rival)?.Nick)+"     Ready "+race.Ready.Length+"     Finishers "+race.Results.Count(x=>x.Ms>=0));
    scorePage=Math.Min(scorePage,Math.Max(0,(race.Results.Length-1)/8));
    if(race.Results.Length>8&&Btn(18,400,244,"Next results  "+(scorePage+1)))scorePage=(scorePage+1)%((race.Results.Length+7)/8);
    if(InCampaign&&career&&ticket.Cash>0&&Btn(278,400,410,Time.realtimeSinceStartup<confirmUntil?"Confirm local career payout":"Claim "+ticket.Cash+" yen + "+ticket.Rep+" rep (stop first)"))Claim();
    if(race.Results.Length==0)Label(18,298,660,(race.GridPoint==null?"Start at leader":"Start "+(int)Vector3.Distance(source.position+offset,Point(race.GridPoint))+" m")+" | "+string.Join(", ",link.Players.Select(m=>m.Nick+(Array.IndexOf(race.Ready,m.Id)>=0?" OK":" ..."))));
    int row=292;
    foreach(var result in race.Results.OrderBy(r=>r.Ms<0?int.MaxValue:r.Ms).Skip(scorePage*8).Take(8)){
     Label(20+(row-292)%2*330,292+(row-292)/2*26,320,(Array.Find(link.Players,m=>m.Id==result.Id)?.Nick??"Left")+"   "+(result.Ms<0?(result.Ms==-1?"DNF":"Racing"):(result.Ms*.001f).ToString("F3")+" s"));row++;
    }
   }
   if(tab==4){
    var net=link.Frames;
    Label(20,80,660,"UDP v13    ACK "+link.ResponseMs+" ms    Jitter "+link.Jitter+" ms    Silence "+link.Silence+" ms");
    Label(20,111,660,"Replies "+link.Replies+"    Sequence gaps "+link.Gaps+"    Expired commands "+link.ExpiredCommands);
    Label(20,142,660,"TX "+net.Tx/1024+" KiB    RX "+net.Rx/1024+" KiB    Peak "+net.Peak+" B    Expired frames "+net.Expired);
    Label(20,173,660,"Remote cars "+ghosts.Count+"    My build "+(link.Uploaded?"confirmed":"pending")+"    Drivers "+link.Players.Length);
    Label(20,204,660,"Traffic "+(world.TrafficOwner==link.Id?"local":link.TrafficFresh?"synced":"waiting")+"   "+replicas.Count+"/"+link.Cars.Length+"   hidden "+noMesh.Count+(link.TrafficFresh&&world.TrafficOwner!=link.Id?"   range "+tooFar+"  busy "+occupiedSpawn+"  pool "+missingPool+"  fail "+failedRent:""));
    if(Btn(20,246,310,"Reload remote cars")){link.RefreshVisuals();ClearCars();RestoreTraffic();}
    if(Btn(340,246,310,"Resend my build"))uploaded=false;
    if(Btn(20,296,310,"Телефон   "+(phoneInbox?"Вкл":"Выкл")))phoneInbox=!phoneInbox;
    if(Btn(340,296,310,"Подробный HUD   "+(verboseOverlay?"Вкл":"Выкл")))verboseOverlay=!verboseOverlay;
    if(InCampaign)Label(20,385,660,world.Mission);else Label(20,385,660,"Standby   "+(world.Standby==""?(world.Prepare?"starting":"waiting"):"armed"));
    if(InCampaign&&world.Workshop!=null){if(Btn(20,338,630,world.Workshop)&&link.State.Zone==1023)link.Command(22);}
    else Label(20,340,660,"ON saves new messages in the game phone. OFF keeps notifications only.");
   }
   if(tab==3){
    Label(20,82,650,"Clock   "+(clock?clock.ClockText:"-")+"    |    Traffic "+(world.TrafficOwner==link.Id?link.Outgoing?.Length:replicas.Count));
    if(!InCampaign&&world.Sky!="")Label(20,108,660,"Небо • "+world.Sky);
    Label(20,132,660,"Участники   "+link.Players.Length+" / "+world.Limit+(RoomAddons.Graphics?"      Графика и погода   Del":""));
    if(race.Owner){
     if(Btn(20,260,260,"Contact "+(race.Contact?"ON":"OFF")))link.Command(7);
    }
    if(Btn(20,306,260,"Vote contact   "+race.Votes))link.Command(8);
    if(access!=null){
     Label(20,354,266,"Приглашения в списке игроков");
     if(Btn(296,354,160,showKey?"Скрыть код":"Показать код"))showKey=!showKey;
     Label(20,398,660,"IP  "+remote+(showKey?"     "+key:""));
    }
   }
   Label(16,438,678,Time.realtimeSinceStartup<noticeUntil?notice:"F4 close    /    "+(race.Owner?"Room leader":"Guest")+"    /    Rep "+link.Stats.Rep+"    Credits "+link.Stats.Balance);
  }finally{GUI.matrix=prev;}
  return true;
 }
}





