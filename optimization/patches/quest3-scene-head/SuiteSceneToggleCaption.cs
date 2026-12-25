using UnityEngine;
using UnityEngine.UI;
namespace Quest3TriggerUI {
 internal sealed class SuiteSceneToggleCaption : MonoBehaviour
 {
  private Image image; private Text caption; private bool last;
  internal static void Attach(Image button)
  { if(button==null)return;var self=button.gameObject.AddComponent<SuiteSceneToggleCaption>();self.image=button;self.caption=button.GetComponentInChildren<Text>(true);self.Refresh(); }
  private void Refresh(){last=SuiteSceneMemory.SavingEnabled;if(image==null)return;if(caption!=null)caption.text=last?"保存:开":"保存:关";image.color=last?new Color(.08f,.68f,.36f,1f):new Color(.28f,.30f,.34f,1f);}
  private void OnEnable(){Refresh();}
  private void Update(){if(last!=SuiteSceneMemory.SavingEnabled)Refresh();}
 }
}
