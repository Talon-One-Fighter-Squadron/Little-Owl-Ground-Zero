using UnityEngine;
using UnityEngine.UI;

namespace AH16N.Airborne {
    // Keep the native cargo manager under its selector so all original events
    // and lifetime rules apply. Draw it outside the inspector's scroll mask.
    internal sealed class EditorCargoDock:MonoBehaviour {
        ScrollRect scroll;
        RectTransform panel;
        public void Open(){
            if(!panel){
                panel=(RectTransform)transform;
                var overlay=gameObject.AddComponent<Canvas>();
                overlay.overrideSorting=true;
                overlay.sortingOrder=10;
                gameObject.AddComponent<GraphicRaycaster>();
                scroll=GetComponentInParent<ScrollRect>();
            }
            if(!scroll)return;
            scroll.onValueChanged.RemoveListener(Align);
            scroll.onValueChanged.AddListener(Align);
            Align(default);
        }
        void Align(Vector2 _){
            if(!scroll||!panel)return;
            var r=(RectTransform)scroll.transform;
            var p=r.TransformPoint(new Vector3(r.rect.xMax,r.rect.center.y,0));
            var s=panel.lossyScale;
            panel.position=new Vector3(p.x+(12f-panel.rect.xMin)*s.x,p.y-panel.rect.center.y*s.y,p.z);
        }
        void OnDisable(){
            if(scroll)scroll.onValueChanged.RemoveListener(Align);
        }
    }
}

