using System;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
partial class Room{
 volatile bool quitHost;
 volatile int liveProfile=-1;
 volatile bool locked=Environment.GetEnvironmentVariable("NR_ROOM_LOCKED")=="1";
 void ControlHost(string key){
  var pipe=new NamedPipeServerStream("NR347-room-"+Environment.ProcessId,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
  _=Task.Run(async()=>{
   using(pipe)while(!quitHost){
    try{
     await pipe.WaitForConnectionAsync();
     using var limit=new CancellationTokenSource(1500);
     byte[] request=new byte[1];
     if(await pipe.ReadAsync(request.AsMemory(),limit.Token)!=1)continue;
     if(request[0]==2){quitHost=true;return;}
     int action=request[0];
     if(action is >=3 and <=24){
      liveProfile=action-4;
     }else if(action is 46 or 47)locked=action==47;
     else if(action!=1)continue;
     var msg=JsonSerializer.SerializeToUtf8Bytes(new[]{local.ToString(),Port.ToString(),key,limitPlayers(),journey==null?"0":"1",Environment.GetEnvironmentVariable("NR_ROOM_TITLE")??"Haruna",locked?"1":"0",liveProfile.ToString(),sprint.Rule.ToString(),sprint.sky});
     await pipe.WriteAsync(msg.AsMemory(),limit.Token);
    }catch(Exception e)when(e is IOException or OperationCanceledException){}
    finally{if(pipe.IsConnected)pipe.Disconnect();}
   }
  });
  string limitPlayers()=>limit.ToString();
 }
}
