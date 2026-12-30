using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
sealed class MusicFolders {
 public static readonly string[] Scenes={"","Garage","Cruise","Meetspot","Race","RaceWin","RaceLoss","Loading","MainMenu"};
 public static readonly string[] Labels={"Общие треки","Гараж","Свободная езда","Парковка","Гонка","Победа","Поражение","Загрузка","Главное меню"};
 public static readonly string[] Extensions={".mp3",".ogg",".wav"};
 public readonly string Library,Settings;
 public MusicFolders(string root){
  string config=Path.Combine(root,"BepInEx","config");
  Settings=Path.Combine(config,"PrivateRoom-scene.txt");
  string folder="CustomMusic";
  foreach(string file in new[]{"nr.room.music.cfg","nr.custommusic.cfg"}){
   var path=Path.Combine(config,file);if(!File.Exists(path))continue;
   var line=File.ReadLines(path).Select(x=>x.Split('=',2)).FirstOrDefault(x=>x.Length==2&&x[0].Trim()=="MusicFolder");
   if(line!=null&&!string.IsNullOrWhiteSpace(line[1])){folder=line[1].Trim();break;}
  }
  Library=Path.GetFullPath(folder,root);
  if(Library.StartsWith(@"\\")||new DriveInfo(Path.GetPathRoot(Library)).DriveType==DriveType.Network)throw new IOException("Требуется локальная библиотека");
 }
 public int Index{
  get=>File.Exists(Settings)?Math.Max(0,Array.IndexOf(Scenes,File.ReadAllText(Settings))):0;
  set{Directory.CreateDirectory(Path.GetDirectoryName(Settings));File.WriteAllText(Settings,Scenes[value]);}
 }
 public string Folder(int index){
  var p=Path.Combine(Library,Scenes[index]);
  for(var d=new DirectoryInfo(p);d!=null;d=d.Parent)if(d.Exists&&d.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("Папка-ссылка");
  return p;
 }
 public string[] Tracks(int i){
  var dir=Folder(i);
  return !Directory.Exists(dir)?Array.Empty<string>():Directory.EnumerateFiles(dir).Where(x=>Extensions.Contains(Path.GetExtension(x).ToLowerInvariant())&&!File.GetAttributes(x).HasFlag(FileAttributes.ReparsePoint)).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
 }
 public static bool Valid(string f){
  if(!Path.IsPathFullyQualified(f)||f.StartsWith(@"\\")||f.IndexOf(':',2)>=0||!File.Exists(f)||File.GetAttributes(f).HasFlag(FileAttributes.ReparsePoint)||new DriveInfo(Path.GetPathRoot(f)).DriveType==DriveType.Network)return false;
  using var input=File.OpenRead(f);if(input.Length<44)return false;
  Span<byte> h=stackalloc byte[12];input.ReadExactly(h);
  return Path.GetExtension(f).ToLowerInvariant() switch{
   ".wav"=>h[..4].SequenceEqual("RIFF"u8)&&h[8..].SequenceEqual("WAVE"u8),
   ".ogg"=>h[..4].SequenceEqual("OggS"u8)&&h[4]==0,
   ".mp3"=>h[..3].SequenceEqual("ID3"u8)||h[0]==255&&(h[1]&224)==224,
   _=>false};
 }
 public (int added,int duplicate,int rejected) Add(int index,string[] files){
  int added=0,duplicate=0,rejected=0;
  var dir=Folder(index);var hashes=new HashSet<string>(Tracks(index).Select(Mods.Hash));
  foreach(string f in files){
   try{
    if(!Valid(f)){rejected++;continue;}
    var hash=Mods.Hash(f);if(hashes.Contains(hash)){duplicate++;continue;}
    Directory.CreateDirectory(dir);var name=Path.GetFileNameWithoutExtension(f);var ext=Path.GetExtension(f);
    var dest=Path.Combine(dir,name+ext);
    for(int k=2;File.Exists(dest);k++)dest=Path.Combine(dir,name+" ("+k+")"+ext);
    var temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".part");
    File.Copy(f,temp,false);
    try{if(Mods.Hash(temp)!=hash)throw new IOException("Файл изменился");File.Move(temp,dest,false);}finally{if(File.Exists(temp))File.Delete(temp);}
    hashes.Add(hash);added++;
   }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){rejected++;}
  }
  return (added,duplicate,rejected);
 }
}
partial class PanelRoom {
 void MusicWindow(){
  var lib=new MusicFolders(root);
  using var win=new Form{Text="Music  /  Custom Music 1.3.4",Size=new Size(870,500),MinimumSize=new Size(720,440),StartPosition=FormStartPosition.CenterParent,AllowDrop=true};
  var categories=new ListBox{Dock=DockStyle.Left,Width=220};
  var tracks=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true};
  var label=new Label{Text=lib.Library+"\nПеретащите MP3, WAV или OGG в список выбранной локации.",Dock=DockStyle.Top,Height=58,Padding=new Padding(8)};
  var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};
  win.Controls.Add(tracks);win.Controls.Add(categories);win.Controls.Add(label);win.Controls.Add(buttons);
  int Cur()=>categories.SelectedIndex;
  string[] files=Array.Empty<string>();
  void Reload(){
   files=lib.Tracks(Cur());tracks.Items.Clear();tracks.Items.AddRange(files.Select(x=>Path.GetFileName(x)).ToArray());
   win.Text="Music  /  "+MusicFolders.Labels[Cur()]+"   ·   "+files.Length+" треков";
  }
  for(int k=0;k<MusicFolders.Scenes.Length;k++)categories.Items.Add(MusicFolders.Labels[k]+"   "+MusicFolders.Scenes[k]);
  categories.SelectedIndex=lib.Index;Reload();
  categories.SelectedIndexChanged+=(_,_)=>Safe(()=>{if(Cur()>=0){lib.Index=Cur();Reload();}});
  bool busy=false;
  async void Add(string[] selected){
   if(busy)return;busy=true;win.UseWaitCursor=true;var scene=Cur();
   try{
    var result=await System.Threading.Tasks.Task.Run(()=>lib.Add(scene,selected));
    label.Text=lib.Library+"\nДобавлено "+result.added+"   ·   Повторы "+result.duplicate+"   ·   Пропущено "+result.rejected+". Изменения вступят в силу при запуске игры.";
    Reload();
   }catch(Exception e){MessageBox.Show(win,e.Message);}finally{busy=false;win.UseWaitCursor=false;}
  }
  win.FormClosing+=(_,e)=>e.Cancel=busy;
  win.DragEnter+=(_,e)=>{if(!busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  win.DragDrop+=(_,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] f)Add(f);};
  void Btn(string name,Action act){var b=new Button{Text=name,AutoSize=true,Height=32};b.Click+=(_,_)=>Safe(act);buttons.Controls.Add(b);}
  Btn("Добавить треки",()=>{using var d=new OpenFileDialog{Multiselect=true,Filter="MP3, WAV, OGG|*.mp3;*.wav;*.ogg"};if(d.ShowDialog(win)==DialogResult.OK)Add(d.FileNames);});
  Btn("Открыть папку",()=>{var dir=lib.Folder(Cur());Directory.CreateDirectory(dir);Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});});
  Btn("Обновить",Reload);
  Btn("Выбрать для комнаты",()=>{if(tracks.SelectedIndex<0)return;var file=files[tracks.SelectedIndex];digest=Mods.Hash(file);track.Text=Path.GetFileName(file);music.Checked=true;win.Close();});
  win.ShowDialog(this);
 }
}
