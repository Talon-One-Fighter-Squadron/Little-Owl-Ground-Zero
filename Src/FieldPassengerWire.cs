using UnityEngine;
using NuclearOption.Networking;
using TMPro;
using UnityEngine.UI;
namespace AH16N.Airborne {
    internal static partial class FieldPassenger {
        static void Send(Action key,uint token,Unit u=null){
            var packet=output.Begin(AirNetwork.Version);
            packet.B((byte)key);packet.U(token);if(key==Action.Board)packet.Id(u);
            AirNetwork.PassengerSend(packet,key!=Action.Pulse);
        }
        static void Tell(Ride r,Action key){
            var p=output.Begin(r.peer.epoch);
            p.B((byte)key);p.U(r.token);
            if(key==Action.Accept){p.U((uint)r.person.id);p.Id(r.transport);}
            if(key==Action.Pulse){
                p.H(++r.serial);p.B(r.door);p.H(Mathf.RoundToInt((r.person.van?.door?.rise??0)*1000));
                // A mirror does not own the pilot's ramp controller. Advertise
                // availability on the existing heartbeat, validate B on host.
                int status=Notice(r)?Mathf.Clamp(Mathf.CeilToInt((r.exitSince+2.25f-Time.time)*254/2.25f),1,254):
                    r.transport is Aircraft&&PassengerRope.CanDescend(r.person)?255:0;
                p.B(status);WriteBench(r.bench,p);
            }
            p.Post(r.peer.connection,AirNetwork.Kind.Passenger,key!=Action.Pulse);
        }
        internal static void Input(AirNetwork.Peer peer,Player who,ref AirNetwork.Input data){
            var action=(Action)data.B();uint id=data.U();
            if(!AirNetwork.Host||!data.ok||id==0||!peer.ready||!who||who.HQ!=peer.side)return;
            float now=Time.unscaledTime;
            if(action==Action.Board){
                uint netId=data.U();
                if(!data.Done||netId==0||now<peer.nextClaim)return;
                peer.nextClaim=now+.17f;
                var d=FieldControl.BoardingLease(who,peer,id);
                if(d==null||d.peer!=peer||now-d.touched>.55f||!Join(d,AirNetwork.Entity<Unit>(netId))){
                    var p=output.Begin(peer.epoch);
                    p.B((int)Action.Denied);p.U(id);p.Post(peer.connection,AirNetwork.Kind.Passenger);
                }
                return;
            }
            var r=Of(who);
            if(r==null||r.peer!=peer||r.token!=id)return;
            if(action==Action.Bench){BenchInput(r,ref data,now);return;}
            if(!data.Done||action<Action.Exit||action>Action.Pulse)return;
            r.pulse=now;
            if(!Do(r,action))Tell(r,Action.Denied);
        }
        internal static void Receive(ref AirNetwork.Input data){
            var action=(Action)data.B();uint id=data.U();
            if(!AirNetwork.Client||!data.ok||id==0)return;
            if(action==Action.Accept){
                uint soldier=data.U(),vehicle=data.U();if(!data.Done)return;
                if(ask==null||request!=id||!askUnit||askUnit.NetId!=vehicle||ask.id!=soldier||
                   FieldControl.local!=null&&FieldControl.local!=ask){
                    Send(Action.Leave,id);return;
                }
                var person=ask;var unit=askUnit;
                RememberView();FieldControl.WatchPassenger();
                if(!Start(person,unit,id))Send(Action.Leave,id);
                return;
            }
            if(action==Action.Pulse){
                int serial=data.H();
                float door=data.B()/255f;
                float height=(short)data.H()*.001f;
                int status=data.B();
                int bits=data.B(),ammo=bits==0?0:data.B(),ms=bits==0?0:data.H();
                if(!data.Done||!Active||id!=pass||(short)(serial-remoteBench.sequence)<=0)return;
                remoteExit=status==255?0:Time.time+status*(2.25f/254);
                remoteHover=status==255?Time.unscaledTime+.8f:0;
                remoteBench.sequence=serial;ReadBench(bits,ammo,ms);
                lastServer=Time.unscaledTime;
                if(mirrorHatch&&localHatch!=null){
                    lip=height;opening=door>localHatch.opened||door>=1;
                    localHatch.Mirror(door);
                }
                return;
            }
            if(!data.Done)return;
            if(action==Action.Denied&&(id==pass||id==request)){
                ask=null;request=0;Message(Active?"ACTION UNAVAILABLE":"BOARDING UNAVAILABLE");
                return;
            }
            if(!Active||id!=pass)return;
            if(action==Action.Off||action==Action.Return)Stop(action==Action.Return);
        }

        static TextMeshProUGUI hint;
        static Material ink;
        static string enterKey,exitKey,gunKey,airGun,note,aaKey,aaStopped,firstKey,ropeKey,ropeGun,ropeAA;
        static float noteUntil;
        static void Message(string text){note=text.ToUpperInvariant();noteUntil=Time.unscaledTime+2;}
        static void ClearPrompt(){
            if(hint)Object.Destroy(hint.transform.parent.gameObject);
            if(ink)Object.Destroy(ink);
            noteUntil=0;hint=null;ink=null;
        }
        static void BuildPrompt(){
            var g=new GameObject("INF / Transport",typeof(RectTransform),typeof(Canvas));
            var c=g.GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=193;
            var scaler=g.AddComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=1;
            var text=new GameObject("Transport",typeof(RectTransform));
            text.transform.SetParent(g.transform,false);
            hint=text.AddComponent<TextMeshProUGUI>();
            var f=FieldInstruments.Font;
            if(f)hint.font=f;
            ink=FieldInstruments.Ink(hint.fontSharedMaterial);
            ink.SetColor("_OutlineColor",new Color32(4,6,4,202));ink.SetFloat("_OutlineWidth",.065f);
            ink.EnableKeyword("OUTLINE_ON");ink.DisableKeyword("GLOW_ON");
            hint.fontSharedMaterial=ink;hint.fontSize=18;hint.alignment=TextAlignmentOptions.MidlineRight;
            hint.color=new Color32(230,234,223,232);
            hint.fontStyle=FontStyles.Normal;hint.richText=false;hint.raycastTarget=false;
            hint.rectTransform.sizeDelta=new Vector2(820,42);
            hint.rectTransform.anchorMin=hint.rectTransform.anchorMax=new Vector2(1,0);
            hint.rectTransform.pivot=new Vector2(1,.5f);
            string b=FieldKeys.Label(FieldKey.Board).ToUpperInvariant();
            enterKey=b+"  BOARD";exitKey=b+"  DISEMBARK";
            aaKey=FieldKeys.Label(FieldKey.Launcher).ToUpperInvariant()+"  STINGER";aaStopped=exitKey+"      "+aaKey;
            airGun=FieldKeys.Label(FieldKey.Gunner).ToUpperInvariant()+"  DOOR GUN";gunKey=exitKey+"      "+airGun;
            firstKey=b+"  DISEMBARK FIRST";ropeKey=b+"  FAST ROPE";
            ropeAA=ropeKey+"      "+aaKey;ropeGun=ropeKey+"      "+airGun;
        }
        static void DrawPrompt(){
            bool message=noteUntil>Time.unscaledTime;
            if(FieldGunner.Active||Active&&(underChute||InJump(Local)||PassengerRope.Descending(Local))||(!Active&&!Offer&&!message)||QuickWheel.Busy||!FieldView.Active||FieldView.Blocked){
                if(hint)hint.enabled=false;
                return;
            }
            if(!hint)BuildPrompt();
            bool stopped=Carrier&&Carrier.rb&&Carrier.rb.linearVelocity.sqrMagnitude<.36f&&
                (!(Carrier is Aircraft a)||a.IsLanded());
            bool rope=Active&&Seated&&!stopped&&(AirNetwork.Client?remoteHover>Time.unscaledTime:PassengerRope.CanDescend(Local));
            string label=ExitFirst?firstKey:message?note:ask!=null?"BOARDING":!Active?enterKey:
                !Seated||AirRaised?"":AirReady?(stopped?aaStopped:rope?ropeAA:aaKey):
                Carrier is Aircraft h&&Cabin.Find(h)==Cabin.Ibis?(stopped?gunKey:rope?ropeGun:airGun):
                stopped?exitKey:rope?ropeKey:"";
            // Use the ammo column when seated. On foot clear the native equipment readout.
            float line=Active?54:137;
            if(hint.rectTransform.anchoredPosition.y!=line)hint.rectTransform.anchoredPosition=new Vector2(-42,line);
            if(hint.text!=label)hint.text=label;
            hint.enabled=label.Length>0;
        }
    }
}