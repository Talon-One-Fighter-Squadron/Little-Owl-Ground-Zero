using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Gear {
        // Both render paths sample the live Stores progress. The hand meets the
        // mounted feed before .219 and stays with it through the .732 seat.
        internal static float FeedOpen(float t)=>E(.077f,.155f,t)-E(.780f,.820f,t);
        internal static float SectionLeft(Job job,float t,bool spent,V fore,V socket,Q held,
            out V palm,out Q facing,out float mount){
            bool crew=job==Job.Gunner;
            V grab=crew?new V(-.061f,-.022f,0):new V(-.014f,-.041f,.007f);
            Q wrist=crew?Q.Euler(-4,69,63):Q.Euler(-2,-8,9);
            float reach=E(.012f,crew?.211f:.204f,t);
            float clear=Sin(PI*reach);
            V weight=socket+held*grab;
            palm=V.Lerp(fore,weight,reach)+new V(-.050f,.008f,.022f)*clear;
            facing=Q.Slerp(Q.identity,held*wrist,reach)*Q.Euler(-8*clear,-13*clear,7*clear);
            float flex=.62f*clear+.12f*reach;
            float change=E(.37f,.462f,t)-E(.484f,.573f,t);
            flex+=.44f*change;
            if(crew){
                float up=FeedOpen(t);
                float take=E(.009f,.072f,t)-E(.151f,.216f,t);
                float shut=E(.732f,.791f,t);
                float lid=take+shut;
                Q hinge=Q.Euler(88*up,0,0);
                V tab=new V(0,.148f,.193f)+hinge*new V(-.030f,.016f,-.080f);
                palm=V.Lerp(palm,tab,lid)+(t<.1f?new V(-.074f,.077f,.036f):new V(-.080f,.012f,0))*Sin(PI*lid);
                facing=Q.Slerp(facing,Q.Euler(7+24*up,-29,-17-13*up),lid);
                flex=Lerp(flex,.21f,lid)+.27f*Sin(PI*lid);
            }
            // An empty feed needs a final press. Keep the wrist on the
            // actual control until the click, then go straight back to ready.
            if(spent){
                float press=E(crew?.819f:.749f,crew?.867f:.851f,t);
                float click=E(.845f,.877f,t)-E(.877f,.904f,t);
                V touch=crew?new V(-.059f,.109f,.091f):new V(-.036f,.111f,.068f);
                touch.x+=.006f*click;
                palm=V.Lerp(palm,touch,press)+new V(-.058f,0,.012f)*Sin(PI*press);
                facing=Q.Slerp(facing,Q.Euler(9,-12,17-6*click),press);
                flex=Lerp(flex,.34f-.13f*click,press)+.38f*Sin(PI*press);
            }
            float back=E(spent?.882f:crew?.824f:.742f,spent?.995f:crew?.966f:.934f,t);
            float arc=Sin(PI*back);
            palm=V.Lerp(palm,fore,back)+(crew?new V(-.092f,.075f,.031f):new V(-.046f,-.011f,.016f))*arc;
            facing=Q.Slerp(facing,Q.identity,back)*Q.Euler(-8*arc,7*arc,-9*arc);
            mount=1-E(.012f,crew?.068f:.117f,t)+E(.46f,.978f,back);
            return Clamp01(flex*(1-back)+.49f*arc);
        }
    }
}
