using TMPro;
using UnityEngine;
using static UnityEngine.Mathf;
using P=UnityEngine.Vector2;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    internal sealed partial class FieldArms {
        // Work in camera space to avoid precision loss at distant map origins.
        // The clear opening is the inner lip used by Art/prism.py clear_pupil,
        // 8.76 mm beyond the rear rim in the unscaled prism mesh.
        internal V ClovePupil {
            get {
                if(active!=HandItem.Weapon||swap>0||!props[0])return V.zero;
                var gun=props[0];
                var lip=PrismOffset+new V(0,.2126132f,-.075148f+.00876f)*TernPrismScale;
                return (gun.localPosition+gun.localRotation*lip)/TernPrismScale;
            }
        }
    }
    internal static partial class FieldControl {
        internal static V ClovePupil=>view==null?V.zero:view.ClovePupil;
        internal static float ClovePower=>view==null?1:view.OpticPower;
    }
    internal sealed partial class FieldHUD {
        struct CloveMark {
            internal RectTransform row,stroke;
            internal TMP_Text label;
            internal float drop;
        }
        CloveMark[] cloveMarks;
        CanvasGroup cloveScale;
        float cloveFocal,cloveStep;
        int cloveHeight;

        void BuildCloveGlass(Arm arm){
            var holder=Place("Clove / metres",center,0,0,1,1);
            holder.SetParent(etch.rectTransform,false);
            cloveScale=holder.gameObject.AddComponent<CanvasGroup>();
            cloveScale.blocksRaycasts=false;
            cloveMarks=new CloveMark[FloorToInt(arm.max/50)];
            for(int j=0;j<cloveMarks.Length;j++){
                ref var m=ref cloveMarks[j];
                int metres=(j+1)*50;
                if(metres<arm.min||arm.TimeTo(metres)>=arm.timeOut)continue;
                bool major=metres%100==0;
                float width=major?21:10;
                m.row=Line(center,0,0,width+2,3,ink).rectTransform;
                m.row.SetParent(holder,false);
                m.stroke=Line(center,0,0,width,1,pale).rectTransform;
                m.stroke.SetParent(m.row,false);
                if(!major)continue;
                m.label=Text(center,36,0,40,15,pale,TextAlignmentOptions.MidlineLeft);
                m.label.rectTransform.SetParent(m.row,false);
                m.label.SetText("{0}",metres);
            }
        }

        void CloveGlass(Person p,bool glass,float aim){
            var lens=FieldView.Lens;
            var eye=glass&&aim>.97f?FieldControl.ClovePupil:V.zero;
            if(eye.z<=0||!lens||!Flight.action||Flight.action.arsenal==null){
                if(cloveScale&&cloveScale.gameObject.activeSelf)cloveScale.gameObject.SetActive(false);
                return;
            }
            var arm=p.Armament;
            if(!cloveScale)BuildCloveGlass(arm);
            if(!cloveScale.gameObject.activeSelf)cloveScale.gameObject.SetActive(true);
            float alpha=SmoothStep(0,1,InverseLerp(.97f,.997f,aim));
            if(cloveScale.alpha!=alpha)cloveScale.alpha=alpha;

            // The field canvas is 1080 units high. Calibrate to the actual
            // camera projection, including a changing zoom or user FOV.
            float focal=540f*Abs(lens.projectionMatrix.m11)*FieldControl.ClovePower;
            int height=Max(1,Screen.height);
            float px=1080f/height;
            bool layout=Abs(cloveFocal-focal)>.1f||height!=cloveHeight||cloveStep!=Time.fixedDeltaTime;
            int pixels=Max(1,RoundToInt(1.35f/px));
            float thickness=pixels*px;
            float phase=((height+pixels)&1)*.5f;
            float size=Clamp(10*px,15,18);
            float radius=.02322f*focal/eye.z-5;
            var pupil=new P(eye.x,eye.y)*(focal/eye.z);
            float lastLine=18,lastLabel=-size;
            for(int j=0;j<cloveMarks.Length;j++){
                ref var m=ref cloveMarks[j];
                if(!m.row)continue;
                if(layout){
                    // Same level, stationary estimate as the crew AI. No
                    // raycasts, range queries or changes to player shots.
                    float distance=(j+1)*50;
                    float lift=arm.Aim(V.forward*distance,V.zero,0).y;
                    m.drop=(Round(lift/distance*focal/px-phase)+phase)*px;
                    m.row.anchoredPosition=new P(0,-m.drop);
                    m.row.sizeDelta=new P(m.row.sizeDelta.x,thickness+2*px);
                    m.stroke.sizeDelta=new P(m.stroke.sizeDelta.x,thickness);
                    if(m.label)m.label.fontSize=size;
                }
                // Leave the illuminated ring clear. During recoil the glass
                // moves around the reticle, so fit the entire line and label.
                float dx=Abs(pupil.x)+(m.label?56:7);
                float dy=Abs(pupil.y+m.drop)+(m.label?size*.64f:3);
                bool inside=radius>0&&m.drop-lastLine>=Max(4,3*px)&&
                    (!m.label||m.drop-lastLabel>=size)&&dx*dx+dy*dy<radius*radius;
                if(inside){lastLine=m.drop;if(m.label)lastLabel=m.drop;}
                if(m.row.gameObject.activeSelf!=inside)m.row.gameObject.SetActive(inside);
            }
            if(layout){cloveFocal=focal;cloveHeight=height;cloveStep=Time.fixedDeltaTime;}
        }
    }
}
