using System;
using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking.Lobbies;
using Steamworks;
using UnityEngine;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        // The browser belongs to the menu scene. Do not apply these rules to
        // invitations, direct joins, hosting, or the connection handshake.
        static LobbyList browser;
        static string browserVersion;
        static Dictionary<LobbyInstance,LobbyListItem> rows;
        static List<LobbyListItem> displayed;
        static Stack<LobbyListItem> spare;
        static readonly HashSet<CSteamID> listed=new HashSet<CSteamID>();
        static readonly HashSet<CSteamID> failedData=new HashSet<CSteamID>();
        static readonly Func<ServerLobbyInstance,string,string> serverData=
            (Func<ServerLobbyInstance,string,string>)AccessTools.Method(typeof(ServerLobbyInstance),"GetData")
                ?.CreateDelegate(typeof(Func<ServerLobbyInstance,string,string>));

        static void InstallBrowser(Harmony h){
            HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(AirNetwork),name);
            h.Patch(AccessTools.Method(typeof(LobbyList),"RefreshLobbyListCleared"),postfix:Hook(nameof(BrowserReset)));
            h.Patch(AccessTools.Method(typeof(LobbyList),"MatchesFilter"),postfix:Hook(nameof(BrowserMatch)));
            h.Patch(AccessTools.Method(typeof(LobbyList),"OnDestroy"),prefix:Hook(nameof(BrowserClosed)));
            h.Patch(AccessTools.Method(typeof(SteamLobby),"RequestLobbyListCallback"),prefix:Hook(nameof(BrowserResults)));
            h.Patch(AccessTools.Method(typeof(SteamLobby),"LobbyDataUpdated"),
                prefix:Hook(nameof(BrowserData)),postfix:Hook(nameof(BrowserAfter)));
        }

        static void BrowserReset(LobbyList __instance,Dictionary<LobbyInstance,LobbyListItem> ___allLobbies,
                                 List<LobbyListItem> ___sortList,Stack<LobbyListItem> ___pool){
            browser=__instance;rows=___allLobbies;displayed=___sortList;spare=___pool;
            // This is the same getter Blueprinter patches for hosting and
            // joining. Read it once per actual refresh, not once per result.
            browserVersion=Application.version;
            listed.Clear();failedData.Clear();
            // Native pruning deliberately keeps old rows on a zero-result
            // refresh. Return them to its pool before the next query starts.
            displayed.Clear();
            foreach(var row in rows.Values)if(row){row.Hide();spare.Push(row);}
            rows.Clear();
        }

        static void BrowserClosed(LobbyList __instance){
            if(!ReferenceEquals(browser,__instance))return;
            browser=null;rows=null;displayed=null;spare=null;browserVersion=null;
            listed.Clear();failedData.Clear();
        }

        static void BrowserResults(LobbyMatchList_t __0){
            if(!browser)return;
            // A late LobbyDataUpdated sets InList even for lobbies absent
            // from this refresh. Count only IDs in actual list callbacks.
            for(int i=0;i<__0.m_nLobbiesMatching;i++)listed.Add(SteamMatchmaking.GetLobbyByIndex(i));
        }

        static void BrowserData(LobbyDataUpdate_t __0,Dictionary<CSteamID,LobbyInstance> ____lobbyData,
                                out LobbyInstance __state){
            __state=null;
            if(!browser)return;
            var id=new CSteamID(__0.m_ulSteamIDLobby);
            if(!listed.Contains(id)||!____lobbyData.TryGetValue(id,out __state))return;
            if(__0.m_bSuccess==0)failedData.Add(id);else failedData.Remove(id);
        }

        static void BrowserAfter(LobbyInstance __state,Dictionary<CSteamID,LobbyInstance> ____lobbyData){
            if(!browser||__state==null||!rows.TryGetValue(__state,out var row))return;
            // SteamLobby silently drops a blocked owner or invalid address.
            // No OnLobbyDataUpdated event follows to remove its previous row.
            var id=__state.LobbyId;
            if(!failedData.Contains(id)&&____lobbyData.TryGetValue(id,out var live)&&ReferenceEquals(live,__state))return;
            rows.Remove(__state);displayed.Remove(row);
            if(row){row.Hide();spare.Push(row);}
        }

        static void BrowserMatch(LobbyListItem __0,ref bool __result){
            // Native insertion and re-sorting both call MatchesFilter.
            // A later metadata update runs this again, including for rows
            // that were initially missing version data. Never cache a verdict.
            if(__result)__result=browser&&__0&&CompatibleListing(__0.lobby);
        }

        static bool CompatibleListing(LobbyInstance lobby){
            if(lobby==null||!lobby.InList||string.IsNullOrEmpty(browserVersion))return false;
            if(lobby is PlayerLobbyInstance){
                var id=lobby.LobbyId;
                if(!listed.Contains(id)||failedData.Contains(id)||
                   !string.Equals(lobby.HostVersion,browserVersion,StringComparison.Ordinal)||
                   !string.Equals(SteamMatchmaking.GetLobbyData(id,Tag),Build,StringComparison.Ordinal))return false;
                return ulong.TryParse(lobby.HostAddress,out var owner)&&owner!=0&&
                    !GameManager.BlockList.Contains(new CSteamID(owner));
            }
            // Only use already advertised rules. Stock 0.35.4 dedicated
            // sessions lack this key. Never initiate a server query here.
            return lobby is ServerLobbyInstance server&&serverData!=null&&
                string.Equals(lobby.HostVersion,browserVersion,StringComparison.Ordinal)&&
                string.Equals(serverData(server,Tag),Build,StringComparison.Ordinal);
        }
    }
}
