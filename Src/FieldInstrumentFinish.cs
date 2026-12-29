using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    internal static partial class FieldSignals {
        // Bottom three rows are shared with the field kit. The last row
        // is generated once, with independent metal and roughness values.
        const int Coat=24,Body=25,Seal=26,Oxide=27,SleeveGrip=28,CoatedGlass=29,Alloy=30,Trim=31;
        static void InstrumentPaint(Color32[] colour,Color32[] material,int stride){
            // RGB, metal fraction, gloss. Pigment over cast metal is dielectric.
            void CoatTile(int type,int rgb,int metal,int gloss){
                int offset=3*Tile*stride+(type%8)*Tile;
                uint state=(uint)(9317*type+5197);
                int Grain(){
                    state=unchecked(state*1664525u+1013904223u);
                    return (int)(state>>24);
                }
                for(int y=0;y<Tile;y++){
                    int brush=Grain()/52-2;
                    for(int x=0;x<Tile;x++){
                        int i=offset+y*stride+x;
                        int grain=(Grain()+Grain()-255)/22;
                        int r=rgb>>16,g=rgb>>8&255,b=rgb&255;
                        int shine=gloss;
                        if(type==CoatedGlass){
                            float u=(x-31.5f)/26f,v=(y-31.5f)/26f;
                            float d=u*u+v*v;
                            float sky=Clamp01(.48f+.8f*v-.24f*u)*Clamp01(1.8f-1.65f*d);
                            float rim=Clamp01(1-Abs(d-.78f)*12)*Clamp01(v-u*.6f);
                            float glint=Clamp01(1-Abs(d-.52f)*11)*Clamp01(-v+u-.4f);
                            r=8+(int)(18*sky+11*rim+14*glint);
                            g=10+(int)(25*sky+23*rim+12*glint);
                            b=13+(int)(29*sky+28*rim+7*glint);
                            grain=0;
                        }else if(type==SleeveGrip){
                            // Bias-cut grip tape, dull yarns with alternating nap.
                            int tow=((x+y/2)>>1)&3;
                            grain+=tow==0?-7:tow==1?5:0;
                            grain+=((x-y)&3)==0?3:-1;
                            shine+=tow==1?8:-3;
                        }else if(type==Body||type==Coat||type==Trim){
                            // Uneven powder coat with occasional exposed flecks.
                            int speck=Grain();
                            // Worn corners under the eye shield, with fine oxide left in the recess.
                            grain=grain/2+(speck<7?-6:speck>250?11:0);
                            if(type==Body||type==Trim){
                                int grit=Grain();
                                float wear=Clamp01((Abs(x-32)-13)*.14f);
                                float strip=Clamp01(1-Abs(y-19)*.21f);
                                grain+=RoundToInt(wear*(1+grit*.018f)-strip*5);
                                shine+=RoundToInt(wear*9)-4;
                            }
                            shine+=grain/2;
                        }else if(type==Seal){
                            grain=grain/2+(Grain()<32?-4:0);
                        }else{
                            grain=grain/3+brush;
                            shine+=brush*3;
                        }
                        colour[i]=new Color32((byte)Max(0,r+grain),(byte)Max(0,g+grain),(byte)Max(0,b+grain),255);
                        material[i]=new Color32((byte)metal,255,0,(byte)(shine+grain));
                    }
                }
            }
            CoatTile(Coat,0x393a32,4,55);
            CoatTile(Body,0x37382e,4,43);
            CoatTile(Seal,0x21211f,0,39);
            CoatTile(Oxide,0x32332f,69,88);
            CoatTile(SleeveGrip,0x373832,0,33);
            CoatTile(CoatedGlass,0,106,155);
            CoatTile(Alloy,0x62615b,172,121);
            CoatTile(Trim,0x4a493b,5,48);
        }

        sealed partial class Shape {
            bool instrument,mounted;
            float partCentre,partSpan;
            void FinishVertex(V p,ref int tile,ref float x,ref float y){
                if(tile==Lens){tile=CoatedGlass;return;}
                if(tile==Red){x=y=.5f;return;}
                if(tile==Ivory||tile==Amber){tile=Trim;x=y=.5f;return;}
                if(tile==Tan)tile=mounted?Coat:Body;
                else if(tile==OD||tile==Olive)tile=Coat;
                else if(tile==Rubber||tile==Black)tile=Seal;
                else if(tile==Gunmetal||tile==Metal)tile=Oxide;
                else if(tile==Steel)tile=Alloy;
                else if(tile==Sand)tile=mounted?Body:Trim;
                // Project in local millimetres. Thin rings and bevels should
                // sample the same grain as their neighbours at oblique angles.
                if(tile==SleeveGrip){
                    x=.5f+(p.x+.45f*p.z)*.021f;
                    y=.5f+(p.y+139)*.0056f;
                }else{
                    x=.5f+(p.x+(mounted?0:.31f*p.y)+.23f*p.z)/(mounted?342:266);
                    y=.5f+(mounted?(p.y-partCentre+.37f*p.z)/partSpan:(p.z+.4f*p.y)/285);
                }
                x=Clamp01(x);y=Clamp01(y);
            }
        }
    }
}
