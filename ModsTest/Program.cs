using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
class ModTest {
 [STAThread] static void Main(string[] args){
  var lab=Path.Combine(Path.GetTempPath(),"NRmods-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(lab);
  void Check(bool v){if(!v)throw new Exception("Missing invariant");}
  foreach(var folder in new[]{"BepInEx/plugins/PrivateRoom","Profiles/Solo"}){
   foreach(var f in Directory.EnumerateFiles(Path.Combine(args[0],folder),"*.dll",SearchOption.AllDirectories)){
    var dest=Path.Combine(lab,Path.GetRelativePath(args[0],f));Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(f,dest);
   }
  }
  var originalFolder=new MusicFolders(Path.GetFullPath(args[0]));
  Console.WriteLine("Existing library count "+Enumerable.Range(0,9).Sum(i=>originalFolder.Tracks(i).Length));
  var music=new MusicFolders(lab);
  var wave=Path.Combine(lab,"test.wav");
  using(var s=new BinaryWriter(File.Create(wave))){s.Write("RIFF"u8);s.Write(196);s.Write("WAVEfmt "u8);s.Write(16);s.Write((short)1);s.Write((short)1);s.Write(8000);s.Write(16000);s.Write((short)2);s.Write((short)16);s.Write("data"u8);s.Write(160);s.Write(new byte[160]);}
  for(int i=0;i<MusicFolders.Scenes.Length;i++){music.Index=i;Check(new MusicFolders(lab).Index==i);Check(music.Add(i,new[]{wave,wave}).Equals((1,1,0)));}
  var original=Mods.Hash(music.Tracks(1).Single());var bytes=File.ReadAllBytes(wave);bytes[^1]=1;File.WriteAllBytes(wave,bytes);
  Check(music.Add(1,new[]{wave}).added==1&&music.Tracks(1).Length==2&&music.Tracks(1).Any(f=>Mods.Hash(f)==original));
  File.WriteAllText(wave,new string('z',66));Check(music.Add(1,new[]{wave}).rejected==1);
  Console.WriteLine("PASS Music 9 folders, persistence, collision, duplicate, malformed file");
  var swap=Path.Combine(lab,"switch");
  var target=Path.Combine(swap,"Profiles","Room","PrivateRoom");Directory.CreateDirectory(target);
  File.WriteAllText(Path.Combine(target,"NR.PrivateRoom.dll"),"fixture");
  var active=Path.Combine(swap,"BepInEx","plugins");Directory.CreateDirectory(active);File.WriteAllText(Path.Combine(active,"original"),"original");
  try{Mods.WithRoom(swap,()=>throw new ApplicationException("test"));throw new Exception("expected rollback");}catch(ApplicationException){}
  Check(File.Exists(Path.Combine(active,"original"))&&Directory.Exists(target));
  Mods.WithRoom(swap,()=>Check(Directory.Exists(Path.Combine(active,"PrivateRoom"))));
  Check(File.ReadAllText(Path.Combine(swap,"Profiles","Solo","original"))=="original");
  Console.WriteLine("PASS Room activation and rollback on failed launch");
  var mods=new Mods(lab);Console.WriteLine(lab);
  foreach(var m in mods.Rows){Console.WriteLine(m.Id+" "+m.Version+" "+string.Join(",",m.Requires));m.On=true;}
  Check(mods.Rows.Count>0&&mods.Rows.All(x=>!Mods.Own.Contains(x.Id)));
  var z=Path.Combine(lab,"Friend.zip");mods.Export(z);var other=Path.Combine(lab,"Friend");
  var list=Mods.Read(z,true,other);
  Check(list.Length==mods.Rows.Count&&Directory.GetFiles(other,"*.dll",SearchOption.AllDirectories).Length==list.Count(x=>x.Included));
  using(var bad=ZipFile.Open(Path.Combine(lab,"Bad.zip"),ZipArchiveMode.Create))bad.CreateEntry("../bad.dll");
  var evil=Path.Combine(lab,"tampered.zip");File.Copy(z,evil);using(var b=ZipFile.Open(evil,ZipArchiveMode.Update))b.CreateEntry("../evil.dll");
  try{Mods.Read(evil,true,other);throw new Exception("unsafe ZIP");}catch(IOException){}
  var fake=Path.Combine(lab,"wronghash.zip");File.Copy(z,fake);using(var b=ZipFile.Open(fake,ZipArchiveMode.Update)){using var f=b.Entries.First(x=>x.Name.EndsWith(".dll")).Open();f.WriteByte(0);}
  try{Mods.Read(fake,true,other);throw new Exception("bad hash");}catch(IOException){}
  foreach(var m in mods.Rows)m.On=m.Id=="nr.nativehud";
  mods.Apply(false,false,false);var on=new Mods(lab);Check(on.Rows.Count(x=>x.On)==1);
  var item=on.Rows.Single(x=>x.On);item.On=false;on.Apply(false,false,false);Check(new Mods(lab).Rows.All(x=>!x.On));
  new Mods(lab).Undo();Check(new Mods(lab).Rows.Single(x=>x.On).Hash==item.Hash);
  File.Copy(new Mods(lab).Rows.Single(x=>x.On).File,Path.Combine(on.Active,"dup.dll"));var dup=new Mods(lab);Check(dup.Rows.Any(m=>dup.Issue(m,false,false,false).Contains("Дубликат")));
  Console.WriteLine("PASS enable disable rollback duplicate, ZIP import, tampering and traversal");
 }
}
