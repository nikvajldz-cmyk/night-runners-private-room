using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using LocalRoom;
sealed partial class League {
 public record Account(int Balance=1000,int Starts=0,int Wins=0,int Rep=0);
 public int stake=100;
 public void ResetOffers()=>offer.Clear();
 public Account Export(string ip)=>Get(ip);
 public void Import(string[] addresses,Account[] accounts){
  var next=new Dictionary<string,Account>(book);
  for(int i=0;i<addresses.Length;i++)next[addresses[i]]=accounts[i];
  if(path!=null){
   if(File.Exists(path))File.Copy(path,path+"."+Guid.NewGuid().ToString("N")+".bak");
   File.WriteAllBytes(path+".tmp",JsonSerializer.SerializeToUtf8Bytes(next));File.Move(path+".tmp",path,true);
  }
  book=next;
 }
 public void Cycle(){if(roster.Count!=0)return;stake=stake==100?250:stake==250?500:100;offer.Clear();}
 readonly string path;
 Dictionary<string,Account> book=new();
 readonly Dictionary<string,string> keys=new();
 readonly Dictionary<string,long> last=new();
 readonly HashSet<string> offer=new();
 readonly Dictionary<string,string> roster=new();
 readonly HashSet<string> pot=new();
 public League(string file=null){
  path=file;if(path!=null&&File.Exists(path))book=JsonSerializer.Deserialize<Dictionary<string,Account>>(File.ReadAllBytes(path))??throw new InvalidDataException();
 }
 Account Get(string key)=>book.GetValueOrDefault(key)??new Account();
 public void Join(string id,string key,int cmd,long serial){
  keys[id]=key;
  if(serial<=last.GetValueOrDefault(id))return;last[id]=serial;
  if(cmd==4&&roster.Count==0&&Get(key).Balance>=stake&&!offer.Remove(id))offer.Add(id);
 }
 public void Prune(Member[] all){
  foreach(var id in keys.Keys.Where(k=>!all.Any(m=>m.Id==k)).ToArray()){keys.Remove(id);offer.Remove(id);last.Remove(id);}
 }
 public void Begin(IEnumerable<string> ids){
  Cancel();foreach(var id in ids){roster[id]=keys.GetValueOrDefault(id,id);if(offer.Contains(id))pot.Add(id);}
  offer.Clear();if(pot.Count<2)pot.Clear();
 }
 public void Cancel(){roster.Clear();pot.Clear();}
 public Score Info(string id){
  var a=Get(keys.GetValueOrDefault(id,id));return new(a.Balance,a.Starts,a.Wins,a.Rep,offer.Contains(id)||pot.Contains(id),pot.Count*stake);
 }
 public void Finish(Dictionary<string,int> results){
  if(roster.Count==0||!roster.Keys.All(results.ContainsKey))return;
  var ranked=roster.Keys.Where(i=>results[i]>=0).OrderBy(i=>results[i]).ThenBy(i=>i).ToArray();
  var winner=ranked.FirstOrDefault(pot.Contains);
  var copy=new Dictionary<string,Account>(book);
  foreach(var pair in roster){
   var a=Get(pair.Value);bool win=ranked.FirstOrDefault()==pair.Key;
   int delta=winner==null||!pot.Contains(pair.Key)?0:(pair.Key==winner?stake*pot.Count:0)-stake;
   copy[pair.Value]=new(a.Balance+delta,a.Starts+1,a.Wins+(win?1:0),a.Rep+(win?25:results[pair.Key]>=0?5:0));
  }
  if(path!=null){File.WriteAllBytes(path+".tmp",JsonSerializer.SerializeToUtf8Bytes(copy));File.Move(path+".tmp",path,true);}
  book=copy;Cancel();
 }
 public static void Test(){
  string file=Path.GetTempFileName();File.Delete(file);
  try{
   var l=new League(file);foreach(var id in new[]{"a","b","c"})l.Join(id,id,id=="c"?0:4,1);
   l.Begin(new[]{"a","b","c"});var r=new Dictionary<string,int>{{"a",500},{"b",-1},{"c",600}};
   l.Finish(r);l.Finish(r);l=new League(file);
   if(l.Info("a").Balance!=1100||l.Info("b").Balance!=900||l.Info("c").Balance!=1000||l.Info("a").Wins!=1)throw new Exception("league");
   Console.WriteLine("PASS opt-in stakes, DNF, spectator balance, persistent stats, no double payout");
  }finally{File.Delete(file);}
 }
}
