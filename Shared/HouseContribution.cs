using System;
using System.IO;
using System.Text.Json;
using System.Globalization;
namespace LocalRoom;
public record HouseContribution(string Campaign,int House,string Token,int Amount,string Seller){
 public bool Valid()=>Guid.TryParseExact(Campaign,"N",out _)&&Guid.TryParseExact(Token,"N",out _)&&House is >0 and <=11&&(4070&(1<<House))!=0&&Amount is >0 and <=99999999&&Seller is {Length:>0 and <=64};
 static string PathOf(string dir,string id,int h)=>Path.Combine(dir,id+"-home-"+h+".json");
 public void Remember(string dir){
  if(!Valid())throw new InvalidDataException();
  Directory.CreateDirectory(dir);string f=PathOf(dir,Campaign,House);
  File.WriteAllBytes(f+".new",JsonSerializer.SerializeToUtf8Bytes(this));File.Move(f+".new",f,true);
 }
 public static HouseContribution Paid(string dir,string id,int house,string seller){
  if(!Guid.TryParseExact(id,"N",out _)||house<1||house>11)return null;
  string f=PathOf(dir,id,house);if(!File.Exists(f))return null;
  var v=JsonSerializer.Deserialize<HouseContribution>(File.ReadAllBytes(f));
  if(v==null||!v.Valid()||v.Campaign!=id||v.House!=house||v.Seller!=seller)return null;
  string receipt=Path.Combine(dir,v.Token+".receipt");
  return File.Exists(receipt)&&File.ReadAllText(receipt)==(-v.Amount).ToString(CultureInfo.InvariantCulture)+"|"+seller?v:null;
 }
 public bool Claim(string dir,Func<bool> eligible,Func<bool> owned,Action issue){
  if(this!=Paid(dir,Campaign,House,Seller)||owned()||!eligible())return false;
  string marker=Path.Combine(dir,Token+".house-issued");
  if(File.Exists(marker))return false;
  using(var s=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None)){s.WriteByte(1);s.Flush(true);}
  issue();return owned();
 }
}
