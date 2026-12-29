using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using U=UnityEngine.Object;
using P=UnityEngine.Vector2;
using Read=AH16N.Airborne.FieldControl.Reading;
using Note=AH16N.Airborne.FieldControl.Msg;

namespace AH16N.Airborne {
    internal sealed partial class FieldHUD {
        // A passive optic in the existing overlay. No second world camera.
        static Texture2D sight,javelinGuide;
        static Texture2D track,ring;
        CanvasGroup eye;
        RawImage[] lights;
        TMP_Text[] legends;
        int panel=-1;
        float eyeFade=-1;
        void Panel(bool seen,bool locked,bool loaded){
            int state=(FieldControl.narrow?1:0)|(seen?2:0)|(locked?4:0)|(loaded?8:0);
            if(panel==state)return;
            panel=state;
            for(int i=0;i<lights.Length;i++){
                bool on=i==0||i==1&&!FieldControl.narrow||i==2&&FieldControl.narrow||
                    i==3&&loaded||i==4&&seen||i==5&&locked||i==6&&loaded||i==7&&!loaded;
                Color c=on?(i==7?new Color32(235,62,35,255):new Color32(76,224,80,255)):
                    (i==7?new Color32(62,19,17,255):new Color32(18,48,31,255));
                lights[i].color=c;legends[i].color=c;
            }
        }
        GameObject seeker;
        RawImage glassEdge,follow;
        TMP_Text cue,metres;
        bool air,hadLock,showingSeeker;
        P followPosition,followSize;
        float nextRange;
        int lastRange=-1;
        static void ReleaseSeeker(){
            if(sight)U.Destroy(sight);sight=null;
            if(javelinGuide)U.Destroy(javelinGuide);javelinGuide=null;
            if(track)U.Destroy(track);track=null;
            if(ring)U.Destroy(ring);ring=null;
        }
        static Texture2D SeekerArt(int layer){
            int n=layer==0?384:layer==1?320:160;
            var texture=new Texture2D(n,n,TextureFormat.RGBA32,layer!=0){
                name=layer==0?"Eyepiece":layer==1?"Acquisition limits":layer==2?"Target gates":"Indicator",
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var data=new Color32[n*n];
            for(int j=0;j<data.Length;j++){
                float x=Abs(j%n+.5f-n*.5f),y=Abs(j/n+.5f-n*.5f);
                if(layer==3){
                    float dist=Abs(Sqrt(x*x+y*y)-72);
                    data[j]=new Color(1,1,1,1-InverseLerp(3.4f,5.1f,dist));
                    continue;
                }
                if(layer==0){
                    float dx=Max(0,x-87),dy=Max(0,y-56);
                    float border=Sqrt(dx*dx+dy*dy)-12;
                    // The field stop is an enclosed eyecup. The clamped edge
                    // texels must stay opaque on ultrawide displays too.
                    float lip=1-InverseLerp(.4f,1.5f,Abs(border-2.8f));
                    float seat=1-InverseLerp(.35f,1.15f,Abs(border-5.5f));
                    float body=SmoothStep(0,1,InverseLerp(-.85f,.85f,border));
                    float shoulder=1-SmoothStep(0,1,InverseLerp(1,14,border));
                    float shade=.012f+.028f*shoulder+.066f*lip+.022f*seat;
                    float opacity=Lerp(.09f+.38f*InverseLerp(-16,0,border),1,body);
                    data[j]=new Color(Lerp(.13f,shade,body),Lerp(.065f,shade+.004f,body),
                        Lerp(.085f,shade+.007f,body),opacity);
                    continue;
                }
                float major=Max(x,y),minor=Min(x,y);
                float edge=Max(Abs(major-73)-2.28f,50-minor);
                if(layer==1){
                    float gate=Min(Max(Abs(x-135)-1.64f,y-21),Max(Abs(y-94)-1.64f,x-30));
                    float tick=Max(Abs(x-8)-2.15f,Abs(j/n+.5f-304)-10);
                    edge=Min(major-1.25f,Min(gate,tick));
                }
                float white=1-InverseLerp(-.53f,.55f,edge);
                float alphaLine=1-InverseLerp(.32f,layer==2?2.7f:1.45f,edge);
                data[j]=new Color(white,white,white,alphaLine*(.82f+.18f*white));
            }
            texture.SetPixels32(data);texture.Apply(layer!=0,true);return texture;
        }
        void BuildSeeker(bool aa){
            air=aa;
            if(air)return; // The Stinger uses the physical open sight.
            if(!sight)sight=SeekerArt(0);
            if(!javelinGuide)javelinGuide=SeekerArt(1);
            if(!track)track=SeekerArt(2);
            seeker=Place("Seeker",center,0,0,1,1).gameObject;
            RawImage Mark(string title,Texture2D tex,float size){
                var p=Place(title,center,0,0,size,size);p.SetParent(seeker.transform,false);
                var g=p.gameObject.AddComponent<RawImage>();g.texture=tex;g.raycastTarget=false;return g;
            }
            glassEdge=Mark("Field stop",sight,1);
            eye=seeker.AddComponent<CanvasGroup>();
            Mark("Guide",javelinGuide,510).color=new Color(.89f,.96f,.94f,.89f);
            follow=Mark("Track",track,160);
            if(!ring)ring=SeekerArt(3);
            lights=new RawImage[8];legends=new TMP_Text[8];
            void Lamp(int index,string name,int x,int y){
                var light=lights[index]=Mark(name,ring,119);
                light.rectTransform.anchoredPosition=new P(x,y);
                var text=legends[index]=Text(center,x,y,112,23,pale,TextAlignmentOptions.Center);
                text.text=name;text.fontStyle=FontStyles.Bold;
                text.transform.SetParent(seeker.transform,false);
            }
            Lamp(0,"DAY",-318,413);Lamp(1,"WIDE",-106,413);
            Lamp(2,"NAR",106,413);Lamp(3,"SEEK",318,413);
            Lamp(4,"TRK",551,114);Lamp(5,"LOCK",551,-114);
            Lamp(6,"TUBE",-551,114);Lamp(7,"OUT",-551,-114);
            cue=Text(center,0,-381,570,24,pale,TextAlignmentOptions.Center);
            cue.characterSpacing=2;cue.transform.SetParent(seeker.transform,false);
            metres=Text(center,0,-415,320,21,pale,TextAlignmentOptions.Center);
            metres.transform.SetParent(seeker.transform,false);
            seeker.SetActive(false);
        }
        void UpdateSeeker(bool tube,float aim,in Read r,Note msg,float now){
            bool on=tube&&aim>.63f;
            if(showingSeeker!=on)seeker.SetActive(showingSeeker=on);
            if(!on){hadLock=false;StopActiveTone();return;}
            float w=1080f*Screen.width/Max(1,Screen.height);
            if(Abs(glassEdge.rectTransform.sizeDelta.x-w)>.01f){
                float size=1800f;
                glassEdge.rectTransform.sizeDelta=new P(w,1080);
                glassEdge.uvRect=new Rect(.5f-w/(size*2),.5f-540/size,w/size,1080/size);
            }
            float fade=SmoothStep(0,1,InverseLerp(.63f,.86f,aim));
            if(eyeFade!=fade){
                eyeFade=fade;eye.alpha=fade;
                var scale=Lerp(.55f,1,fade);
                var lens=(RectTransform)eye.transform;
                lens.localScale=new Vector3(scale,scale,1);
                lens.anchoredPosition=new P(-80,-135)*(1-fade);
            }
            var cam=FieldView.Lens;var target=r.tracked;
            bool seen=r.tracking&&cam&&target&&!target.disabled;
            Vector3 point=seen?AirWatch.Centre(target):Vector3.zero;
            Vector3 screen=seen?cam.WorldToViewportPoint(point):Vector3.zero;
            P shift=new P((screen.x-.5f)*w,(screen.y-.5f)*1080);
            seen&=screen.z>0&&(Abs(shift.x)<401&&Abs(shift.y)<259);
            bool loaded=r.tubes>0&&!r.TubeReload&&msg!=Note.Cooling;
            bool tracking=seen&&loaded&&!r.wall&&!r.loading;
            bool locked=tracking&&r.locked;
            Panel(seen,locked,loaded);
            // Use the same confirmed target and sight boundary as the lamps.
            // No spatial emitter on the unit or sound on a remote observer.
            UpdateTone(tracking,locked);
            if(follow.enabled!=seen)follow.enabled=seen;
            if(seen){
                var rect=follow.rectTransform;
                if(!followPosition.Equals(shift))rect.anchoredPosition=followPosition=shift;
                float size=locked?86:Round(Lerp(194,109,r.lift));
                // Keep the tracking corners outside the silhouette at both magnifications.
                float wide=Round(size*(Lerp(1.72f,1.2f,InverseLerp(10,17,cam.fieldOfView))));
                if(followSize.x!=wide||followSize.y!=size)rect.sizeDelta=followSize=new P(wide,size);
                follow.color=locked?green:amber;
                if(now>=nextRange){
                    nextRange=now+.10f;
                    int distance=RoundToInt((point-cam.transform.position).magnitude);
                    if(distance!=lastRange){metres.SetText("{0} M",distance);lastRange=distance;}
                }
            }else if(lastRange>=0){lastRange=-1;metres.text="";}
            hadLock=locked;
            var state=locked?"LOCK":r.tubes<1?"EMPTY":r.TubeReload||msg==Note.Cooling?"RELOADING":
                msg==Note.Raise?"STAND TO AIM":msg>=Note.Still?FieldControl.Notice(msg):
                seen?"ACQUIRING":"SCAN GROUND";
            if(cue.text!=state)cue.text=state;
            cue.color=locked?green:seen||r.tubes<1||msg>=Note.Still?amber:pale;
        }
    }
}
