using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Web.Script.Serialization;

class PatchSpec { public string Name; public int Offset; public byte[] Original; public PatchSpec(string n,int o,byte[] b){Name=n;Offset=o;Original=b;} }
class Options { public int Mode; public bool NoTax,NoHeat,Supply; public int Swords=10; }
static class Engine {
 public const string OriginalHash="778b47ffe6b49be8d00624508bde8a8bb88e5ec81e7b3ea9e4a1d0d5497cf6b1";
 public static readonly string Home=AppDomain.CurrentDomain.BaseDirectory;
 public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=67108864,RecursionLimit=256};}
 public static string Hash(byte[] b){using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
 public static bool Running(){return Process.GetProcessesByName("ForgeTax").Length>0;}
 public static void Stopped(){if(Running())throw new Exception("请先在游戏菜单中保存并退出 ForgeTax，再执行写入或恢复。");}
 static byte[] IntCode(int n){return new byte[]{0x20}.Concat(BitConverter.GetBytes(n)).Concat(new byte[]{0x2a}).ToArray();}
 static byte[] Ctor(int outcome){var b=new List<byte>();for(int i=0;i<5;i++){b.Add(2);if(i==outcome){b.Add(0x20);b.AddRange(BitConverter.GetBytes(1000));}else b.Add(0x16);b.Add(0x7d);b.AddRange(BitConverter.GetBytes(Specs.Fields[i]));}b.Add(0x2a);return b.ToArray();}
 // Preserve the original ticket draw; convert destruction to Hold before returning.
 static byte[] NoBreak(){return Specs.All[1].Original.Take(14).Concat(new byte[]{0x16,0x0a,0x16,0x0b,0x2b,0x19,0x06,0x02,0x07,0x28,0x47,0x01,0x00,0x06,0x58,0x0a,0x03,0x06,0x2f,0x07,0x07,0x2d,0x02,0x18,0x2a,0x07,0x2a,0x07,0x17,0x58,0x0b,0x07,0x1b,0x32,0xe3,0x1a,0x2a}).ToArray();}
 static byte[] Pad(PatchSpec s,byte[] b){if(b.Length>s.Original.Length)throw new Exception("补丁长度错误");var r=new byte[s.Original.Length];Buffer.BlockCopy(b,0,r,0,b.Length);r[r.Length-1]=0x2a;return r;}
 public static byte[] Region(PatchSpec s,Options o){
  if(s.Name==".ctor" && (o.Mode==1||o.Mode==2))return Pad(s,Ctor(o.Mode==1?3:4));
  if(s.Name=="Roll"&&o.Mode==3)return Pad(s,NoBreak());
  if(s.Name=="get_Quota"&&o.NoTax)return Pad(s,new byte[]{0x16,0x6c,0x2a});
  if(s.Name=="get_NoHeatingRequired"&&o.NoHeat)return Pad(s,new byte[]{0x17,0x2a});
  if(s.Name=="get_SwordSupply"&&o.Supply)return Pad(s,IntCode(o.Swords));
  return s.Original;
 }
 public static byte[] Build(byte[] original,Options o){if(Hash(original)!=OriginalHash)throw new Exception("原版校验不符");var b=(byte[])original.Clone();foreach(var s in Specs.All)Buffer.BlockCopy(Region(s,o),0,b,s.Offset,s.Original.Length);return b;}
 public static Options Inspect(byte[] current,out byte[] original){
  if(current.Length!=450560)throw new Exception("游戏版本不受支持。仅支持 Steam Build 25883842。");
  original=(byte[])current.Clone();var o=new Options();
  foreach(var s in Specs.All){var r=current.Skip(s.Offset).Take(s.Original.Length).ToArray();bool ok=r.SequenceEqual(s.Original);
   if(!ok){
    if(s.Name==".ctor"){for(int m=1;m<=2;m++){var test=new Options{Mode=m};if(r.SequenceEqual(Region(s,test))){o.Mode=m;ok=true;}}}
    else if(s.Name=="Roll"){if(r.SequenceEqual(Region(s,new Options{Mode=3}))){if(o.Mode!=0)throw new Exception("锻造补丁冲突");o.Mode=3;ok=true;}}
    else if(s.Name=="get_Quota"){ok=r.SequenceEqual(Region(s,new Options{NoTax=true}));o.NoTax=ok;}
    else if(s.Name=="get_NoHeatingRequired"){ok=r.SequenceEqual(Region(s,new Options{NoHeat=true}));o.NoHeat=ok;}
    else if(s.Name=="get_SwordSupply"){for(int n=1;n<=99;n++)if(r.SequenceEqual(Region(s,new Options{Supply=true,Swords=n}))){o.Supply=true;o.Swords=n;ok=true;break;}}
   }
   if(!ok)throw new Exception("检测到未知修改："+s.Name+"。请先用 Steam 验证游戏文件。");
   Buffer.BlockCopy(s.Original,0,original,s.Offset,s.Original.Length);
  }
  if(Hash(original)!=OriginalHash)throw new Exception("游戏文件与目标版本不同，已停止写入。");return o;
 }
 public static string Dll(string root){return Path.Combine(root,"ForgeTax_Data","Managed","Assembly-CSharp.dll");}
 public static string Backup(byte[] bytes,string name){string d=Path.Combine(Home,"backups");Directory.CreateDirectory(d);string p=Path.Combine(d,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+"-"+name);File.WriteAllBytes(p,bytes);if(!File.ReadAllBytes(p).SequenceEqual(bytes))throw new Exception("备份校验失败");return p;}
 public static void Atomic(string path,byte[] data){string temp=path+".forgetax-"+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(data,0,data.Length);f.Flush(true);}if(!File.ReadAllBytes(temp).SequenceEqual(data))throw new Exception("临时文件校验失败");File.Replace(temp,path,null);if(!File.ReadAllBytes(path).SequenceEqual(data))throw new Exception("写入后校验失败，请使用备份恢复。");}finally{if(File.Exists(temp))File.Delete(temp);}}
 public static void Apply(string root,Options o,bool restore){Stopped();string p=Dll(root);byte[] original;var now=File.ReadAllBytes(p);Inspect(now,out original);var result=restore?original:Build(original,o);if(now.SequenceEqual(result))return;Backup(now,"Assembly-CSharp.dll");string pristine=Path.Combine(Home,"backups","Assembly-CSharp.original-25883842.dll");if(!File.Exists(pristine)){Directory.CreateDirectory(Path.GetDirectoryName(pristine));File.WriteAllBytes(pristine,original);}if(Hash(File.ReadAllBytes(pristine))!=OriginalHash)throw new Exception("原版备份校验失败");Stopped();if(!File.ReadAllBytes(p).SequenceEqual(now))throw new Exception("文件已变化，请重新检测。");Atomic(p,result);}
 public static string DefaultSave {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"AppData","LocalLow","DefaultCompany","ForgeTax","Save");}}
 public static Dictionary<string,object> ReadSave(string path,out Dictionary<string,object> envelope,out string payload){envelope=Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(path,Encoding.UTF8));if(!envelope.ContainsKey("payload")||Convert.ToInt32(envelope["version"])!=1)throw new Exception("不支持的存档封装格式");payload=(string)envelope["payload"];using(var s=SHA256.Create()){string checksum=Convert.ToBase64String(s.ComputeHash(Encoding.UTF8.GetBytes(payload)));if(checksum!=(string)envelope["checksum"])throw new Exception("存档校验失败，未写入。");}var d=Json().Deserialize<Dictionary<string,object>>(payload);if(Convert.ToInt32(d["schema"])!=2||!Convert.ToBoolean(d["active"]))throw new Exception("请选择一个进行中的 schema 2 存档。");return d;}
 static string SetNumber(string s,string key,string val){var rx=new Regex("(\""+Regex.Escape(key)+"\"\\s*:\\s*)(-?[0-9]+(?:\\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)");if(rx.Matches(s).Count!=1)throw new Exception("字段不唯一或缺失："+key);return rx.Replace(s,m=>m.Groups[1].Value+val,1);}
 public static byte[] EditSave(byte[] raw,decimal money,int day,bool resetMisses){
  var env=Json().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(raw).TrimStart('\ufeff'));string payload=(string)env["payload"];using(var sha=SHA256.Create())if((string)env["checksum"]!=Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(payload))))throw new Exception("存档校验失败");
  var data=Json().Deserialize<Dictionary<string,object>>(payload);if(Convert.ToInt32(env["version"])!=1||Convert.ToInt32(data["schema"])!=2||!Convert.ToBoolean(data["active"]))throw new Exception("存档格式或状态不支持");var c=(Dictionary<string,object>)data["campaign"];
  if(Convert.ToBoolean(c["finished"]))throw new Exception("该局已经结束，请选择进行中的存档。");
  int oldDay=Convert.ToInt32(c["round"]);if(day!=oldDay && (Convert.ToBoolean(c["settled"])||Convert.ToBoolean(c["shopping"])||Convert.ToInt32(data["openingCheckpoint"])!=0))throw new Exception("天数只能在开场教程结束、当天尚未结算且非商店阶段修改。金钱可保持原天数单独修改。");
  int deadline=Math.Max(1,Convert.ToInt32(c["contractDeadlineRound"]));if(!Convert.ToBoolean(c["endless"]) && day>deadline)throw new Exception("天数不能超过本局合同期限："+deadline);
  // Edit only numeric fields in the existing campaign text, preserving all other payload data.
  int key=payload.IndexOf("\"campaign\"",StringComparison.Ordinal);int start=payload.IndexOf('{',key);int depth=0,end=-1;bool quoted=false,escaped=false;for(int i=start;i<payload.Length;i++){char ch=payload[i];if(quoted){if(escaped)escaped=false;else if(ch=='\\')escaped=true;else if(ch=='\"')quoted=false;}else{if(ch=='\"')quoted=true;else if(ch=='{')depth++;else if(ch=='}'&&--depth==0){end=i+1;break;}}}if(start<0||end<0)throw new Exception("campaign 解析失败");
  string part=payload.Substring(start,end-start);part=SetNumber(part,"wallet",money.ToString(System.Globalization.CultureInfo.InvariantCulture));part=SetNumber(part,"round",day.ToString());if(resetMisses)part=SetNumber(part,"missedTributes","0");payload=payload.Substring(0,start)+part+payload.Substring(end);env["payload"]=payload;using(var sha=SHA256.Create())env["checksum"]=Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)));return new UTF8Encoding(false).GetBytes(Json().Serialize(env));
 }
}

class Trainer : Form { static bool rendering;
 TextBox root=new TextBox(),saveRoot=new TextBox();ComboBox mode=new ComboBox(),slots=new ComboBox();CheckBox tax=new CheckBox(),heat=new CheckBox(),supply=new CheckBox(),reset=new CheckBox();NumericUpDown count=new NumericUpDown(),money=new NumericUpDown(),day=new NumericUpDown();Label status=new Label(),saveInfo=new Label();string loadedSave,loadedHash;
 [STAThread]static int Main(string[] args){try{if(args.Length>0&&args[0]=="--self-test"){Tests.Run();return 0;}Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);if(args.Length>0&&args[0]=="--render"){rendering=true;using(var f=new Trainer()){f.status.Text="版本校验通过 · 游戏正在运行，请退出后应用修改。";f.saveInfo.Text="第 14 天 · 欠税 2 次";f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-3000,-3000);f.Show();Application.DoEvents();using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle.IsEmpty?new Rectangle(0,0,f.Width,f.Height):new Rectangle(0,0,f.Width,f.Height));b.Save(Path.Combine(Engine.Home,"preview.png"));}}return 0;}Application.Run(new Trainer());return 0;}catch(Exception e){if(args.Length>0)File.WriteAllText(Path.Combine(Engine.Home,"test-error.txt"),e.ToString());else MessageBox.Show(e.Message,"ForgeTax 修改器");return 1;}}
 public Trainer(){Text="ForgeTax 修改器 · Build 25883842";ClientSize=new Size(690,650);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;Font=new Font("Microsoft YaHei UI",10);BackColor=Color.FromArgb(242,244,248);
  Label title=LabelAt("ForgeTax 修改器",22,15,430,34);title.Font=new Font(Font.FontFamily,20,FontStyle.Bold);LabelAt("退出游戏 → 选择功能 → 应用修改 → 启动游戏",24,55,640,28);
  root.SetBounds(24,94,535,29);root.Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam","steamapps","common","ForgeTax");Controls.Add(root);ButtonAt("选择目录",565,92,100,32,()=>{using(var f=new FolderBrowserDialog()){if(f.ShowDialog()==DialogResult.OK){root.Text=f.SelectedPath;Detect();}}});
  mode.DropDownStyle=ComboBoxStyle.DropDownList;mode.Items.AddRange(new object[]{"原始锻造概率","锻造必成功（达到等级上限后仍受上限限制）","锻造必大成功（达到等级上限后仍受上限限制）","仅防碎（破碎结果改为维持）"});mode.SetBounds(24,140,641,32);mode.SelectedIndex=0;Controls.Add(mode);
  Check(tax,"免贡税：每日需求为 0",24,186,300);Check(heat,"免加热",370,186,250);Check(supply,"每日剑胚数量",24,223,200);count.SetBounds(230,221,88,30);count.Minimum=1;count.Maximum=99;count.Value=10;Controls.Add(count);LabelAt("仅影响次日发放",335,222,290,30);
  ButtonAt("检测当前设置",24,270,145,37,Detect);ButtonAt("应用修改",184,270,145,37,()=>Run(()=>{Engine.Apply(root.Text,GetOptions(),false);Detect();status.Text="已应用。重新启动游戏后生效，备份已保存。";}));ButtonAt("恢复原版",344,270,145,37,()=>Run(()=>{Engine.Apply(root.Text,new Options(),true);Detect();status.Text="已恢复原版。存档不会回滚。";}));ButtonAt("启动游戏",504,270,161,37,()=>Run(()=>{Process.Start(new ProcessStartInfo("steam://rungameid/5245810"){UseShellExecute=true});}));
  status.SetBounds(24,315,641,43);Controls.Add(status);
  LabelAt("金钱 / 天数存档编辑",24,365,600,30).Font=new Font(Font.FontFamily,12,FontStyle.Bold);
  saveRoot.SetBounds(24,402,476,29);saveRoot.Text=Engine.DefaultSave;Controls.Add(saveRoot);ButtonAt("选择存档夹",510,400,155,32,()=>{using(var f=new FolderBrowserDialog()){f.SelectedPath=saveRoot.Text;if(f.ShowDialog()==DialogResult.OK){saveRoot.Text=f.SelectedPath;RefreshSlots();}}});
  slots.SetBounds(24,444,180,30);slots.DropDownStyle=ComboBoxStyle.DropDownList;Controls.Add(slots);ButtonAt("读取存档",217,441,120,33,ReadSlot);saveInfo.SetBounds(350,443,310,32);Controls.Add(saveInfo);
  LabelAt("金钱",24,490,45,30);money.SetBounds(75,486,175,30);money.Maximum=999999999;Controls.Add(money);LabelAt("天数",275,490,45,30);day.SetBounds(325,486,80,30);day.Minimum=1;day.Maximum=999;Controls.Add(day);Check(reset,"清除当前欠税次数",425,488,242);
  ButtonAt("保存金钱 / 天数",24,537,208,37,WriteSlot);ButtonAt("查看备份",249,537,145,37,()=>Run(()=>{string p=Path.Combine(Engine.Home,"backups");Directory.CreateDirectory(p);Process.Start(new ProcessStartInfo(p){UseShellExecute=true});}));ButtonAt("恢复存档备份",410,537,255,37,RestoreSave);
  LabelAt("写入前请保存并退出游戏。每次修改自动备份；Steam 更新后需重新适配。\n仅防碎模式下，概率面板显示原始概率，破碎抽签实际转为维持。",24,590,641,55);
  Shown+=(s,e)=>{if(!rendering){if(File.Exists(Engine.Dll(root.Text)))Detect();else status.Text="请选择包含 ForgeTax_Data 的游戏目录。";RefreshSlots();}};
 }
 Label LabelAt(string s,int x,int y,int w,int h){var c=new Label{Text=s};c.SetBounds(x,y,w,h);Controls.Add(c);return c;}
 void Check(CheckBox c,string s,int x,int y,int w){c.Text=s;c.SetBounds(x,y,w,28);Controls.Add(c);}
 void ButtonAt(string s,int x,int y,int w,int h,Action a){var b=new Button{Text=s,FlatStyle=FlatStyle.Flat,BackColor=Color.White};b.SetBounds(x,y,w,h);b.Click+=(o,e)=>a();Controls.Add(b);}
 void Run(Action a){try{a();}catch(Exception e){status.Text=e.Message;MessageBox.Show(this,e.Message,"操作未完成",MessageBoxButtons.OK,MessageBoxIcon.Information);}}
 Options GetOptions(){return new Options{Mode=mode.SelectedIndex,NoTax=tax.Checked,NoHeat=heat.Checked,Supply=supply.Checked,Swords=(int)count.Value};}
 void Detect(){Run(()=>{byte[] original;var o=Engine.Inspect(File.ReadAllBytes(Engine.Dll(root.Text)),out original);mode.SelectedIndex=o.Mode;tax.Checked=o.NoTax;heat.Checked=o.NoHeat;supply.Checked=o.Supply;count.Value=o.Swords;status.Text="版本校验通过 · "+(Engine.Running()?"游戏正在运行，请退出后应用修改。":"游戏已退出，可应用修改。");});}
 void RefreshSlots(){Run(()=>{slots.Items.Clear();loadedSave=null;loadedHash=null;if(Directory.Exists(saveRoot.Text))foreach(string f in Directory.GetFiles(saveRoot.Text,"*.json").Where(p=>Regex.IsMatch(Path.GetFileName(p),@"^run(?:[_-]?\d+)?\.json$",RegexOptions.IgnoreCase)))slots.Items.Add(Path.GetFileName(f));if(slots.Items.Count>0)slots.SelectedIndex=0;else saveInfo.Text="未找到进行中的存档文件";});}
 void ReadSlot(){Run(()=>{if(slots.SelectedItem==null)throw new Exception("请先选择存档文件");loadedSave=null;loadedHash=null;string p=Path.Combine(saveRoot.Text,slots.SelectedItem.ToString());Dictionary<string,object> env;string payload;var d=Engine.ReadSave(p,out env,out payload);var c=(Dictionary<string,object>)d["campaign"];decimal cash=Convert.ToDecimal(c["wallet"]);int round=Convert.ToInt32(c["round"]);if(cash<0||cash>money.Maximum||round<1||round>day.Maximum)throw new Exception("存档数值超出当前编辑范围");money.Value=cash;day.Value=round;reset.Checked=false;loadedSave=p;loadedHash=Engine.Hash(File.ReadAllBytes(p));saveInfo.Text="第 "+round+" 天 · 欠税 "+c["missedTributes"]+" 次";});}
 void WriteSlot(){Run(()=>{Engine.Stopped();if(loadedSave==null||slots.SelectedItem==null||!string.Equals(loadedSave,Path.Combine(saveRoot.Text,slots.SelectedItem.ToString()),StringComparison.OrdinalIgnoreCase))throw new Exception("请先读取所选存档");byte[] raw=File.ReadAllBytes(loadedSave);if(Engine.Hash(raw)!=loadedHash)throw new Exception("存档已经变化，请重新读取后编辑。");byte[] result=Engine.EditSave(raw,money.Value,(int)day.Value,reset.Checked);Engine.Backup(raw,Path.GetFileName(loadedSave));Engine.Stopped();if(Engine.Hash(File.ReadAllBytes(loadedSave))!=loadedHash)throw new Exception("存档已经变化，已停止写入。");Engine.Atomic(loadedSave,result);ReadSlot();status.Text="存档已保存并备份。启动游戏后选择继续。";});}
 void RestoreSave(){Run(()=>{Engine.Stopped();if(slots.SelectedItem==null)throw new Exception("请先选择目标存档");using(var f=new OpenFileDialog{Title="选择本工具生成的存档备份",InitialDirectory=Path.Combine(Engine.Home,"backups"),Filter="存档备份 (*.json)|*.json"}){if(f.ShowDialog()!=DialogResult.OK)return;Dictionary<string,object> env;string payload;Engine.ReadSave(f.FileName,out env,out payload);string p=Path.Combine(saveRoot.Text,slots.SelectedItem.ToString());byte[] current=File.ReadAllBytes(p);Engine.Backup(current,Path.GetFileName(p));Engine.Stopped();Engine.Atomic(p,File.ReadAllBytes(f.FileName));ReadSlot();status.Text="存档已从备份恢复。";}});}
}


