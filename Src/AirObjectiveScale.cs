using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AH16N.Airborne {
    // Only change the rendered vertices on the respawn map. Unity keeps
    // its normal pointer rectangle below unit markers. Hover feedback is
    // driven by the same graphic raycast as ClickIcon.
    internal sealed class InfantryBaseArt : BaseMeshEffect,IPointerEnterHandler,IPointerExitHandler {
        bool over;
        public void OnPointerEnter(PointerEventData e){Hover(true);}
        public void OnPointerExit(PointerEventData e){Hover(false);}
        void Hover(bool value){
            if(over==value||!IsActive())return;
            over=value;
            graphic.SetVerticesDirty();
        }
        protected override void OnDisable(){over=false;base.OnDisable();}
        public override void ModifyMesh(VertexHelper mesh){
            if(!IsActive()||!DynamicMap.mapMaximized)return;
            var middle=graphic.rectTransform.rect.center;
            var v=default(UIVertex);
            float size=over&&graphic.raycastTarget?1f:.46f;
            for(int i=0;i<mesh.currentVertCount;i++){
                mesh.PopulateUIVertex(ref v,i);
                v.position.x=middle.x+(v.position.x-middle.x)*size;
                v.position.y=middle.y+(v.position.y-middle.y)*size;
                mesh.SetUIVertex(v,i);
            }
        }
    }

    internal static partial class AirCargo {
        static void SizeMapBase(AirbaseMapIcon __instance,float __1,bool __3){
            var image=__instance.iconImage;
            if(!image||!__instance.airbase)return;
            bool full=__3&&Ready;
            bool selecting=full&&Flight.action&&Flight.action.page?.Visible==true;
            if(selecting)image.rectTransform.localScale=Vector3.one*(16f*__1);
            bool respawn=full&&!selecting;
            if(!image.TryGetComponent<InfantryBaseArt>(out var art)){
                if(!respawn)return;
                art=image.gameObject.AddComponent<InfantryBaseArt>();
            }
            if(art.enabled!=respawn)art.enabled=respawn;
        }

        // Let Unity resolve actual unit hits first. No list of contacts to
        // scan, synthetic clicks or changing the user's target selection.
        static Transform baseLayer;
        static int baseIndex;
        static void MapUnitPriority(DynamicMap __instance,GameObject ___airbaseLayer){
            if(!Ready||!DynamicMap.mapMaximized||!___airbaseLayer||!__instance.iconLayer)return;
            var icons=__instance.iconLayer.transform;
            var bases=___airbaseLayer.transform;
            if(icons.parent!=bases.parent||bases.GetSiblingIndex()<=icons.GetSiblingIndex())return;
            baseIndex=bases.GetSiblingIndex();
            baseLayer=bases;
            bases.SetSiblingIndex(icons.GetSiblingIndex());
        }
        static void RestoreMapPriority(GameObject ___airbaseLayer){
            if(!DynamicMap.mapMaximized&&baseLayer&&___airbaseLayer&&___airbaseLayer.transform==baseLayer){
                baseLayer.SetSiblingIndex(baseIndex);
                baseLayer=null;
            }
        }
    }
}
