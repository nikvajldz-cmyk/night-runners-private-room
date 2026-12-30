using System;
using System.IO;
using System.Diagnostics;
public partial class Bridge{
 Process spare;
 float retrySpare;
 void StopSpare(){
  if(spare==null)return;
  try{if(!spare.HasExited)spare.StandardInput.Close();}catch(Exception){}
  spare.Dispose();spare=null;
 }
 void SpareTick(float now){
  if(link.World==null||remote==local)return;
  if(!link.World.Prepare){StopSpare();return;}
  if(spare!=null&&!spare.HasExited||now<retrySpare)return;
  retrySpare=now+5;StopSpare();
  try{
   var path=Path.Combine(BepInEx.Paths.BepInExRootPath,"PrivateRoomHost","PrivateHost.exe");
   var psi=new ProcessStartInfo(path){WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
   psi.ArgumentList.Add("reserve");psi.ArgumentList.Add(local);psi.ArgumentList.Add(remote);
   spare=Process.Start(psi);spare.BeginOutputReadLine();spare.BeginErrorReadLine();spare.StandardInput.WriteLine(key);spare.StandardInput.Flush();
  }catch(Exception ex){StopSpare();UnityEngine.Debug.LogWarning("Reserve host "+ex.GetType().Name);}
 }
}
