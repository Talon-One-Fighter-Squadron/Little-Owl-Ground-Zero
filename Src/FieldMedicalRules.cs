using System;

namespace AH16N.Airborne {
    // Pure policy shared by the simulation and the offline regression checks.
    // Values are in the native 100-point UnitPart damage scale after armour.
    internal static class Triage {
        internal const byte Medic=1, Down=2, Stable=4, Helping=8, Sling=16;
        internal const float PerRescue=.05f, MinimumJourney=100f;
        internal const float Reach=1.55f, HandOff=2.25f;
        internal static bool CanSave(float hp,float harm,float blast,float fire,float impact,float roll){
            if(!(hp>=24 && hp<=100.01f && harm>=hp-16 && harm<380 &&
                 blast<68 && fire<8 && impact<16 && roll>=0))return false;
            // Carbines can inflict about 290 damage on this lightly protected
            // proxy. Heavy guns, direct explosive hits and crashes stay lethal.
            return roll<(harm<150?.64f:harm<324?.43f:.18f);
        }
        internal static float Retain(float hp,float harm)=>Math.Min(23f,Math.Min(hp-2,Math.Max(10,24-.039f*harm)));
        internal static float Window(float hp)=>78+Math.Min(150,Math.Max(0,hp*7));
        internal static float Treatment(bool medic)=>medic?4.8f:9.6f;
        internal static int ScoreRole(int job,bool launcher,bool crew){
            if(crew||job==4||job==5||job==6||job==7)return -1;
            // No crew or weapon slots are reassigned. Prefer a line rifle to
            // the section leader or the controller of an anti-air weapon.
            return (job==2?40:job==3?35:job==0?25:20)-(launcher?18:0);
        }
        internal static bool Rewardable(bool paid,bool seenHostile,float movedSq,bool friendly,bool atRest)=>
            !paid&&seenHostile&&movedSq>=MinimumJourney*MinimumJourney&&friendly&&atRest;
        internal static bool Immediate(float now,float alarm,float hit,float fear,bool close)=>
            alarm>now||close||now-hit<2.65f||fear>.22f;
        internal static bool Fits(byte condition)=>
            (condition&~31)==0&&((condition&Down)!=0?(condition&Helping)==0:(condition&(Stable|Sling))==0);
    }
}
