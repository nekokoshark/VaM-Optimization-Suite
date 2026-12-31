using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

namespace VaMSuiteInstaller {
 sealed class GuidePane : Panel {
  static readonly string[] Names={"radial-overview.png","radial-functions-1.png","radial-functions-2.png","radial-hair.png","keyboard.png","bindings.png","performance-loading.png","performance-cpu.png","performance-hair-lighting.png","performance-hair.png","performance-vr.png"};
  static readonly string[] Captions={"圆盘总览","圆盘功能 1","圆盘功能 2","头发三级菜单","VR 全功能键盘","临时快捷键、绑定和预设","加载与缓存","CPU 与内存","毛发补光","自研毛发","VR 画面"};
  Panel scroll;
  FlowLayoutPanel list;
  readonly List<PictureBox> pictures=new List<PictureBox>();
  bool loaded, fitting;
  public GuidePane(){
   BackColor=Theme.Page;Dock=DockStyle.Fill;Visible=false;
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,Margin=Padding.Empty};
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,66));
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
   layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   var title=new Label{Text="图文使用指南\n按真实控件布局重绘。点击图示可放大查看。",Dock=DockStyle.Fill,Font=Theme.Font(12,true),ForeColor=Theme.Text,TextAlign=ContentAlignment.MiddleLeft};
   layout.Controls.Add(title,0,0);
   var nav=new FlowLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,WrapContents=false};
   AddNav(nav,"圆盘",0);AddNav(nav,"头发",3);AddNav(nav,"键盘",4);AddNav(nav,"快捷键",5);AddNav(nav,"性能",6);layout.Controls.Add(nav,0,1);
   scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Theme.Page};
   list=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,FlowDirection=FlowDirection.TopDown,WrapContents=false,Margin=Padding.Empty,Padding=new Padding(0,0,8,10)};
   scroll.Controls.Add(list);layout.Controls.Add(scroll,0,2);Controls.Add(layout);
   scroll.Resize+=(s,e)=>Fit();
  }
  public void ShowSection(int index){EnsureLoaded();if(index>=0&&index<pictures.Count)scroll.ScrollControlIntoView(pictures[index]);}
  void AddNav(FlowLayoutPanel p,string caption,int target){
   var b=new RoseButton{Text=caption,Width=110,Height=34,Margin=new Padding(0,0,8,0)};
   b.Click+=(s,e)=>ShowSection(target);p.Controls.Add(b);
  }
  public void EnsureLoaded(){
   if(loaded)return;
   var staged=new List<PictureBox>();
   try {
    using(var p=new Payload())for(int j=0;j<Names.Length;j++){
     var b=new PictureBox{Image=p.ReadGuideImage(Names[j]),AccessibleName=Captions[j],Cursor=Cursors.Hand,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White,Margin=new Padding(0,0,0,12)};
     b.Click+=(s,e)=>Zoom((PictureBox)s);staged.Add(b);
    }
    pictures.AddRange(staged);foreach(var b in staged)list.Controls.Add(b);loaded=true;Fit();
   }catch(Exception e){
    foreach(var b in staged){if(b.Image!=null)b.Image.Dispose();b.Dispose();}
    pictures.Clear();MessageBox.Show("图文指南加载失败："+e.Message,"图文使用指南",MessageBoxButtons.OK,MessageBoxIcon.Warning);
   }
  }
  void Fit(){
   if(fitting||scroll==null||list==null)return;fitting=true;
   try{int width=Math.Max(240,scroll.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-12);list.SuspendLayout();foreach(var b in pictures){b.Width=width;b.Height=(int)Math.Round((double)width*b.Image.Height/b.Image.Width);}list.ResumeLayout(true);}
   finally{fitting=false;}
  }
  static void Zoom(PictureBox source){
   using(var f=new Form{Text=source.AccessibleName+"（滚动查看原图）",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(Math.Min(1400,Screen.PrimaryScreen.WorkingArea.Width-100),Math.Min(900,Screen.PrimaryScreen.WorkingArea.Height-100)),BackColor=Theme.Page}){
    var viewport=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Theme.Page};
    using(var bitmap=new Bitmap(source.Image)){
     var image=new PictureBox{Image=bitmap,Size=bitmap.Size,SizeMode=PictureBoxSizeMode.Normal,BackColor=Theme.Page};
     viewport.Controls.Add(image);f.Controls.Add(viewport);f.ShowDialog(source.FindForm());image.Image=null;
    }
   }
  }
  protected override void Dispose(bool disposing){if(disposing)foreach(var b in pictures){var img=b.Image;b.Image=null;if(img!=null)img.Dispose();}base.Dispose(disposing);}
 }
}
