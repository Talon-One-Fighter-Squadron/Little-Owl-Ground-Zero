using UnityEngine;
using V=UnityEngine.Vector3;


namespace AH16N.Airborne {
    internal static partial class FieldMedical {
        internal static void Fit(Person p)=>p.rig?.MedicSleeves(Medic(p));
    }
    internal static partial class AirObjects {
        internal static Transform Dressing(Transform strap){
            // Preserve the attachment name and the three LOD children on both rigs.
            const string name="Dressing roll";
            if(!masters.TryGetValue(name,out var template)||!template){
                Load();
                if(!shapes.ContainsKey(name)){
                    var set=new Mesh[3];
                    for(int k=0;k<3;k++)set[k]=new AidPouch().Sew(k);
                    shapes.Add(name,set);
                }
                var cloth=DressingMaterial();
                template=Prepare(name);
                for(int k=0;k<template.childCount;k++)
                    template.GetChild(k).GetComponent<MeshRenderer>().sharedMaterial=k==0?NearDressingMaterial():cloth;
            }
            return Attach(name,strap,new V(0,.099f,-.263f));
        }
    }
}
