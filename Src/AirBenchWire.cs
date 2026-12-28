using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        // Only the brief mount, dismount, rope or launcher motion uses this
        // format. Resting passengers reconstruct their idle seat locally.
        static void PutBench(Packet m,in Rider.Move x,float scale){
            m.B((x.frontSeat?1:0)|(x.dismount?2:0)|(x.planted?4:0));
            m.Unit(scale);m.H(RoundToInt(x.walk*256));
            m.Unit(x.reach);m.Unit(x.hang);m.Unit(x.release);m.Unit(x.brake);
            m.Unit(x.landing);m.Unit(x.run);m.Unit(x.kneel);m.Unit(x.patrol);
            m.Unit(x.draw);m.Unit(x.shock);m.Unit(x.cabinCarry);m.Unit(x.tubeSwing);
            m.Unit(x.tubeClear);m.Unit(x.seatTuck);m.Unit(x.stepOff);m.Unit(x.pressureL);
            m.Unit(x.pressureR);m.Unit(x.anchorL);m.Unit(x.anchorR);m.Unit(x.foldL);
            m.Unit(x.foldR);m.Unit(x.stow);m.Delta(x.leanForward,2);m.Delta(x.leanSide,2);
            m.Delta(x.twistBody,2);m.Delta(x.watchSide,2);m.Delta(x.lookDown,2);m.Delta(x.soleL,400);
            m.Delta(x.soleR,400);m.Small(x.sight,120);m.Small(x.vertical,120);m.Small(x.soleNormalL,120);
            m.Small(x.soleNormalR,120);m.Small(x.hi,82);m.Small(x.lo,82);m.Small(x.boots,82);
            m.Small(x.offset,82);m.Small(x.palmL,82);m.Small(x.palmR,82);m.Small(x.leftPlant,82);
            m.Small(x.rightPlant,82);m.Turn(x.leftRotation);m.Turn(x.rightRotation);
        }
        static void GetBench(ref Input m,ref Rider.Move x,out float scale){
            int flags=m.B();x.frontSeat=(flags&1)!=0;x.dismount=(flags&2)!=0;x.planted=(flags&4)!=0;
            scale=Clamp(m.Unit(),.75f,1);x.walk=(short)m.H()*(1f/256);
            x.reach=m.Unit();x.hang=m.Unit();x.release=m.Unit();
            x.brake=m.Unit();x.landing=m.Unit();x.run=m.Unit();
            x.kneel=m.Unit();x.patrol=m.Unit();x.draw=m.Unit();
            x.shock=m.Unit();x.cabinCarry=m.Unit();x.tubeSwing=m.Unit();
            x.tubeClear=m.Unit();x.seatTuck=m.Unit();x.stepOff=m.Unit();
            x.pressureL=m.Unit();x.pressureR=m.Unit();x.anchorL=m.Unit();
            x.anchorR=m.Unit();x.foldL=m.Unit();x.foldR=m.Unit();
            x.stow=m.Unit();x.leanForward=m.Delta(2);x.leanSide=m.Delta(2);
            x.twistBody=m.Delta(2);x.watchSide=m.Delta(2);x.lookDown=m.Delta(2);
            x.soleL=m.Delta(400);x.soleR=m.Delta(400);x.sight=m.Small(120);
            x.vertical=m.Small(120);x.soleNormalL=m.Small(120);x.soleNormalR=m.Small(120);
            x.hi=m.Small(82);x.lo=m.Small(82);x.boots=m.Small(82);
            x.offset=m.Small(82);x.palmL=m.Small(82);x.palmR=m.Small(82);
            x.leftPlant=m.Small(82);x.rightPlant=m.Small(82);x.leftRotation=m.Turn();
            x.rightRotation=m.Turn();
        }
        static void BlendBench(in Rider.Move a,ref Rider.Move x,float t){
            x.walk=LerpUnclamped(a.walk,x.walk,t);
            x.reach=LerpUnclamped(a.reach,x.reach,t);x.hang=LerpUnclamped(a.hang,x.hang,t);
            x.release=LerpUnclamped(a.release,x.release,t);x.brake=LerpUnclamped(a.brake,x.brake,t);
            x.landing=LerpUnclamped(a.landing,x.landing,t);x.run=LerpUnclamped(a.run,x.run,t);
            x.kneel=LerpUnclamped(a.kneel,x.kneel,t);x.patrol=LerpUnclamped(a.patrol,x.patrol,t);
            x.draw=LerpUnclamped(a.draw,x.draw,t);x.shock=LerpUnclamped(a.shock,x.shock,t);
            x.cabinCarry=LerpUnclamped(a.cabinCarry,x.cabinCarry,t);x.tubeSwing=LerpUnclamped(a.tubeSwing,x.tubeSwing,t);
            x.tubeClear=LerpUnclamped(a.tubeClear,x.tubeClear,t);x.seatTuck=LerpUnclamped(a.seatTuck,x.seatTuck,t);
            x.stepOff=LerpUnclamped(a.stepOff,x.stepOff,t);x.pressureL=LerpUnclamped(a.pressureL,x.pressureL,t);
            x.pressureR=LerpUnclamped(a.pressureR,x.pressureR,t);x.anchorL=LerpUnclamped(a.anchorL,x.anchorL,t);
            x.anchorR=LerpUnclamped(a.anchorR,x.anchorR,t);x.foldL=LerpUnclamped(a.foldL,x.foldL,t);
            x.foldR=LerpUnclamped(a.foldR,x.foldR,t);x.stow=LerpUnclamped(a.stow,x.stow,t);
            x.leanForward=LerpUnclamped(a.leanForward,x.leanForward,t);x.leanSide=LerpUnclamped(a.leanSide,x.leanSide,t);
            x.twistBody=LerpUnclamped(a.twistBody,x.twistBody,t);x.watchSide=LerpUnclamped(a.watchSide,x.watchSide,t);
            x.lookDown=LerpUnclamped(a.lookDown,x.lookDown,t);x.soleL=LerpUnclamped(a.soleL,x.soleL,t);
            x.soleR=LerpUnclamped(a.soleR,x.soleR,t);x.sight=V.LerpUnclamped(a.sight,x.sight,t);
            x.vertical=V.LerpUnclamped(a.vertical,x.vertical,t);x.soleNormalL=V.LerpUnclamped(a.soleNormalL,x.soleNormalL,t);
            x.soleNormalR=V.LerpUnclamped(a.soleNormalR,x.soleNormalR,t);x.hi=V.LerpUnclamped(a.hi,x.hi,t);
            x.lo=V.LerpUnclamped(a.lo,x.lo,t);x.boots=V.LerpUnclamped(a.boots,x.boots,t);
            x.offset=V.LerpUnclamped(a.offset,x.offset,t);x.palmL=V.LerpUnclamped(a.palmL,x.palmL,t);
            x.palmR=V.LerpUnclamped(a.palmR,x.palmR,t);x.leftPlant=V.LerpUnclamped(a.leftPlant,x.leftPlant,t);
            x.rightPlant=V.LerpUnclamped(a.rightPlant,x.rightPlant,t);x.leftRotation=Q.Lerp(a.leftRotation,x.leftRotation,t);
            x.rightRotation=Q.Lerp(a.rightRotation,x.rightRotation,t);
        }
    }
}
