using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AH16N.Airborne {
    // Work only on the local NightVision instance. The game continues to
    // meter the scene, switch volumes, and drive exposure and bloom threshold.
    internal static class FieldNight {
        enum View { Stock, Foot, Air }
        static View current;
        static Volume owner;
        static VolumeProfile profile;
        struct Setting<T> {
            VolumeParameter<T> field;
            T original;
            bool over;
            internal void Set(VolumeParameter<T> parameter,T value){
                field=parameter;original=field.value;over=field.overrideState;
                field.Override(value);
            }
            internal void Restore(){
                if(field==null)return;
                field.value=original;field.overrideState=over;field=null;
            }
        }
        static Setting<float> contrast,saturation,bloom,spread,dirt,falloff,softness,grain,response;
        static Setting<bool> circular;
        static Setting<Color> filter;
        static Setting<Vector4> gamma;

        static View Role(){
            if(!AirNetwork.Playing||DynamicMap.mapMaximized)return View.Stock;
            if(FieldView.Active){
                if(FieldGunner.Active)return View.Air;
                return FieldControl.Active||FieldPassenger.Active?View.Foot:View.Stock;
            }
            var c=CameraStateManager.i;
            if(c&&c.currentState==c.cockpitState&&GameManager.GetLocalAircraft(out var a)&&
                a&&a.LocalSim&&!a.disabled&&c.followingUnit==a&&!a.HasEjected())return View.Air;
            return View.Stock;
        }
        internal static void Update(Volume active){
            var next=active&&active.isActiveAndEnabled&&active.weight>0&&active.HasInstantiatedProfile()?Role():View.Stock;
            if(current==next&&(current==View.Stock||owner==active&&profile==active.profile))return;
            Reset();
            if(next==View.Stock)return;
            owner=active;profile=active.profile;current=next;
            bool foot=next==View.Foot;
            if(profile.TryGet<ColorAdjustments>(out var colour)){
                contrast.Set(colour.contrast,14f);
                saturation.Set(colour.saturation,-67f);
                filter.Set(colour.colorFilter,new Color(.138f,.76f,.235f));
            }
            if(profile.TryGet<LiftGammaGain>(out var wheels)){
                gamma.Set(wheels.gamma,new Vector4(.89f,1,.916f,.696f));
            }
            if(profile.TryGet<Bloom>(out var light)){
                bloom.Set(light.intensity,foot?3.9f:2.85f);
                spread.Set(light.scatter,foot?.38f:.32f);
                dirt.Set(light.dirtIntensity,foot?.15f:.08f);
            }
            if(profile.TryGet<Vignette>(out var edge)){
                // A round, softly feathered eye box on foot. Preserve lateral
                // vision for instrument scans through the wider aviation set.
                circular.Set(edge.rounded,true);
                falloff.Set(edge.intensity,foot?.309f:.219f);
                softness.Set(edge.smoothness,foot?.50f:.55f);
            }
            if(profile.TryGet<FilmGrain>(out var noise)){
                grain.Set(noise.intensity,foot?.52f:.32f);
                response.Set(noise.response,foot?.68f:.78f);
            }
        }
        internal static void Reset(){
            if(current==View.Stock)return;
            contrast.Restore();saturation.Restore();filter.Restore();gamma.Restore();
            bloom.Restore();spread.Restore();dirt.Restore();
            circular.Restore();falloff.Restore();softness.Restore();
            grain.Restore();response.Restore();
            owner=null;profile=null;current=View.Stock;
        }
    }
}
