using UnityEngine;
using UnityEngine.Rendering;
using Unity.Collections;
using System.Collections.Generic;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal sealed partial class FieldArms {
        // Only the controlled soldier has a display. One opaque surface, one
        // draw, no live viewport or UI canvas. Change UVs on whole metres,
        // code or link transitions. Yaw only adjusts four UV pairs.
        static readonly Mesh[] faces=new Mesh[5];
        static Texture2D lcd;
        static Material glassPlate;
        MeshFilter front;
        int bars=-1,lastRadio=-1,homeAngle=-999;
        static void ReleaseScreen(){
            if(lcd)Object.Destroy(lcd);
            if(glassPlate)Object.Destroy(glassPlate);
            for(int i=0;i<faces.Length;i++){
                if(faces[i])Object.Destroy(faces[i]);
                faces[i]=null;
            }
            lcd=null;glassPlate=null;
        }
        static void BuildScreen(){
            const string panel="LinkPanel.png";
            using(var stream=AirObjects.Data(panel))
            using(var data=new System.IO.BinaryReader(stream)){
                lcd=new Texture2D(4,4,TextureFormat.RGBA32,true,false){name=panel,
                    filterMode=FilterMode.Trilinear,anisoLevel=3,wrapMode=TextureWrapMode.Clamp};
                if(!lcd.LoadImage(data.ReadBytes((int)stream.Length)))throw new System.IO.InvalidDataException(panel);
            }
            InstrumentType(lcd);
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(!shader||!shader.isSupported)shader=Shader.Find("Universal Render Pipeline/Lit");
            glassPlate=new Material(shader){name="Remote / antiglare display"};
            glassPlate.SetTexture("_BaseMap",lcd);glassPlate.SetColor("_BaseColor",Color.white);
        }
        // The baked monospace face remains visible while the GPU supplies
        // the native HUD distance field. No synchronous readback, extra
        // camera, font material edits or work on subsequent phone draws.
        static void InstrumentType(Texture2D screen){
            var font=FieldInstruments.Font;
            var atlas=font?font.atlasTexture:null;
            if(atlas){
                LittleOwl.Log.LogInfo($"Link display panel={screen.format} source={atlas.format} {atlas.width}x{atlas.height} readable={atlas.isReadable} async={SystemInfo.supportsAsyncGPUReadback}");
                if(atlas.isReadable&&(atlas.format==TextureFormat.Alpha8||atlas.format==TextureFormat.R8)){
                    PrintScreen(screen,font,atlas.GetPixelData<byte>(0));
                    return;
                }
                if(SystemInfo.supportsAsyncGPUReadback){
                    // Unity can expose an Alpha8 atlas as RGBA on the GPU.
                    // Ask for the same four channels on every backend.
                    AsyncGPUReadback.Request(atlas,0,TextureFormat.RGBA32,request=>{
                        if(!screen||screen!=lcd)return;
                        if(!request.hasError&&font&&atlas)PrintScreen(screen,font,request.GetData<byte>(),4);
                        else{
                            LittleOwl.Log.LogInfo("Link display using baked face (HUD readback unavailable)");
                            screen.Apply(false,true);
                        }
                    });
                    return;
                }
            }
            LittleOwl.Log.LogInfo("Link display using baked face (no accessible HUD atlas)");
            screen.Apply(false,true);
        }
        static void PrintScreen(Texture2D screen,TMPro.TMP_FontAsset font,NativeArray<byte> field,int channels=1){
            var atlas=font.atlasTexture;
            int width=atlas.width,rows=atlas.height,stride=width*channels;
            var glyphs=font.characterLookupTable;
            foreach(char c in "0123456789mCODELINKSTWA"){
                if(field.Length!=stride*rows||!glyphs.TryGetValue(c,out var entry)||
                    entry.glyph==null||entry.glyph.atlasIndex!=0||entry.glyph.glyphRect.height<=0){
                    LittleOwl.Log.LogInfo($"Link display using baked face (glyph {c}, {field.Length}/{stride*rows} bytes)");
                    screen.Apply(false,true);
                    return;
                }
            }
            // R8 and Alpha8 differ in which channel carries the mask.
            int mask=0;
            if(channels==4){
                for(int i=0;i<field.Length;i+=64){
                    if(field[i+3]!=field[3]){mask=3;break;}
                    if(field[i]!=field[0])break;
                }
            }
            var theme=NuclearOption.UIStyleSystem.ThemeManager.Active;
            var palette=theme?theme.ColorTheme:null;
            Color32 clear=palette?(Color32)palette.AllClear:new Color32(145,255,148,255);
            Color32 wait=palette?(Color32)palette.Warning:new Color32(255,193,111,255);
            Color32 lost=palette?(Color32)palette.Alert:new Color32(255,123,100,255);
            var bright=new Color32(248,248,248,255);
            var pale=new Color32(214,214,214,255);
            // PNG decoders can return RGB24, ARGB32 or RGBA32.
            var pixels=screen.GetPixels32(0);
            var bg=pixels[0];
            // Fixed-pitch cells keep 01, 11 and 99 aligned. Sample the SDF
            // at pixel centres and smooth the contour over one output pixel.
            void Word(string label,int center,int top,int pitch,int height,Color32 ink){
                int left=center-pitch*label.Length/2;
                foreach(char c in label){
                    var rect=glyphs[c].glyph.glyphRect;
                    float scale=(float)rect.height/height;
                    float dx=Max(scale,(float)rect.width/(pitch-2));
                    float edge=255f*scale/(2*font.atlasPadding+1);
                    for(int y=-1;y<=height;y++){
                        float v=rect.y+rect.height-.5f-(y+.5f)*scale;
                        int row=Clamp(FloorToInt(v),0,rows-2);
                        int dst=(511-top-y)*1024+left;
                        for(int x=0;x<pitch;x++){
                            float u=rect.x+(rect.width-1)*.5f+(x-(pitch-1)*.5f)*dx;
                            if(u<rect.x-1||u>rect.x+rect.width){pixels[dst+x]=bg;continue;}
                            int col=Clamp(FloorToInt(u),0,width-2);
                            int i=row*stride+col*channels+mask;
                            float a=Lerp(field[i],field[i+channels],u-col);
                            float b=Lerp(field[i+stride],field[i+stride+channels],u-col);
                            pixels[dst+x]=Color32.Lerp(bg,ink,.5f+(Lerp(a,b,v-row)-126f)/edge);
                        }
                    }
                    left+=pitch;
                }
            }
            for(int i=0;i<4;i++){
                Word("CODE",719,46+64*i,22,27,pale);
                Word("0"+(i+1),799,46+64*i,22,27,bright);
            }
            for(int i=0;i<6;i++)Word(i==0?"LOST":i==5?"WAIT":"LINK",120+166*i,326,22,27,i==0?lost:i==5?wait:clear);
            for(int i=0;i<10;i++)Word(i.ToString(),41+70*i,404,66,74,bright);
            Word("m",947,440,56,38,pale);
            screen.SetPixels32(pixels);
            screen.Apply(true,true);
            LittleOwl.Log.LogInfo("Link display using "+font.name);
        }
        // Source coordinates are in Art/LinkPanel.ps1, from the top left.
        // Cut the glyphs into the face rather than stacking text on glass.
        static class Panel {
            static int dial;
            // The arrow points home relative to the operator's facing.
            // Inverse rotation in texture coordinates leaves the glass fixed.
            internal static void Bearing(Mesh face,int degrees){
                float a=degrees*Deg2Rad,cs=Cos(a),sn=Sin(a);
                for(int i=0;i<4;i++){
                    float x=(i&1)==0?-47:47,y=i<2?-55:55;
                    uv[dial+i]=new P((802+x*cs+y*sn)/1024f,1-(442+y*cs-x*sn)/512f);
                }
                face.SetUVs(0,uv);
            }
            static readonly List<V> points=new List<V>(112);
            static readonly List<P> uv=new List<P>(112);
            static readonly List<int> indices=new List<int>(168);
            static void Vertex(float x,float y,float u,float v){
                points.Add(new V((x-320)*.00023125f,(152-y)*.00023125f,-.0109f));
                uv.Add(new P(u/1024f,1-v/512f));
            }
            static void Cell(int x,int y,int w,int h,int u=-1,int v=-1,int cut=0){
                if(w<=0)return;
                if(u<0){u=x;v=y;}
                int a=points.Count,top=Max(0,cut),bottom=Max(0,-cut);

                Vertex(x+top,y,u+top,v);Vertex(x+w-top,y,u+w-top,v);
                Vertex(x+bottom,y+h,u+bottom,v+h);Vertex(x+w-bottom,y+h,u+w-bottom,v+h);
                indices.Add(a);indices.Add(a+1);indices.Add(a+2);
                indices.Add(a+1);indices.Add(a+3);indices.Add(a+2);
            }
            internal static Mesh Render(int strength,int metres,int channel,bool waiting){
                points.Clear();uv.Clear();indices.Clear();
                Cell(0,0,640,17,cut:17);
                Cell(0,17,640,15);
                Cell(0,32,124,56);
                Cell(124,32,160,56,10+166*(waiting?5:strength),312);
                Cell(284,32,72,56);
                Cell(356,32,160,56,668,32+64*(channel-1));
                Cell(516,32,124,56);
                Cell(0,88,640,16);

                int count=metres>=1000?4:metres>=100?3:metres>=10?2:1;
                int x=320-(134+count*66+70)/2;
                Cell(0,104,x,124);
                dial=uv.Count;
                Cell(x,104,106,124,740,380);
                x+=106;
                Cell(x,104,28,124,135,104);
                x+=28;
                for(int i=count-1;i>=0;i--){
                    Cell(x+66*i,104,66,124,8+70*(metres%10),380);
                    metres/=10;
                }
                x+=66*count;
                Cell(x,104,70,124,917,380);x+=70;
                Cell(x,104,640-x,124);
                Cell(0,228,640,59);
                Cell(0,287,640,17,cut:-17);
                var m=faces[strength];
                if(!m){
                    faces[strength]=m=new Mesh{name="Remote / "+strength};
                    m.MarkDynamic();
                }
                m.Clear();m.SetVertices(points);m.SetTriangles(indices,0);
                m.RecalculateNormals();
                return m;
            }
        }
        void UpdateScreen(float distance,int channel,bool waiting,float yaw){
            int metres=Clamp(CeilToInt(distance),0,9999);
            int signal=distance<0||distance>FieldStand.Range?0:
                4-Max(0,CeilToInt(distance/(FieldStand.Range*.25f))-1);
            channel=Clamp(channel,1,4);
            int radio=metres*10+channel+(waiting?5:0);
            V home=FieldStand.Origin(who)-who.boots.ToLocalPosition();
            int angle=RoundToInt(DeltaAngle(yaw,Rad2Deg*Atan2(home.x,home.z)));
            if(front&&bars==signal&&lastRadio==radio){
                if(Abs(DeltaAngle(homeAngle,angle))>=2)Panel.Bearing(faces[bars],homeAngle=angle);
                return;
            }
            if(!front){
                if(!lcd)BuildScreen();
                var go=new GameObject("Link"){layer=phone.gameObject.layer};
                go.transform.SetParent(phone,false);
                front=go.AddComponent<MeshFilter>();
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=glassPlate;r.receiveShadows=false;
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                r.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
                r.allowOcclusionWhenDynamic=false;
            }
            var face=Panel.Render(signal,metres,channel,waiting);
            Panel.Bearing(face,homeAngle=angle);
            if(front.sharedMesh!=face)front.sharedMesh=face;
            bars=signal;lastRadio=radio;
        }
    }
}
