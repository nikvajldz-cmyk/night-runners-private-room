using System;
using System.Net;
using System.Linq;
using System.Threading;
using LocalRoom;
partial class Room{
 bool automatic;
 long selectedAt;
 void Elect(long now){
  var candidates=peers.Values.Where(p=>!p.port.Address.Equals(local)&&Trusted(p.port.Address)&&now-p.time<2500).Select(p=>p.port.Address).OrderBy(ip=>ip.ToString(),StringComparer.Ordinal).ToArray();
  if(reserve!=null&&candidates.Contains(reserve)&&(now-selectedAt<9000||now-checkedAt<3000))return;
  var next=candidates.FirstOrDefault(x=>!x.Equals(reserve))??candidates.FirstOrDefault();
  if(!Equals(next,reserve)){reserve=next;checkedAt=0;checkId="";}
  selectedAt=now;due=now+150;
 }
 static void RunSpare(string address,string original){
  string code=Console.ReadLine()??"";
  if(code.Length!=12||!code.All(Uri.IsHexDigit)||address==original)throw new ArgumentException();
  using var room=new Room(RoomLogin.Port,code,address,original){automatic=true,upstream=IPAddress.Parse(original)};
  room.ratings=new Ratings(System.IO.Path.Combine(AppContext.BaseDirectory,"Rankings"),"standby|"+room.Port);room.sprint.league=new League();var stop=System.Threading.Tasks.Task.Run(()=>Console.ReadLine());
  while(!stop.IsCompleted){try{room.Pump();}catch(System.Net.Sockets.SocketException){}Thread.Sleep(10);}
 }
}

