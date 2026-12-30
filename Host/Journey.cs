using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using LocalRoom;
partial class Room {
 internal Journey journey;
 internal sealed class Journey{
  public record Finish(string Event,string Route,int A,int B,int Reward,int ModelA,int ModelB,int Zone);
  public record Save(string[] Team,int Stage,string RaceId,int Balance,int[] Cars,Finish[] History=null,int Meet=0,bool Workshop=false);
  public const int Rounds=6;
  internal readonly string path;
  public Save State{get;private set;}
  public Journey(string file){
   path=file;State=File.Exists(file)?JsonSerializer.Deserialize<Save>(File.ReadAllBytes(path)):new Save(Array.Empty<string>(),0,"",0,Array.Empty<int>());
   if(State==null||State.History?.Length>Rounds||State.Stage<0||State.Stage>4||State.Team==null||State.Cars==null)throw new InvalidDataException("Invalid campaign");
  }
  void Commit(Save next){
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   using(var fs=new FileStream(path+".new",FileMode.Create,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(fs,next);fs.Flush(true);}
   File.Move(path+".new",path,true);State=next;
  }
  readonly System.Collections.Generic.Dictionary<string,long> consent=new();
  public bool Workshop(Member[] cars,Request req,Func<Member,string> identity,long now){
   if(cars.Length!=2||cars.Any(m=>m.State.Zone!=1023)||!State.Team.SequenceEqual(cars.Select(identity).OrderBy(x=>x,StringComparer.Ordinal))){consent.Clear();return false;}
   if(State.Workshop)return true;
   if(State.Balance<750)return false;
   if(req.Action==22&&cars.Any(m=>m.Id==req.Id))consent[req.Id]=now;
   if(!cars.All(m=>consent.TryGetValue(m.Id,out long t)&&now-t<30000))return false;
   Commit(State with {Balance=State.Balance-750,Workshop=true});consent.Clear();return true;
  }
  public string ServiceInfo(long now)=>State.Workshop?"Мастерская • ремонт в гараже":$"Мастерская 750 • согласны {consent.Values.Count(t=>now-t<30000)}/2";
  public string Advance(Member[] cars,Race race,Func<Member,string> identity,string route=""){
   var history=State.History??Array.Empty<Finish>();
   bool last=history.Length==Rounds;
   string hint="";
   if(cars.Length!=2)return "Ожидание напарника";
   var order=cars.OrderBy(identity,StringComparer.Ordinal).ToArray();
   var ids=order.Select(identity).ToArray();if(ids[0]==ids[1]||State.Stage>0&&!State.Team.SequenceEqual(ids))return "Другой состав команды";
   var zone=order[0].State.Zone;bool same=zone==order[1].State.Zone;
   if(same)switch(State.Stage){
    case 0 when zone==1023&&order.All(m=>m.Model>0):Commit(new Save(ids,1,"",0,order.Select(m=>m.Model).ToArray()));break;
    case 1 when zone>0&&zone<1023:Commit(State with{Stage=2,RaceId=race.EventId,Meet=zone});break;
    case 2 when zone==0&&!string.IsNullOrEmpty(race.EventId)&&race.EventId!=State.RaceId&&order.All(m=>race.Results.Any(r=>r.Id==m.Id&&r.Ms>=0)):
     if(history.Any(x=>x.Event==race.EventId)||last)break;
     if(history.Length>0&&(race.Total<1||string.IsNullOrWhiteSpace(route))){hint="Выберите маршрут с воротами";break;}
     if(history.Any(x=>x.Route==route)&&history.Select(x=>x.Route).Distinct().Count()<3){hint="Нужен новый маршрут";break;}
     if(history.Length>=3&&history.Last().Route==route){hint="Смените маршрут";break;}
     int a=race.Results.First(r=>r.Id==order[0].Id).Ms,b=race.Results.First(r=>r.Id==order[1].Id).Ms;
     int reward=500+history.Length*250+(history.Length>0&&Math.Abs((long)a-b)<3000?200:0);
     var result=new Finish(race.EventId,route,a,b,reward,order[0].Model,order[1].Model,State.Meet);
     Commit(State with{Stage=3,RaceId=race.EventId,Balance=State.Balance+reward,History=history.Append(result).ToArray(),Cars=order.Select(m=>m.Model).ToArray()});break;
    case 3 when zone==1023:Commit(State with{Stage=last?4:1,Balance=State.Balance+250});break;
   }
   int n=State.History?.Length??0;
   string task=State.Stage switch {0=>"Вместе в гараж",1=>"Вместе на парковку",2 when hint!=""=>hint,2 when n==0=>"Оба финишируйте",2 when n<3=>"Новый маршрут с воротами",2=>"Другой маршрут с воротами",3=>"Вернитесь в гараж",_=>"Чемпионат завершён"};
   return $"{n}/{Rounds}  {task}  •  {State.Balance}";
  }
 }
 string TeamId(Member m)=>peers[m.Id].port.Address.ToString()+"-"+m.Nick;
 void Service(Member[] cars,Request req,long now){
  if(journey==null)return;
  try{if(journey.Workshop(cars,req,TeamId,now))foreach(var m in cars)if(contacts.Damage(m.Id)!=0)contacts.ResetCar(m.Id);}
  catch(IOException){}catch(UnauthorizedAccessException){}
 }
 string Mission(Member[] cars,Race race){
  try{return journey?.Advance(cars,race,TeamId,route);}
  catch(IOException){return "Ошибка записи профиля";}catch(UnauthorizedAccessException){return "Нет доступа к профилю";}
 }
}
