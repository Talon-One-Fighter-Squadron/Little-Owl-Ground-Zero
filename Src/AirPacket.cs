using System;
using System.Runtime.InteropServices;
using Mirage;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        // A frame is completely consumed on the Mirage callback. No segment
        // from a transport reader is retained after the callback returns.
        [StructLayout(LayoutKind.Explicit)]
        struct Bits {
            [FieldOffset(0)] internal uint word;
            [FieldOffset(0)] internal float real;
        }
        internal sealed class Packet {
            readonly byte[] data=new byte[MaxPayload];
            internal int used;
            internal int Space=>data.Length-used;
            internal Packet Begin(uint epoch){used=0;U(epoch);return this;}
            internal void Post(INetworkPlayer to,Kind k,bool sure=true)=>Send(to,k,data,used,sure);
            internal void B(int n)=>data[used++]=(byte)n;
            internal void H(int n){B(n);B(n>>8);}
            internal void U(uint n){H((int)n);H((int)(n>>16));}
            internal void F(float f)=>U(new Bits{real=f}.word);
            internal void At(V v){F(v.x);F(v.y);F(v.z);}
            internal void Id(NetworkBehaviour value)=>U(value?value.NetId:0u);
            internal void Unit(float f)=>B(RoundToInt(Clamp01(f)*255));
            internal void Delta(float f,float scale=1)=>B(Clamp(RoundToInt(f*scale),-127,127));
            internal void Small(V v,float scale=100){Delta(v.x,scale);Delta(v.y,scale);Delta(v.z,scale);}
            internal void Short(V v,float scale=1000){H(Clamp(RoundToInt(v.x*scale),-32767,32767));H(Clamp(RoundToInt(v.y*scale),-32767,32767));H(Clamp(RoundToInt(v.z*scale),-32767,32767));}
            // The omitted component is the largest. Its sign is folded
            // into the other three to keep rotations continuous.
            internal void Turn(Q q){
                if(q.w==0&&q.x==0&&q.y==0&&q.z==0)q=Q.identity;
                int top=3;
                if(Abs(q.x)>Abs(q[top]))top=0;
                if(Abs(q.y)>Abs(q[top]))top=1;
                if(Abs(q.z)>Abs(q[top]))top=2;
                float scale=q[top]<0?-722f:722f;
                uint k=(uint)top;
                for(int j=0;j<4;j++)if(j!=top)k=(k<<10)|(uint)(512+Clamp(RoundToInt(q[j]*scale),-511,511));
                U(k);
            }
        }
        internal struct Input {
            readonly byte[] data;
            readonly int end;
            int at;
            internal bool ok;
            internal Input(ArraySegment<byte> src){
                data=src.Array;at=src.Offset;end=at+src.Count;ok=data!=null;
            }
            internal bool Done=>ok&&at==end;
            internal int Left=>ok?end-at:0;
            internal int B(){if(at<end)return data[at++];ok=false;return 0;}
            internal int H()=>B()|(B()<<8);
            internal uint U()=>(uint)(H()|(H()<<16));
            internal float F(){
                var f=new Bits{word=U()}.real;
                if(float.IsNaN(f)||float.IsInfinity(f)||Abs(f)>1000000f){ok=false;return 0;}
                return f;
            }
            internal V At()=>new V(F(),F(),F());
            internal float Unit()=>B()*(1f/255);
            internal float Delta(float scale=1)=>(sbyte)B()/scale;
            internal V Small(float scale=100)=>new V(Delta(scale),Delta(scale),Delta(scale));
            internal V Short(float scale=1000)=>new V((short)H()/scale,(short)H()/scale,(short)H()/scale);
            internal Q Turn(){
                uint bits=U();
                int top=(int)(bits>>30);
                Q q=default;float remaining=1;
                for(int j=3;j>=0;j--)if(j!=top){
                    var f=((int)(bits&1023)-512)*(1f/722);
                    q[j]=f;remaining-=f*f;bits>>=10;
                }
                if(remaining<-.01f)ok=false;
                q[top]=Sqrt(Max(0,remaining));
                return q;
            }
        }
        internal static T Entity<T>(uint id) where T:NetworkBehaviour {
            if(id==0||!network)return null;
            var world=Host?network.Server.World:network.Client.World;
            if(world==null||!world.TryGetIdentity(id,out var ident)||!ident)return null;
            return ident.GetComponent<T>();
        }
    }
}
