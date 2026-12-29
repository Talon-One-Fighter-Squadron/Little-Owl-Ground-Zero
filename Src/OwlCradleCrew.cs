using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using U=UnityEngine.Object;

namespace AH16N.Airborne {
    internal sealed partial class OwlPallet {
        MeshRenderer seatedPilot;
        bool pilotVisible,pilotSampled;

        // Only the occupied exterior needs a figure. Keep the one baked mesh
        // with the pallet across an aborted rollout or a change of occupant.
        internal void ShowPilot(bool visible){
            if(!Root||GameManager.IsHeadless)return;
            visible=visible&&panel&&!panel.enabled;
            if(visible==pilotVisible)return;
            pilotVisible=visible;
            if(visible&&!pilotSampled){
                pilotSampled=true;
                try{
                    if(Encyclopedia.Lookup.TryGetValue(LittleOwl.Key,out var model)&&model&&model.unitPrefab){
                        var a=model.unitPrefab.GetComponent<Aircraft>();
                        if(a&&a.pilots?.Length>0&&a.pilots[0])
                            BakePilot(a.transform,a.pilots[0].GetComponentInChildren<SkinnedMeshRenderer>(true));
                    }
                }catch(System.Exception e){
                    LittleOwl.Log?.LogWarning("Owl cradle pilot unavailable: "+e.Message);
                }
            }
            if(seatedPilot)seatedPilot.enabled=visible;
        }

        void BakePilot(Transform aircraft,SkinnedMeshRenderer skin){
            if(!skin||!skin.sharedMesh)return;
            // Copy only the transforms. The temporary skeleton is in aircraft
            // coordinates, independent of origin shifts and the moving bay.
            var stage=Node(null,"Owl pilot pose",V.zero);
            try{
                var copies=new Dictionary<Transform,Transform>{{aircraft,stage}};
                Transform Bone(Transform src){
                    if(!src)return null;
                    if(copies.TryGetValue(src,out var found))return found;
                    var parent=Bone(src.parent);
                    if(!parent)throw new System.InvalidOperationException("Pilot bone outside airframe");
                    var t=Node(parent,src.name,src.localPosition);
                    t.localRotation=src.localRotation;t.localScale=src.localScale;
                    copies.Add(src,t);
                    return t;
                }
                var bones=skin.bones;
                for(int i=0;i<bones.Length;i++)bones[i]=Bone(bones[i]);
                // Terminal joints often have no weights, so are omitted
                // from the skin's bone list. Keep their rest axes for IK.
                if(skin.transform.parent)
                    foreach(var t in skin.transform.parent.GetComponentsInChildren<Transform>(true))
                        if(t.name.EndsWith("_end",System.StringComparison.Ordinal))Bone(t);
                // Bake in aircraft metres, not the imported skin's scaled
                // transform. Its bind poses already contain the rig conversion.
                var pose=stage.gameObject.AddComponent<SkinnedMeshRenderer>();
                pose.enabled=false;pose.sharedMesh=skin.sharedMesh;
                pose.rootBone=stage;pose.bones=bones;
                // Same neutral control targets as Crew.Pose on the native Owl.
                foreach(var pair in copies){
                    var tr=pair.Value;
                    switch(tr.name){
                        case "head":tr.rotation=Q.AngleAxis(-8,V.right)*tr.rotation;break;
                        case "upperarm_L":Reach(tr,"forearm_L","hand_L","LB_CollectiveL",
                            new V(-.029f,.105f,.201f),new V(.050f,-.045f,.131f),new V(-.64f,-.72f,-1.02f));break;
                        case "upperarm_R":Reach(tr,"forearm_R","hand_R","LB_CyclicL",
                            new V(.047f,.427f,-.043f),new V(-.078f,-.014f,.142f),new V(.64f,-.72f,-1.02f));break;
                        case "thigh_L":Reach(tr,"shin_L","foot_L","LB_PedalLB",
                            new V(0,.098f,-.213f),new V(-.006f,.072f,.202f),new V(-.14f,1,.27f));break;
                        case "thigh_R":Reach(tr,"shin_R","foot_R","LB_PedalLA",
                            new V(0,.098f,-.213f),new V(.006f,.072f,.202f),new V(.14f,1,.27f));break;
                    }
                }
                var mesh=Own(new Mesh{name="Owl seated pilot",indexFormat=skin.sharedMesh.indexFormat});
                pose.BakeMesh(mesh,false);
                if(mesh.vertexCount==0)throw new System.InvalidOperationException("Empty pilot mesh");
                mesh.RecalculateBounds();
                var bounds=mesh.bounds;
                var height=bounds.size.y;
                V eye=Eye.localPosition;
                // Never draw a corrupted or incompatible skeleton across the bay.
                if(!(height>.65f&&height<1.75f&&bounds.size.x<1.25f&&bounds.size.z<1.85f&&
                     Mathf.Abs(bounds.max.y-eye.y)<.48f&&(bounds.center-eye).sqrMagnitude<1.7f))
                    throw new System.InvalidOperationException("Pilot outside seat "+bounds+" eye "+eye);
                mesh.UploadMeshData(true);
                var at=Node(Root,mesh.name,V.zero);
                seatedPilot=Draw(at,mesh);
                seatedPilot.sharedMaterials=skin.sharedMaterials;
                seatedPilot.renderingLayerMask=skin.renderingLayerMask;
                seatedPilot.receiveShadows=skin.receiveShadows;
                seatedPilot.shadowCastingMode=skin.shadowCastingMode;
            }finally{U.Destroy(stage.gameObject);}
        }

        void Reach(Transform upper,string lowerName,string wristName,string control,V offset,V aim,V pole){
            var joint=upper.Find(lowerName);
            var wrist=joint?joint.Find(wristName):null;
            var target=Root.Find(control);
            if(!wrist||!target)return;
            var delta=target.localPosition+target.localRotation*V.Scale(target.localScale,offset)-upper.position;
            if(delta.sqrMagnitude<.0001f||delta.sqrMagnitude>1.8f)return;
            float a=V.Distance(upper.position,joint.position),b=V.Distance(joint.position,wrist.position);
            float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.001f,a+b-.003f);
            var axis=delta.normalized;
            float x=(a*a+d*d-b*b)/(2*d);
            var bend=axis*x+V.ProjectOnPlane(pole,axis).normalized*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            upper.rotation=Q.FromToRotation(joint.position-upper.position,bend)*upper.rotation;
            joint.rotation=Q.FromToRotation(wrist.position-joint.position,upper.position+d*axis-joint.position)*joint.rotation;
            var end=wrist.Find(wristName+"_end");
            if(end)wrist.rotation=Q.FromToRotation(end.position-wrist.position,target.localRotation*aim)*wrist.rotation;
        }
    }
}
