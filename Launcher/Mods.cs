using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.IO.Compression;
using System.Text.Json;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;

record ModInfo(string Id,string Name,string Version,string[] Requires,string[] Conflicts,string Hash,string Source,string File,string Origin){
 public bool On;
 public string Key=>Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Id.ToLowerInvariant())))[..16];
 public string Stamp=>Key+Hash;
}
sealed class Mods {
 public readonly List<ModInfo> Rows=new();
 public readonly string Active,Home,Root;
 public string Previous=>Path.Combine(Home,"previous");
 public static readonly HashSet<string> Own=new(StringComparer.OrdinalIgnoreCase){"nr.room.spec","nr.room.music","nr.room.tape","nr.privateroom"};
 const string Site="https://github.com/nikvajldz-cmyk/";
 public static readonly Dictionary<string,string> Allowed=new(){
 ["484299BE9846311D5B42B3D19043822C15322EC4524C3AD36A7FD8946F208C0B"]="NR.DriveView.dll",
 ["36B774676171F62497A5E783642F431E1D291B437FB820B2A9DA4DD378D45D8D"]="NR.GameLogicOptimizer.dll",
 ["C279CFE7FF12C66DB4F3E6E5EF7ABD98A202AB8712267B3A94B577D61B92FC64"]="NR.NativeHud.dll",
 ["F1085422E5ECF312AB37B2E12B426F498E430DFA1E84A6862725093591ACBBC9"]="NR.RenderOptimizer.dll",
 };
 static string Source(string id)=>id switch{"nr.custommusic"=>Site+"night-runners-custom-music",_=>id.StartsWith("nr.")?Site:""};
 static void Guard(string path){
  for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)if(d.Exists&&d.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("Ссылка: "+path);
 }
 static IEnumerable<string> Files(string dir){
  Guard(dir);if(!Directory.Exists(dir))yield break;
  foreach(var f in Directory.EnumerateFileSystemEntries(dir)){
   var a=File.GetAttributes(f);if(a.HasFlag(FileAttributes.ReparsePoint))throw new IOException("Ссылка: "+f);
   if(a.HasFlag(FileAttributes.Directory)){foreach(var x in Files(f))yield return x;}else yield return f;
  }
 }
 public static string Hash(string file){using var f=File.OpenRead(file);return Convert.ToHexString(SHA256.HashData(f));}
 static IEnumerable<ModInfo> Inspect(string file,string origin){
  using var stream=File.OpenRead(file);using var pe=new PEReader(stream);
  if(!pe.HasMetadata)yield break;
  var md=pe.GetMetadataReader();
  if(!md.IsAssembly||new[]{"NR.PrivateRoom","NR.RoomMusic","NR.RoomTape","NR.RoomSpec","RoomWire"}.Contains(md.GetString(md.GetAssemblyDefinition().Name),StringComparer.OrdinalIgnoreCase))yield break;
  foreach(var handle in md.TypeDefinitions){
   var type=md.GetTypeDefinition(handle);string id="",name="",version="";List<string> deps=new(),bad=new();
   foreach(var h in type.GetCustomAttributes()){
    var a=md.GetCustomAttribute(h);if(a.Constructor.Kind!=HandleKind.MemberReference)continue;
    var ctor=md.GetMemberReference((MemberReferenceHandle)a.Constructor);
    if(ctor.Parent.Kind!=HandleKind.TypeReference)continue;
    var t=md.GetTypeReference((TypeReferenceHandle)ctor.Parent);
    if(md.GetString(t.Namespace)!="BepInEx")continue;
    var b=md.GetBlobReader(a.Value);if(b.ReadUInt16()!=1)continue;
    switch(md.GetString(t.Name)){
     case "BepInPlugin": id=b.ReadSerializedString();name=b.ReadSerializedString();version=b.ReadSerializedString();break;
     case "BepInDependency":
      var key=b.ReadSerializedString();var sig=md.GetBlobReader(ctor.Signature);sig.ReadSignatureHeader();int n=sig.ReadCompressedInteger();sig.ReadSignatureTypeCode();sig.ReadSignatureTypeCode();
      if(n==2&&sig.ReadSignatureTypeCode()==SignatureTypeCode.String)deps.Add(key+">="+b.ReadSerializedString());
      else deps.Add((n==2&&b.ReadInt32()==2?"?":"")+key);break;
     case "BepInIncompatibility":bad.Add(b.ReadSerializedString());break;
    }
   }
   if(!string.IsNullOrWhiteSpace(id)&&!Own.Contains(id)&&!deps.Any(d=>Own.Contains(d.TrimStart('?').Split('>')[0])))yield return new(id,name,version,deps.ToArray(),bad.ToArray(),Hash(file),Source(id),file,origin);
  }
 }
 public Mods(string root){
  Root=root;Home=Path.Combine(root,"Profiles","PrivateRoomMods");Guard(Home);
  var plugins=Path.Combine(root,"BepInEx","plugins");var room=Path.Combine(root,"Profiles","Room","PrivateRoom","NR.PrivateRoom.dll");
  Active=File.Exists(room)?Path.GetDirectoryName(Path.GetDirectoryName(room)):plugins;
  Scan(Active,"Room",true);
  Scan(Active==plugins?Path.Combine(root,"Profiles","Solo"):plugins,"Solo",false);
  Scan(Path.Combine(Home,"library"),"Пакет",false);
  Scan(Previous,"Резерв",false);
  if(Directory.Exists(Home))foreach(var d in Directory.GetDirectories(Home,"archive-*"))Scan(d,"Архив",false);
 }
 void Scan(string folder,string label,bool active){
  foreach(var file in Files(folder).Where(x=>x.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))){
   try{
    foreach(var m in Inspect(file,label)){
     if(!active&&Rows.Any(x=>x.Hash==m.Hash&&x.Id==m.Id))continue;
     m.On=active;Rows.Add(m);
    }
   }catch(BadImageFormatException){if(active)throw new IOException("Некорректная DLL: "+file);}
  }
 }
 public string Issue(ModInfo m,bool tape,bool spec,bool music){
  if(!m.On)return "";
  var all=Rows.Where(x=>x.On).ToList();
  if(all.Count(x=>string.Equals(x.Id,m.Id,StringComparison.OrdinalIgnoreCase))>1)return "Дубликат GUID";
  if((m.Id=="nr.custommusic"&&music)||(m.Id=="nr.anyspec"&&spec)||(tape&&(m.Id is "nr.nighttape.studio" or "nr.driveview")))return "Конфликт со встроенным модулем";
  if(m.Id=="nr.custommusic")return "Используйте встроенный Custom Music";
  if(m.Id=="nr.anyspec")return "Используйте сетевой AnySpec";
  foreach(var d in m.Requires.Where(x=>!x.StartsWith("?"))){
   var parts=d.Split(">=");var target=all.Find(x=>x.Id==parts[0]);
   if(target==null||parts.Length>1&&(!Version.TryParse(target.Version,out var v)||!Version.TryParse(parts[1],out var min)||v<min))return "Нужен "+d;
  }
  if(all.Any(x=>m.Conflicts.Contains(x.Id)))return "Конфликт GUID";
  if(Rows.Any(x=>x.File==m.File&&!x.On))return "Одна DLL — общая галочка";
  return "";
 }
 static void Idle(){if(Process.GetProcessesByName("NIGHT-RUNNERS PRIVATE ALPHA").Length!=0)throw new IOException("Сначала закройте игру");}
 public static void WithRoom(string root,Action launch){
  Idle();
  var active=Path.Combine(root,"BepInEx","plugins");
  var room=Path.Combine(root,"Profiles","Room");var solo=Path.Combine(root,"Profiles","Solo");
  foreach(var d in new[]{active,room,solo})Guard(d);
  bool Has(string dir)=>File.Exists(Path.Combine(dir,"PrivateRoom","NR.PrivateRoom.dll"));
  if(Has(active)&&Has(room))throw new IOException("Найдены два профиля Room. Уберите дубликат в резерв.");
  if(Has(active)){launch();return;}
  if(!Has(room)||Directory.Exists(solo)||!Directory.Exists(active))throw new IOException("Конфликт профилей Room и Solo");
  Directory.Move(active,solo);
  try{Directory.Move(room,active);}catch{Directory.Move(solo,active);throw;}
  try{launch();}catch{Directory.Move(active,room);Directory.Move(solo,active);throw;}
 }
 public void Apply(bool tape,bool spec,bool music){
  Idle();if(!File.Exists(Path.Combine(Active,"PrivateRoom","NR.PrivateRoom.dll")))throw new IOException("Профиль Room не найден");
  foreach(var m in Rows){var why=Issue(m,tape,spec,music);if(why!="")throw new IOException(m.Name+": "+why);if(Hash(m.File)!=m.Hash)throw new IOException("Состав изменён. Откройте Mods заново.");}
  Directory.CreateDirectory(Home);var tmp=Path.Combine(Home,Guid.NewGuid().ToString("N"));
  void Copy(string f,string rel){
   var to=Path.Combine(tmp,rel);Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(f,to,false);
   if(Hash(to)!=Hash(f))throw new IOException("Ошибка копирования");
  }
  foreach(var f in Files(Active))if(!Rows.Any(x=>x.File==f&&!x.On))Copy(f,Path.GetRelativePath(Active,f));
  foreach(var m in Rows.Where(x=>x.On&&x.Origin!="Room").DistinctBy(x=>x.File)){
   var folder=Path.Combine("RoomExtras",m.Hash);
   Copy(m.File,Path.Combine(folder,Path.GetFileName(m.File)));
   var data=Path.Combine(Path.GetDirectoryName(m.File),"names.json");
   if(m.Id=="nr.realnames.338"&&File.Exists(data)&&!File.GetAttributes(data).HasFlag(FileAttributes.ReparsePoint))Copy(data,Path.Combine(folder,"names.json"));
  }
  Idle();if(Directory.Exists(Previous))Directory.Move(Previous,Path.Combine(Home,"archive-"+Guid.NewGuid().ToString("N")));
  Directory.Move(Active,Previous);
  try{Directory.Move(tmp,Active);}catch{Directory.Move(Previous,Active);throw;}
 }
 public void Undo(){
  Idle();if(!Directory.Exists(Previous))throw new IOException("Нет предыдущего профиля");
  Guard(Previous);var back=Path.Combine(Home,Guid.NewGuid().ToString("N"));
  Directory.Move(Active,back);try{Directory.Move(Previous,Active);}catch{Directory.Move(back,Active);throw;}
  Directory.Move(back,Previous);
 }
 public record Item(string Id,string Version,string Hash,string Source,bool Included);
 public void Export(string path){
  var selected=Rows.Where(x=>x.On).ToArray();
  if(selected.GroupBy(x=>x.Id,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new IOException("Дубликат GUID");
  if(selected.Any(m=>System.Text.RegularExpressions.Regex.IsMatch(m.Id,@"(?:[0-9]{1,3}\.){3}[0-9]{1,3}")||!System.Text.RegularExpressions.Regex.IsMatch(m.Id,@"^[a-zA-Z0-9_.-]{1,128}$")||!Version.TryParse(m.Version,out _)))throw new IOException("Проверьте GUID и версию");
  var list=selected.Select(m=>new Item(m.Id,m.Version,m.Hash,m.Source,Allowed.ContainsKey(m.Hash))).ToArray();
  if(list.Length==0)throw new IOException("Нет выбранных модов");
  using var stream=new FileStream(path,FileMode.CreateNew);using var z=new ZipArchive(stream,ZipArchiveMode.Create);
  using(var dst=z.CreateEntry("manifest.json").Open())JsonSerializer.Serialize(dst,list);
  foreach(var h in list.Where(x=>x.Included).Select(x=>x.Hash).Distinct()){
   var data=File.ReadAllBytes(Rows.First(x=>x.Hash==h).File);
   if(Convert.ToHexString(SHA256.HashData(data))!=h)throw new IOException("Файл изменился");
   using var dst=z.CreateEntry(h+".dll").Open();dst.Write(data);
  }
  if(list.Any(x=>x.Included&&x.Id=="nr.custommusic")){
   using var dst=z.CreateEntry("CustomMusic-MIT.txt").Open();using var lic=typeof(Mods).Assembly.GetManifestResourceStream("MusicLicense");lic.CopyTo(dst);
  }
 }
 public static Item[] Read(string path,bool import,string home){
  if(new FileInfo(path).Length>67108864)throw new IOException("ZIP > 64 МБ");
  using var z=ZipFile.OpenRead(path);
  if(z.Entries.Count>256||z.Entries.Select(x=>x.FullName).Distinct().Count()!=z.Entries.Count||z.Entries.Sum(x=>x.Length)>67108864)throw new IOException("Недопустимый ZIP");
  byte[] Bytes(ZipArchiveEntry e,int limit){
   if(e==null||e.Length>limit)throw new IOException("Недопустимая запись");using var s=e.Open();byte[] b=new byte[(int)e.Length];s.ReadExactly(b);if(s.ReadByte()!=-1)throw new IOException("Размер");return b;
  }
  var rows=JsonSerializer.Deserialize<Item[]>(Bytes(z.GetEntry("manifest.json"),524288));
  if(rows==null||rows.Length>512||rows.Any(x=>x==null||Own.Contains(x.Id)||!FeaturesHash(x.Hash)))throw new IOException("Манифест");
  foreach(var e in z.Entries)if(e.FullName!="manifest.json"&&e.FullName!="CustomMusic-MIT.txt"&&!rows.Any(x=>x.Included&&x.Hash+".dll"==e.FullName))throw new IOException("Лишний путь в ZIP");
  var staged=new Dictionary<string,byte[]>();
  foreach(var x in rows.Where(x=>x.Included)){
   if(!Allowed.ContainsKey(x.Hash))throw new IOException("Неизвестная сборка");
   var data=Bytes(z.GetEntry(x.Hash+".dll"),16777216);
   if(Convert.ToHexString(SHA256.HashData(data))!=x.Hash)throw new IOException("SHA-256");
   staged[x.Hash]=data;
  }
  if(import)foreach(var pair in staged){
   var dir=Path.Combine(home,"library",pair.Key);Guard(dir);Directory.CreateDirectory(dir);
   var file=Path.Combine(dir,Allowed[pair.Key]);
   if(File.Exists(file)&&Hash(file)==pair.Key)continue;
   using var dst=new FileStream(file,FileMode.CreateNew);dst.Write(pair.Value);
  }
  return rows;
 }
 static bool FeaturesHash(string h)=>h!=null&&h.Length==64&&h.All(Uri.IsHexDigit);
}
partial class PanelRoom {
 string inventory="";
 void ModsWindow(){
  using var win=new Form{Text="Mods   /   Private Room · 3.4.7",Size=new Size(1140,600),MinimumSize=new Size(760,440),StartPosition=FormStartPosition.CenterParent};
  var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,BackgroundColor=Color.White,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells};
  grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize;grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="Вкл при следующем запуске",Width=112});
  foreach(var (title,width) in new[]{("Плагин",185),("Версия",75),("Источник",80),("Работа в игре",205),("Партнёр",157),("Зависимости",170),("В ZIP",85),("SHA-256",160)}){
   grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=title,Width=width,ReadOnly=true});
  }
  var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,Padding=new Padding(5)};
  var hint=new Label{Text="Галочка выбирает мод для профиля Room. Факт работы проверяется в игре. Solo остаётся без изменений.\nСравнение с ZIP или с последней сессией. В сеть отправляются только отпечатки включённых модов.",Dock=DockStyle.Top,Height=59,Padding=new Padding(9)};
  win.Controls.Add(grid);win.Controls.Add(hint);win.Controls.Add(bar);
  Mods data=null;Mods.Item[] peer=null;bool refresh=false;
  void Guarded(Action a){try{a();}catch(Exception ex){MessageBox.Show(win,ex.Message,"Mods");}}
  void Status(){
   var path=Path.Combine(root,"BepInEx","config","PrivateRoom-match.txt");
   var result=Path.Combine(root,"BepInEx","config","PrivateRoom-loaded.txt");
   var loaded=File.Exists(result)?File.ReadAllLines(result):Array.Empty<string>();
   var last=File.Exists(path)?File.ReadAllLines(path):Array.Empty<string>();
   foreach(DataGridViewRow r in grid.Rows){
    var m=(ModInfo)r.Tag;var issue=data.Issue(m,tape.Checked,spec.Checked,music.Checked);
    r.Cells[4].Value=issue!=""?issue:m.On?(m.Origin=="Room"?(loaded.Contains(m.Stamp)?"Загружен ранее":"Включён"):"К включению")+" · не проверен":"Отключён";
    r.Cells[4].Style.ForeColor=issue!=""?Color.Firebrick:m.On?Color.DarkSlateBlue:Color.Gray;
    var mark=last.LastOrDefault(x=>x.StartsWith(m.Stamp+" "))?.Split(' ').Last();
    r.Cells[5].Value=peer!=null?(peer.Any(x=>x.Hash==m.Hash)?"SHA совпадает":peer.Any(x=>x.Id==m.Id)?"Другая сборка":"Отсутствует"):mark switch{"1"=>"SHA совпадает","2"=>"Другая сборка","3"=>"Отсутствует",_=>"Нет данных"};
   }
  }
  void LoadMods(){
   refresh=true;try{
    data=new Mods(root);grid.Rows.Clear();
    foreach(var m in data.Rows){
     int i=grid.Rows.Add(m.On,m.Name,m.Version,m.Origin,"","",string.Join(", ",m.Requires.Concat(m.Conflicts.Select(x=>"!"+x))),Mods.Allowed.ContainsKey(m.Hash)?"DLL":"Список",m.Hash);
     grid.Rows[i].Tag=m;grid.Rows[i].Cells[1].ToolTipText=m.Id+" — "+m.File;
    }
    Status();
   }finally{refresh=false;}
  }
  grid.CurrentCellDirtyStateChanged+=(_,_)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
  grid.CellValueChanged+=(_,e)=>{if(!refresh&&e.RowIndex>=0&&e.ColumnIndex==0){var r=grid.Rows[e.RowIndex];((ModInfo)r.Tag).On=(bool)r.Cells[0].Value;Guarded(Status);}};
  void Btn(string text,Action a){var b=new Button{AutoSize=true,Text=text,Height=32};b.Click+=(_,_)=>Guarded(a);bar.Controls.Add(b);}
  Btn("Применить",()=>{data.Apply(tape.Checked,spec.Checked,music.Checked);LoadMods();});
  Btn("Откат",()=>{data.Undo();LoadMods();});
  Btn("Экспорт пакета модов",()=>{using var d=new SaveFileDialog{Filter="ZIP|*.zip",FileName="FriendMods.zip"};if(d.ShowDialog(win)==DialogResult.OK){data.Export(d.FileName);MessageBox.Show(win,"Готово. В ZIP попали только разрешённые DLL и манифест.");}});
  void Open(bool import){using var d=new OpenFileDialog{Filter="ZIP|*.zip"};if(d.ShowDialog(win)!=DialogResult.OK)return;peer=Mods.Read(d.FileName,import,data.Home);if(import)LoadMods();else Status();MessageBox.Show(win,"В пакете "+peer.Length+". Отсутствуют здесь: "+string.Join(", ",peer.Where(x=>!data.Rows.Any(y=>x.Hash==y.Hash)).Select(x=>x.Id)));}
  Btn("Сравнить ZIP",()=>Open(false));Btn("Импорт в библиотеку",()=>Open(true));Btn("Обновить",LoadMods);
  LoadMods();win.ShowDialog(this);
 }
}