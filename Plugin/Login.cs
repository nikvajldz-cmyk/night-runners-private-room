using System;
using System.IO;
using UnityEngine;
using LocalRoom;
public partial class Bridge {
 internal static bool autoLogin;
 bool connecting,initialized,roadReady,confirmed;
 string editName="",editHost="",editCode="",hint="",myIp="";
 string[] addresses=Array.Empty<string>();
 float lastReply;
 static string PrefFile=>Path.Combine(BepInEx.Paths.ConfigPath,"PrivateRoom.last");
 void RefreshIp(){
  try{addresses=RoomLogin.Detect();}catch{addresses=Array.Empty<string>();}
  if(Array.IndexOf(addresses,myIp)<0)myIp=addresses.Length==0?"":addresses[0];
  hint=myIp==""?"Нет активного Radmin VPN. Включите его и нажмите «Обновить».":"";
 }
 void InitLogin(){
  initialized=true;editName=nick;editHost="";
  if(!autoLogin)try{
   var p=File.ReadAllLines(PrefFile);
   if(p.Length>0&&Member.Valid(p[0]))editName=p[0];
  }catch(IOException){}catch(UnauthorizedAccessException){}
  string Env(string s)=>Environment.GetEnvironmentVariable("NR_ROOM_"+s)??"";
  string role=Env("ROLE");
  if(role=="host"||role=="join"){
   editName=Env("NICK");myIp=Env("IP");RefreshIp();if(myIp=="")return;
   if(role=="host")StartOwn();else{editHost=Env("HOST");editCode=Env("CODE");manual=true;SubmitLogin();}
   return;
  }
  if(!autoLogin)return;
  if(RoomLogin.Address(remote)){myIp=local;RefreshIp();if(myIp=="")return;local=myIp;}
  connecting=true;
 }
 void SubmitLogin(){
  editHost=editHost.Trim();editName=editName.Trim();editCode=editCode.Trim().ToUpperInvariant();
  bool invite=RoomInvite.Read(editCode,out var supplied,out var pass,out var udp,out var campaign);
  if(invite){
   if(coopMode!=campaign){hint="Выберите режим приглашения   "+(campaign?"Кампания":"Обычный МП");return;}
   Environment.SetEnvironmentVariable("NR_ROOM_PORT",udp.ToString());
  }else invite=RoomInvite.Split(editCode,out supplied,out pass);
  if(invite){editHost=supplied;editCode=pass;}
  if(!manual&&!invite){
   var matches=Array.FindAll(found,ip=>browser?.Matches(ip,editCode)==true);
   if(matches.Length==1)editHost=matches[0];
   else if(editHost==""||browser?.Matches(editHost,editCode)!=true){hint="Нет совпадений. Проверьте код или вставьте приглашение IP/код.";return;}
  }
  RefreshIp();hint=RoomLogin.Error(editName,editHost,editCode,myIp);
  if(hint!="")return;
  StopSearch();local=myIp;remote=editHost;key=editCode;nick=editName;connecting=true;confirmed=false;next=0;tab=0;
  selected=input="";page=scorePage=0;muted.Clear();noticeUntil=0;
 }
 void Disconnect(string reason,bool reopen){
  StopOwn();StopSearch();manual=showKey=false;editHost="";connecting=false;confirmed=false;editCode="";key="";tab=0;
  OnDisable();hint=reason;
  if(reopen)OpenRoomMenu();
 }
 void OpenRoomMenu(){
  if(menu)return;
  RoomAddons.Editor?.Invoke(false);RoomAddons.BlockDelete=true;oldVisible=Cursor.visible;oldLock=Cursor.lockState;menu=true;KeepCursor();
  if(tab==1&&link?.World!=null){focus=4;caret=input.Length;selectAll=false;}
  Cursor.lockState=(CursorLockMode)CursorLockMode.None;Cursor.visible=true;
  if(link==null&&!connecting)RefreshIp();
 }
 void LoginFrame(float now){
  if(link.Admission>=2){
   string why=link.Admission switch{2=>"Хост отклонил заявку или отозвал доступ. Повтор через 30 секунд.",3=>"Комната или очередь заполнена.",4=>"С этого IP уже есть заявка.",_=>"Время ожидания истекло. Отправьте заявку заново."};
   Disconnect(why,true);return;
  }
  if(link.World==null){
   if(link.Admission==1&&Environment.TickCount64-link.LastStatus<2000)lastReply=now;
   if(now-lastReply>(confirmed?30:8))Disconnect("Нет ответа. Проверьте код, адрес хоста и сеть Radmin.",true);
   return;
  }
  lastReply=now;
  if(confirmed&&(link.World.Mission!=null)==coopMode)return;
  if((link.World.Mission!=null)!=coopMode){Disconnect("Режим комнаты отличается. Выберите "+(coopMode?"Обычный МП":"Кампания")+" и войдите снова.",true);return;}
  confirmed=true;editCode="";tab=0;
  if(RoomLogin.Address(remote))try{File.WriteAllLines(PrefFile,new[]{nick});}catch(Exception){}
 }
 Vector2 panelPoint;
 string pressed="";
 bool LoginButton(Rect r,string title){
  var e=Event.current;
  bool hit=panelPoint.x>=r.x&&panelPoint.x<r.x+r.width&&panelPoint.y>=r.y&&panelPoint.y<r.y+r.height;
  string id=r.x+"-"+r.y;
  if(hit&&e.button==0&&(int)e.type==EventType.MouseDown){pressed=id;e.Use();return false;}
  if(e.button==0&&(int)e.type==EventType.MouseUp&&pressed==id){pressed="";e.Use();return hit;}
  return GUI.Button(r,title);
 }
 bool DrawLogin(){
  var before=GUI.matrix;
  float sc=Mathf.Min(1,Mathf.Min(Screen.width/620f,Screen.height/432f));
  var pt=Event.current.mousePosition;panelPoint=new Vector2((pt.x-Screen.width*.5f)/sc+300,(pt.y-Screen.height*.5f)/sc+206);
  GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-600*sc)/2,(Screen.height-412*sc)/2,0),Quaternion.identity,new Vector3(sc,sc,1));
  try{
   GUI.Box(new Rect(0,0,600,412),"PRIVATE ROOM   /   3.4.7     •     F4");
   if(LoginButton(new Rect(543,5,48,26),"X")){CloseMenu();return true;}
   if(firstLine!=null){GUI.Label(new Rect(24,110,540,38),"Запуск комнаты...");return true;}
   if(connecting){
    if(local==remote&&LoginButton(new Rect(28,154,544,40),"Скопировать приглашение"))CopyInvite();
    GUI.Label(new Rect(28,95,545,60),link==null?"Вход подготовлен. Закройте F4 и выезжайте на Харуну.":link.Admission==1?"Заявка отправлена. Ждём решения хоста до двух минут.":"Подключение к "+remote+" ...");
    if(LoginButton(new Rect(28,210,544,42),"Отменить"))Disconnect("",true);
    return true;
   }
   GUI.Label(new Rect(26,43,350,30),"Мой Radmin IP     "+(myIp==""?"—":myIp));
   if(addresses.Length>1&&LoginButton(new Rect(313,40,122,30),"Следующий"))myIp=addresses[(Array.IndexOf(addresses,myIp)+1)%addresses.Length];
   if(LoginButton(new Rect(446,40,128,30),"Обновить"))RefreshIp();
   GUI.Label(new Rect(26,91,158,30),"Ник");
   editName=Field(new Rect(190,88,384,32),editName,16,1);
   if(LoginButton(new Rect(26,134,154,32),manual?"IP вручную":"Автопоиск")){
    focus=0;manual=!manual;editHost=editCode=hint="";searchAt=0;
   }
   if(manual)editHost=Field(new Rect(190,134,384,32),editHost,32,2);
   else if(LoginButton(new Rect(190,134,384,32),found.Length==0?"Поиск комнат...":(editHost==""?"Выбрать хоста":editHost)+"    ("+found.Length+")")&&found.Length>0){
    editHost=found[(Array.IndexOf(found,editHost)+1)%found.Length];editCode="";
   }
   GUI.Label(new Rect(26,183,158,30),"Код / приглашение");
   editCode=Field(new Rect(190,180,260,32),editCode,48,3,true);
   if(LoginButton(new Rect(459,180,115,32),"Вставить")){
    var pasted=(GUIUtility.systemCopyBuffer??"").Trim();
    if(RoomInvite.Read(pasted,out _,out _,out _,out _)||RoomInvite.Split(pasted,out _,out _)||pasted.Length==12){editCode=pasted;focus=3;caret=pasted.Length;selectAll=false;}else hint="Нужен код или приглашение IP/код.";
   }
   if(LoginButton(new Rect(26,224,268,33),(!coopMode?"•  ":"")+"Обычный МП")){coopMode=false;focus=0;}
   if(LoginButton(new Rect(306,224,268,33),(coopMode?"•  ":"")+"Кампания · 2 игрока")){coopMode=true;focus=0;}
   GUI.Label(new Rect(26,268,550,56),hint!=""?hint:roadReady?"Вставьте приглашение IP/код или введите код найденной комнаты.":"Подключение начнётся при выезде на Харуну.");
   var e=Event.current;
   bool enter=(int)e.type==EventType.KeyDown&&((int)e.keyCode==KeyCode.Return||(int)e.keyCode==KeyCode.KeypadEnter);
   if(LoginButton(new Rect(26,339,268,44),"Отправить заявку")||enter){if(enter)e.Use();SubmitLogin();}
   if(LoginButton(new Rect(306,339,268,44),"Создать комнату"))StartOwn();
  }finally{GUI.matrix=before;}
  return true;
 }
}




