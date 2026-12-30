using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
public sealed class RoomPluginReport:MonoBehaviour {
 public RoomPluginReport(IntPtr p):base(p){}
 bool done;
 public void Update(){
  if(done||Time.realtimeSinceStartup<3||IL2CPPChainloader.Instance==null)return;
  done=true;
  try{
   var report=IL2CPPChainloader.Instance.Plugins.Where(p=>p.Value.Instance!=null&&!p.Key.StartsWith("nr.room.")&&p.Key!="nr.privateroom")
    .Select(p=>{
      var path=p.Value.Instance.GetType().Assembly.Location;
      if(!File.Exists(path))return "";
      using var f=File.OpenRead(path);using var sha=SHA256.Create();
      return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(p.Key.ToLowerInvariant()))).Substring(0,16)+Convert.ToHexString(sha.ComputeHash(f));
    }).Where(x=>x.Length==80).ToArray();
   var file=Path.Combine(Paths.ConfigPath,"PrivateRoom-loaded.txt");
   File.WriteAllLines(file,report);
   Bridge.modKeys=Bridge.modKeys.Intersect(report).ToArray();
  }catch(Exception e){Bridge.modKeys=Array.Empty<string>();Debug.LogWarning("Private Room inventory: "+e.GetType().Name);}
 }
}
