using System;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Security.Cryptography;
partial class Room{
 const int RankBlock=6144,RankLimit=2048;
 RankState sentTable,receivedTable;
 string sentDigest,receivedDigest,inDigest;
 byte[] rankBytes;
 byte[][] receiving;
 int expected,sendPart;
 IPAddress rankTarget;
 long rankDue;
 Move Attach(Move move,IPAddress dest){
  var table=ratings?.State;
  if(table==null)return move;
  if(table!=sentTable){
   sentTable=table;rankBytes=JsonSerializer.SerializeToUtf8Bytes(table);
   sentDigest=Convert.ToHexString(SHA256.HashData(rankBytes));
   rankTarget=null;
  }
  if(rankBytes.Length<12000)return move with{Table=table};
  if(!dest.Equals(rankTarget)){rankTarget=dest;sendPart=0;rankDue=0;}
  return move with{Digest=sentDigest};
 }
 void PumpTable(long now){
  if(rankTarget==null||now<rankDue||(!rankTarget.Equals(reserve)&&!rankTarget.Equals(destination)))return;
  int count=(rankBytes.Length+RankBlock-1)/RankBlock;
  if(count>RankLimit||sendPart>=count)return;
  rankDue=now+220;
  SendMove(rankTarget,JsonSerializer.SerializeToUtf8Bytes(new Move(key,Guid.NewGuid().ToString("N"),"part",Digest:sentDigest,Index:sendPart,Total:count,Block:rankBytes.AsSpan(sendPart*RankBlock,Math.Min(RankBlock,rankBytes.Length-sendPart*RankBlock)).ToArray())));
 }
 bool ReadTable(IPAddress from,ref Move m){
  if(m.Kind=="next"){
   if(from.Equals(rankTarget)&&m.Digest==sentDigest&&m.Index>=0&&m.Index<=sendPart+1&&m.Index<=RankLimit){
    sendPart=m.Index;rankDue=Environment.TickCount64+15;
   }
   return false;
  }
  if(m.Digest==null)return m.Kind!="part";
  if(!from.Equals(upstream)||m.Digest.Length!=64||m.Digest.Any(c=>!Uri.IsHexDigit(c)))return false;
  string digest=m.Digest;
  if(m.Kind!="part"){
   if(m.Kind is not ("offer" or "checkpoint"))return false;
   if(receivedDigest==digest){m=m with{Table=receivedTable};return true;}
   SendMove(from,JsonSerializer.SerializeToUtf8Bytes(new Move(key,m.Id,"next",Digest:digest,Index:inDigest==digest?expected:0)));
   return false;
  }
  if(m.Total is <1 or >RankLimit||m.Index<0||m.Index>=m.Total||m.Block is not {Length:>0 and <=RankBlock}||m.Index<m.Total-1&&m.Block.Length!=RankBlock)return false;
  if(inDigest!=digest){receiving=new byte[m.Total][];expected=0;inDigest=digest;}
  if(m.Total!=receiving.Length)return false;
  if(m.Index==expected){
   receiving[expected++]=m.Block;
   if(expected==m.Total){
    byte[] payload=receiving.SelectMany(x=>x).ToArray();
    expected=0;
    if(Convert.ToHexString(SHA256.HashData(payload))!=digest)return false;
    RankState table;try{table=JsonSerializer.Deserialize<RankState>(payload);}catch(JsonException){return false;}
    if(!Ratings.Valid(table))return false;
    receivedTable=table;receivedDigest=digest;expected=m.Total;Array.Clear(receiving);
   }
  }
  SendMove(from,JsonSerializer.SerializeToUtf8Bytes(new Move(key,m.Id,"next",Digest:digest,Index:expected)));
  return false;
 }
}
