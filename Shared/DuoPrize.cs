using System;
using System.IO;
namespace LocalRoom;
public static class DuoPrize{
 public static int New(int before,int after,bool won,bool finish)=>won&&finish&&before>=0&&before<=7&&after>=0&&after<=7?after&~before:0;
 public static bool Issue(string dir,string campaign,int team,int reward,Func<int> read,Action<int> write){
  if(!Guid.TryParseExact(campaign,"N",out _)||team is <1 or >13||reward is not (1 or 2 or 4))return false;
  Directory.CreateDirectory(dir);
  var path=Path.Combine(dir,campaign+"-"+team+"-"+reward+".receipt");
  if(File.Exists(path)||(read()&reward)!=0)return false;
  using(var fs=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){fs.WriteByte(1);fs.Flush(true);}
  write(reward);if((read()&reward)==0)return false;
  File.AppendAllText(path,"confirmed");return true;
 }
}
