using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using P=UnityEngine.Vector2;

namespace AH16N.Airborne {
    // The map uses this screen-space cursor. Both world cameras see a
    // separate depth-tested footprint on the actual terrain.
    internal sealed class OrderMarker : MaskableGraphic {
        const int samples=84;
        static readonly P[] bearings=Bearings();
        static P[] Bearings(){
            var result=new P[samples];
            for(int i=0;i<samples;i++)result[i]=OrderDial.Dir(i*(PI*2/samples));
            return result;
        }
        internal static OrderMarker Create(Transform parent){
            var go=new GameObject("Order point",typeof(RectTransform));
            go.transform.SetParent(parent,false);
            var marker=go.AddComponent<OrderMarker>();
            marker.enabled=false;marker.raycastTarget=false;
            marker.rectTransform.sizeDelta=P.one*58;
            return marker;
        }
        protected override void OnPopulateMesh(VertexHelper mesh){
            mesh.Clear();
            float aa=1/Max(.45f,canvas.scaleFactor);
            var ink=(Color32)color;
            var shade=new Color32(7,13,8,0);
            void Band(float radius,Color32 tint,byte opacity){
                tint.a=opacity;
                int start=mesh.currentVertCount;
                for(int i=0;i<samples;i++){
                    mesh.AddVert(bearings[i]*radius,tint,P.zero);
                    if(start<samples)continue;
                    int n=start+i,m=start+(i+1)%samples;
                    mesh.AddTriangle(n-samples,n,m);
                    mesh.AddTriangle(n-samples,m,m-samples);
                }
            }
            // Soft interior and a dark keyline on the sunlit side.
            Band(0,ink,17);Band(21-aa,ink,33);Band(22,shade,114);
            Band(22+aa,ink,222);Band(23.5f+aa,ink,222);
            Band(23.5f+2*aa,shade,130);Band(23.5f+3*aa,shade,0);
        }
    }
    internal static partial class QuickWheel {
        static OrderMarker marker;
        static OrderFootprint footprint;
        static float markUntil,nextContact;
        static GlobalPosition markAt;
        static void HidePoint(){
            if(marker&&marker.enabled)marker.enabled=false;
            footprint?.Hide();
            markUntil=0;
        }
        static bool PlacePoint(){
            if(!map){
                if(footprint==null||!footprint.Place())return false;
                // Only a pilot's live attack track can move. Poll at 8 Hz,
                // ignore sub-half-metre jitter and never read the hidden unit.
                if(pilot&&choice==1&&QuickPilot.Tracking&&Time.unscaledTime>=nextContact){
                    nextContact=Time.unscaledTime+.125f;
                    if(!QuickPilot.Preview(1,out var at))return false;
                    var drift=at-markAt;drift.y=0;
                    if(drift.sqrMagnitude>=.25f){
                        markAt=at;
                        return CameraStateManager.i&&CameraStateManager.i.mainCamera&&
                            footprint.Show(CameraStateManager.i.mainCamera,markAt,dial.accent);
                    }
                }
                return true;
            }
            if(!marker)return false;
            var panel=(RectTransform)root.transform;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(panel,anchor,null,out var local))return false;
            marker.rectTransform.anchoredPosition=local;
            if(!marker.enabled)marker.enabled=true;
            return true;
        }
        static bool PreviewPoint(){
            if(choice<0||choice==2||(dial.disabled&(1<<choice))!=0)return false;
            if(map){
                if(!QuickMap.Site(anchor)||choice==4&&QuickMap.Unload)return false;
            }else if(pilot){
                if(!QuickPilot.Preview(choice,out markAt))return false;
                nextContact=Time.unscaledTime+.125f;
            }else{
                if(choice==4||!hit)return false;
                markAt=ground;
            }
            if(!map){
                var cam=pilot?(CameraStateManager.i?CameraStateManager.i.mainCamera:null):FieldView.Lens;
                if(!cam||!cam.isActiveAndEnabled)return false;
                if(footprint==null)footprint=new OrderFootprint();
                return footprint.Show(cam,markAt,dial.accent);
            }
            marker.color=dial.accent;
            marker.canvasRenderer.SetAlpha(1);
            return PlacePoint();
        }
        static void Linger(){
            if(markUntil<=0)return;
            float remain=markUntil-Time.unscaledTime;
            if(remain<=0||!Application.isFocused||map!=DynamicMap.mapMaximized||
               !map&&pilot==FieldControl.Active||!PlacePoint()){HidePoint();return;}
            float fade=SmoothStep(0,1,remain/(map?.47f:.67f));
            if(map)marker.canvasRenderer.SetAlpha(fade);
            else footprint.Fade(fade);
        }
    }
}
