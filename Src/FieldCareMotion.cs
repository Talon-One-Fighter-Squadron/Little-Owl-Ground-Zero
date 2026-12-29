using UnityEngine;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N.Airborne {
    // Author both views against the treatment clock. The cloth sound
    // at .46 falls on the transfer from pouch to patient.
    internal readonly struct CareStroke {
        internal readonly float fetch,draw,place,press,sweep,tuck,finish;
        internal CareStroke(float t){
            draw=E(.315f,.435f,t);
            place=E(.395f,.55f,t);
            fetch=E(.172f,.314f,t)*(1-place);
            press=E(.055f,.121f,t)-E(.136f,.209f,t)
                 +E(.527f,.597f,t)-E(.613f,.704f,t)
                 +E(.828f,.90f,t)-E(.908f,.971f,t);
            sweep=E(.592f,.767f,t);
            tuck=E(.71f,.816f,t)-E(.821f,.937f,t);
            finish=E(.902f,.997f,t);
        }
    }

    internal sealed partial class FieldArms {
        Transform compress;
        float careTime;
        V contact,strapContact;
        void ResetCare(){
            attending=hauling=careTime=0;
            contact=strapContact=default;
            if(compress)AirObjects.Set(compress,false);
        }
        CareStroke LiftPouch(Transform item,bool drag,float progress,float dt,out V at,out Q angle){
            bool pull=drag&&FieldMedical.Busy(who);
            bool work=!pull&&progress>=0&&progress<1;
            if(work){
                // Smooth the remote byte samples, leaving the exchange and
                // feedback under the existing treatment logic.
                if(progress+.06f<careTime)careTime=0;
                careTime=AirNetwork.Client?Lerp(careTime,progress,1-Exp(-dt*25)):progress;
            }
            var beat=new CareStroke(careTime);
            attending=MoveTowards(attending,work?1:0,dt*(work?2.85f:3.38f));
            hauling=MoveTowards(hauling,pull?1:0,dt*4.4f);
            float offer=beat.fetch*(1-.52f*beat.draw),lift=beat.draw*beat.fetch;
            float side=Ease(attending)*(1-.86f*beat.finish);
            at=new V(.066f,-.139f-.44f*Ease(hauling),.409f)+side*
                new V(-.211f+.048f*offer-.018f*beat.sweep,
                      -.044f+.071f*offer-.017f*lift-.011f*beat.press,
                      -.022f-.042f*offer+.024f*beat.tuck);
            angle=Q.Euler(-12+side*(-9+20*offer-7*lift),-8+side*(27-17*offer+6*beat.sweep),
                          -5+side*(17-29*offer+8*lift+5*beat.tuck));
            AirObjects.Set(item,hauling<.84f);
            return beat;
        }
        V CareAnchor(V eye,Q rotation,float dt,bool drag,ref V cached){
            // Retain the last contact through release, even if the patient
            // is no longer linked to the medic in the latest snapshot.
            V joint;
            if(drag?FieldMedical.GrabPoint(who,out joint):FieldMedical.SleevePoint(who,out joint)){
                V p=Q.Inverse(rotation)*(joint-eye);
                if(p.z>.17f){
                    p*=Clamp(p.z,.35f,.59f)/p.z;
                    p.x=Clamp(p.x,-.154f,.154f);
                    p.y=Clamp(p.y,-.195f,drag?.041f:.30f*p.z);
                    cached=cached.z>0?V.Lerp(cached,p,1-Exp(-dt*29)):p;
                }
            }
            return cached.z>0?cached:new V(-.029f,-.091f,.477f);
        }
        void Dress(in CareStroke beat,V eye,Q view,V at,Q prop,float step,float scale,float dt,
                   out V a,out V b,out Q leftAngle,out Q rightAngle){
            // Index the support hand to the pouch seam throughout the lift.
            float drag=Ease(hauling)*scale;
            fingers.Pouch(1-drag);
            a=at+prop*new V(-.094f,.013f,0);
            b=at+prop*new V(.108f,-.041f,-.002f);
            leftAngle=prop;
            rightAngle=prop*Q.Euler(8,-11,-17);
            if(attending<=0&&hauling<=0){
                if(careTime>0||contact.z>0||strapContact.z>0)ResetCare();
                triggerHand.Flex(0);
                return;
            }
            float work=Ease(attending)*scale*(1-beat.finish);
            float take=beat.fetch,draw=beat.draw;
            float arc=4*take*(1-take),reach=4*work*(1-work);
            // Plant the heel of the palm and lift clear between grips.
            V sleeve=work>0?CareAnchor(eye,view,dt,false,ref contact):contact;
            V pad=sleeve+new V(.012f*beat.sweep-.009f*beat.tuck,
                -.007f-.016f*beat.sweep+.012f*beat.tuck,.008f*beat.press-.012f*beat.tuck);
            Q flat=Q.LookRotation(new V(-.43f-.34f*beat.sweep+.22f*beat.tuck,.84f,.26f-.19f*beat.press),
                                  new V(-.88f,-.48f,.02f));
            V palm=pad+new V(.019f,-.012f,-.024f)-flat*V.forward*.023f;
            // Thumb on the near face of the fold, fingers behind. Move the
            // cloth and the pinch together through the turn of the wrist.
            V fold=at+prop*new V(.062f+.068f*draw,.092f+.086f*draw,-.007f+.056f*draw);
            Q pinch=prop*Q.Euler(-9+13*draw,-16-37*draw,-13+24*draw);
            V grab=fold+pinch*new V(.021f,.014f,-.004f);
            V lift=new V(.052f-.035f*draw,.026f,-.039f)*arc;
            V target=V.Lerp(palm,grab,take)+lift;
            b=V.Lerp(b,target,work)+reach*new V(.049f,.024f,-.035f);
            rightAngle=Q.Slerp(rightAngle,Q.Slerp(flat,pinch,take),work);
            float curl=E(.248f,.326f,careTime)-E(.443f,.559f,careTime);
            float opening=(.79f+.11f*beat.press-.29f*beat.tuck-.71f*curl)*work;
            triggerHand.Flex(opening*(1-drag));
            bool show=careTime>.315f&&careTime<.94f&&work>.01f&&drag<.98f;
            AirObjects.Set(compress,show);
            if(show){
                V center=V.Lerp(fold,pad,beat.place)+lift;
                float size=E(.315f,.361f,careTime)*(1-E(.842f,.94f,careTime))*work*(1-drag);
                compress.localScale=new V(size,size,size*(1-.29f*beat.press));
                compress.SetLocalPositionAndRotation(center+(b-target),
                    Q.Slerp(pinch,Q.Euler(-7,8,-19+32*beat.tuck),beat.place));
            }
            if(drag>0){
                V strap=CareAnchor(eye,view,dt,true,ref strapContact);
                float tug=.009f*Cos(2*step)*sway;
                a=V.Lerp(a,strap+new V(-.092f,tug,.008f+tug),drag);
                b=V.Lerp(b,strap+new V(.092f,tug,.012f+tug),drag);
                leftAngle=Q.Slerp(leftAngle,Q.Euler(19,14,68),drag);
                rightAngle=Q.Slerp(rightAngle,Q.Euler(18,-17,-68),drag);
            }
        }
    }
}
