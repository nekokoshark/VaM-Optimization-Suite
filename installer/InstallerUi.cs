using System.Linq;
using System;
using System.Drawing;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VaMSuiteInstaller {
 static class Theme {
  public static readonly Color Page=Color.FromArgb(255,248,251),White=Color.White,Card=Color.FromArgb(255,249,251),Blush=Color.FromArgb(253,230,240),Pink=Color.FromArgb(212,76,132),Deep=Color.FromArgb(172,48,100),Text=Color.FromArgb(65,40,55),Muted=Color.FromArgb(131,99,116),Line=Color.FromArgb(239,216,227);
  public static GraphicsPath Round(Rectangle r,int radius){var p=new GraphicsPath();int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));if(d<=1){p.AddRectangle(r);return p;}p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
  public static Font Font(float size,bool bold=false){return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Point);}
 }
 sealed class RoseCard:Panel{
  public RoseCard(){BackColor=Theme.Card;Padding=new Padding(16);DoubleBuffered=true;}
  protected override void OnResize(EventArgs e){base.OnResize(e);if(Width>2&&Height>2){using(var p=Theme.Round(new Rectangle(0,0,Width,Height),12)){var old=Region;Region=new Region(p);if(old!=null)old.Dispose();}}Invalidate();}
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var p=Theme.Round(new Rectangle(0,0,Width-1,Height-1),12))using(var pen=new Pen(Theme.Line))e.Graphics.DrawPath(pen,p);}
 }
 sealed class RoseButton:Button{
  Color tint=Theme.Blush; public bool Selected {get;set;}
  public RoseButton(bool primary=false){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;Font=Theme.Font(10,true);BackColor=primary?Theme.Pink:Theme.Blush;ForeColor=primary?Color.White:Theme.Deep;tint=BackColor;TextAlign=ContentAlignment.MiddleCenter;Height=42;}
  public void SetTint(Color color){tint=color;BackColor=color;Invalidate();}
  protected override void OnResize(EventArgs e){base.OnResize(e);if(Width>2&&Height>2){using(var p=Theme.Round(new Rectangle(0,0,Width,Height),9)){var old=Region;Region=new Region(p);if(old!=null)old.Dispose();}}}
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);BackColor=ControlPaint.Light(tint,0.12f);}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);BackColor=tint;}
 }
 sealed class RoseToggle:CheckBox{
  public RoseToggle(string accessible,bool value){Text="";AccessibleName=accessible;AutoSize=false;Width=48;Height=28;Checked=value;Cursor=Cursors.Hand;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);Margin=new Padding(0);}
  protected override void OnCheckedChanged(EventArgs e){base.OnCheckedChanged(e);Invalidate();}
  protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.Clear(Theme.Card);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   int w=Width-4,h=Math.Min(24,Height-3),y=(Height-h)/2;
   using(var path=Theme.Round(new Rectangle(2,y,w,h),h/2))
   using(var b=new SolidBrush(!Enabled?Theme.Line:Checked?Theme.Pink:Color.FromArgb(222,205,214)))e.Graphics.FillPath(b,path);
   int d=h-6;int x=Checked?w-d-1:5;
   using(var b=new SolidBrush(Color.White))e.Graphics.FillEllipse(b,x,y+3,d,d);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,ClientRectangle,Theme.Deep,Parent.BackColor);
  }
 }
 sealed class VrMark:Control{
  public VrMark(){DoubleBuffered=true;Size=new Size(52,48);}
  protected override void OnPaint(PaintEventArgs e){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var p=Theme.Round(new Rectangle(6,9,39,26),8))using(var pen=new Pen(Theme.Pink,3)){e.Graphics.DrawPath(pen,p);e.Graphics.DrawLine(pen,15,22,21,22);e.Graphics.DrawLine(pen,30,22,36,22);e.Graphics.DrawArc(pen,20,25,12,9,200,140);}}
 }
 sealed class InfoCard:Panel{
  Label title,desc,body,source;bool fitting;
  public InfoCard(string h,string d,string[] items,string src){
   BackColor=Theme.White;Margin=new Padding(0,0,0,12);Padding=new Padding(16);DoubleBuffered=true;
   title=Make(h,14,true,Theme.Deep);desc=Make(d,10,true,Theme.Text);body=Make("•  "+String.Join("\n\n•  ",items),10,false,Theme.Text);source=Make(src,9,false,Theme.Muted);
   Controls.Add(title);Controls.Add(desc);Controls.Add(body);Controls.Add(source);
  }
  static Label Make(string text,float size,bool bold,Color color){return new Label{Text=text,Font=Theme.Font(size,bold),ForeColor=color,BackColor=Theme.White,AutoSize=false,TextAlign=ContentAlignment.TopLeft,UseCompatibleTextRendering=false};}
  public void FitWidth(int w){if(fitting)return;fitting=true;Width=w;int inner=w-32;int bodyHeight=TextRenderer.MeasureText(body.Text,body.Font,new Size(inner,20000),TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|TextFormatFlags.NoPrefix).Height+24;
   title.SetBounds(16,14,inner,28);desc.SetBounds(16,45,inner,25);body.SetBounds(16,76,inner,bodyHeight);source.SetBounds(16,76+bodyHeight+4,inner,25);Height=76+bodyHeight+43;
   using(var path=Theme.Round(new Rectangle(0,0,Width,Height),12)){var old=Region;Region=new Region(path);if(old!=null)old.Dispose();}fitting=false;Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var path=Theme.Round(new Rectangle(0,0,Width-1,Height-1),12))using(var pen=new Pen(Theme.Line))e.Graphics.DrawPath(pen,path);}
 }
 sealed class InstallerForm:Form{
  TextBox root,log;ComboBox profile,vrs,gameVersion;CheckBox opt,perf,fg,bc7,replace,prebuild;RoseButton browse,install,check,restore,dependencyCheck;
  Label status,summary,sideStatus,versionHint,routeHint,renderHint,progressTitle,progressDetail,progressElapsed;ProgressBar operationProgress;
  readonly InstallerProgressState progressState=new InstallerProgressState();readonly Stopwatch workClock=new Stopwatch();readonly System.Windows.Forms.Timer progressTimer=new System.Windows.Forms.Timer{Interval=1000};readonly System.Windows.Forms.Timer routeTimer=new System.Windows.Forms.Timer{Interval=300};Panel content,configHost,logHost,helpHost,legacyHelpHost,coreHeading,optRow,perfRow,prebuildRow,bc7Row,fgRow;GuidePane guideHost;RoseCard rootCard,coreCard,renderCard;
  RoseButton nSetup,nCore,nRender,nHelp,nGuide,nPerfGuide,nLog;bool busy=false,preview=false,switchingVersion=false;
  int priorVersionIndex=0, priorProfileIndex=0;
  EnvironmentReport environment;
  sealed class ModuleSelection {public bool Opt,Perf,Bc7,Prebuild,Fg,Replace;public string Vrs;}
  readonly ModuleSelection modules13=new ModuleSelection{Opt=true,Perf=true,Prebuild=true,Fg=true,Replace=true,Vrs="auto"};
  readonly ModuleSelection modules03=new ModuleSelection{Opt=true,Replace=true,Vrs="none"};
  readonly System.Collections.Generic.List<string> vrsCodes=new System.Collections.Generic.List<string>{"none","auto","fixed"};
  static Label LabelOf(string t,float size=10,bool bold=false,Color? c=null){return new Label{Text=t,Font=Theme.Font(size,bold),ForeColor=c??Theme.Text,BackColor=Color.Transparent,AutoSize=true,Margin=new Padding(0),TextAlign=ContentAlignment.MiddleLeft};}
  static Label FillLabel(string t,float size=9,bool bold=false,Color? c=null){var l=LabelOf(t,size,bold,c);l.AutoSize=false;l.Dock=DockStyle.Fill;l.TextAlign=ContentAlignment.MiddleLeft;return l;}
  static TableLayoutPanel Grid(int rows,int cols){return new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=rows,ColumnCount=cols,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=Color.Transparent};}
  static void Rows(TableLayoutPanel x,params int[] heights){foreach(int h in heights){x.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));}}
  static void Cols(TableLayoutPanel x,params int[] widths){foreach(int w in widths){x.ColumnStyles.Add(w==0?new ColumnStyle(SizeType.Percent,100):new ColumnStyle(SizeType.Absolute,w));}}
  static RoseButton ButtonOf(string t,int width,bool primary=false){return new RoseButton(primary){Text=t,Width=width,Margin=new Padding(8,0,0,0),Dock=DockStyle.None};}
  static ComboBox Combo(params string[] items){var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Font=Theme.Font(10),ForeColor=Theme.Text,BackColor=Theme.White,FlatStyle=FlatStyle.Flat,Dock=DockStyle.Fill,Margin=new Padding(0,5,0,0)};c.Items.AddRange(items);c.SelectedIndex=0;return c;}

  static Panel Heading(string title,string desc){
   var p=new Panel{Dock=DockStyle.Fill,BackColor=Color.Transparent,Margin=Padding.Empty};
   var t=FillLabel(title,15,true);var d=FillLabel(desc,9,false,Theme.Muted);
   t.Dock=DockStyle.None;d.Dock=DockStyle.None;t.TextAlign=ContentAlignment.TopLeft;d.TextAlign=ContentAlignment.TopLeft;
   p.Controls.Add(t);p.Controls.Add(d);
   p.Resize+=(a,b)=>{t.SetBounds(0,1,p.Width,27);d.SetBounds(0,30,p.Width,23);};return p;
  }
  static Panel Row(string title,string desc,Control control,int controlWidth=54){
   var p=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Card,Margin=Padding.Empty};
   var t=FillLabel(title,10,true);var d=FillLabel(desc,8.5f,false,Theme.Muted);
   t.Dock=DockStyle.None;d.Dock=DockStyle.None;t.TextAlign=ContentAlignment.TopLeft;d.TextAlign=ContentAlignment.TopLeft;
   p.Controls.Add(t);p.Controls.Add(d);p.Controls.Add(control);control.BackColor=Theme.Card;control.BringToFront();
   p.Resize+=(a,b)=>{int w=Math.Max(20,p.Width-controlWidth-8);t.SetBounds(0,1,w,23);d.SetBounds(0,25,w,23);control.Location=new Point(Math.Max(0,p.Width-control.Width-1),Math.Max(0,(p.Height-control.Height)/2));};
   return p;
  }
  public InstallerForm(bool previewMode=false){
   preview=previewMode; Text="VaM Optimization Suite";Font=Theme.Font(10);StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(1080,770);MinimumSize=new Size(1000,690);AutoScaleMode=AutoScaleMode.Dpi;BackColor=Theme.Page;
   var frame=Grid(3,1);Rows(frame,78,0,112);Controls.Add(frame);
   // Header
   var top=Grid(1,2);Cols(top,0,345);top.BackColor=Theme.White;top.Padding=new Padding(20,10,20,10);frame.Controls.Add(top,0,0);
   var brand=new Panel{Dock=DockStyle.Fill,BackColor=Theme.White,Margin=Padding.Empty};var icon=new VrMark{Location=new Point(0,4)};brand.Controls.Add(icon);
   var brandTitle=FillLabel("VaM  优化安装器",17,true);brandTitle.Dock=DockStyle.None;var brandSub=FillLabel("OPTIMIZATION SUITE   /   1.22.0.13",9,false,Theme.Muted);brandSub.Dock=DockStyle.None;
   brand.Controls.Add(brandTitle);brand.Controls.Add(brandSub);brand.Resize+=(a2,b2)=>{brandTitle.SetBounds(58,2,Math.Max(150,brand.Width-60),31);brandSub.SetBounds(58,34,Math.Max(150,brand.Width-60),19);};top.Controls.Add(brand,0,0);
   var run=new Panel{Dock=DockStyle.Fill,BackColor=Theme.White,Margin=Padding.Empty};var runLabel=FillLabel("运行环境  /  RUNTIME",9,true,Theme.Deep);runLabel.Dock=DockStyle.None;profile=Combo("VDXR  /  OpenXR","PSP SteamVR  /  OpenXR","PICO XR  /  OpenXR","SteamVR  /  原生 OpenVR");profile.Dock=DockStyle.None;run.Controls.Add(runLabel);run.Controls.Add(profile);run.Resize+=(a2,b2)=>{runLabel.SetBounds(2,0,run.Width-4,21);profile.SetBounds(2,24,run.Width-4,29);};top.Controls.Add(run,1,0);
   // Sidebar and main panel
   var body=Grid(1,2);Cols(body,222,0);frame.Controls.Add(body,0,1);
   var side=Grid(10,1);Rows(side,32,48,48,48,33,48,48,48,48,0);side.Padding=new Padding(16,20,16,18);side.BackColor=Theme.White;body.Controls.Add(side,0,0);
   side.Controls.Add(FillLabel("安装配置",10,true,Theme.Muted),0,0);
   nSetup=Nav("01   游戏目录");nCore=Nav("02   优化模块");nRender=Nav("03   渲染模块");side.Controls.Add(nSetup,0,1);side.Controls.Add(nCore,0,2);side.Controls.Add(nRender,0,3);
   side.Controls.Add(FillLabel("工具与帮助",10,true,Theme.Muted),0,4);nHelp=Nav("◆   功能说明");nLog=Nav("☷   运行日志");side.Controls.Add(nHelp,0,5);nGuide=Nav("图文使用指南");side.Controls.Add(nGuide,0,6);nPerfGuide=Nav("性能优化图解");side.Controls.Add(nPerfGuide,0,7);side.Controls.Add(nLog,0,8);
   var badge=new RoseCard{Dock=DockStyle.Bottom,Height=88,Margin=new Padding(0,6,0,0)};var badgeGrid=Grid(2,1);Rows(badgeGrid,24,0);badgeGrid.Controls.Add(FillLabel("正式版",11,true,Theme.Deep),0,0);sideStatus=FillLabel("v"+Program.Version+"  ·  本地安装",9,false,Theme.Muted);badgeGrid.Controls.Add(sideStatus,0,1);badge.Controls.Add(badgeGrid);side.Controls.Add(badge,0,9);
   content=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Page,Padding=new Padding(22,18,22,10)};body.Controls.Add(content,1,0);
   configHost=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Theme.Page};content.Controls.Add(configHost);
   var cfg=Grid(5,1);cfg.Dock=DockStyle.Top;cfg.Height=708;Rows(cfg,60,216,308,89,0);cfg.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));configHost.Controls.Add(cfg);
   cfg.Controls.Add(Heading("定制你的 VaM 安装", "选择游戏目录和需要的组件；安装后可在游戏根目录直接双击 BAT。"),0,0);
   rootCard=new RoseCard{Dock=DockStyle.Fill,Margin=new Padding(0,0,0,12)};var pathgrid=Grid(5,1);Rows(pathgrid,29,40,36,32,0);pathgrid.Controls.Add(FillLabel("游戏根目录",12,true),0,0);var pathrow=Grid(1,2);Cols(pathrow,0,100);root=new TextBox{Dock=DockStyle.Fill,Font=Theme.Font(11),BackColor=Theme.White,ForeColor=Theme.Text,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(0,3,12,0)};pathrow.Controls.Add(root,0,0);browse=ButtonOf("浏览目录",95);browse.Dock=DockStyle.Fill;browse.Margin=Padding.Empty;pathrow.Controls.Add(browse,1,0);pathgrid.Controls.Add(pathrow,0,1);
   var versionRow=Grid(1,2);Cols(versionRow,104,0);versionRow.Controls.Add(FillLabel("\u6e38\u620f\u7248\u672c",10,true),0,0);
   gameVersion=Combo(VersionProfile.For(VersionProfile.V13).DisplayName,VersionProfile.For(VersionProfile.V03).DisplayName);gameVersion.AccessibleName="VaM game version";versionRow.Controls.Add(gameVersion,1,0);pathgrid.Controls.Add(versionRow,0,2);
   versionHint=FillLabel("",9,false,Theme.Deep);pathgrid.Controls.Add(versionHint,0,3);routeHint=FillLabel("选择 VaM 游戏根目录后自动识别已有运行路线。",8.5f,false,Theme.Deep);pathgrid.Controls.Add(routeHint,0,4);routeTimer.Tick+=(a,b)=>{routeTimer.Stop();routeHint.Text=RenderRoutePolicy.Inventory(root.Text);};root.TextChanged+=(a,b)=>{ResetEnvironment();routeTimer.Stop();routeTimer.Start();};rootCard.Controls.Add(pathgrid);cfg.Controls.Add(rootCard,0,1);
   browse.Click+=(s,e)=>{using(var d=new FolderBrowserDialog()){d.Description="请选择包含 VaM.exe 和 VaM_Data 的文件夹";if(Directory.Exists(root.Text))d.SelectedPath=root.Text;if(d.ShowDialog()==DialogResult.OK)root.Text=d.SelectedPath;}};
   var cards=Grid(1,2);cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));cfg.Controls.Add(cards,0,2);
   coreCard=new RoseCard{Dock=DockStyle.Fill,Margin=new Padding(0,0,8,12)};cards.Controls.Add(coreCard,0,0);var core=Grid(5,1);Rows(core,45,58,58,58,0);
   coreHeading=Heading("优化模块","基础整合组 + 独立性能模块");core.Controls.Add(coreHeading,0,0);
   opt=new RoseToggle("基础优化整合",true);perf=new RoseToggle("VaM.Performance",true);bc7=new RoseToggle("BC7 预建缓存",false);prebuild=new RoseToggle("预构建缓存",true);
   optRow=Row("基础优化整合","Load · Memory · Quest3TriggerUI",opt);core.Controls.Add(optRow,0,1);
   perfRow=Row("VaM.Performance","CPU / GPU 物理及渲染优化",perf);core.Controls.Add(perfRow,0,2);
   prebuildRow=Row("预构建缓存","大资源库可关闭，游戏中按需生成",prebuild);core.Controls.Add(prebuildRow,0,3);
   bc7Row=Row("BC7 预建缓存","可选全库转换，首次耗时",bc7);core.Controls.Add(bc7Row,0,4);coreCard.Controls.Add(core);
   renderCard=new RoseCard{Dock=DockStyle.Fill,Margin=new Padding(8,0,0,12)};cards.Controls.Add(renderCard,1,0);var rendering=Grid(4,1);Rows(rendering,45,77,58,0);rendering.Controls.Add(Heading("渲染模块","注视点渲染与光流补帧"),0,0);
   var vr=Grid(2,1);Rows(vr,24,0);vr.Controls.Add(FillLabel("VRS  注视点渲染",10,true),0,0);vrs=Combo("不安装 VRS","自动眼追 / 固定 VRS 回退","仅固定 VRS");vrs.SelectedIndex=1;vr.Controls.Add(vrs,0,1);rendering.Controls.Add(vr,0,1);
   fg=new RoseToggle("OFXR 2× 补帧",true);fgRow=Row("OFXR 2× 补帧","OpenXR，原生 OpenVR 不可用",fg);rendering.Controls.Add(fgRow,0,2);
   renderHint=FillLabel("直连眼追未验证时自动使用固定 VRS",8.5f,false,Theme.Deep);rendering.Controls.Add(renderHint,0,3);renderCard.Controls.Add(rendering);
   var safety=new RoseCard{Dock=DockStyle.Fill,Margin=new Padding(0,0,0,12)};replace=new RoseToggle("备份并替换冲突渲染组件",true);safety.Controls.Add(Row("备份并替换冲突的 VRS / OpenComposite 文件","默认开启：先备份再替换冲突文件；取消勾选可保留原文件。",replace));cfg.Controls.Add(safety,0,3);
   cfg.Controls.Add(FillLabel("✓  所需组件自动检测并 SHA-256 校验     ·     安装后生成所选 BAT     ·     不同 VR 环境需实机验收",9,false,Theme.Muted),0,4);
   // Independent human-readable help page, scrollable and offline.
   helpHost=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Page,Visible=false};content.Controls.Add(helpHost);
   var hg=Grid(2,1);Rows(hg,65,0);hg.Controls.Add(Heading("功能说明","了解每个组件的具体作用、VR 操作和使用边界。"),0,0);
   var helpScroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Theme.Page};
   var help=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,FlowDirection=FlowDirection.TopDown,WrapContents=false,Margin=Padding.Empty,Padding=new Padding(0,0,15,0),BackColor=Theme.Page};
   helpScroll.Controls.Add(help);hg.Controls.Add(helpScroll,0,1);helpHost.Controls.Add(hg);
   Action resizeHelp=()=>{int w=Math.Max(400,helpScroll.ClientSize.Width-22);help.SuspendLayout();foreach(Control c2 in help.Controls){var card=c2 as InfoCard;if(card!=null)card.FitWidth(w);}help.ResumeLayout();};
   helpScroll.Resize+=(a,b)=>resizeHelp();
   HelpSection(help,"Quest3TriggerUI  ·  4.6.356 完整人物编辑版","VR 原生交互与资源浏览（包含于基础优化）",new[]{
    "手柄操作：右手食指扳机与握把组合呼出空间键盘；长按食指扳机打开径向快捷菜单，便于在不离开 VR 的情况下进行操作。映射依运行环境与手柄支持而异。",
    "离线拼音输入：内置中文词典、全拼和简拼、候选词联想、逐段提交与可选词频记忆；不必通过网络输入法。",
    "预设与文件浏览：在 VR 内管理外观、替换、服装、发型、皮肤等资源；显示 VAR 包内资源，支持搜索、排序、标签页及其浏览状态，并可选择目标人物。",
    "场景外观记忆：键盘标题栏提供重置、保存和保存开关，默认开启。首次从原始场景加载时单独保存不可覆盖的人物原始基线；重置恢复原始外观、服装和发型，关闭后停止记忆读取与写入，仍可执行原始重置。",
    "人物预设：完整同步换脸、换身、换头、换发型、换皮肤、换服装、换外观、外观＋服装、叠加、叠加（无化妆）、化妆 11 项；支持撤销。缺少个别 Morph 时继续使用有效资源，不猜测替代资产。",
    "部件独立存取：从人物预设中分别提取衣物、发型、皮肤或眼部设置；允许组合现有预设，而不是每次都替换整个人物。",
    "收藏坞与编辑器：人物坞人名/拼音搜索、全部/收藏、自定义多分组、名称/修改时间/最近提交排序、后台索引；人物分组左侧卡片可快速切换、重命名、删除分组或新增；收藏不自动改写。",
    "浏览器：全局查跨目录和 VAR 路径，默认将添加插件交回原生浏览器。人物预设保存及覆盖默认关闭，允许覆盖时二次确认并备份。",
    "大库性能：人物格子按可见范围复用，后台索引、可见缩略图分帧处理，默认 96 MiB LRU 缓存。自动记录纹理请求、保留有效原生缓存、空闲桌面修补已知缺失缓存；正常 VR 不重复预热。",
    "辅助交互：多机位拍照、自动跟随 Windows 默认音频设备、物理降载快捷选项、头发模拟与碰撞调节、包管理器卡顿防护（可配置）。",
    "新旧插件依赖：该版本的内存功能已从 TriggerUI 主体迁出，由 VaM.Memory 承担。本安装器保留 Load r5 的 HotLoader 与 Memory，单一 payload 替换为 4.6.356 完整兼容版，并补齐公开拼音词典；不会再叠装另一套 TriggerUI DLL。"
   ,"完整扩展功能需要另行安装对应插件：UI Assist（含 ACE 的版本）及 AtomStorablesCatalogue、BrowserAssist、AlternateUI、Embody、Timeline.287、LightLinker、vecterror._MorphCollection_.26、GoingGoingGone.15、BetterBends.15、OrificeDynamics.30；其他可选联动见依赖清单。"
    ,"此次修订直接打开活跃且具备 ACE 的 UI Assist 服装编辑器，不依赖 Lee 或任何特定 UIAP。没有受支持的 ACE 时回退原版服装页；其他可选功能缺少依赖不会自动启用。"
    ,"具体包名、对应功能与版本参见项目 optimization/UIASSIST-COMPATIBILITY.md。付费插件和个人菜单预设不随安装器分发。"
   },"原项目：github.com/nekokoshark/Quest3TriggerUI");
   HelpSection(help,"VaM-Load-Acceleration  ·  1.8.26-r5","降低重复加载与资源索引开销",new[]{
    "通过人物、资源目录、包索引、形变和载入阶段缓存，减少重复读取、解析和初始化；使用预建缓存加快后续加载。",
    "BC7 预建缓存为可选项：将合适的纹理缓存转为压缩 GPU 格式，可减少存储和显存传输开销。首次转换可能耗时，不必每次启用。",
    "本套件以稳定 r5 为基础；已包含 Memory 与 TriggerUI，不独立串行安装。更新和还原采用文件哈希与事务记录。"
   },"原项目：github.com/nekokoshark/VaM-Load-Acceleration");
   HelpSection(help,"VaM.Memory  ·  1.8.26","资源生命周期与 Mono 内存回收",new[]{
    "减少更换人物、预设和场景后不再使用的对象、纹理、资产包租约及原生暂存页被持续保留的情况。",
    "与匹配的 Mono 运行库补丁配合，改善 GC 后空闲原生内存回收；不保证所有场景具有相同内存或帧率收益。"
   },"原项目：github.com/nekokoshark/VaM-Memory");
   HelpSection(help,"VaM.Performance  ·  0.7.70-r2","独立 CPU/GPU 性能补丁",new[]{
    "优化物理变换任务派发，保守排除不会发生碰撞的衣物块，并修正衣物身体碰撞输入；头发光照采用合并与查表。",
    "可选骨骼近似代理、头发密度自适应不是默认无损模式，依场景调整；独立勾选此项，不重复覆盖基础整合共用文件。"
   },"原项目：github.com/nekokoshark/VaM.Performance");
   HelpSection(help,"VRS  ·  注视点渲染","节省外围像素着色成本",new[]{
    "固定注视点保持中心高着色精度，降低外围精度；有可用 PICO 眼追和本机校准时，SteamVR 路线可尝试随注视更新，无数据回退固定 VRS。",
    "VDXR 与 PICO XR 的直连动态眼追尚未完成验证，暂时固定 VRS。需要支持相应 NVAPI VRS 的 GPU，实际效果取决于游戏渲染和头显。"
   },"本地定制 VRPerfKit_RSF / Tracker");
   HelpSection(help,"OFXR  ·  2× 光流补帧","OpenXR 会话中的帧生成",new[]{
    "在真实渲染帧之间生成补充画面，目标是改善显示连贯性；不等于游戏 CPU/物理频率翻倍，也可能有运动伪影。",
    "使用开启 VRS 同步的 V068 兼容候选，支持选择 OpenXR 启动路线；原生 OpenVR 不安装 OFXR，避免与其它补帧方案叠加。真实头显组合仍需要验收。"
   },"原项目：github.com/nekokoshark/VaM-OFXR");
   HelpSection(help,"安装与恢复","VaM 1.22.0.13 / 1.22.0.3（有限兼容）",new[]{"安装器自动校验内置与官方依赖，创建对应游戏根目录 BAT，不修改全局 OpenXR 运行时设置。默认先备份再替换冲突渲染文件，取消勾选则遇冲突停止；恢复按事务哈希执行。","启动时自动检查 GitHub 正式版本；确认后下载并校验 SHA-256，只覆盖安装器并重启，不自动修改游戏。"},"版本 "+Program.Version);
   HelpSection(help,"v0.4 毛发优化与依赖","默认自研 A9；两种作者模式可选",new[]{"Sally.OnePassHair.4（CC0）：对应头发 → OnePassHair；随安装器内置。","DreamVAM HairMagic 2（CC BY-SA）：对应头发 → HairMagic；内置适配宿主、作者原资源及源码署名，无需再装独立 VAR。","未内置的功能扩展：Embody 对应第一人称；UI Assist/ACE 对应服装编辑；LightLinker 对应灯光；DiviningRod 对应男性对齐；GoingGoingGone 对应男性透明。按需合法取得对应插件。"},"完整功能与依赖清单见 optimization/FEATURE-DEPENDENCIES.md");
   resizeHelp();
   legacyHelpHost=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Page,Visible=false};content.Controls.Add(legacyHelpHost);
   var legacyGrid=Grid(2,1);Rows(legacyGrid,65,0);legacyGrid.Controls.Add(Heading(VersionProfile.LegacyCompatibilityLabel,"1.22.0.3 不等于 1.22.0.13 完整优化套件。"),0,0);
   var legacyCard=new InfoCard("旧版本兼容边界","旧版未包含后续官方安全修复。",new[]{
    "\u72ec\u7acb03\u5305\u5305\u542b Mono\u3001\u5706\u76d8\u548c\u8f93\u5165\u63a5\u53e3\uff1b\u4ec5\u6253\u53058\u9879\u5df2\u9a8c\u8bc1\u5185\u5b58\u6a21\u5757\uff0c9\u9879\u5b9e\u9a8c\u6a21\u5757\u672a\u5b89\u88c5\u4e5f\u672a\u6253\u5305\u3002",
    "Transform\u3001\u97f3\u9891\u3001\u8863\u7269\u3001\u5355\u901a\u9053\u6bdb\u53d14\u00d7\u3001BC7\u548c\u539f\u751f\u7269\u7406\u63a7\u5236\u5df2\u5b8c\u6210\u72ec\u7acb\u9a8c\u8bc1\uff1b\u539f\u751f\u5019\u9009\u9ed8\u8ba4\u5173\u95ed\uff0c\u672a\u8bc1\u660e\u5b9e\u9645\u5e27\u7387\u63d0\u5347\u3002\u5b8c\u6574\u591a\u706f\u4e0e\u539f\u751f\u76ae\u80a4\u540e\u7aef\u7f3a\u5931\u3002",
    "VRS\u4e0eOFXR\u5b8c\u6210\u72ec\u7acb\u5b89\u88c5/\u56de\u9000\u9a8c\u8bc1\uff0c\u771f\u5b9e\u5934\u663e\u672a\u5168\u9762\u9a8c\u6536\uff1b\u7b2c\u4e09\u65b9\u6bdb\u53d1\u4e0e\u5168\u5e93\u9884\u6784\u5efa\u4e0d\u572803\u8303\u56f4\u5185\u3002",
    "13\u7248\u56fe\u6587\u6307\u5357\u4ec5\u9002\u752813\uff1b03\u8be6\u7ec6\u8303\u56f4\u89c1\u7248\u672c\u517c\u5bb9\u8bf4\u660e\u3002\u65e703\u7f3a\u5c11\u540e\u7eed\u5b98\u65b9\u5b89\u5168\u4fee\u590d\uff0c\u4f18\u5148\u4f7f\u7528\u65b0\u7248\u3002"},"03 \u517c\u5bb9\u8303\u56f4");
   var legacyScroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Theme.Page};
   legacyCard.Dock=DockStyle.Top;legacyScroll.Controls.Add(legacyCard);legacyGrid.Controls.Add(legacyScroll,0,1);legacyHelpHost.Controls.Add(legacyGrid);
   legacyScroll.Resize+=(s,e)=>legacyCard.FitWidth(Math.Max(400,legacyScroll.ClientSize.Width-20));legacyCard.FitWidth(730);
   guideHost=new GuidePane();content.Controls.Add(guideHost);
   // Log page
   logHost=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Page,Visible=false};content.Controls.Add(logHost);
   var lg=Grid(3,1);Rows(lg,65,124,0);lg.Controls.Add(Heading("安装进度与运行日志","当前步骤、真实缓存进度及完整技术日志均显示在这里。"),0,0);
   var progressCard=new RoseCard{Dock=DockStyle.Fill,Margin=new Padding(0,0,0,10)};var pg=Grid(3,1);Rows(pg,24,22,0);var pgHeader=Grid(1,2);Cols(pgHeader,0,180);progressTitle=FillLabel("等待开始",11,true,Theme.Deep);progressElapsed=FillLabel("",9,false,Theme.Muted);progressElapsed.TextAlign=ContentAlignment.MiddleRight;pgHeader.Controls.Add(progressTitle,0,0);pgHeader.Controls.Add(progressElapsed,1,0);pg.Controls.Add(pgHeader,0,0);operationProgress=new ProgressBar{Dock=DockStyle.Fill,Margin=new Padding(0,3,0,0),Minimum=0,Maximum=100,Style=ProgressBarStyle.Continuous,MarqueeAnimationSpeed=30};pg.Controls.Add(operationProgress,0,1);progressDetail=FillLabel("选择安装、检查或恢复后显示实际进度。",9,false,Theme.Text);progressDetail.TextAlign=ContentAlignment.MiddleLeft;pg.Controls.Add(progressDetail,0,2);progressCard.Controls.Add(pg);lg.Controls.Add(progressCard,0,1);progressTimer.Tick+=(a,b2)=>RenderProgress();FormClosed+=(a,b2)=>{progressTimer.Dispose();routeTimer.Dispose();};
   var lc=new RoseCard{Dock=DockStyle.Fill,BackColor=Theme.White};log=new TextBox{Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Both,WordWrap=false,ReadOnly=true,Font=new Font("Consolas",10),BorderStyle=BorderStyle.None,BackColor=Theme.White,ForeColor=Theme.Text};lc.Controls.Add(log);lg.Controls.Add(lc,0,2);logHost.Controls.Add(lg);
   // Footer
   var foot=Grid(1,2);Cols(foot,0,434);foot.BackColor=Theme.White;foot.Padding=new Padding(20,12,20,12);frame.Controls.Add(foot,0,2);
   var state=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Theme.White};summary=FillLabel("",11,true);status=FillLabel("就绪 · 先选游戏根目录",9,false,Theme.Muted);summary.Dock=DockStyle.None;status.Dock=DockStyle.None;state.Controls.Add(summary);state.Controls.Add(status);state.Resize+=(a,b)=>{summary.SetBounds(0,3,state.Width,25);status.SetBounds(0,30,state.Width,20);};foot.Controls.Add(state,0,0);
   var action=Grid(2,3);Rows(action,45,30);Cols(action,120,130,0);action.Padding=new Padding(0,4,4,0);
   check=ButtonOf("环境检查",112);restore=ButtonOf("恢复原文件",122);install=ButtonOf("▶  开始安装",155,true);
   foreach(var b in new[]{check,restore,install})b.Dock=DockStyle.Fill;
   action.Controls.Add(check,0,0);action.Controls.Add(restore,1,0);action.Controls.Add(install,2,0);
   dependencyCheck=new RoseButton(false){Text="依赖检查",AccessibleName="依赖检查",Height=28,Width=112,Font=Theme.Font(9,true),Margin=new Padding(0,4,0,0),Anchor=AnchorStyles.Right|AnchorStyles.Top};
   action.Controls.Add(dependencyCheck,2,1);foot.Controls.Add(action,1,0);
   dependencyCheck.Click+=(s,e)=>OpenDependencyCheck();
   nSetup.Click+=(s,e)=>ShowConfig(rootCard,nSetup);nCore.Click+=(s,e)=>ShowConfig(coreCard,nCore);nRender.Click+=(s,e)=>ShowConfig(renderCard,nRender);nHelp.Click+=(s,e)=>ShowPage(SelectedVersion.IsLegacy?legacyHelpHost:helpHost,nHelp);nGuide.Click+=(s,e)=>{if(!SelectedVersion.IsLegacy){ShowPage(guideHost,nGuide);guideHost.ShowSection(0);}};nPerfGuide.Click+=(s,e)=>{if(!SelectedVersion.IsLegacy){ShowPage(guideHost,nPerfGuide);guideHost.ShowSection(6);}};nLog.Click+=(s,e)=>ShowPage(logHost,nLog);
   gameVersion.SelectedIndexChanged+=(s,e)=>{ResetEnvironment();brandSub.Text="OPTIMIZATION SUITE   /   "+SelectedVersion.GameVersion;SwitchVersion();};
   profile.SelectedIndexChanged+=(s,e)=>{if(switchingVersion)return;ResetEnvironment();if(profile.SelectedIndex==3||priorProfileIndex==3)fg.Checked=false;priorProfileIndex=profile.SelectedIndex;SetControls(!busy);UpdateSummary();};
   opt.CheckedChanged+=(s,e)=>{if(switchingVersion)return;if(!opt.Checked){bc7.Checked=false;perf.Checked=false;}SetControls(!busy);UpdateSummary();};
   perf.CheckedChanged+=(s,e)=>{if(!switchingVersion)UpdateSummary();};bc7.CheckedChanged+=(s,e)=>{if(!switchingVersion)UpdateSummary();};vrs.SelectedIndexChanged+=(s,e)=>{if(!switchingVersion){ResetEnvironment();SetControls(!busy);UpdateSummary();}};replace.CheckedChanged+=(s,e)=>{if(!switchingVersion)ResetEnvironment();};fg.CheckedChanged+=(s,e)=>{if(!switchingVersion)UpdateSummary();};
   check.Click+=(s,e)=>CheckEnvironment();install.Click+=(s,e)=>Start(false,false);restore.Click+=(s,e)=>Start(false,true);
   FormClosing+=(s,e)=>{if(busy){e.Cancel=true;MessageBox.Show("安装或检查仍在运行，请等待完成。",Text);}};
   ShowConfig(rootCard,nSetup);SetControls(true);UpdateSummary();
   if(!preview)Shown+=(s,e)=>CheckForInstallerUpdate();
  }
  void ResetEnvironment(){if(environment==null)return;environment=null;ApplyVersionLabels();SetControls(!busy);UpdateSummary();}
  async void CheckEnvironment(){
   if(busy)return;if(String.IsNullOrWhiteSpace(root.Text)){ShowConfig(rootCard,nSetup);MessageBox.Show("请选择 VaM 根目录",Text);return;}
   environment=null;ApplyVersionLabels();var job=BuildJob(true,false);
   busy=true;SetControls(false);log.Clear();status.Text="正在只读检查游戏文件…";progressTitle.Text="正在检查环境";progressDetail.Text="检查现有文件、安装记录和可安装模块。";operationProgress.Style=ProgressBarStyle.Marquee;ShowPage(logHost,nLog);
   EnvironmentReport report;
   try{report=await Task.Run(()=>EnvironmentProbe.Inspect(job,WriteLog));}
   catch(Exception ex){WriteLog(ex.ToString());report=new EnvironmentReport{Detail="环境检查未完成："+InstallerErrorText.Describe(ex)+"\r\n请查看运行日志，核对游戏目录及安装记录。"};}
   busy=false;environment=report;
   switchingVersion=true;
   try{
    if(report.Base!=EnvironmentReport.Available)opt.Checked=report.Base==EnvironmentReport.Installed;
    if(report.Performance!=EnvironmentReport.Available)perf.Checked=report.Performance==EnvironmentReport.Installed;
    if(report.Cache!=EnvironmentReport.Available)prebuild.Checked=false;
    if(report.Bc7!=EnvironmentReport.Available)bc7.Checked=false;
    if(report.Mode!=null&&vrsCodes.Contains(report.Mode))vrs.SelectedIndex=vrsCodes.IndexOf(report.Mode);
    if(report.Fg!=EnvironmentReport.Available)fg.Checked=report.Fg==EnvironmentReport.Installed;
   }finally{switchingVersion=false;}
   ApplyVersionLabels();MarkEnvironment();SetControls(true);UpdateSummary();
   status.Text="环境检查完成 · 已更新可安装功能";progressTitle.Text="环境检查完成";progressDetail.Text="已更新功能选择页。";operationProgress.Style=ProgressBarStyle.Continuous;operationProgress.Value=100;
   ShowConfig(coreCard,nCore);
   using(var dlg=new Form{Text="环境检查结果",StartPosition=FormStartPosition.CenterParent,Size=new Size(720,600),Font=Theme.Font(10),MinimizeBox=false,MaximizeBox=false}){
    var detail=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Text=report.Summary(),WordWrap=true,BackColor=Color.White};
    var ok=new Button{Text="确定",Dock=DockStyle.Bottom,Height=40,DialogResult=DialogResult.OK};dlg.Controls.Add(detail);dlg.Controls.Add(ok);dlg.AcceptButton=ok;dlg.ShowDialog(this);
   }
  }
  void MarkEnvironment(){
   if(environment==null)return;
   SetCopy(optRow,environment.UiOnly?"通用功能兼容模式":"基础优化整合","状态："+EnvironmentReport.Label(environment.Base));
   SetCopy(perfRow,"VaM.Performance","状态："+EnvironmentReport.Label(environment.Performance));
   SetCopy(prebuildRow,SelectedVersion.IsLegacy?"保留现有核心文件":"预构建缓存","状态："+EnvironmentReport.Label(environment.Cache));
   SetCopy(bc7Row,"BC7 缓存","状态："+EnvironmentReport.Label(environment.Bc7));
   renderHint.Text="运行路线："+EnvironmentReport.Label(environment.Render)+" · VRS："+EnvironmentReport.Label(environment.Vrs)+" · 补帧："+EnvironmentReport.Label(environment.Fg);
  }
  void OpenDependencyCheck(){
   if(busy)return;
   var dialog=new DependencyDialog(BuildJob(true,false));
   // Existing offscreen preview mode is also used by the UI fixture; the production dialog stays modal.
   if(preview){dialog.ShowInTaskbar=false;dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new Point(-15000,-15000);dialog.FormClosed+=(a,b)=>dialog.Dispose();dialog.Show(this);return;}
   using(dialog)dialog.ShowDialog(this);
  }
  async void CheckForInstallerUpdate(){
   UpdateRelease release;
   try{release=await Task.Run(()=>InstallerUpdater.Check());}
   catch(Exception ex){if(!IsDisposed){WriteLog("更新检查未完成："+InstallerErrorText.DescribeUpdate(ex));WriteLog(ex.ToString());}return;}
   if(release==null)return;
   while(!IsDisposed&&(busy||Form.ActiveForm!=this))await Task.Delay(500);
   if(IsDisposed||Disposing)return;
   if(MessageBox.Show(this,"发现正式版 "+release.Tag+"（当前 v"+Program.Version+"）。\n下载约 "+Math.Ceiling(release.Size/1048576.0)+" MiB，覆盖当前安装器并重新启动？\n不会自动修改 VaM 游戏文件。","安装器更新",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   busy=true;SetControls(false);status.Text="下载并校验新版安装器…";sideStatus.Text="正在更新 "+release.Tag;
   try{
    var progress=new Progress<long>(n=>{if(!IsDisposed)status.Text="下载新版安装器："+(n/1048576.0).ToString("0.0")+" / "+(release.Size/1048576.0).ToString("0.0")+" MiB";});
    await Task.Run(()=>InstallerUpdater.StageAndHandoff(release,n=>((IProgress<long>)progress).Report(n)));
    busy=false;Close();
   }catch(Exception ex){busy=false;SetControls(true);sideStatus.Text="v"+Program.Version+"  ·  本地安装";status.Text="更新失败 · 原安装器保留";WriteLog(ex.ToString());MessageBox.Show(this,InstallerErrorText.DescribeUpdate(ex),"安装器更新未完成",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  }
  RoseButton Nav(string text){var b=new RoseButton(false){Text=text,Dock=DockStyle.Fill,Margin=new Padding(0,3,0,5),TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(14,0,0,0),ForeColor=Theme.Muted,Font=Theme.Font(10,true)};b.SetTint(Theme.White);return b;}
  void ShowPage(Panel panel,RoseButton active){foreach(var p in new Panel[]{configHost,helpHost,legacyHelpHost,guideHost,logHost})p.Visible=p==panel;panel.BringToFront();if(panel==guideHost)guideHost.EnsureLoaded();foreach(RoseButton n in new[]{nSetup,nCore,nRender,nHelp,nGuide,nPerfGuide,nLog}){n.SetTint(n==active?Theme.Blush:Theme.White);n.ForeColor=n==active?Theme.Deep:Theme.Muted;}}
  void ShowConfig(Control item,RoseButton active){ShowPage(configHost,active);configHost.ScrollControlIntoView(item);}
  static void HelpSection(FlowLayoutPanel list,string header,string desc,string[] items,string source){
   var card=new InfoCard(header,desc,items,source);list.Controls.Add(card);card.FitWidth(730);
  }
  VersionProfile SelectedVersion {get{return VersionProfile.For(gameVersion.SelectedIndex==1?VersionProfile.V03:VersionProfile.V13);}}
  bool NativeFgAvailable {get{return !SelectedVersion.IsLegacy&&SelectedVersion.RenderCertified&&profile.SelectedIndex==3&&SelectedVrsCode=="auto";}}
  string SelectedVrsCode {get{return vrs.SelectedIndex>=0&&vrs.SelectedIndex<vrsCodes.Count?vrsCodes[vrs.SelectedIndex]:"none";}}
  static void SetCopy(Panel p,string title,string desc){foreach(Control c in p.Controls){var l=c as Label;if(l!=null)l.Text=l.Font.Bold?title:desc;}}
  void ApplyVersionLabels(){
   bool legacy=SelectedVersion.IsLegacy;
   if(legacy){
    SetCopy(coreHeading,VersionProfile.LegacyCompatibilityLabel,"Mono\u3001\u5706\u76d8\u3001\u72ec\u7acb\u5185\u5b58\u53ca\u53ef\u9009\u6a21\u5757");
    SetCopy(optRow,"03 \u72ec\u7acb\u517c\u5bb9\u5305","Mono / \u5706\u76d8 / \u516b\u9879\u5df2\u72ec\u7acb\u9a8c\u8bc1\u5185\u5b58\u6a21\u5757");
    SetCopy(perfRow,SelectedVersion.PerformanceCertified?"03 \u539f\u751f\u6027\u80fd\u5019\u9009":"03 \u539f\u751f\u6027\u80fd\u5019\u9009\uff08\u5f85\u5f00\u653e\uff09","Transform\u3001\u97f3\u9891\u3001\u8863\u7269\u4e0e\u5355\u901a\u9053\u6bdb\u53d14\u00d7\uff1b\u539f\u751f\u5019\u9009\u9700\u660e\u786e\u542f\u7528");
    SetCopy(prebuildRow,"\u4fdd\u7559\u73b0\u6709\u6838\u5fc3\u6587\u4ef6","\u4e0d\u66ff\u6362 Assembly-CSharp / Mono\uff1b\u4ec5\u542f\u7528\u517c\u5bb9\u6a21\u5757");
    SetCopy(bc7Row,SelectedVersion.Bc7Certified?"03 BC7 \u7f13\u5b58\u8f6c\u6362":"03 BC7 \u5019\u9009\uff08\u5f85\u5f00\u653e\uff09","\u53ea\u8f6c\u6362\u5f53\u524d03\u5185\u7f6e\u7f13\u5b58\uff0c\u53ef\u7cbe\u786e\u56de\u9000");
    renderHint.Text="03 VRS / OFXR \u5b89\u88c5\u56de\u9000\u5df2\u9a8c\u8bc1\uff0c\u771f\u5b9e\u5934\u663e\u672a\u5168\u9762\u9a8c\u6536";
    nHelp.Text="03兼容说明";nGuide.Text="13图文指南（非03）";nPerfGuide.Text="13性能图解（非03）";
   }else{
    SetCopy(coreHeading,"优化模块","基础整合组 + 独立性能模块");
    SetCopy(optRow,"基础优化整合","Load · Memory · Quest3TriggerUI");
    SetCopy(perfRow,"VaM.Performance","CPU / GPU 物理及渲染优化");
    SetCopy(prebuildRow,"预构建缓存","大资源库可关闭，游戏中按需生成");
    SetCopy(bc7Row,"BC7 预建缓存","可选全库转换，首次耗时");
    renderHint.Text="直连眼追未验证时自动使用固定 VRS";nHelp.Text="◆   功能说明";nGuide.Text="图文使用指南";nPerfGuide.Text="性能优化图解";
   }
   nGuide.Enabled=!legacy;nPerfGuide.Enabled=!legacy;
  }
  void SwitchVersion(){
   switchingVersion=true;
   try{
    var saved=priorVersionIndex==1?modules03:modules13;
    saved.Opt=opt.Checked;saved.Perf=perf.Checked;saved.Bc7=bc7.Checked;saved.Prebuild=prebuild.Checked;saved.Fg=fg.Checked;saved.Replace=replace.Checked;saved.Vrs=SelectedVrsCode;
    priorVersionIndex=gameVersion.SelectedIndex;var selected=SelectedVersion;
    saved=selected.IsLegacy?modules03:modules13;
    opt.Checked=selected.OptimizationCertified&&saved.Opt;perf.Checked=selected.PerformanceCertified&&saved.Perf;bc7.Checked=selected.Bc7Certified&&saved.Bc7;prebuild.Checked=(selected.PrebuildCertified||selected.IsLegacy)&&saved.Prebuild;
    fg.Checked=selected.FgCertified&&saved.Fg&&profile.SelectedIndex!=3;replace.Checked=selected.RenderCertified&&saved.Replace;
    vrs.Items.Clear();vrsCodes.Clear();
    vrs.Items.Add("不安装 VRS");vrsCodes.Add("none");
    if(selected.DynamicVrsCertified){vrs.Items.Add("自动眼追 / 固定 VRS 回退");vrsCodes.Add("auto");}
    if(selected.FixedVrsCertified){vrs.Items.Add("仅固定 VRS");vrsCodes.Add("fixed");}
    vrs.SelectedIndex=Math.Max(0,vrsCodes.IndexOf(saved.Vrs));
    ApplyVersionLabels();
   }finally{switchingVersion=false;}
   SetControls(!busy);UpdateSummary();
  }
  void UpdateSummary(){
   if(summary==null)return;var selected=SelectedVersion;versionHint.Text=selected.StatusReason;
   if(!selected.Certified){summary.Text=(selected.IsLegacy?VersionProfile.LegacyCompatibilityLabel:"VaM "+selected.GameVersion)+" / 仅可检查";return;}
   var parts=new System.Collections.Generic.List<string>();
   if(selected.OptimizationCertified&&opt.Checked)parts.Add(selected.IsLegacy?"基础包":"基础优化");
   if(selected.PerformanceCertified&&perf.Checked&&opt.Checked)parts.Add("Performance");
   if(selected.RenderCertified&&SelectedVrsCode!="none")parts.Add("VRS");
   if(selected.FgCertified&&fg.Checked&&profile.SelectedIndex!=3)parts.Add("OFXR");
   if(NativeFgAvailable&&fg.Checked)parts.Add("Native68");
   string choice=parts.Count==0?"仅运行环境":String.Join("  +  ",parts.ToArray());
   summary.Text=selected.IsLegacy?VersionProfile.LegacyCompatibilityLabel+" / "+choice:choice;
  }
  void RenderProgress(){progressTitle.Text=progressState.Stage;progressDetail.Text=progressState.Detail;progressElapsed.Text="已耗时 "+InstallerProgressState.Duration((long)workClock.Elapsed.TotalSeconds);operationProgress.Style=progressState.Percent.HasValue?ProgressBarStyle.Continuous:ProgressBarStyle.Marquee;if(progressState.Percent.HasValue)operationProgress.Value=progressState.Percent.Value;status.Text=progressState.Stage+(progressState.Percent.HasValue?" · "+progressState.Percent.Value+"%":"")+" · "+InstallerProgressState.Duration((long)workClock.Elapsed.TotalSeconds);}
  void WriteLog(string line){if(IsDisposed)return;if(InvokeRequired){BeginInvoke(new Action<string>(WriteLog),line);return;}log.AppendText(line+Environment.NewLine);if(busy&&workClock.IsRunning&&progressState.Apply(line))RenderProgress();}
  async void Start(bool checking,bool restoring){
   if(busy)return;
   if(!SelectedVersion.Certified&&(!checking||restoring))return;
   if(!checking&&!restoring&&environment==null){CheckEnvironment();return;}
   if(String.IsNullOrWhiteSpace(root.Text)){ShowConfig(rootCard,nSetup);MessageBox.Show("请选择 VaM 根目录",Text);return;}
   var job=BuildJob(checking,restoring);
   if(!restoring&&job.Optimize&&(job.UnknownPreserved03||job.UnknownPreserved13||job.UnknownMono)){
    string msg="检测到游戏核心或 Mono 与已知版本不同。\n\n可使用通用功能兼容模式：保留现有 Assembly-CSharp 和 Mono，不需要原版备份。自动检查圆盘、键盘及相关功能所需接口；个别不兼容的功能将停用。此模式不安装补帧、VRS、GC 或原生性能补丁。\n\n是否继续使用通用功能兼容模式？";
    if(MessageBox.Show(this,msg,"通用功能兼容模式",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    job.UiOnly=true;job.PreserveCore=false;job.Render=false;job.Fg=false;job.NativeFg=false;job.Performance=false;job.Bc7=false;job.Prebuild=false;
   }

   if(!restoring&&!job.UiOnly&&job.Optimize&&job.GameVersion==VersionProfile.V03&&job.UnknownPreserved03){
    {
     if(MessageBox.Show(this,"\u68c0\u6d4b\u5230 03 \u6e38\u620f\u6838\u5fc3\u5df2\u4fee\u6539\u3002\u662f\u5426\u4f7f\u7528\u4fdd\u7559\u6838\u5fc3\u7684\u517c\u5bb9\u6a21\u5f0f\uff1f\n\u4ec5\u5b89\u88c5\u901a\u8fc7\u68c0\u67e5\u7684\u5185\u5b58\u6a21\u5757\uff0c\u4e0d\u4f1a\u66ff\u6362 Assembly-CSharp \u6216 Mono\uff0c\u4e0d\u5b89\u88c5\u5706\u76d8\u3001VRS\u3001FG \u6216\u539f\u751f\u6027\u80fd\u8865\u4e01\u3002","\u4fdd\u7559\u6838\u5fc3\u517c\u5bb9\u5b89\u88c5",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
     job.PreserveCore=true;prebuild.Checked=true;
    }
    job.Render=false;job.Fg=false;job.NativeFg=false;job.Performance=false;job.Bc7=false;job.Prebuild=false;
   }
   if(!restoring&&!job.UiOnly&&job.Optimize&&job.GameVersion==VersionProfile.V13&&job.UnknownPreserved13){
    if(MessageBox.Show(this,"\u68c0\u6d4b\u5230 13 \u6e38\u620f\u6838\u5fc3\u5df2\u4fee\u6539\u3002\u662f\u5426\u4f7f\u7528\u4fdd\u7559\u6838\u5fc3\u7684\u517c\u5bb9\u6a21\u5f0f\uff1f\n\u4ec5\u5b89\u88c5\u901a\u8fc7\u68c0\u67e5\u7684\u5185\u5b58\u6a21\u5757\uff0c\u4e0d\u66ff\u6362 Assembly-CSharp \u6216 Mono\uff0c\u4e0d\u542f\u7528\u5706\u76d8\u3001VRS\u3001FG\u3001\u539f\u751f\u76ae\u80a4\u6216 GC \u4fee\u6539\u3002","\u4fdd\u7559\u6838\u5fc3\u517c\u5bb9\u5b89\u88c5",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    job.PreserveCore=true;job.Render=false;job.Fg=false;job.NativeFg=false;job.Performance=false;job.Bc7=false;job.Prebuild=false;
   }
   if(!restoring&&job.PreserveCore&&job.Optimize){job.Performance=false;job.Prebuild=false;}

   if(!checking&&!restoring&&job.Render){try{routeHint.Text=RenderRoutePolicy.Inventory(root.Text);if(RenderRoutePolicy.HasRecord(root.Text)){if(MessageBox.Show(this,RenderRoutePolicy.AppendConfirmation(root.Text,job.Profile),"追加运行路线",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;job.AddCompatibleRoute=true;job.Optimize=false;job.Performance=false;job.Bc7=false;job.Prebuild=false;}}catch(Exception ex){MessageBox.Show(this,InstallerErrorText.Describe(ex),"无法检查运行路线",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}}
   if(!checking&&!job.AddCompatibleRoute){var prompt=restoring?"恢复本套件的已记录事务？":"对所选 VaM 目录安装所选功能？请先退出游戏。";if(!restoring&&job.Render)prompt+=RenderRoutePolicy.Confirmation(job.Profile);if(!restoring&&replace.Checked&&SelectedVersion.RenderCertified)prompt+="\n\n已勾选备份并替换冲突的渲染文件。原有 VR 补丁可能暂时被替换，可通过恢复原文件还原。";if(SelectedVersion.IsLegacy&&!restoring)prompt+="\n\n03\u4e3a\u6709\u9650\u517c\u5bb9\u7248\uff1b\u65e7\u7248\u7f3a\u5c11\u540e\u7eed\u5b98\u65b9\u5b89\u5168\u4fee\u590d\u3002\u5b8c\u6574\u591a\u706f\u6bdb\u53d1\u3001\u76ae\u80a4\u539f\u751f\u52a0\u901f\u3001\u7b2c\u4e09\u65b9\u6bdb\u53d1\u548c\u5168\u91cf\u9884\u6784\u5efa\u672a\u5b89\u88c5\u3002";if(MessageBox.Show(this,prompt,Text,MessageBoxButtons.YesNo,restoring?MessageBoxIcon.Question:MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;}
   if(!restoring&&!job.AddCompatibleRoute&&job.Optimize&&!job.PreserveCore&&!job.UiOnly){
    try{
     var recovery=CoreRecovery.Inspect(job.Root,job.GameVersion);
     if(recovery!=null){
      recovery.AutoLocate();
      string details=String.Join("\n",recovery.Record.Entries.Select(x=>x.Relative).ToArray());
      string action=checking?"\u6062\u590d\u540e\u7ee7\u7eed\u68c0\u67e5":"\u6062\u590d\u540e\u7ee7\u7eed\u5b89\u88c5";
      string warning="\u68c0\u6d4b\u5230\u6e38\u620f\u6838\u5fc3\u6587\u4ef6\u88ab\u4fee\u6539\uff1a\n"+details+"\n\n\u66ff\u6362\u540e\uff0c\u4e4b\u524d\u7684\u6838\u5fc3\u4fee\u6539\u548c\u4f9d\u8d56\u5b83\u7684 UIAssist \u7b49\u63d2\u4ef6\u53ef\u80fd\u5931\u6548\u3002\u5b89\u88c5\u5668\u5c06\u5148\u5907\u4efd\u73b0\u6709\u6587\u4ef6\uff0c\u53ea\u66ff\u6362\u4e0a\u8ff0\u6587\u4ef6\uff0c\u4e0d\u4f1a\u5220\u9664\u63d2\u4ef6\u6216\u66f4\u6539\u573a\u666f\u3002\u4ee5\u540e\u70b9\u51fb\u201c\u6062\u590d\u539f\u6587\u4ef6\u201d\u53ef\u8fd8\u539f\u4e4b\u524d\u7684\u4fee\u6539\u7248\u3002";
      if(!recovery.Complete){
       if(MessageBox.Show(this,warning+"\n\n\u672a\u627e\u5230\u6240\u6709\u540c\u7248\u672c\u539f\u6587\u4ef6\u3002\u662f\u5426\u9009\u62e9\u4e00\u4e2a\u81ea\u5df1\u7684\u539f\u7248 VaM \u76ee\u5f55\u4f5c\u4e3a\u6062\u590d\u6765\u6e90\uff1f","\u6838\u5fc3\u6587\u4ef6\u4e0d\u5339\u914d",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
       using(var pick=new FolderBrowserDialog()){pick.Description="\u9009\u62e9\u540c\u7248\u672c\u539f\u7248 VaM \u76ee\u5f55";if(pick.ShowDialog(this)!=DialogResult.OK)return;recovery.Locate(pick.SelectedPath);}
       if(!recovery.Complete){MessageBox.Show(this,"\u6240\u9009\u6587\u4ef6\u672a\u901a\u8fc7\u5bf9\u5e94\u7248\u672c\u7684\u539f\u7248\u6821\u9a8c\u3002\u8bf7\u4f7f\u7528\u5b98\u65b9\u66f4\u65b0\u5de5\u5177\u5728\u72ec\u7acb\u76ee\u5f55\u51c6\u5907\u5bf9\u5e94\u539f\u7248\uff0c\u672a\u4fee\u6539\u73b0\u6709\u6587\u4ef6\u3002",Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
      }
      if(MessageBox.Show(this,warning+"\n\n\u539f\u7248\u6821\u9a8c\u5df2\u901a\u8fc7\u3002\u662f\u5426\u540c\u610f"+action+"\uff1f","\u786e\u8ba4\u6838\u5fc3\u6587\u4ef6\u6062\u590d",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
      job.Recovery=recovery;
     }
    }catch(Exception ex){MessageBox.Show(this,InstallerErrorText.Describe(ex),"\u6838\u5fc3\u6587\u4ef6\u68c0\u67e5\u672a\u5b8c\u6210",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
   }
   string operation=checking?"环境检查":restoring?"恢复":"安装";busy=true;log.Clear();progressState.Reset();workClock.Restart();progressTimer.Start();RenderProgress();SetControls(false);ShowPage(logHost,nLog);
   try{await Task.Run(()=>job.Execute(WriteLog));progressTimer.Stop();workClock.Stop();progressState.Finish(true,operation);RenderProgress();string uiResult=job.UiOnly&&!restoring?"\n\n通用功能兼容检查通过。原有核心文件保持不变。实际VR交互需进入游戏确认。"+(job.UiHeadStatus=="false"?"\n部分功能未通过兼容检查，已停用；详见运行日志。":""):"";MessageBox.Show(this,operation+"已完成！\n"+progressState.Detail+uiResult,Text,MessageBoxButtons.OK,MessageBoxIcon.Information);}
   catch(Exception ex){WriteLog(ex.ToString());progressTimer.Stop();workClock.Stop();progressState.Finish(false,operation);RenderProgress();MessageBox.Show(this,InstallerErrorText.Describe(ex),operation+"未完成",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   finally{progressTimer.Stop();workClock.Stop();busy=false;ResetEnvironment();SetControls(true);routeHint.Text=RenderRoutePolicy.Inventory(root.Text);}
  }
  Job BuildJob(bool checking,bool restoring){
   var selected=SelectedVersion;
   return new Job{Root=root.Text,GameVersion=selected.GameVersion,Profile=new[]{"VDXR","PSP-SteamVR","PICOXR","SteamVR-OpenVR"}[profile.SelectedIndex],Vrs=SelectedVrsCode,Optimize=selected.OptimizationCertified&&opt.Checked&&(environment==null||environment.Base==EnvironmentReport.Available),Performance=selected.PerformanceCertified&&perf.Checked&&opt.Checked&&(environment==null||environment.Performance==EnvironmentReport.Available),Render=(selected.RenderCertified||!selected.Certified)&&(environment==null||environment.Render==EnvironmentReport.Available),Fg=selected.FgCertified&&fg.Checked&&profile.SelectedIndex!=3&&(environment==null||environment.Fg==EnvironmentReport.Available),NativeFg=NativeFgAvailable&&fg.Checked&&(environment==null||environment.Fg==EnvironmentReport.Available),Bc7=selected.Bc7Certified&&bc7.Checked&&(environment==null||environment.Bc7==EnvironmentReport.Available),Prebuild=selected.PrebuildCertified&&prebuild.Checked&&(environment==null||environment.Cache==EnvironmentReport.Available),PreserveCore=selected.IsLegacy&&opt.Checked&&prebuild.Checked&&(environment==null||environment.Cache==EnvironmentReport.Available),Replace=selected.RenderCertified&&replace.Checked,Check=checking,Restore=restoring};
  }
  void SetControls(bool enabled){
   var selected=SelectedVersion;
   bool installable=enabled&&selected.Certified,optimization=enabled&&selected.OptimizationCertified,full=enabled&&selected.OptimizationCertified&&opt.Checked,render=enabled&&selected.RenderCertified;
   foreach(Control c in new Control[]{root,browse,gameVersion,check,dependencyCheck})c.Enabled=enabled;
   profile.Enabled=installable;vrs.Enabled=render&&(selected.FixedVrsCertified||selected.DynamicVrsCertified);replace.Enabled=render;opt.Enabled=optimization;
   install.Enabled=installable&&(selected.RenderCertified||opt.Checked);restore.Enabled=installable;
   if(profile.SelectedIndex==3){SetCopy(fgRow,"Native68 \u8865\u5e27","13 / SteamVR-OpenVR / \u81ea\u52a8 VRS CE0");if(!NativeFgAvailable)fg.Checked=false;}else SetCopy(fgRow,"OFXR 2\u00d7 \u8865\u5e27","OpenXR");
   fg.Enabled=render&&(NativeFgAvailable||(selected.FgCertified&&profile.SelectedIndex!=3));bc7.Enabled=full&&selected.Bc7Certified;prebuild.Enabled=full&&(selected.PrebuildCertified||selected.IsLegacy);perf.Enabled=full&&selected.PerformanceCertified;
   if(environment!=null){
    opt.Enabled=optimization&&environment.Base==EnvironmentReport.Available;
    perf.Enabled=full&&environment.Performance==EnvironmentReport.Available;
    prebuild.Enabled=full&&environment.Cache==EnvironmentReport.Available;
    bc7.Enabled=full&&environment.Bc7==EnvironmentReport.Available;
    vrs.Enabled=render&&environment.Vrs==EnvironmentReport.Available;replace.Enabled=render&&!environment.UiOnly;
    fg.Enabled=render&&environment.Fg==EnvironmentReport.Available;
    MarkEnvironment();
    install.Enabled=installable&&(environment.Base==EnvironmentReport.Available&&opt.Checked||environment.Render==EnvironmentReport.Available);
   }
  }
  protected override bool ShowWithoutActivation{get{return preview||base.ShowWithoutActivation;}}
  public static void SavePreview(string output,bool helpPage,bool guidePage=false){
   using(var f=new InstallerForm(true)){
    f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-15000,-15000);f.root.Text=@"D:\Games\VaM";f.Show();Application.DoEvents();
    if(helpPage){f.ShowPage(f.helpHost,f.nHelp);Application.DoEvents();}if(guidePage){f.ShowPage(f.guideHost,f.nGuide);Application.DoEvents();}
    using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,f.Width,f.Height));b.Save(output,ImageFormat.Png);}f.Close();
   }
  }
 }
}
