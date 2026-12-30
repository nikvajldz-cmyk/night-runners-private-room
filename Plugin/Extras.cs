extern alias il;
using LocalRoom;
using PlanetJem.Audio;
using System;
using System.Linq;
using UnityEngine;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 static bool Opt(string name)=>Environment.GetEnvironmentVariable("NR_ROOM_"+name)=="1";
 bool syncTape=Opt("VISUAL"),syncMusic=Opt("AUDIO"),syncSpec=Opt("FREE"),sharedWeather=Environment.GetEnvironmentVariable("NR_ROOM_WEATHER")!="0";
 int myGrade=int.TryParse(Environment.GetEnvironmentVariable("NR_ROOM_PRESET"),out var choice)&&choice is >=0 and <=6?choice:0;
 string chosenSong=Environment.GetEnvironmentVariable("NR_ROOM_TRACK")??"",mediaNote="";
 MusicPlayer deck;
 float nextExtras,playAt;
 int applied=-1;
 static readonly string[] grades={"Original","Handycam","Street VHS","Worn Tape","Camcorder","Night Trip","Midnight"};
 static bool HasTools=>RoomAddons.Graphics||RoomAddons.Music!=""||RoomAddons.Spec!="";
 void ManualLook(int grade,int sky,int amount){
  if(grade>=-1){syncTape=false;applied=myGrade=grade;}
  if(sky>=0){sharedWeather=false;lastSky=mode=sky;lastPower=power=amount;}
 }
 internal static string[] modKeys=(Environment.GetEnvironmentVariable("NR_ROOM_MODS")??"").Split(',',StringSplitOptions.RemoveEmptyEntries);
 readonly System.Collections.Generic.Dictionary<string,int> modResults=new();
 int modSlot;float nextMod;
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] void CompareMods(Match match,float now){
  if(modKeys.Length==0)return;
  if(now>=nextMod){nextMod=now+1.4f;modSlot=(modSlot+1)%modKeys.Length;}
  if(match==null||match.Status<0||match.Status>3||!modKeys.Contains(match.Check))return;
  if(modResults.TryGetValue(match.Check,out int old)&&old==match.Status)return;
  modResults[match.Check]=match.Status;
  try{System.IO.File.WriteAllLines(System.IO.Path.Combine(BepInEx.Paths.ConfigPath,"PrivateRoom-match.txt"),modResults.Select(x=>x.Key+" "+x.Value));}catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
 }
 void ResetExtras(){
  modResults.Clear();
  RoomAddons.Manual=null;
  RoomAddons.Any=false;RoomAddons.BlockDelete=false;
  if(applied!=myGrade)RoomAddons.Select?.Invoke(myGrade);
  applied=-1;deck=null;nextExtras=0;mediaNote="";
 }
 void Extras(float now){
  if(now<nextExtras)return;nextExtras=now+.25f;
  var w=link.World;var match=link.Silence<1100?w?.Compatible:null;
  bool lead=w?.Leader==link.Id;
  RoomAddons.Any=syncSpec&&match?.Free==true&&RoomAddons.Spec!="";
  int next=((!lead||match?.Directed==true)&&syncTape&&match?.Visual==true&&match.Preset is >=0 and <=6)?match.Preset:myGrade;
  if(RoomAddons.Graphics)RoomAddons.Manual=ManualLook;
  if(RoomAddons.Graphics&&next>=0&&applied!=next){RoomAddons.Select(next);applied=next;}
  Song song=null;
  if(RoomAddons.Music!=""&&(syncMusic||chosenSong!=""))try{
   if(!deck)deck=UnityEngine.Object.FindObjectOfType<MusicPlayer>();
   if(deck&&!deck.IsTransitioning){
    int current=deck.NowPlaying==null?0:(int)deck.NowPlaying.TrackId;
    var library=RoomAddons.Tracks;
    string id=library.TryGetValue(current,out var h)?h:"";
    if(lead&&syncMusic&&id!="")song=new Song(id,deck.CurrentTime,deck.IsPaused);
    var target=!lead&&syncMusic&&match?.Audio==true?match.Track:null;
    if(target==null&&chosenSong!="")target=new Song(chosenSong,0,false);
    mediaNote=id==""?"Local":id.Substring(0,8);
    if(target?.Valid()==true){
     int index=library.FirstOrDefault(v=>v.Value==target.Id).Key;
     float position=target.Seconds+(target.Pause?0:Math.Min(.5f,link.ResponseMs*.0005f));
     if(index<100000)mediaNote="Skip / no matching file";
     else if(id!=target.Id&&now>=playAt){
      playAt=now+4;
      _=deck.PlayTrackAsync((TrackId)index,position,false,default);
     }else if(id==target.Id){
      if(Math.Abs(deck.CurrentTime-position)>.65f&&position<deck.CurrentDuration)deck.Seek(position);
      if(target.Pause!=deck.IsPaused){if(target.Pause)deck.Pause();else deck.Resume();}
      chosenSong="";
     }
    }
   }
  }catch(Exception e){mediaNote=e.GetType().Name;syncMusic=false;chosenSong="";Debug.LogWarning("Room track "+e);}
  CompareMods(match,now);
  link.Options=new Features(RoomAddons.Tape,RoomAddons.Music,RoomAddons.Spec,RoomAddons.Graphics&&syncTape,RoomAddons.Music!=""&&syncMusic,RoomAddons.Spec!=""&&syncSpec,Math.Max(myGrade,0),song,RoomAddons.Graphics&&RoomAddons.Weather!=null&&sharedWeather,modKeys.Length==0?"":modKeys[modSlot%modKeys.Length],modKeys.Length);
 }
 void ExtrasPanel(){
  bool Btn(int x,int y,int w,string text)=>GUI.Button(new Rect(x,y,w,31),text);
  void Text(int y,string text)=>GUI.Label(new Rect(20,y,675,27),text);
  var m=link.World.Compatible;bool host=link.World.Leader==link.Id;
  if(RoomAddons.Graphics){
  Text(81,"Night Tape     /     "+(host?"Ведущий":"Участник")+"     /     "+(RoomAddons.Tape==""?"Модуль отключён":m?.Directed==true?"Профиль сервера":"Локальный модуль"));
  for(int i=0;i<grades.Length;i++)if(Btn(18+i%4*169,111+i/4*36,163,(i==applied?"• ":"")+grades[i])){myGrade=i;if(!host||m?.Directed==true)syncTape=false;applied=-1;}
  if(Btn(18,195,330,syncTape?(host?"Общий пресет":"Пресет сервера"):"Свой пресет"))syncTape=!syncTape;
  if(RoomAddons.Weather!=null&&Btn(356,195,331,sharedWeather?"Погода комнаты":"Своя погода"))sharedWeather=!sharedWeather;
  if(Btn(525,147,163,"Редактор →")){CloseMenu();RoomAddons.Editor(true);return;}
  }
  int row=RoomAddons.Graphics?237:94;
  if(RoomAddons.Music!=""&&Btn(18,row,330,syncMusic?(host?"Общая музыка":"Музыка ведущего"):"Своя музыка"))syncMusic=!syncMusic;
  if(RoomAddons.Spec!=""&&Btn(356,row,331,syncSpec?"Any Spec запрошен":"Any Spec выключен"))syncSpec=!syncSpec;
  Text(388,"Синхронизация     "+(m?.Visual==true?"Графика   ":"")+(m?.Audio==true?"Музыка   ":"")+(RoomAddons.Any?"Any Spec":""));
  if(RoomAddons.Music!="")Text(417,"Локальных треков    "+RoomAddons.Tracks.Count);
  if(!RoomAddons.Graphics||RoomAddons.Weather==null)return;
  int currentSky=sharedWeather&&m!=null&&m.Climate>=0&&(!host||m.Directed)?m.Climate:mode;
  for(int i=0;i<3;i++)if(Btn(18+i*157,279,151,(currentSky==i?"• ":"")+new[]{"Ясно","Дождь","Снег"}[i])){
   if(!host||m?.Directed==true)sharedWeather=false;
   mode=i;
  }
  if(currentSky!=0&&Btn(490,279,92,"− 10%")){power=Math.Max(0,power-10);if(!host||m?.Directed==true)sharedWeather=false;}
  if(currentSky!=0&&Btn(588,279,99,"+ 10%")){power=Math.Min(100,power+10);if(!host||m?.Directed==true)sharedWeather=false;}
  bool remoteSky=sharedWeather&&m!=null&&m.Climate>=0&&(!host||m.Directed);
  if(currentSky!=0)Text(322,"Осадки   "+(remoteSky?m.Strength:power)+"%     "+(remoteSky?"По настройкам комнаты":"Свои настройки"));
  Text(354,"Вне F4 клавиша Delete открывает редактор Night Tape.");
 }
}

