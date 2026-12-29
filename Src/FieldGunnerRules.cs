using System;

namespace AH16N.Airborne {
    // Only seat-local angles and intent cross the wire. Positions, unit IDs
    // to hit, ammo, weapon choice, and firing rates never come from a gunner.
    internal static class GunnerRules {
        internal const float TriggerHold=.20f, LeaseHold=2.2f;
        // Local offsets from the elevation pivot. Keep the range ladder on
        // the same line of sight as the camera on both resident mounts.
        internal const float SightHeight=.307f, SightAft=.56f, SightFov=31f;
        internal const float RestHeight=.32f, RestAft=.702f, RestRight=.035f;
        internal const float MuzzleHeight=.046f;
        // Traverse is measured from the angled mount. Lean towards the grips
        // at either jamb, without changing the pilot's mount or firing arc.
        internal const float ForwardAft=.465f, RearAft=.36f;
        static float Ease(float t)=>t<=0?0:t>=1?1:t*t*(3-2*t);
        internal static void SightOffset(float lateral,float aim,out float right,out float aft){
            float front=Ease((27-lateral)/25),rear=Ease((lateral-43)/22);
            float middle=1-front-rear;
            right=RestRight*(1-aim)*middle;
            aft=(RestAft+(SightAft-RestAft)*aim)*middle+ForwardAft*front+RearAft*rear;
        }
        // Treat the mouse path as a single vector. Reversing one axis in a
        // circle is not a request to discard that axis's queued displacement.
        internal const float Lead=.075f;
        internal static void Input(float currentX,float currentY,float dx,float dy,
                float yawRate,float pitchRate,ref float x,ref float y){
            if(dx==0&&dy==0||yawRate<=0||pitchRate<=0)return;
            float a=(x-currentX)/yawRate,b=(y-currentY)/pitchRate;
            dx/=yawRate;dy/=pitchRate;
            float dot=a*dx+b*dy;
            if(dot<0){
                // Only bleed momentum proportional to opposing mouse travel.
                float keep=Math.Max(0,1+2.5f*dot/Math.Max(.000001f,a*a+b*b));
                a*=keep;b*=keep;
            }
            a+=dx;b+=dy;
            float length=a*a+b*b;
            float scale=length>Lead*Lead?Lead/(float)Math.Sqrt(length):1;
            x=currentX+a*scale*yawRate;y=currentY+b*scale*pitchRate;
        }
        // Roll onto the physical rate limit without flattening diagonal arcs.
        internal static float Gain(float horizontal,float vertical){
            const float gain=21f;
            float length=(horizontal*horizontal+vertical*vertical)*(gain*gain);
            if(length<=.49f)return gain;
            float demand=(float)Math.Sqrt(length);
            float edge=Math.Max(0,1.3f-demand);
            return gain*(1-edge*edge/1.2f)/demand;
        }
        internal static float Drive(float position,float target,float gain,float dt,float response,ref float speed){
            float error=target-position;
            speed+=(error*gain-speed)*response;
            float travel=dt*speed;
            if(Math.Abs(error)<.0001f||travel*error>0&&Math.Abs(travel)>=Math.Abs(error)){
                speed=0;return target;
            }
            return position+travel;
        }
        // Hermite interpolation with limited slopes. A stop cannot overshoot
        // the simulated joint, even when the user immediately reverses.
        internal static float Between(float from,float to,float entry,float exit,float u){
            float delta=to-from;
            if(delta==0)return to;
            float a=Math.Max(0,Math.Min(2,entry/delta)),b=Math.Max(0,Math.Min(2,exit/delta));
            return from+delta*u*(u*(3-2*u)+(1-u)*((1-u)*a-u*b));
        }
        internal static int Belts(int total,int loaded,int capacity,bool changing)=>
            Math.Max(0,(total-loaded+capacity-1)/capacity-(changing?1:0));
        // Native ammo sync carries only a total, even when the other door
        // stopped firing. Keep a partly used belt and any live reload.
        internal static int SyncedClip(int prior,int clip,int total,int capacity,bool changing){
            if(changing||total<=0)return 0;
            if(prior<=0)return (total-1)%capacity+1;
            int left=clip+total-prior;
            if(left<0)left=(left%capacity+capacity)%capacity;
            return Math.Min(total,Math.Min(capacity,left));
        }
        internal const int Scale=100;
        internal static bool Newer(ushort sequence,ushort previous) {
            int diff=unchecked((ushort)(sequence-previous));
            return diff>0&&diff<0x8000;
        }
        internal static int Angle(float degrees)=>(int)Math.Round(degrees*Scale);
        internal static float Read(int bits)=>unchecked((short)bits)/(float)Scale;
        internal static bool Aim(float yaw,float pitch,int buttons) =>
            yaw>=-70&&yaw<=70&&pitch>=-30&&pitch<=35&&buttons>=0&&buttons<=2;
        // The owner and vehicle themselves must also be compared on the host.
        internal static bool CanJoin(bool live,bool sameSide,bool otherPilot,bool vacant,bool available,bool hasSeat) =>
            live&&sameSide&&otherPilot&&vacant&&available&&!hasSeat;
        internal static bool CanFire(float age,bool intent,bool valid,bool safe,bool ready) =>
            age>=0&&age<=TriggerHold&&intent&&valid&&safe&&ready;
        // The physical mount's outer stop is a cone. Its horizontal travel
        // narrows as elevation grows. Keep a small margin for wire rounding.
        internal static float Traverse(float yaw,float pitch,int side){
            float lateral=yaw*side;
            if(lateral<=-56)return -56*side;
            if(lateral<66)return yaw;
            const double rad=Math.PI/180;
            double limit=Math.Acos(Math.Cos(69.9*rad)/Math.Cos(pitch*rad))/rad;
            return side*(float)Math.Min(lateral,limit);
        }
        internal static bool OwnWindow(float lateral,float outward,float height) =>
            lateral>0&&outward>.045f&&height>=-.5f&&height<=.342f;
        // Approximate the native step integration once, on taking a 40 mm seat.
        internal static float DropRatio(int metres,float speed,float drag,float gravity){
            if(!(speed>0)||metres<1)return 0;
            const float dt=1f/60f;
            float x=0,y=SightHeight-MuzzleHeight,vx=speed,vy=0;
            for(int i=0;i<360&&x<metres;i++){
                vy+=9.81f*gravity*dt;
                float fade=1-(float)Math.Sqrt(vx*vx+vy*vy)*drag*dt/speed;
                vx*=fade;vy*=fade;
                x+=vx*dt;y+=vy*dt;
            }
            return x>0?y/x:0;
        }
        internal static int Playback(ushort count,ushort previous) {
            int shots=unchecked((ushort)(count-previous));
            return shots>=0x8000?0:Math.Min(3,shots);
        }
    }
}
