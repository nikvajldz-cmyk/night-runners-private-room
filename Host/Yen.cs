using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using LocalRoom;
partial class Room{
 internal sealed class YenBank{
  public record Entry(string Token,string From,string To,string A,string B,int Amount,int Stage);
  readonly string path;
  Dictionary<string,Entry> rows=new();
  public YenBank(string file=null){path=file;if(file!=null&&File.Exists(file))rows=JsonSerializer.Deserialize<Dictionary<string,Entry>>(File.ReadAllBytes(file))??throw new InvalidDataException();}
  public bool Settled(string key,string from,string to,int amount)=>rows.TryGetValue(key,out var r)&&r.Stage==4&&r.Amount==amount&&r.From==from&&r.To==to;
  public Entry Find(string user)=>rows.Values.FirstOrDefault(x=>x.Stage<4&&(x.From==user||x.To==user));
  void Commit(Entry item){
   var next=new Dictionary<string,Entry>(rows){[item.Token]=item};
   if(path!=null){
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    using(var fs=new FileStream(path+".new",FileMode.Create,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(fs,next);fs.Flush(true);}
    File.Move(path+".new",path,true);
   }
   rows=next;
  }
  public string Apply(int action,string token,string who,string dest,string nick,string other,int amount){
   if(!Guid.TryParseExact(token,"N",out _))return "Некорректный номер";
   if(action==23){
    if(rows.ContainsKey(token))return null;
    if(dest==null||dest==who||amount<1||amount>99999999)return "Проверьте адресата и сумму";
    if(Find(who)!=null||Find(dest)!=null)return "Уже есть незавершённый перевод";
    Commit(new(token,who,dest,nick,other,amount,1));return null;
   }
   if(!rows.TryGetValue(token,out var e)||who!=e.From&&who!=e.To)return "Перевод не найден";
   int stage=action switch{
    24 when who==e.To&&e.Stage==1=>2,
    25 when who==e.From&&e.Stage==2=>3,
    26 when who==e.To&&e.Stage==3=>4,
    27 when e.Stage==1||e.Stage==2&&who==e.From=>5,
    _=>e.Stage};
   if(stage!=e.Stage)Commit(e with{Stage=stage});
   return null;
  }
 }
 internal YenBank bank=new();
 readonly Dictionary<string,long> paySeq=new();
 readonly Dictionary<string,string> payErrors=new();
 string Wallet(string id)=>peers[id].port.Address+"/"+peers[id].nick;
 void PaymentCommand(Request r){
  if(journey==null||r.Action<23||r.Action>27||r.Serial<=paySeq.GetValueOrDefault(r.Id)||r.Ctl==null)return;
  foreach(var old in paySeq.Keys.Where(x=>!peers.ContainsKey(x)).ToArray()){paySeq.Remove(old);payErrors.Remove(old);}
  paySeq[r.Id]=r.Serial;
  string target=r.Ctl.Target;bool live=target!=null&&peers.ContainsKey(target);
  try{payErrors[r.Id]=bank.Apply(r.Action,r.Ctl.Ticket,Wallet(r.Id),live?Wallet(target):null,peers[r.Id].nick,live?peers[target].nick:null,r.Ctl.Yen);}
  catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){payErrors[r.Id]="Ошибка записи на хосте. Повторите подтверждение.";}
 }
 YenSlip Slip(string id){
  string account=Wallet(id);var e=bank.Find(account);if(e==null)return null;
  bool sender=e.From==account;
  return new(e.Token,sender?e.B:e.A,e.Amount,sender,e.Stage,peers.Keys.Any(x=>Wallet(x)==(sender?e.To:e.From)));
 }
}
