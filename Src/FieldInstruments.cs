using TMPro;
using UnityEngine;
using System;
namespace AH16N.Airborne {
    // Use aircraft instrument lettering on equipment. Resolve once per
    // mission and reuse the game's own atlas, weights and kerning.
    internal static class FieldInstruments {
        static TMP_FontAsset selected;
        // Native HUD materials may carry a black face from the source
        // display. Use local ink so the game keeps its own colours.
        internal static Material Ink(Material source){
            var ink=new Material(source);
            if(ink.HasProperty("_FaceColor"))ink.SetColor("_FaceColor",Color.white);
            if(ink.HasProperty("_Color"))ink.SetColor("_Color",Color.white);
            if(ink.HasProperty("_FaceDilate"))ink.SetFloat("_FaceDilate",.058f);
            return ink;
        }
        internal static void Reset()=>selected=null;
        internal static TMP_FontAsset Font {
            get {
                if(selected)return selected;
                int score=0;
                foreach(var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()){
                    if(!font||!font.material||!font.atlasTexture)continue;
                    string name=font.name;
                    int rank=name.IndexOf("Brass Mono",StringComparison.OrdinalIgnoreCase)>=0?
                        (name.IndexOf("Glow",StringComparison.OrdinalIgnoreCase)>=0?3:name.IndexOf("HUD",StringComparison.OrdinalIgnoreCase)>=0?5:4):
                        name.IndexOf("SpaceMono",StringComparison.OrdinalIgnoreCase)>=0?3:
                        name.IndexOf("Barlow",StringComparison.OrdinalIgnoreCase)>=0?2:0;
                    if(rank>score&&font.HasCharacter('M')&&font.HasCharacter('0')&&font.HasCharacter('9')){
                        selected=font;score=rank;
                    }
                }
                if(!selected&&Flight.action&&Flight.action.page?.CrewFont)selected=Flight.action.page.CrewFont;
                if(!selected)selected=TMP_Settings.defaultFontAsset;
                if(selected)LittleOwl.Log.LogInfo("Field instrument font "+selected.name);
                return selected;
            }
        }
    }
}
