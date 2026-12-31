using System;
using System.Drawing;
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
  TextBox root,log;ComboBox profile,vrs;CheckBox opt,perf,fg,bc7,replace,prebuild;RoseButton browse,install,check,restore;
  Label status,summary,sideStatus;Panel content,configHost,logHost,helpHost;GuidePane guideHost;RoseCard rootCard,coreCard,renderCard;
  RoseButton nSetup,nCore,nRender,nHelp,nGuide,nPerfGuide,nLog;bool busy=false,preview=false;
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
   preview=previewMode; Text="VaM Optimization Suite | 1.22.0.13";Font=Theme.Font(10);StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(1080,770);MinimumSize=new Size(1000,690);AutoScaleMode=AutoScaleMode.Dpi;BackColor=Theme.Page;
   var frame=Grid(3,1);Rows(frame,78,0,78);Controls.Add(frame);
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
   var cfg=Grid(5,1);cfg.Dock=DockStyle.Top;cfg.Height=602;Rows(cfg,60,110,308,89,0);cfg.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));configHost.Controls.Add(cfg);
   cfg.Controls.Add(Heading("定制你的 VaM 安装", "选择游戏目录和需要的组件；安装后可在游戏根目录直接双击 BAT。"),0,0);
   rootCard=new RoseCard{Dock=DockStyle.Fill,Margin=new Padding(0,0,0,12)};var pathgrid=Grid(2,1);Rows(pathgrid,29,0);pathgrid.Controls.Add(FillLabel("游戏根目录",12,true),0,0);var pathrow=Grid(1,2);Cols(pathrow,0,100);root=new TextBox{Dock=DockStyle.Fill,Font=Theme.Font(11),BackColor=Theme.White,ForeColor=Theme.Text,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(0,3,12,0)};pathrow.Controls.Add(root,0,0);browse=ButtonOf("浏览目录",95);browse.Dock=DockStyle.Fill;browse.Margin=Padding.Empty;pathrow.Controls.Add(browse,1,0);pathgrid.Controls.Add(pathrow,0,1);rootCard.Controls.Add(pathgrid);cfg.Controls.Add(rootCard,0,1);
   browse.Click+=(s,e)=>{using(var d=new FolderBrowserDialog()){d.Description="请选择包含 VaM.exe 和 VaM_Data 的文件夹";if(Directory.Exists(root.Text))d.SelectedPath=root.Text;if(d.ShowDialog()==DialogResult.OK)root.Text=d.SelectedPath;}};
   var cards=Grid(1,2);cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));cfg.Controls.Add(cards,0,2);
   coreCard=new RoseCard{Dock=DockStyle.Fill,Margin=new Padding(0,0,8,12)};cards.Controls.Add(coreCard,0,0);var core=Grid(5,1);Rows(core,45,58,58,58,0);
   core.Controls.Add(Heading("优化模块","基础整合组 + 独立性能模块"),0,0);
   opt=new RoseToggle("基础优化整合",true);perf=new RoseToggle("VaM.Performance",true);bc7=new RoseToggle("BC7 预建缓存",false);prebuild=new RoseToggle("预构建缓存",true);
   core.Controls.Add(Row("基础优化整合","Load · Memory · Quest3TriggerUI",opt),0,1);
   core.Controls.Add(Row("VaM.Performance","CPU / GPU 物理及渲染优化",perf),0,2);
   core.Controls.Add(Row("预构建缓存","大资源库可关闭，游戏中按需生成",prebuild),0,3);
   core.Controls.Add(Row("BC7 预建缓存","可选全库转换，首次耗时",bc7),0,4);coreCard.Controls.Add(core);
   renderCard=new RoseCard{Dock=DockStyle.Fill,Margin=new Padding(8,0,0,12)};cards.Controls.Add(renderCard,1,0);var rendering=Grid(4,1);Rows(rendering,45,77,58,0);rendering.Controls.Add(Heading("渲染模块","注视点渲染与光流补帧"),0,0);
   var vr=Grid(2,1);Rows(vr,24,0);vr.Controls.Add(FillLabel("VRS  注视点渲染",10,true),0,0);vrs=Combo("不安装 VRS","自动眼追 / 固定 VRS 回退","仅固定 VRS");vrs.SelectedIndex=1;vr.Controls.Add(vrs,0,1);rendering.Controls.Add(vr,0,1);
   fg=new RoseToggle("OFXR 2× 补帧",true);rendering.Controls.Add(Row("OFXR 2× 补帧","OpenXR，原生 OpenVR 不可用",fg),0,2);
   rendering.Controls.Add(FillLabel("直连眼追未验证时自动使用固定 VRS",8.5f,false,Theme.Deep),0,3);renderCard.Controls.Add(rendering);
   var safety=new RoseCard{Dock=DockStyle.Fill,Margin=new Padding(0,0,0,12)};replace=new RoseToggle("备份并替换冲突渲染组件",false);safety.Controls.Add(Row("备份并替换冲突的 VRS / OpenComposite 文件","默认保留已安装的文件；仅在明确开启时备份并替换冲突项。",replace));cfg.Controls.Add(safety,0,3);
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
   HelpSection(help,"安装与恢复","目标 VaM 1.22.0.13",new[]{"安装器自动校验内置与官方依赖，创建对应游戏根目录 BAT，不修改全局 OpenXR 运行时设置。若遇文件冲突，默认停止或由用户选择备份替换；恢复按事务哈希执行。","启动时自动检查 GitHub 正式版本；确认后下载并校验 SHA-256，只覆盖安装器并重启，不自动修改游戏。"},"版本 0.4");
   HelpSection(help,"v0.4 毛发优化与依赖","默认自研 A9；两种作者模式可选",new[]{"Sally.OnePassHair.4（CC0）：对应头发 → OnePassHair；随安装器内置。","DreamVAM HairMagic 2（CC BY-SA）：对应头发 → HairMagic；内置适配宿主、作者原资源及源码署名，无需再装独立 VAR。","未内置的功能扩展：Embody 对应第一人称；UI Assist/ACE 对应服装编辑；LightLinker 对应灯光；DiviningRod 对应男性对齐；GoingGoingGone 对应男性透明。按需合法取得对应插件。"},"完整功能与依赖清单见 optimization/FEATURE-DEPENDENCIES.md");
   resizeHelp();
   guideHost=new GuidePane();content.Controls.Add(guideHost);
   // Log page
   logHost=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Page,Visible=false};content.Controls.Add(logHost);
   var lg=Grid(2,1);Rows(lg,65,0);lg.Controls.Add(Heading("运行日志","自动解包、依赖检查、组件安装和恢复过程均显示在这里。"),0,0);
   var lc=new RoseCard{Dock=DockStyle.Fill,BackColor=Theme.White};log=new TextBox{Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Both,WordWrap=false,ReadOnly=true,Font=new Font("Consolas",10),BorderStyle=BorderStyle.None,BackColor=Theme.White,ForeColor=Theme.Text};lc.Controls.Add(log);lg.Controls.Add(lc,0,1);logHost.Controls.Add(lg);
   // Footer
   var foot=Grid(1,2);Cols(foot,0,434);foot.BackColor=Theme.White;foot.Padding=new Padding(20,12,20,12);frame.Controls.Add(foot,0,2);
   var state=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Theme.White};summary=FillLabel("",11,true);status=FillLabel("就绪 · 先选游戏根目录",9,false,Theme.Muted);summary.Dock=DockStyle.None;status.Dock=DockStyle.None;state.Controls.Add(summary);state.Controls.Add(status);state.Resize+=(a,b)=>{summary.SetBounds(0,3,state.Width,25);status.SetBounds(0,30,state.Width,20);};foot.Controls.Add(state,0,0);
   var action=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Margin=Padding.Empty,Padding=new Padding(0,4,0,0)};
   check=ButtonOf("环境检查",112);restore=ButtonOf("恢复原文件",122);install=ButtonOf("▶  开始安装",155,true);action.Controls.Add(check);action.Controls.Add(restore);action.Controls.Add(install);foot.Controls.Add(action,1,0);
   nSetup.Click+=(s,e)=>ShowConfig(rootCard,nSetup);nCore.Click+=(s,e)=>ShowConfig(coreCard,nCore);nRender.Click+=(s,e)=>ShowConfig(renderCard,nRender);nHelp.Click+=(s,e)=>ShowPage(helpHost,nHelp);nGuide.Click+=(s,e)=>{ShowPage(guideHost,nGuide);guideHost.ShowSection(0);};nPerfGuide.Click+=(s,e)=>{ShowPage(guideHost,nPerfGuide);guideHost.ShowSection(6);};nLog.Click+=(s,e)=>ShowPage(logHost,nLog);
   profile.SelectedIndexChanged+=(s,e)=>{fg.Enabled=!busy&&profile.SelectedIndex!=3;if(profile.SelectedIndex==3)fg.Checked=false;UpdateSummary();};
   opt.CheckedChanged+=(s,e)=>{bc7.Enabled=!busy&&opt.Checked;prebuild.Enabled=!busy&&opt.Checked;perf.Enabled=!busy&&opt.Checked;if(!opt.Checked){bc7.Checked=false;perf.Checked=false;}UpdateSummary();};
   perf.CheckedChanged+=(s,e)=>UpdateSummary();bc7.CheckedChanged+=(s,e)=>UpdateSummary();vrs.SelectedIndexChanged+=(s,e)=>UpdateSummary();fg.CheckedChanged+=(s,e)=>UpdateSummary();
   check.Click+=(s,e)=>Start(true,false);install.Click+=(s,e)=>Start(false,false);restore.Click+=(s,e)=>Start(false,true);
   FormClosing+=(s,e)=>{if(busy){e.Cancel=true;MessageBox.Show("安装或检查仍在运行，请等待完成。",Text);}};
   ShowConfig(rootCard,nSetup);UpdateSummary();
   if(!preview)Shown+=(s,e)=>CheckForInstallerUpdate();
  }
  async void CheckForInstallerUpdate(){
   UpdateRelease release;
   try{release=await Task.Run(()=>InstallerUpdater.Check());}
   catch(Exception ex){if(!IsDisposed)WriteLog("更新检查未完成："+ex.Message);return;}
   if(release==null)return;
   while(!IsDisposed&&(busy||Form.ActiveForm!=this))await Task.Delay(500);
   if(IsDisposed||Disposing)return;
   if(MessageBox.Show(this,"发现正式版 "+release.Tag+"（当前 v"+Program.Version+"）。\n下载约 "+Math.Ceiling(release.Size/1048576.0)+" MiB，覆盖当前安装器并重新启动？\n不会自动修改 VaM 游戏文件。","安装器更新",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   busy=true;SetControls(false);status.Text="下载并校验新版安装器…";sideStatus.Text="正在更新 "+release.Tag;
   try{
    var progress=new Progress<long>(n=>{if(!IsDisposed)status.Text="下载新版安装器："+(n/1048576.0).ToString("0.0")+" / "+(release.Size/1048576.0).ToString("0.0")+" MiB";});
    await Task.Run(()=>InstallerUpdater.StageAndHandoff(release,n=>((IProgress<long>)progress).Report(n)));
    busy=false;Close();
   }catch(Exception ex){busy=false;SetControls(true);sideStatus.Text="v"+Program.Version+"  ·  本地安装";status.Text="更新失败 · 原安装器保留";WriteLog(ex.ToString());MessageBox.Show(this,ex.Message,"安装器更新",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  }
  RoseButton Nav(string text){var b=new RoseButton(false){Text=text,Dock=DockStyle.Fill,Margin=new Padding(0,3,0,5),TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(14,0,0,0),ForeColor=Theme.Muted,Font=Theme.Font(10,true)};b.SetTint(Theme.White);return b;}
  void ShowPage(Panel panel,RoseButton active){foreach(var p in new Panel[]{configHost,helpHost,guideHost,logHost})p.Visible=p==panel;panel.BringToFront();if(panel==guideHost)guideHost.EnsureLoaded();foreach(RoseButton n in new[]{nSetup,nCore,nRender,nHelp,nGuide,nPerfGuide,nLog}){n.SetTint(n==active?Theme.Blush:Theme.White);n.ForeColor=n==active?Theme.Deep:Theme.Muted;}}
  void ShowConfig(Control item,RoseButton active){ShowPage(configHost,active);configHost.ScrollControlIntoView(item);}
  static void HelpSection(FlowLayoutPanel list,string header,string desc,string[] items,string source){
   var card=new InfoCard(header,desc,items,source);list.Controls.Add(card);card.FitWidth(730);
  }
  void UpdateSummary(){if(summary==null)return;var parts=new System.Collections.Generic.List<string>();if(opt.Checked)parts.Add("基础优化");if(perf.Checked&&opt.Checked)parts.Add("Performance");if(vrs.SelectedIndex>0)parts.Add("VRS");if(fg.Checked&&profile.SelectedIndex!=3)parts.Add("OFXR");summary.Text=parts.Count==0?"仅运行环境":String.Join("  +  ",parts.ToArray());}
  void WriteLog(string line){if(IsDisposed)return;if(InvokeRequired){BeginInvoke(new Action<string>(WriteLog),line);return;}log.AppendText(line+Environment.NewLine);if(busy && (line.StartsWith("STAGE ")||line.StartsWith("WORKER_")||line.StartsWith("CACHE_COMMIT_PROGRESS")||line.StartsWith("RESTORE_PROGRESS")||line.StartsWith("HEARTBEAT")))status.Text=line.Length>100?line.Substring(0,100):line;}
  async void Start(bool checking,bool restoring){
   if(busy)return;if(String.IsNullOrWhiteSpace(root.Text)){ShowConfig(rootCard,nSetup);MessageBox.Show("请选择 VaM 根目录",Text);return;}
   if(!checking){var prompt=restoring?"恢复本套件的已记录事务？":"对所选 VaM 目录安装所选功能？请先退出游戏。";if(MessageBox.Show(prompt,Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;}
   var job=new Job{Root=root.Text,Profile=new[]{"VDXR","PSP-SteamVR","PICOXR","SteamVR-OpenVR"}[profile.SelectedIndex],Vrs=new[]{"none","auto","fixed"}[vrs.SelectedIndex],Optimize=opt.Checked,Performance=perf.Checked&&opt.Checked,Fg=fg.Checked&&profile.SelectedIndex!=3,Bc7=bc7.Checked,Prebuild=prebuild.Checked,Replace=replace.Checked,Check=checking,Restore=restoring};
   busy=true;log.Clear();status.Text="执行中 · 请勿退出";SetControls(false);ShowPage(logHost,nLog);
   try{await Task.Run(()=>job.Execute(WriteLog));status.Text="完成 · 请查看日志";MessageBox.Show(status.Text,Text);}
   catch(Exception ex){WriteLog(ex.ToString());status.Text="失败 / 未完成 · 请查看日志";MessageBox.Show(ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   finally{busy=false;SetControls(true);}
  }
  void SetControls(bool enabled){foreach(Control c in new Control[]{root,browse,profile,vrs,opt,replace,install,check,restore})c.Enabled=enabled;fg.Enabled=enabled&&profile.SelectedIndex!=3;bc7.Enabled=enabled&&opt.Checked;prebuild.Enabled=enabled&&opt.Checked;perf.Enabled=enabled&&opt.Checked;}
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
