using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using P=UnityEngine.Vector2;

namespace AH16N.Airborne {
    internal sealed partial class FieldHUD {
        static Texture2D radioTexture;
        RawImage radioGrain,radioBand;
        float nextNoise;
        int burstFrames;
        uint noiseState=0xdab5197u;

        static void ReleaseRadioNoise(){
            if(radioTexture)Object.Destroy(radioTexture);
            radioTexture=null;
        }
        // A local sequence keeps visual interference independent of the
        // simulation's random stream. The receiver never rewrites pixels.
        uint NextNoise(){
            noiseState^=noiseState<<13;
            noiseState^=noiseState>>17;
            return noiseState^=noiseState<<5;
        }
        float NoiseUnit()=>(NextNoise()>>8)*(1f/16777216f);
        RawImage RadioLayer(string name){
            var rect=Place(name,center,0,0,1280,852);
            rect.SetSiblingIndex(scope.rectTransform.GetSiblingIndex());
            var layer=rect.gameObject.AddComponent<RawImage>();
            layer.raycastTarget=false;layer.texture=radioTexture;
            return layer;
        }
        void BuildRadioNoise(){
            if(!radioTexture){
                radioTexture=new Texture2D(512,256,TextureFormat.RGBA32,false){
                    name="Tripod / receiver",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Point};
                var data=radioTexture.GetPixelData<Color32>(0);
                for(int i=0;i<data.Length;i++){
                    uint sample=NextNoise();
                    byte grey=(byte)(sample>>24);
                    data[i]=new Color32(grey,grey,grey,(byte)(96+(sample&159)));
                }
                radioTexture.Apply(false,true);
            }
            radioGrain=RadioLayer("Receiver grain");
            radioBand=RadioLayer("Receiver dropout");
            radioBand.enabled=false;
        }
        void UpdateRadioNoise(Person p,bool surveyUp){
            // Wait for the opaque rim so no interference escapes the aperture
            // as the operator raises or lowers the remote viewer.
            float d=surveyUp&&scope.enabled&&scope.color.a>=.999f&&FieldStand.IsRemote(p)
                ?FieldStand.Distance(p):-1;
            if(d<=FieldStand.Range*.25f||d>FieldStand.Range){
                if(radioGrain&&radioGrain.enabled){
                    radioGrain.enabled=radioBand.enabled=false;
                    nextNoise=0;burstFrames=0;
                }
                return;
            }
            float now=Time.unscaledTime;
            if(now<nextNoise)return;
            nextNoise=now+1f/24;
            if(!radioGrain)BuildRadioNoise();
            float loss=InverseLerp(FieldStand.Range*.25f,FieldStand.Range,d);
            float edge=SmoothStep(0,1,InverseLerp(.64f,1,loss));
            float grain=loss*(.074f+.098f*loss)+.064f*edge;
            radioGrain.enabled=true;
            radioGrain.color=new Color(1,1,1,grain);
            radioGrain.uvRect=new Rect(NoiseUnit(),NoiseUnit(),2.1f,2.81f);

            // A damaged scan can linger for a few receiver ticks. Short runs
            // of correlated blocks grow darker and wider as the link fails.
            if(burstFrames==0&&NoiseUnit()<loss*loss*(.058f+.163f*edge)){
                bool dark=NoiseUnit()<edge*.67f;
                float w=96+(234+510*edge)*NoiseUnit();
                float h=1.3f+NoiseUnit()*(2+edge*(dark?12:5));
                var band=radioBand.rectTransform;
                band.sizeDelta=new P(w,h);
                band.anchoredPosition=new P((NoiseUnit()-.5f)*(1240-w),(NoiseUnit()-.5f)*756);
                float tint=dark?.09f:1;
                radioBand.color=new Color(tint,tint,tint,loss*(.18f+.37f*edge));
                burstFrames=1+FloorToInt(NoiseUnit()*(1+2*edge));
            }
            radioBand.enabled=burstFrames>0;
            if(burstFrames>0){
                radioBand.uvRect=new Rect(NoiseUnit(),NoiseUnit(),.038f+.12f*NoiseUnit(),.013f);
                burstFrames--;
            }
        }
    }
}
