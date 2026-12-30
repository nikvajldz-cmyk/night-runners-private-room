using System;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Diagnostics;
using System.Threading;
partial class PanelRoom{
 bool independent;
 static string[] Contact(Process proc,string command,byte op=1){
  using var c=new NamedPipeClientStream(".","NR347-room-"+proc.Id,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
  c.Connect(1000);
  c.WriteByte(command=="stop"?(byte)2:op);c.Flush();
  if(command=="stop")return null;
  using var limit=new CancellationTokenSource(1500);
  return JsonSerializer.DeserializeAsync<string[]>(c,cancellationToken:limit.Token).AsTask().GetAwaiter().GetResult();
 }
 void Attach(){
  foreach(var p in Process.GetProcessesByName("PrivateHost")){
   try{
    if(server!=null||p.HasExited||!string.Equals(p.MainModule.FileName,Path.Combine(AppContext.BaseDirectory,"PrivateHost.exe"),StringComparison.OrdinalIgnoreCase))continue;
    var s=Contact(p,"status");
    if(s?.Length is not (8 or 10)||!int.TryParse(s[1],out int udp)||!int.TryParse(s[3],out int size)||s[2].Length!=12)continue;
    accessMode.SelectedIndex=s[6]=="1"?1:0;
    if(int.TryParse(s[7],out int style)&&style is >=0 and <21){if(tape.Visible)tape.Checked=true;preset.SelectedIndex=style%7;climate.SelectedIndex=style/7;mode.SelectedIndex=1;}else mode.SelectedIndex=0;
    role.SelectedIndex=2;coop.SelectedIndex=int.Parse(s[4]);title.Text=s[5];
    if(!ip.Items.Contains(s[0]))ip.Items.Add(s[0]);ip.SelectedItem=s[0];host.Text=s[0];port.Value=udp;cap.Value=size;code.Text=s[2];
    server=p;independent=true;
    if(s.Length==10){raceRule.SelectedIndex=Math.Clamp(int.Parse(s[8]),0,2);sky.SelectedIndex=Math.Max(0,Array.IndexOf(new[]{"","Clear","Cloudy","Overcast","Rain","Storm"},s[9]));}
    sky.Enabled=raceRule.Enabled=false;
    host.Enabled=role.Enabled=coop.Enabled=title.Enabled=ip.Enabled=port.Enabled=cap.Enabled=code.Enabled=false;
    Say("Выделенный сервер работает • "+s[0]+" UDP "+udp);return;
   }catch(Exception e)when(e is IOException or TimeoutException or OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception){}
   finally{if(server!=p)p.Dispose();}
  }
 }
}
