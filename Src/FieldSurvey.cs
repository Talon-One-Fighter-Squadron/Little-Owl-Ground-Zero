using UnityEngine;
using TMPro;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;
using Sensor=AH16N.Airborne.FieldSignals.Response;

namespace AH16N.Airborne {
    internal sealed partial class FieldHUD {
        static Texture2D survey;
        GameObject readout;
        string coverTips;
        TMP_Text bearing,scale,range,emission,links,channel;
        Material instrumentInk;
        readonly RectTransform[] gates=new RectTransform[3];
        readonly TMP_Text[] indices=new TMP_Text[3];
        int lastCode,heading=-1,surveyRange=-2,lastLinks=-1,lastMarks=-1;
        float sampleAt,measureAt;
        string CoverInfo(Person p)=>FieldBarricade.Active(p)>=0?"DEPLOYING":
            FieldBarricade.Owns(p)?"IN PLACE":FieldBarricade.Preview(p)?"CLEAR TO PLACE":"FIND LEVEL GROUND";
        TMP_Text Display(float x,float y,float size,TextAlignmentOptions align=TextAlignmentOptions.Center){
            var text=Text(center,x,y,260,size,new Color32(235,242,236,255),align);
            var instrument=FieldInstruments.Font;
            if(instrument){
                if(!instrumentInk){
                    instrumentInk=FieldInstruments.Ink(instrument.material);
                    if(instrumentInk.HasProperty("_OutlineWidth")){
                        instrumentInk.SetFloat("_OutlineWidth",.074f);
                        instrumentInk.SetColor("_OutlineColor",new Color32(0,8,12,219));
                        instrumentInk.EnableKeyword("OUTLINE_ON");
                    }
                }
                text.font=instrument;text.fontSharedMaterial=instrumentInk;
            }
            text.transform.SetParent(readout.transform,false);
            return text;
        }
        RectTransform TrackFrame(int slot){
            var box=Place("Laser track",center,0,0,74,54);
            box.SetParent(readout.transform,false);
            for(int j=0;j<4;j++){
                var anchor=new P(j&1,j>>1);
                float dx=anchor.x==0?1:-1,dy=anchor.y==0?1:-1;
                Line(anchor,dx*5,0,12,2,green).transform.SetParent(box,false);
                Line(anchor,0,dy*5,2,12,green).transform.SetParent(box,false);
            }
            var label=indices[slot]=Display(0,0,17);
            label.text=(slot+1).ToString();
            var r=label.rectTransform;
            r.SetParent(box,false);r.anchorMin=r.anchorMax=P.one;
            r.anchoredPosition=new P(9,5);
            return gates[slot]=box;
        }
        void LockGates(FieldSignals.Kit kit,int count){
            var lens=FieldView.Lens;
            for(int j=0;j<3;j++){
                var box=gates[j];
                if(j>=count||!lens||!kit.Mark(j)){
                    if(box&&box.gameObject.activeSelf)box.gameObject.SetActive(false);
                    continue;
                }
                var screen=lens.WorldToViewportPoint(FieldSignals.MarkPoint(kit,j));
                float x=(screen.x-.5f)*1080*lens.aspect,y=(screen.y-.5f)*1080;
                if(screen.z<=0||Abs(x)>562||Abs(y)>254){
                    if(box&&box.gameObject.activeSelf)box.gameObject.SetActive(false);
                    continue;
                }
                if(!box)box=TrackFrame(j);
                if(!box.gameObject.activeSelf)box.gameObject.SetActive(true);
                if(indices[j].enabled!=(count>1))indices[j].enabled=count>1;
                var pos=new P(Round(x),Round(y));
                if(box.anchoredPosition!=pos)box.anchoredPosition=pos;
            }
        }
        void UpdateSurvey(Person p,FootIntent i,bool show,float now){
            if(!show){
                if(readout.activeSelf)readout.SetActive(false);
                return;
            }
            if(!readout){
                readout=Place("Rangefinder",center,0,0,1,1).gameObject;
                bearing=Display(0,292,21);
                scale=Display(-396,292,20);
                channel=Display(396,292,20);
                links=Display(396,-292,20);
                range=Display(-396,-292,23);
                emission=Display(0,-292,21);
            }
            if(!readout.activeSelf){
                readout.SetActive(true);
                sampleAt=measureAt=0;
            }
            var k=p.signals;
            bool held=i.Has(FieldBits.Fire);
            bool active=held&&k!=null&&k.tool==FieldSignals.Laser;
            int count=active&&k.state==Sensor.Paint?k.Marks:0;
            bool on=count>0;
            // Keep moving marks live, but hide the gates just once on loss.
            if(count>0||lastMarks>0)LockGates(k,count);
            int code=Max(1,(int)i.color);
            if(lastCode!=code){lastCode=code;channel.SetText("CODE {0}",code);}
            if(now<sampleAt&&lastMarks==count)return;
            sampleAt=now+.072f;
            int az=RoundToInt(Repeat(i.yaw,360))%360;
            if(az!=heading){
                heading=az;bearing.SetText(az<10?"AZ 00{0}":az<100?"AZ 0{0}":"AZ {0}",az);
            }
            bool masked=active&&(k.state==Sensor.Masked||k.state==Sensor.Lost);
            string status=on?"LASER ON":masked?"LINE OF SIGHT LOST":held?"ACQUIRING":"LASER OFF";
            if(emission.text!=status){
                emission.text=status;
                emission.color=on?green:held?amber:secondary;
            }
            string zoom=FieldStand.IsRemote(p)?(FieldControl.laserZoom?"REMOTE NARROW":"REMOTE WIDE"):FieldControl.laserZoom?"NARROW":"WIDE";
            if(scale.text!=zoom)scale.text=zoom;
            int n=on&&k.spot.NetId!=k.targetId?-1:on?k.receivers:0;
            if(lastLinks!=n||lastMarks!=count){
                lastLinks=n;lastMarks=count;
                if(n<0)links.SetText("{0}/3 TRK",count);
                else if(on)links.SetText("{0}/3 TRK   {1} AIR",count,n);
                else links.text="";
            }
            // Always report the centre ray. Held off-axis locks can be on
            // different vehicles at different ranges.
            if(now<measureAt)return;
            measureAt=now+.166f;
            int metres=RoundToInt(FieldSignals.SurveyRay(p,FieldStand.Origin(p),i.Turn*V.forward).distance);
            if(metres==surveyRange)return;
            surveyRange=metres;
            if(metres>0)range.SetText("{0} M",metres);else range.text="---- M";
        }
    }
}
