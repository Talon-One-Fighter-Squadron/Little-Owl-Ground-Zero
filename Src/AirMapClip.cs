using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    // Share the mask transform between infantry icons in the small map. Leave
    // the native Images, their order, hit tests, materials and event handlers
    // intact. Expanded map and any unusual hierarchy use normal uGUI.
    internal sealed partial class Flight {
        readonly MapClip icons=new MapClip();
        sealed class MapClip : IClippable {
            struct Item {
                internal Image image;
                internal RectTransform tr;
                internal CanvasRenderer draw;
            }
            readonly List<Item> items=new List<Item>(384);
            readonly HashSet<Image> members=new HashSet<Image>();
            RectMask2D mask;
            Transform root;
            Rect clip;
            Vector2 softness;
            bool valid,refresh;
            float inspect;
            public GameObject gameObject=>mask?mask.gameObject:null;
            public RectTransform rectTransform=>mask?mask.rectTransform:null;
            public void RecalculateClipping(){refresh=true;}
            public void Cull(Rect r,bool ok){clip=r;valid=ok;}
            public void SetClipRect(Rect r,bool ok){
                clip=r;valid=ok;
                for(int i=0;i<items.Count;i++){
                    var a=items[i];
                    if(a.image)a.image.SetClipRect(r,ok);
                }
            }
            public void SetClipSoftness(Vector2 value){
                if(!root||items.Count==0)return;
                var inv=root.worldToLocalMatrix;
                bool change=softness!=value;softness=value;
                for(int i=items.Count-1;i>=0;i--){
                    var a=items[i];
                    if(!a.image||!a.image.isActiveAndEnabled){
                        members.Remove(a.image);
                        items[i]=items[items.Count-1];items.RemoveAt(items.Count-1);
                        continue;
                    }
                    if(change)a.image.SetClipSoftness(value);
                    // A transformed rectangle has four axis-aligned extrema.
                    // Near a mask edge use uGUI's exact world corner ordering.
                    var m=a.tr.localToWorldMatrix;
                    var r=a.tr.rect;
                    // A UI rectangle always has z=0. Only two rows and three
                    // columns affect X/Y. Preserve the parent's full 3D tilt.
                    float xx=inv.m00*m.m00+inv.m01*m.m10+inv.m02*m.m20;
                    float xy=inv.m00*m.m01+inv.m01*m.m11+inv.m02*m.m21;
                    float yx=inv.m10*m.m00+inv.m11*m.m10+inv.m12*m.m20;
                    float yy=inv.m10*m.m01+inv.m11*m.m11+inv.m12*m.m21;
                    var c=r.center;
                    float cx=xx*c.x+xy*c.y+(inv.m00*m.m03+inv.m01*m.m13+inv.m02*m.m23+inv.m03);
                    float cy=yx*c.x+yy*c.y+(inv.m10*m.m03+inv.m11*m.m13+inv.m12*m.m23+inv.m13);
                    float dx=(Abs(xx*r.width)+Abs(xy*r.height))*.5f;
                    float dy=(Abs(yx*r.width)+Abs(yy*r.height))*.5f;
                    float x=Min(cx-clip.xMin,clip.xMax-cx)+dx;
                    float y=Min(cy-clip.yMin,clip.yMax-cy)+dy;
                    float edge=Min(x,y);
                    if(valid&&Abs(edge)<.12f){a.image.Cull(clip,true);continue;}
                    bool hidden=!valid||edge<0;
                    if(a.draw.cull==hidden)continue;
                    a.draw.cull=hidden;
                    a.image.onCullStateChanged.Invoke(hidden);
                    a.image.OnCullingChanged();
                }
            }
            internal void Release(){
                if(mask)mask.RemoveClippable(this);
                for(int i=0;i<items.Count;i++){
                    var a=items[i].image;
                    if(a&&a.isActiveAndEnabled)a.RecalculateClipping();
                }
                items.Clear();members.Clear();mask=null;root=null;
                inspect=0;valid=refresh=false;
            }
            internal void Update(int population){
                if(population<64||DynamicMap.mapMaximized||!DynamicMap.i){
                    if(items.Count!=0||mask)Release();
                    return;
                }
                if(refresh||mask&&!mask.isActiveAndEnabled||!root&&items.Count>0){Release();return;}
                float now=Time.unscaledTime;
                if(now<inspect)return;
                inspect=now+.38f;
                var list=DynamicMap.i.mapIcons;
                int start=items.Count;
                for(int i=0;i<list.Count;i++){
                    if(!(list[i] is UnitMapIcon icon))continue;
                    var img=icon.iconImage;
                    if(!img||members.Contains(img)||!icon.unit||!icon.unit.definition||
                       icon.unit.definition.jsonKey!=Transport.GuardId||!img.isActiveAndEnabled||
                       !img.maskable||img.GetType()!=typeof(Image)||!img.canvas)continue;
                    var parent=MaskUtilities.GetRectMaskForClippable(img);
                    if(!parent||!parent.isActiveAndEnabled)continue;
                    var top=img.canvas.rootCanvas;
                    if(!top||top.renderMode==RenderMode.WorldSpace)continue;
                    if(!mask){mask=parent;root=top.transform;mask.AddClippable(this);}
                    if(parent!=mask||root!=top.transform)continue;
                    mask.RemoveClippable(img);
                    img.SetClipSoftness(mask.softness);
                    items.Add(new Item{image=img,tr=img.rectTransform,draw=img.canvasRenderer});
                    members.Add(img);
                }
                if(items.Count>start)mask.AddClippable(this);
            }
        }
    }
}
