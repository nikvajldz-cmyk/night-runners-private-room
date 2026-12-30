using System;
using System.IO;
using System.Text;
namespace LocalRoom;
public static class YenReceipt{
 static string FileFor(string dir,YenSlip slip){
  if(!Guid.TryParseExact(slip.Token,"N",out _)||slip.Amount is <1 or >99999999)throw new InvalidDataException();
  return Path.Combine(dir,slip.Token+".receipt");
 }
 public static bool Started(string dir,YenSlip slip)=>File.Exists(FileFor(dir,slip));
 public static bool Apply(string dir,YenSlip slip,Func<int> balance,Action<int> change){
  if(slip.Stage!=(slip.Sender?2:3))return false;
  string f=FileFor(dir,slip);int delta=slip.Sender?-slip.Amount:slip.Amount;
  string stamp=delta.ToString(System.Globalization.CultureInfo.InvariantCulture)+"|"+slip.Other;
  if(File.Exists(f))return File.ReadAllText(f)==stamp;
  int before=balance();long after=(long)before+delta;
  if(before<0||after<0||after>int.MaxValue)return false;
  Directory.CreateDirectory(dir);
  using(var fs=new FileStream(f,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   fs.Write(Encoding.UTF8.GetBytes("pending|"+stamp+"|"+before));fs.Flush(true);
  }
  change(delta);
  if(balance()!=after)return false;
  using(var fs=new FileStream(f+".done",FileMode.Create,FileAccess.Write,FileShare.None)){
   fs.Write(Encoding.UTF8.GetBytes(stamp));fs.Flush(true);
  }
  File.Move(f+".done",f,true);return true;
 }
}
