using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace UnityEngine {
 public struct Vector2 {public float x,y;public Vector2(float a,float b){x=a;y=b;}}
 public class Object{ public static void Destroy(GameObject g){g.destroyed=true;g.activeSelf=false;} }
 public class GameObject { public bool activeSelf=true,destroyed;public RectTransform transform;public bool activeInHierarchy{get{return activeSelf&&!destroyed;}}public GameObject(){transform=new RectTransform(this);} public void SetActive(bool a){activeSelf=a;}}
 public class RectTransform{public GameObject gameObject;public RectTransform parent;public Vector2 anchorMin,anchorMax,pivot,sizeDelta,anchoredPosition;public Rect rect{get{return new Rect{width=sizeDelta.x,height=sizeDelta.y};}}public int index;public GridLayoutGroup grid=new GridLayoutGroup();public RectTransform(GameObject g){gameObject=g;}public T GetComponent<T>()where T:class{return grid as T;}public void SetParent(RectTransform p,bool keep){parent=p;}public int GetSiblingIndex(){return index;}}
 public class Rect{public float width,height;}
 public class Padding{public int left=5,right=5,top=0,bottom=5;}
 public class GridLayoutGroup{public bool enabled=true;public Padding padding=new Padding();public Vector2 cellSize=new Vector2(100,80),spacing=new Vector2(10,10);public int constraintCount=2;}
 public class Color{public Color(float r,float g,float b,float a){}}
 public static class Mathf{public static int CeilToInt(float f){return (int)Math.Ceiling(f);}public static float Clamp(float v,float a,float b){return Math.Max(a,Math.Min(b,v));}public static float Max(float a,float b){return Math.Max(a,b);}public static int Max(int a,int b){return Math.Max(a,b);}public static int Min(int a,int b){return Math.Min(a,b);}public static int FloorToInt(float v){return (int)Math.Floor(v);}public static int Clamp(int v,int a,int b){return Math.Max(a,Math.Min(b,v));}}
 public static class Time{public static int frameCount;}
 public static class Input{public static bool Held,Released;public static bool GetMouseButton(int i){return Held;}public static bool GetMouseButtonUp(int i){return Released;}}
}
namespace UnityEngine.UI {public class RawImage{public object texture;public Color color;}public class Text{public string text;}public class Image{public Color color;public Text label=new Text();public T GetComponentInChildren<T>()where T:class{return label as T;}}}
namespace Quest3TriggerUI {
 internal class TriggerStateMachine{internal bool Pressed;internal int ReleasedFrame=-1;}
 internal class Quest3TriggerUIPlugin{internal static bool ClothingDragActive;internal static object ClothingDragCandidate;internal static TriggerStateMachine Trigger=new TriggerStateMachine(),LeftTrigger=new TriggerStateMachine();}
 internal static partial class UiAssistHudLink{
  private static int _pdTab=0,_pdCellPosition;private const int FavColumns=2;private const float FavCellW=100,FavCellH=85,PdCellH=80,FavSpacing=10,FavPad=5,FavColW=220,FavTagGap=10,PdStripW=15,PdGridH=400;
  private static RectTransform _pdDock=new GameObject().transform,_pdCells=new GameObject().transform,_pdTabStrip=new GameObject().transform;
  private static float _pdScrollY,_pdContentH;
  private static List<string> _pdBuildSlots;
  private static List<string> requested=new List<string>();
  private static List<PdSlotTag> _pdVisibleCells=new List<PdSlotTag>();
  private static HashSet<PdSlotTag> _pdKeptCells=new HashSet<PdSlotTag>();
  private class PdSlotTag{public string Path;public GameObject gameObject=new GameObject();public RectTransform transform{get{return gameObject.transform;}}public RawImage Thumb=new RawImage();public Image NameHit=new Image(),Bg=new Image();}
  private static Queue<PdSlotTag> _pdThumbQueue=new Queue<PdSlotTag>();private static HashSet<PdSlotTag> _pdThumbQueued=new HashSet<PdSlotTag>();
  private static PdSlotTag _pdHzTag,_pdActionCell,_pdSaveTag;
  private static GameObject _pdSaveOverlay,_pdRenameOverlay,_pdHintCell;
  private static int created,hidden,renameCancelled,maxLive,maxPool;
  private static void SetPdZoom(bool v){}
  private static void HidePdPersonActions(){_pdActionCell=null;hidden++;}
  private static void CancelDockRename(){_pdRenameOverlay.SetActive(false);renameCancelled++;}
  private static string PdCellCaption(string path){return "caption:"+path;}
  private static void ApplyPdThumb(PdSlotTag t){if(t.Path!=null)_pdThumbQueued.Add(t);}
  private static void PlacePdCell(PdSlotTag t){_pdKeptCells.Add(t);PlacePdVirtualCell(t,_pdCellPosition++);}
  private static void CreatePdSlot(string path){if(TryReusePdVirtualPool(path))return;var t=new PdSlotTag{Path=path};t.NameHit.label.text=PdCellCaption(path);_pdVisibleCells.Add(t);PlacePdCell(t);created++;}
  private static void EnsurePdSlots(){}
  private static List<string> PdDisplaySlots(){return requested;}
  private static float DockMaxScroll(float c,float v){return Math.Max(0f,c-v);}
  private static void UpdateDockScrollbar(int n){}
  private static void PumpVisiblePdVisuals(){}
  private static void UpdatePdCellRaycasts(){}
  private static void TeardownPdCellInteraction(){_pdThumbQueue.Clear();_pdThumbQueued.Clear();_pdBuildSlots=null;}
  private static void CreatePdHintSlot(){_pdHintCell=new GameObject();}
  private static long Mark(){return 0L;}
  private static long ElapsedMs(long mark){return 0;}
  private static void Assert(bool ok,string why){if(!ok)throw new Exception(why);}
  private static void Finish(bool restart){Time.frameCount++;int tries=40;while(!PumpPdVirtualCells(12,restart)&&tries-->0){restart=false;Time.frameCount++;}Assert(tries>0,"viewport did not settle");}
  private static void At(float y){_pdScrollY=y;Finish(false);}
  private static PdSlotTag Find(string p){return _pdVisibleCells.Find(x=>x.Path==p);}
  private static void CheckRange(){
   int first,end;PdVirtualRange(requested.Count,FavColumns,PdCellH+FavSpacing,_pdScrollY,PdGridH,out first,out end);
   Assert(_pdVisibleCells.Count==end-first,"cell count only window");
   maxLive=Math.Max(maxLive,_pdVisibleCells.Count);maxPool=Math.Max(maxPool,_pdVirtualPool.Count);
   int bound=FavColumns*((int)Math.Ceiling(PdGridH/(PdCellH+FavSpacing))+3);
   Assert(_pdVisibleCells.Count<=bound&&_pdVirtualPool.Count<=Math.Max(24,2*bound),"viewport+buffer and inactive pool cap");
   var actual=new HashSet<int>();foreach(var tag in _pdVisibleCells){
    int i=PdLogicalIndex(tag);Assert(actual.Add(i)&&i>=first&&i<end,"unique valid logical index");
    Assert(tag.Path==requested[i],"logical index/path");Assert(PdVirtualClickValid(tag),"live click valid");
    Assert(tag.NameHit.label.text==PdCellCaption(tag.Path),"pooled caption rebound");
    Assert(Math.Abs(tag.transform.anchoredPosition.y+(i/FavColumns)*(PdCellH+FavSpacing))<.1f,"absolute position");
   }
  }
  public static void Main(){
   for(int i=0;i<1328;i++)requested.Add("P"+i);
   Finish(true);CheckRange();
   Assert(_pdVisibleCells.Count<20&&created<20,"1328 objects not created");
   Assert(_pdContentH>59000,"full scrollbar height retained");
   var p4=Find("P4");_pdActionCell=p4;
   requested.Reverse(); // pending selection stays if path within new viewport window
   requested.Remove("P4");requested.Insert(3,"P4");
   Finish(true);CheckRange();
   Assert(ReferenceEquals(Find("P4"),p4)&&_pdActionCell==p4,"same path retained on reorder");
   var old=Find("P4");_pdSaveTag=old;_pdSaveOverlay=new GameObject();_pdSaveOverlay.transform.parent=old.transform;
   _pdRenameOverlay=new GameObject();_pdRenameOverlay.transform.parent=old.transform;
   Quest3TriggerUIPlugin.Trigger.Pressed=true;At(28000);CheckRange();
   Assert(!old.gameObject.activeSelf&&old.Path==null&&!PdVirtualClickValid(old),"pressed cell not rebound");
   Assert(_pdActionCell==null&&hidden>0&&_pdSaveTag==null&&!_pdSaveOverlay.activeSelf&&renameCancelled>0,"cell-bound overlays detached");
   Assert(_pdSaveOverlay.transform.parent==_pdDock&&_pdRenameOverlay.transform.parent==_pdDock,"overlay owner moved off pooled cell");
   Quest3TriggerUIPlugin.Trigger.Pressed=false;Quest3TriggerUIPlugin.Trigger.ReleasedFrame=Time.frameCount;
   Assert(!CanReusePdVirtualPool(),"no release-frame reuse");
   Time.frameCount++;Assert(CanReusePdVirtualPool(),"resume safe reuse");
   int before=created;
   for(int i=0;i<24;i++){At(1000+i*1900);CheckRange();}
   Assert(created<=before+18,"steady scroll recycles instead of creating every row");
   Assert(!_pdCells.grid.enabled,"native grid disabled (metrics preserved)");
   int drop=GridInsertIndex(new Vector2(20,-45005),_pdCells,requested.Count);
   Assert(drop==1000,"drag insertion uses full logical row, not local pool sibling");
   var dragCell=_pdVisibleCells[0];string capturedPath=dragCell.Path;
   Quest3TriggerUIPlugin.ClothingDragActive=true;
   Quest3TriggerUIPlugin.ClothingDragCandidate=new object();
   for(int i=0;i<20;i++){At((i%2==0?5000:35000)+i*15);CheckRange();}
   Assert(!dragCell.gameObject.activeSelf&&dragCell.Path==null&&requested.Contains(capturedPath),"drag press identity not retargeted");
   Quest3TriggerUIPlugin.ClothingDragActive=false;Quest3TriggerUIPlugin.ClothingDragCandidate=null;
   requested=new List<string>{"filteredA","filteredB"};_pdScrollY=20000;Finish(true);CheckRange();
   Assert(_pdScrollY==0f&&_pdVisibleCells.Count==2,"filter result/scroll clamp");
   requested.Clear();Finish(true);Assert(_pdVisibleCells.Count==0&&_pdHintCell!=null,"empty hint");
   requested.Add("afterEmpty");Finish(true);Assert(_pdVisibleCells.Count==1&&_pdHintCell==null,"empty to nonempty");
   LeavePdVirtualTab();Assert(_pdVisibleCells.Count==0&&_pdVirtualView==null&&_pdVirtualPool.Count>0,"person tab parked pool");
   _pdTab=2;SetPdVirtualLayout(false);Assert(_pdCells.grid.enabled,"legacy grid enabled");
   ClearPdVirtualState();Assert(_pdVirtualPool.Count==0&&_pdVirtualIndices.Count==0,"hard teardown releases refs");
   Console.WriteLine("MAX visible="+maxLive+" inactive pool="+maxPool+" (1328 logical)");
   Console.WriteLine("PASS 1328 logical entries bounded viewport cells; full content geometry; reordered same-path selection preserved; pressed stale cell no rebind/click; overlays detach; pooled scroll reuse; filter clamp and empty transitions; tab/teardown");
  }
 }
}
