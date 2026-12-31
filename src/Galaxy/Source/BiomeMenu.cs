using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace Galaxy
{
    public sealed class BiomeMenu : MonoBehaviour
    {
        [HarmonyPatch(typeof(WorldTemplatesWindow),"OnEnable")]
        static class Install
        {
            static void Postfix(WorldTemplatesWindow __instance)
            {
                if(GalaxyRuntime.Disabled || __instance.preview_template==null)return;
                var menu=__instance.GetComponent<BiomeMenu>();
                if(menu==null)menu=__instance.gameObject.AddComponent<BiomeMenu>();
                menu.Attach(__instance);
            }
        }
        const int PageSize=20;
        static readonly Color Navy=new Color32(27,37,55,255), Slate=new Color32(51,68,89,255),
            Red=new Color32(150,61,60,255), Teal=new Color32(30,117,110,255),
            Gold=new Color32(255,213,127,255);
        readonly List<BiomeAsset> choices=new List<BiomeAsset>();
        readonly HashSet<string> draft=new HashSet<string>();
        readonly List<Text> cells=new List<Text>();
        static Font fallback;
        Font font;
        Text entry,status,pageLabel;
        GameObject overlay;
        int page;
        static string L(string zh,string en){return GalaxyCfg.English?en:zh;}

        static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
            r.sizeDelta=new Vector2(w,h);
            r.anchoredPosition=new Vector2(x,y);
            return r;
        }
        Text Label(Transform parent,string value,float x,float y,float w,float h,int size)
        {
            var label=Rect(parent,"Label",x,y,w,h).gameObject.AddComponent<Text>();
            label.font=font;
            label.fontSize=size;
            label.resizeTextForBestFit=true;
            label.resizeTextMinSize=Mathf.Max(6,size/2);
            label.resizeTextMaxSize=size;
            label.alignment=TextAnchor.MiddleCenter;
            label.raycastTarget=false;
            label.horizontalOverflow=HorizontalWrapMode.Wrap;
            label.color=Color.white;
            label.text=value;
            return label;
        }
        Text ButtonAt(Transform parent,string title,float x,float y,float w,float h,int size,Color c,UnityAction click)
        {
            var rect=Rect(parent,"Option",x,y,w,h);
            var bg=rect.gameObject.AddComponent<Image>();
            bg.color=c;
            var button=rect.gameObject.AddComponent<Button>();
            button.targetGraphic=bg;
            button.onClick.AddListener(click);
            return Label(rect,title,0,0,w-6,h-2,size);
        }
        void Attach(WorldTemplatesWindow window)
        {
            font=window.text_hi.font;
            if(font==null || !font.HasCharacter('屏')){
                if(fallback==null)fallback=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Arial"},18);
                if(fallback!=null)font=fallback;
            }
            if(entry==null){
                // Anchor to the preview, outside the vanilla generator-settings layout.
                var preview=window.preview_template.rectTransform;
                entry=ButtonAt(preview,"",0,0,78,18,10,Teal,Open);
                var button=(RectTransform)entry.transform.parent;
                button.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
                button.anchorMin=button.anchorMax=new Vector2(.5f,0);
                button.pivot=new Vector2(.5f,0);
                button.anchoredPosition=new Vector2(0,2);
            }
            RefreshEntry();
        }
        void RefreshEntry()
        {
            int n=BiomeGeneration.Blocked.Count;
            entry.text=L("屏蔽群系","Block biomes")+(n==0?"":" ("+n+")");
            entry.transform.parent.GetComponent<Image>().color=n>0?Red:Teal;
        }
        void Open()
        {
            if(overlay!=null)return;
            choices.Clear();draft.Clear();cells.Clear();page=0;
            var seen=new HashSet<string>();
            foreach(var b in BiomeLibrary.pool_biomes)
                if(b!=null && !string.IsNullOrEmpty(b.id) && seen.Add(b.id)){
                    choices.Add(b);
                    if(BiomeGeneration.Blocked.Contains(b.id))draft.Add(b.id);
                }
            overlay=new GameObject("Galaxy biome picker",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            var canvas=overlay.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=32000;
            var scale=overlay.GetComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1000,720);
            scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var shade=Rect(overlay.transform,"Backdrop",0,0,0,0);
            shade.anchorMin=Vector2.zero;shade.anchorMax=Vector2.one;
            shade.gameObject.AddComponent<Image>().color=new Color(0,0,0,.68f);
            var panel=Rect(shade,"Biomes",0,0,668,638);
            panel.gameObject.AddComponent<Image>().color=Navy;
            Label(panel,L("屏蔽群系","Block biomes"),0,277,580,42,28).color=Gold;
            Label(panel,L("选择不参与新世界随机生成的群系，红色表示已屏蔽。","Select biomes to exclude from generation. Red means blocked."),0,235,630,32,17);
            for(int i=0;i<PageSize;i++){
                int slot=i;
                cells.Add(ButtonAt(panel,"",i%2==0?-156:156,191-38*(i/2),300,33,17,Slate,()=>Toggle(slot)));
            }
            status=Label(panel,"",0,-196,590,30,17);
            status.color=Gold;
            if(choices.Count>PageSize){
                ButtonAt(panel,"<",-78,-228,42,26,18,Slate,()=>{if(page>0)page--;Refresh();});
                pageLabel=Label(panel,"",0,-228,96,26,16);
                ButtonAt(panel,">",78,-228,42,26,18,Slate,()=>{if((page+1)*PageSize<choices.Count)page++;Refresh();});
            }
            ButtonAt(panel,L("全部允许","Allow all"),-214,-273,180,42,18,Slate,()=>{draft.Clear();Refresh();});
            ButtonAt(panel,L("取消","Cancel"),0,-273,180,42,18,Slate,Close);
            ButtonAt(panel,L("确定","Apply"),214,-273,180,42,18,Teal,()=>{
                if(!BiomeGeneration.Apply(draft)){
                    status.text=L("保存失败，请检查目录写入权限后重试","Could not save. Check folder permissions and retry.");
                    return;
                }
                RefreshEntry();Close();
            });
            Refresh();
        }
        void Toggle(int slot)
        {
            int n=page*PageSize+slot;
            if(n>=choices.Count)return;
            string id=choices[n].id;
            if(!draft.Add(id))draft.Remove(id);
            Refresh();
        }
        void Refresh()
        {
            for(int i=0;i<cells.Count;i++){
                int n=page*PageSize+i;
                var label=cells[i];
                var row=label.transform.parent.gameObject;
                row.SetActive(n<choices.Count);
                if(n>=choices.Count)continue;
                var b=choices[n];
                string key=string.IsNullOrEmpty(b.localized_key)?b.id:b.getLocaleID();
                string name=LocalizedTextManager.stringExists(key)?LocalizedTextManager.getText(key):b.localized_key??b.id;
                bool blocked=draft.Contains(b.id);
                row.GetComponent<Image>().color=blocked?Red:Slate;
                label.text=(blocked?"[×]  ":"[  ]  ")+name;
            }
            if(pageLabel!=null)pageLabel.text=(page+1)+" / "+((choices.Count+PageSize-1)/PageSize);
            status.text=draft.Count==choices.Count?L("将不生成随机群系","No random biomes will generate"):
                L("已屏蔽 ","Blocked ")+draft.Count+" / "+choices.Count;
        }
        void Update(){if(overlay!=null && Input.GetKeyDown(KeyCode.Escape))Close();}
        void OnDisable(){Close();}
        void Close()
        {
            if(overlay!=null){overlay.SetActive(false);Destroy(overlay);}
            overlay=null;
        }
    }
}
