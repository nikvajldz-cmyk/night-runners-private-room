using System;
using System.IO;
using System.Linq;
using LocalRoom;
using UnityEngine;
using Proc=System.Diagnostics.Process;
public partial class Bridge{
 RoomBrowser browser;
 string[] found=Array.Empty<string>();
 bool manual,showKey;
 float searchAt,checkNic,startAt;
 Proc ownHost;
 System.Threading.Tasks.Task<string> firstLine;
 void StopSearch(){
  browser?.Dispose();browser=null;found=Array.Empty<string>();
 }
 void StopOwn(){
  firstLine=null;
  if(ownHost==null)return;
  try{if(!ownHost.HasExited)ownHost.StandardInput.Close();}catch(Exception){}
  ownHost.Dispose();ownHost=null;
 }
 public void OnDestroy(){StopSpare();CloseMenu();StopSearch();StopOwn();}
 void StartOwn(){
  if(ownHost!=null||firstLine!=null||connecting)return;
  editName=editName.Trim();
  if(!Member.Valid(editName)){hint="Введите ник из 1–16 букв, цифр, дефисов или подчёркиваний.";return;}
  RefreshIp();if(myIp=="")return;
  StopSearch();
  string path=Path.Combine(BepInEx.Paths.BepInExRootPath,"PrivateRoomHost","PrivateHost.exe");
  if(!File.Exists(path)){hint="Для создания комнаты установите полный пакет Private Room.";return;}
  try{
   var settings=new System.Diagnostics.ProcessStartInfo(path,"game "+myIp){
    WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=false,CreateNoWindow=true,WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden,
    RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
   settings.Environment["NR_ROOM_COOP"]=coopMode?"1":"0";
   settings.Environment["NR_ROOM_LIMIT"]=coopMode?"2":(Opt("COOP")?"8":RoomLogin.Capacity.ToString());
   ownHost=Proc.Start(settings);
   firstLine=ownHost.StandardOutput.ReadLineAsync();ownHost.BeginErrorReadLine();startAt=Time.realtimeSinceStartup;
  }catch(Exception){StopOwn();hint="Проверьте PrivateHost.exe и .NET 8 x64.";}
 }
 static async System.Threading.Tasks.Task DrainHost(StreamReader output){
  try{while(await output.ReadLineAsync().ConfigureAwait(false)!=null){}}
  catch(Exception e)when(e is ObjectDisposedException or IOException){}
 }
 void Browse(float now){
  if(firstLine!=null){
   if(firstLine.IsCompleted){
    var s=firstLine.IsCompletedSuccessfully?firstLine.Result:null;
    firstLine=null;
    var parts=s?.Split(' ');
    if(parts?.Length==3&&parts[0]==myIp+":"+RoomLogin.Port&&parts[1]=="code"&&RoomLogin.Error(editName,myIp,parts[2],myIp)==""){
     _=DrainHost(ownHost.StandardOutput);
     editHost=myIp;editCode=parts[2];manual=true;SubmitLogin();
     if(!connecting)StopOwn();return;
    }
    StopOwn();hint="Хост не запустился. Проверьте .NET 8 и порт UDP "+RoomLogin.Port+".";
   }else if(now-startAt>12){StopOwn();hint="Истекло время запуска сервера.";}
   return;
  }
  if(!menu||connecting||manual){if(browser!=null)StopSearch();return;}
  if(now<searchAt)return;searchAt=now+.25f;
  try{
   if(now>=checkNic){
    checkNic=now+4;
    var old=myIp;var options=RoomLogin.Detect();
    if(!options.SequenceEqual(addresses)){RefreshIp();if(old!=myIp){editHost=editCode="";StopSearch();}}
   }
   if(myIp=="")return;
   if(browser?.Local!=myIp){StopSearch();browser=new RoomBrowser(myIp,RoomLogin.Port);}
   browser.Tick();
   found=browser.Visible(Environment.TickCount64).Where(ip=>ip!=myIp).ToArray();
   if(!found.Contains(editHost)){
    if(editHost!=""&&!RoomInvite.Split(editCode,out _,out _))editCode="";
    editHost=found.Length==1?found[0]:"";
   }
  }catch(Exception){StopSearch();searchAt=now+5;hint="Автопоиск недоступен. Вставьте приглашение или укажите IP.";}
 }
 void CopyInvite(){
  GUIUtility.systemCopyBuffer=RoomInvite.Link(remote,key,RoomLogin.Port,coopMode);
  notice="Приглашение скопировано";noticeUntil=Time.realtimeSinceStartup+3;
 }
}

