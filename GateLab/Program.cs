using LocalRoom;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
bool drag=args.Contains("--drag");
var path=Path.GetFullPath(args[0]);string suite=Guid.NewGuid().ToString("N");
Board Round(int port,bool play,bool swap,bool coop=false){
 var start=new ProcessStartInfo(path,"dedicated 127.0.0.1"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,WorkingDirectory=Path.GetDirectoryName(path)};
 start.Environment["NR_ROOM_PORT"]=port.ToString();start.Environment["NR_ROOM_COOP"]=coop?"1":"0";start.Environment["NR_ROOM_TITLE"]=suite;start.Environment["NR_ROOM_DETACH"]="0";
 if(drag){start.Environment["NR_ROOM_RACE"]="1";start.Environment["NR_ROOM_SKY"]="Storm";}
 using var p=Process.Start(start);
 try{
 var key=p.StandardOutput.ReadLine().Split(' ')[^1];
 using var host=new Client(port,key,"127.0.0.1","127.0.0.1","First"){Ranking=0};
 using var guest=new Client(port,key,"127.0.0.2","127.0.0.1","Second"){Ranking=2,Apply=true};
 using var browser=new RoomBrowser("127.0.0.2",port);
 host.Profile(Path.Combine(Path.GetTempPath(),suite+"a"));guest.Profile(Path.Combine(Path.GetTempPath(),suite+"b"));
 var a=new Pose(0,0,0,0);var b=a with{X=300};
 void Tick(int count,Pose x,Pose y){
  for(int i=0;i<count;i++){
   host.Tick(x);guest.Tick(y);browser.Tick();
   if(host.Access?.Pending.FirstOrDefault() is Applicant user){host.Ctl=new Control(Target:user.Token);host.Command(16);}
   Thread.Sleep(23);
  }
 }
 Tick(44,a,a);
 if(!browser.Matches("127.0.0.1",key)||guest.Players.Length!=2||host.World.Top==null)throw new Exception("discovery or approval");
 if(drag&&(host.Race.Rule!=(coop?0:1)||guest.World.Sky!=(coop?"":"Storm")))throw new Exception("rule isolation");
 if(play){
  if(drag){
   host.Ctl=new Control(End:b,Route:"Drag",Gates:new[]{a with{X=100},a with{X=200}}){Origin=a};
   host.Command(13);Tick(18,a,a);
   guest.Command(6);Tick(13,a,a);
   if(host.Race.Ready.Contains(guest.Id))throw new Exception("decline");
  }else{host.Command(1);Tick(14,b,a);host.Command(21);Tick(12,a,a);}
  guest.Command(5);Tick(14,a,a);host.Command(2);Tick(234,a,a);
  if(host.Race.Results.Length!=2)throw new Exception("start");
  if(drag){
   for(int i=1;i<=60;i++){
    var lead=a with{X=Math.Min(300,6*i)};var chase=a with{X=5*i};
    Tick(3,swap?chase:lead,swap?lead:chase);
   }
  }else Tick(18,swap?a:b,swap?b:a);
  Tick(48,b,b);
  if(guest.World.Top.Rows.Length!=2||guest.World.Top.Rows[0].Ms<=0)throw new Exception("timing");
 }
 var board=host.World.Top;
 Console.WriteLine("port="+port+" coop="+coop+" rank="+string.Join(",",board.Rows.Select(d=>d.Name+"/"+d.Wins+"/"+d.Count)));
 return board;
 }finally{if(!p.HasExited){p.StandardInput.Close();if(!p.WaitForExit(5000))throw new Exception("stop");}}
}
var one=Round(39831,true,false);var two=Round(39832,true,true);
var after=Round(39831,false,false);var again=Round(39832,false,false);var mode=Round(39831,false,false,true);
if(one.Server==two.Server||after.Server!=one.Server||again.Server!=two.Server||after.Rows[0].Name!="First"||again.Rows[0].Name!="Second"||!one.Rows.SequenceEqual(after.Rows)||!two.Rows.SequenceEqual(again.Rows)||mode.Server==one.Server||mode.Rows.Length!=0)throw new Exception("isolation");
Console.WriteLine("PASS two dedicated processes, opposite winners, restart, separate campaign, browser and approval");
