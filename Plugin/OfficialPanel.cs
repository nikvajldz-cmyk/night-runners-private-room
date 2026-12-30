using System;
using BepInEx.Unity.IL2CPP;
using PlanetJem.Multiplayer;
using UnityEngine;
public sealed class OfficialPanel:MonoBehaviour{
 public OfficialPanel(IntPtr p):base(p){}
 NetSystem net;
 float next;
 int driver,route,bet;
 bool shown,traffic=true,contact;
 string message="";
 public void Update(){
  if(!net && Time.realtimeSinceStartup>=next){net=UnityEngine.Object.FindObjectOfType<NetSystem>();next=Time.realtimeSinceStartup+3;}
 }
 public void OnGUI(){
  if(!net||!net.IsOnline||!NetSystem.InSession)return;
  var ev=Event.current;
  if((int)ev.type==EventType.KeyDown&&(int)ev.keyCode==KeyCode.F6){shown=!shown;ev.Use();}
  if(!shown)return;
  try{
   GUI.Box(new Rect(14,55,485,245),"Official room "+net.RoomSize+"/"+net.RoomSizeLimit+" | F6");
   if(NetSystem.RingingChallengeSeconds>0){
    GUI.Label(new Rect(30,82,420,26),"Challenge: "+NetSystem.RingingChallengeName);
    if(GUI.Button(new Rect(30,120,170,28),"Accept"))NetSystem.AnswerRingingChallenge();
    if(GUI.Button(new Rect(220,120,170,28),"Decline"))NetSystem.DeclineRingingChallenge();
    return;
   }
   if(NetSystem.OutgoingRaceInviteSeconds>0){
    if(GUI.Button(new Rect(30,82,260,28),"Cancel outgoing invite"))NetSystem.CancelRaceInvite();
    return;
   }
   var targets=NetSystem.RaceTargets();var routes=NetSystem.PhoneRaceRoutes();
   if(targets==null||routes==null||targets.Count==0||routes.Count==0){
    GUI.Label(new Rect(30,90,440,26),"Waiting for eligible drivers and routes");return;
   }
   driver%=targets.Count;route%=routes.Count;
   var t=targets[driver];var r=routes[route];
   if(GUI.Button(new Rect(30,85,445,28),"Driver: "+t.Name)){driver=(driver+1)%targets.Count;bet=0;return;}
   if(GUI.Button(new Rect(30,118,445,28),"Route: "+NetSystem.RaceInviteLabel(r,1))){route=(route+1)%routes.Count;return;}
   int max=Math.Max(0,NetSystem.RaceBetLimit(t.Slot));bet=Math.Min(max,bet);
   if(GUI.Button(new Rect(30,152,200,28),"Bet: "+bet+" / "+max))bet=bet>=max?0:(int)Math.Min(max,(long)bet+1000);
   traffic=GUI.Toggle(new Rect(240,152,100,25),traffic,"Traffic");
   contact=GUI.Toggle(new Rect(350,152,120,25),contact,"Contact");
   if(GUI.Button(new Rect(30,190,445,30),"Send invite to "+t.Name+" | "+bet)){
    if(NetSystem.CanInvite(ref t,out float wait))message=NetSystem.SendRaceInvite(t.Slot,r,1,bet,traffic,contact)?"Sent":"Rejected by game";
    else message="Unavailable: "+wait.ToString("F1");
   }
   GUI.Label(new Rect(30,230,440,28),message);
  }catch(Exception ex){shown=false;Debug.LogWarning("PrivateRoom panel: "+ex.Message);}
 }
}
