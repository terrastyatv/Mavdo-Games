using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
[assembly:AssemblyTitle("MAV GAMES")]
[assembly:AssemblyCompany("MAV GAMES")]
[assembly:AssemblyDescription("MAV GAMES")]
[assembly:AssemblyProduct("MAV GAMES")]
[assembly:AssemblyVersion("1.1.1.0")]

public class Asset { public string browser_download_url, digest; public long size; }
public class Release { public string tag_name; public bool draft; public Asset[] assets; }
public class Launcher : Form {
 const string Api="https://api.github.com/repos/terrastyatv/Mavdo-Games/releases?per_page=100";
 const string GameSite="https://project-oathlands.freedev.app/";
 const string Game="Beyond The Oathlands.exe";
 static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MAV Games","Oathlands");
 static readonly string Live=Path.Combine(Root,"game"), Old=Path.Combine(Root,"previous"), Stage=Path.Combine(Root,"staging"), Zip=Path.Combine(Root,"download.zip");
 static readonly HttpClient Http=new HttpClient { Timeout=TimeSpan.FromSeconds(30) };
 static readonly string[] Links={GameSite,"https://mavdo.freedev.app/","https://terrastya.freedev.app/","https://discord.gg/JzBnZBMWJn","https://www.youtube.com/@terrastya-ttv","https://www.twitch.tv/terras33"};
 static readonly string[] Names={"Game website","Mavdo website","Terrastya website","Discord","YouTube","Twitch"};
 readonly ContextMenuStrip MenuBox=new ContextMenuStrip();
 readonly System.Windows.Forms.Timer Poll=new System.Windows.Forms.Timer {Interval=180000};
 readonly ToolTip Tips=new ToolTip {InitialDelay=200};
 readonly Font Small=new Font("Segoe UI",11), Big=new Font("Segoe UI",15,FontStyle.Bold);
 string message="Checking GitHub...", headline="Open official news  ↗", second="Beyond the Oathlands",version="";
 int percent=-1,hover=-1;
 bool busy,checking,playing,drag;
 Point origin;
 Asset asset; string tag;
 bool Installed {get{return Valid(Live);}}
 string ActionText {get{return busy?"Working...":playing?"Game running":Installed?(asset!=null&&version!=asset.digest?"Update Game":"Start Game"):asset!=null?"Install Game":checking?"Checking...":"Retry connection";}}
 static bool Valid(string dir){return File.Exists(Path.Combine(dir,Game)) && File.Exists(Path.Combine(dir,"UnityPlayer.dll")) && Directory.Exists(Path.Combine(dir,"Beyond The Oathlands_Data"));}
 static void Clean(string dir){if(Directory.Exists(dir))Directory.Delete(dir,true);}
 static string Hash(string path){using(var h=SHA256.Create())using(var f=File.OpenRead(path))return "sha256:"+BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
 static string Safe(string dir,string name){
  var full=Path.GetFullPath(Path.Combine(dir,name));
  if(Path.IsPathRooted(name)||name.Contains(":")||!full.StartsWith(Path.GetFullPath(dir)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unsafe archive entry");
  return full;
 }
 static void Extract(string archive,string dir){
  using(var zip=ZipFile.OpenRead(archive)){
   foreach(var e in zip.Entries){
    string dest=Safe(dir,e.FullName);
    if(e.Name.Length==0){Directory.CreateDirectory(dest);continue;}
    Directory.CreateDirectory(Path.GetDirectoryName(dest));e.ExtractToFile(dest,false);
   }
  }
 }
 static Asset SelectAsset(string json,out string selected){
  var releases=new JavaScriptSerializer {MaxJsonLength=8000000}.Deserialize<Release[]>(json);
  var r=releases.First(x=>!x.draft&&Regex.IsMatch(x.tag_name,@"^oathlands-v[0-9][A-Za-z0-9._-]*$"));
  var a=r.assets.Single(x=>x.browser_download_url.StartsWith("https://github.com/terrastyatv/Mavdo-Games/releases/download/"+r.tag_name+"/",StringComparison.Ordinal)&&x.browser_download_url.EndsWith(".zip",StringComparison.OrdinalIgnoreCase));
  if(a.size<=0||!Regex.IsMatch(a.digest??"","^sha256:[0-9a-f]{64}$"))throw new InvalidDataException("Missing game checksum");
  selected=r.tag_name;return a;
 }
 static void Recover(){
  Directory.CreateDirectory(Root);
  if(!Directory.Exists(Live)&&Directory.Exists(Old))Directory.Move(Old,Live);
  if(Valid(Live))Clean(Old);
  Clean(Stage);File.Delete(Zip);
 }
 void Local(){var p=Path.Combine(Live,".mav-sha256");version=File.Exists(p)?File.ReadAllText(p):"";}
 async Task RefreshData(){
  if(checking||busy||playing)return;
  checking=true;Invalidate();
  try{
   asset=SelectAsset(await Http.GetStringAsync(Api),out tag);
   message=Installed?(version==asset.digest?"Ready to play":"New build available for "+tag):"Available to install from GitHub";
  }catch{asset=null;message="Cannot verify the latest release. Check your connection.";}
  finally{checking=false;Invalidate();}
  try{
   var html=await Http.GetStringAsync(GameSite+"?page=news");
   var titles=Regex.Matches(html,@"<h[234]\b[^>]*>(.*?)</h[234]>",RegexOptions.Singleline|RegexOptions.IgnoreCase,TimeSpan.FromSeconds(1)).Cast<Match>().Select(m=>WebUtility.HtmlDecode(Regex.Replace(m.Groups[1].Value,"<[^>]*>","")).Trim()).Where(t=>t.Length>4&&!t.Equals("Latest news",StringComparison.OrdinalIgnoreCase)).Distinct().Take(2).ToArray();
   if(titles.Length>0){headline=titles[0];second=titles.Length==2?titles[1]:"View all news  ↗";Invalidate();}
  }catch{/* Keep the official news link available offline. */}
 }
 async Task Maintain(bool remove){
  if(busy||playing||checking)return;
  if(!remove&&asset==null){await RefreshData();return;}
  if(Directory.Exists(Live)&&MessageBox.Show(this,(remove?"Delete":"Replace")+" all files in the game folder? Back up local saves and mods first.\n"+Live,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  busy=true;Invalidate();
  try{
   Recover();
   if(remove){message="Removing game...";await Task.Run(()=>{Clean(Old);Clean(Live);});version="";message="Game removed";return;}
   message="Downloading "+tag;percent=0;Invalidate();
   using(var res=await Http.GetAsync(asset.browser_download_url,HttpCompletionOption.ResponseHeadersRead)){
    res.EnsureSuccessStatusCode();
    if(res.RequestMessage.RequestUri.Scheme!="https")throw new InvalidDataException("Invalid download redirect.");
    using(var input=await res.Content.ReadAsStreamAsync())
    using(var output=new FileStream(Zip,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true)){
     var buffer=new byte[131072];long total=0;int n;
     while((n=await input.ReadAsync(buffer,0,buffer.Length))>0){
      total+=n;if(total>asset.size)throw new InvalidDataException("Unexpected file size");
      await output.WriteAsync(buffer,0,n);int p=(int)(100*total/asset.size);if(p!=percent){percent=p;Invalidate();}
     }
     if(total!=asset.size)throw new InvalidDataException("Incomplete download");
    }
   }
   message="Checking SHA-256 and extracting game...";percent=-1;Invalidate();
   await Task.Run(()=>{
    if(Hash(Zip)!=asset.digest)throw new InvalidDataException("Game checksum mismatch");
    Extract(Zip,Stage);
    var src=Valid(Stage)?Stage:Directory.GetDirectories(Stage).Single(Valid);
    File.WriteAllText(Path.Combine(src,".mav-sha256"),asset.digest);
    if(Directory.Exists(Live))Directory.Move(Live,Old);
    try{Directory.Move(src,Live);}catch{if(Directory.Exists(Old))Directory.Move(Old,Live);throw;}
    Clean(Old);
   });
   Local();message="Ready to play";
  }catch(Exception e){message=e.Message;}
  finally{try{File.Delete(Zip);Clean(Stage);}catch{message="Close any open game files and restart MAV GAMES.";}busy=false;percent=-1;Invalidate();}
 }
 void Draw(Graphics g,string value,int x,int y,int width,Color color,bool large=false){
  TextRenderer.DrawText(g,value,large?Big:Small,new Rectangle(x,y,width,34),color,TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|(large?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;
  Draw(g,headline,62,331,320,Color.White);Draw(g,second,62,382,320,Color.Gainsboro);
  Draw(g,tag??"Beyond the Oathlands",44,523,650,Color.Wheat);
  Draw(g,message,44,553,665,Color.White);
  Draw(g,ActionText,746,540,230,Color.FromArgb(24,22,18),true);
  if(percent>=0)g.FillRectangle(Brushes.Wheat,44,593,percent*5,4);
 }
 int Hit(int x,int y){
  if(y<50)return x>1027?12:x>987?11:-1;
  if(x>=1010&&x<1055&&y>=133&&y<447&&(y-133)%54<44)return (y-133)/54;
  if(x>=44&&x<=400&&y>=277&&y<426)return 6;
  if(y>=528&&y<=588&&x>=746&&x<=1042)return x<980?7:8;
  return -1;
 }
 public Launcher(){
  Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);ShowIcon=true;
  Text="MAV GAMES";FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(1080,620);StartPosition=FormStartPosition.CenterScreen;
  DoubleBuffered=true;BackgroundImage=new Bitmap(Assembly.GetExecutingAssembly().GetManifestResourceStream("skin.png"));
  MenuBox.Items.Add("Repair game",null,async(s,e)=>await Maintain(false));
  MenuBox.Items.Add("Uninstall game",null,async(s,e)=>await Maintain(true));
  MouseDown+=(s,e)=>{drag=e.Y<50&&e.X<985;origin=e.Location;};
  MouseUp+=(s,e)=>drag=false;
  MouseMove+=(s,e)=>{
   if(drag){Left+=e.X-origin.X;Top+=e.Y-origin.Y;return;}
   int k=Hit(e.X,e.Y);if(k==hover)return;hover=k;Cursor=k>=0?Cursors.Hand:Cursors.Default;
   Tips.SetToolTip(this,k>=0&&k<6?Names[k]:k==8?"Game options":k==6?"Latest news":"");
  };
  MouseClick+=async(s,e)=>{
   int k=Hit(e.X,e.Y);
   try{
    if(k==12)Close();else if(k==11)WindowState=FormWindowState.Minimized;
    else if(k>=0&&k<=6)Process.Start(k==6?GameSite+"?page=news":Links[k]);
    else if(!busy&&!playing&&!checking){
     if(k==8)MenuBox.Show(this,880,470);
     if(k==7){
      if(ActionText=="Start Game"){
       using(var game=Process.Start(new ProcessStartInfo(Path.Combine(Live,Game)){WorkingDirectory=Live,UseShellExecute=false})){
        playing=true;Invalidate();try{await Task.Run(()=>game.WaitForExit());}finally{playing=false;Invalidate();}
       }
      }else await Maintain(false);
     }
    }
   }catch(Exception ex){message=ex.Message;Invalidate();}
  };
  FormClosing+=(s,e)=>{if(busy&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;MessageBox.Show("Wait for the file operation to finish.");}};
  Poll.Tick+=async(s,e)=>await RefreshData();
  Shown+=async(s,e)=>{Recover();Local();Poll.Start();await RefreshData();};
 }
 [STAThread] public static int Main(string[] args){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  Http.DefaultRequestHeaders.UserAgent.ParseAdd("MAV-Games/1.1.1");
  Application.EnableVisualStyles();
  if(args.Length==1&&args[0]=="--self-test"){
   string t;SelectAsset(Http.GetStringAsync(Api).GetAwaiter().GetResult(),out t);
   try{Safe(Root,@"..\escape");return 2;}catch(InvalidDataException){}
   using(var form=new Launcher()){if(form.Icon==null||Application.CompanyName!="MAV GAMES"||form.BackgroundImage.Width!=1080||form.Hit(850,550)!=7)return 3;}
   return 0;
  }
  bool first;using(var mutex=new Mutex(true,@"Local\MavGamesOathlandsLauncher",out first)){if(first)Application.Run(new Launcher());}
  return 0;
 }
}
