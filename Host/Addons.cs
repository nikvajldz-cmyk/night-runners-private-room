using LocalRoom;
using System;
using System.Collections.Generic;
using System.Linq;
partial class Room{
 readonly Dictionary<string,(Features f,long t)> features=new();
 readonly Dictionary<string,HashSet<string>> manifests=new();
 int CheckMods(string id,string mod,long now){
  if(mod.Length!=80||peers.Count<2)return 0;
  int result=1;
  foreach(var key in peers.Keys.Where(k=>k!=id)){
   if(!features.TryGetValue(key,out var row)||now-row.t>2200||!manifests.TryGetValue(key,out var seen)||seen.Count!=row.f.Count)return 0;
   if(!seen.Contains(mod))result=Math.Max(result,seen.Any(x=>x.StartsWith(mod.Substring(0,16),StringComparison.Ordinal))?2:3);
  }
  return result;
 }
 void Register(Request r,long now){
  if(r.Options==null)return;
  foreach(var id in features.Keys.Where(i=>!peers.ContainsKey(i)).ToArray())features.Remove(id);
  foreach(var k in manifests.Keys.Where(k=>!peers.ContainsKey(k)).ToArray())manifests.Remove(k);
  if(!r.Options.Valid()){features.Remove(r.Id);manifests.Remove(r.Id);return;}
  var opt=r.Options;
  if(!features.TryGetValue(r.Id,out var old)||old.f.Count!=opt.Count||!manifests.TryGetValue(r.Id,out var entries))manifests[r.Id]=entries=new();
  if(opt.Count>0){if(entries.Count>=opt.Count&&!entries.Contains(opt.Mod))entries.Clear();entries.Add(opt.Mod);}
  features[r.Id]=(opt,now);
 }
 Match Compatible(string id){
  long now=Environment.TickCount64;
  if(!features.TryGetValue(leader,out var root)||!features.TryGetValue(id,out var row)||now-root.t>2200||now-row.t>2200)return null;
  var h=root.f;var g=row.f;
  bool vis=h.Visual&&g.Visual&&h.Tape!=""&&g.Tape==h.Tape;
  bool audio=h.Audio&&g.Audio&&h.Music!=""&&g.Music==h.Music;
  bool spec=h.Free&&h.Spec!=""&&peers.Keys.All(i=>features.TryGetValue(i,out var x)&&x.f.Spec==h.Spec&&x.f.Free&&now-x.t<2200);
  var song=audio?h.Track:null;
  if(song!=null&&!song.Pause)song=song with {Seconds=song.Seconds+(now-root.t)*.001f};
  var profile=liveProfile;
  bool directed=profile>=0&&profile<21;
  bool climate=h.Tape!=""&&h.Climate&&g.Climate&&(g.Tape==h.Tape);
  return new(vis,audio,spec,vis?(directed?profile%7:h.Preset):-1,song,climate?(directed?profile/7:weather):-1,climate?(directed?70:power):0,directed,g.Mod,CheckMods(id,g.Mod,now));
 }
}
