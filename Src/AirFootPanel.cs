using System;
using System.Collections.Generic;
using NuclearOption.MissionEditorScripts;
using NuclearOption.MissionEditorScripts.MultiSelect;
using NuclearOption.SavedMission;
using TMPro;
using UnityEngine;

namespace AH16N.Airborne {
    internal sealed class FootPanel:MonoBehaviour {
        UnitPanel owner;
        MultiSelect<SavedUnit> selection;
        GameObject row;
        TMP_Dropdown preset,slot,equipment;
        readonly List<SavedUnit> bound=new List<SavedUnit>();
        readonly List<string> versions=new List<string>();
        readonly List<string> choices=new List<string>();
        readonly List<int> slots=new List<int>();
        int position;
        bool writing;
        void Build(GameObject sample){
            row=Instantiate(sample,sample.transform.parent,false);
            row.name="Infantry Roster";
            row.transform.SetSiblingIndex(sample.transform.GetSiblingIndex()+1);
            preset=row.GetComponentInChildren<TMP_Dropdown>(true);
            foreach(var t in row.GetComponentsInChildren<TMP_Text>(true))
                if(!t.transform.IsChildOf(preset.transform)){t.text="Squad";break;}
            preset.name="Squad Preset";
            slot=Instantiate(preset,preset.transform.parent,false);slot.name="Squad Member";
            equipment=Instantiate(preset,preset.transform.parent,false);equipment.name="Member Role";
            preset.onValueChanged=new TMP_Dropdown.DropdownEvent();
            slot.onValueChanged=new TMP_Dropdown.DropdownEvent();
            equipment.onValueChanged=new TMP_Dropdown.DropdownEvent();
            preset.onValueChanged.AddListener(i=>{
                if(i<0||i>=FootRoster.Presets.Length||versions.Count==0)return;
                position=0;
                Apply(FootRoster.Pattern(i,versions[0].Length));
            });
            slot.onValueChanged.AddListener(i=>{
                if(i<0||i>=slots.Count||versions.Count==0)return;
                position=slots[i];Roles(versions[0]);
            });
            equipment.onValueChanged.AddListener(i=>{
                if(i>=0&&i<choices.Count)Apply(choices[i]);
            });
        }
        internal void Bind(UnitPanel panel,MultiSelect<SavedUnit> selected,GameObject sample){
            if(writing)return;
            owner=panel;selection=selected;
            var targets=selected?.Targets;
            var item=targets!=null&&targets.Count>0?targets[0]:null;
            var spec=FootRoster.Find(item?.type);
            if(bound.Count==0||bound[0]!=item)position=0;
            bound.Clear();versions.Clear();
            if(spec==null||spec.size<4){Hide();return;}
            foreach(var t in targets){
                if(t.type!=spec.id){Hide();return;}
                bound.Add(t);versions.Add(spec.Read(t));
            }
            if(!row)Build(sample);
            Refresh();
        }
        void Hide(){
            if(row&&row.activeSelf){
                row.SetActive(false);
                FixLayout.RebuildRootEndOfFrame(owner.gameObject);
            }
        }
        void Refresh(){
            string data=versions[0];
            bool same=versions.TrueForAll(s=>s==data);
            var labels=new List<string>(FootRoster.Presets);
            int index=same?FootRoster.PatternOf(data):-1;
            if(index<0){index=labels.Count;labels.Add(same?"Custom":"Different squads");}
            InfantryPanel.Fill(preset,labels,index);
            row.SetActive(true);
            slot.gameObject.SetActive(same);equipment.gameObject.SetActive(same);
            if(same){
                labels.Clear();slots.Clear();
                if(position>=data.Length)position=0;
                if(FootRoster.Helper(data[position]))position--;
                for(int i=0;i<data.Length;i++){
                    if(FootRoster.Helper(data[i]))continue;
                    slots.Add(i);
                    string seats=(i+1).ToString("00");
                    if(FootRoster.Support(data[i]))seats+="-"+(i+2).ToString("00");
                    labels.Add("Team "+(char)('A'+i/4)+"  /  "+seats+"   "+FootRoster.Title(data[i]));
                }
                InfantryPanel.Fill(slot,labels,slots.IndexOf(position));
                Roles(data);
            }
            FixLayout.RebuildRoot(owner.gameObject);
            FixLayout.RebuildRootEndOfFrame(owner.gameObject);
        }
        void Roles(string data){
            choices.Clear();
            var labels=new List<string>();
            foreach(char c in FootRoster.Jobs){
                var next=FootRoster.Replace(data,position,c);
                if(next==null)continue;
                choices.Add(next);
                string name=FootRoster.Title(c);
                if(FootRoster.Support(c)&&!FootRoster.Support(data[position]))
                    name+="  /  slots "+(position+1)+"-"+(position+2);
                labels.Add(name);
            }
            InfantryPanel.Fill(equipment,labels,choices.IndexOf(data));
        }
        void Apply(string next){
            if(writing||!row||!row.activeInHierarchy||bound.Count==0||selection.Targets.Count!=bound.Count)return;
            for(int i=0;i<bound.Count;i++){
                var t=bound[i];var spec=FootRoster.Find(t.type);
                if(spec==null||selection.Targets[i]!=t||!t.Unit||spec.Read(t)!=versions[i]||!FootRoster.Valid(next,spec.size))return;
            }
            writing=true;
            try{
                for(int i=0;i<bound.Count;i++){
                    var t=bound[i];
                    owner.CheckOverride(t);
                    FootRoster.Find(t.type).Save(t,next);
                    if(t.Unit.TryGetComponent<FootMarker>(out var marker))marker.Show(next,t.faction);
                    versions[i]=next;
                }
            }finally{writing=false;Refresh();}
        }
    }
}
