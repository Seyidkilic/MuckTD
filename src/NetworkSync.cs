using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MuckTD
{
    /// <summary>
    /// Custom packets on top of Muck's own Packet/ServerSend/ClientSend pipeline.
    /// Handlers are injected into LocalClient.packetHandlers and Server.PacketHandlers; sending reuses
    /// vanilla's private SendTCPData/SendUDPData (so Steam P2P and Classic TCP both work).
    /// Host-authoritative: the host applies everything locally and broadcasts to every other client.
    /// All players must run the mod (vanilla clients would throw on unknown packet ids).
    /// </summary>
    internal static class NetworkSync
    {
        // server -> client
        private const int S_State = 32100;
        private const int S_TowerSpawn = 32101;
        private const int S_TowerUpdate = 32102;
        private const int S_TowerRemove = 32103;
        private const int S_TowerFire = 32104;
        private const int S_MobTag = 32105;
        private const int S_MobStatus = 32106;
        private const int S_Alert = 32107;
        private const int S_Result = 32108;
        private const int S_MobTarget = 32109;
        private const int S_TowerList = 32110;
        private const int S_Respawn = 32111;
        private const int S_Ability = 32112;
        private const int S_Report = 32113;
        private const int C_RespawnRequest = 32152;
        // client -> server
        private const int C_Request = 32150;
        private const int C_RequestSync = 32151;

        public static bool HostFreeBuild;
        public static bool HostKeepInventory = true;
        private static bool stateDirty;
        private static float lastSyncRequest = -100f;
        private static readonly Dictionary<int, TagInfo> pendingTags = new Dictionary<int, TagInfo>();

        private static Action<int, Packet> serverTcp;
        private static Action<int, Packet> serverUdp;
        private static Action<Packet> clientTcp;
        private static bool delegatesResolved;
        public static bool NetworkBroken;

        private struct TagInfo
        {
            public float Speed;
            public float Damage;
            public bool Elite;
            public CreatureKind Kind;
        }

        public static void ResetState()
        {
            HostFreeBuild = false;
            stateDirty = false;
            pendingTags.Clear();
        }

        // ================================================================ plumbing

        private static void ResolveDelegates()
        {
            if (delegatesResolved) return;
            delegatesResolved = true;
            try
            {
                serverTcp = AccessTools.MethodDelegate<Action<int, Packet>>(AccessTools.Method(typeof(ServerSend), "SendTCPData", new[] { typeof(int), typeof(Packet) }));
                serverUdp = AccessTools.MethodDelegate<Action<int, Packet>>(AccessTools.Method(typeof(ServerSend), "SendUDPData", new[] { typeof(int), typeof(Packet) }));
                clientTcp = AccessTools.MethodDelegate<Action<Packet>>(AccessTools.Method(typeof(ClientSend), "SendTCPData", new[] { typeof(Packet) }));
            }
            catch (Exception e)
            {
                NetworkBroken = true;
                Plugin.Log.LogError("NetworkSync: could not bind vanilla send methods, multiplayer sync disabled: " + e.Message);
            }
        }

        public static void EnsureHandlers()
        {
            try
            {
                if (LocalClient.packetHandlers != null && !LocalClient.packetHandlers.ContainsKey(S_State)) RegisterClient();
                if (Server.PacketHandlers != null && !Server.PacketHandlers.ContainsKey(C_Request)) RegisterServer();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("EnsureHandlers: " + e.Message);
            }
        }

        public static void RegisterClient()
        {
            Dictionary<int, LocalClient.PacketHandler> h = LocalClient.packetHandlers;
            if (h == null) return;
            h[S_State] = p => Safe("State", () => OnState(p));
            h[S_TowerSpawn] = p => Safe("TowerSpawn", () => OnTowerSpawn(p));
            h[S_TowerUpdate] = p => Safe("TowerUpdate", () => OnTowerUpdate(p));
            h[S_TowerRemove] = p => Safe("TowerRemove", () => OnTowerRemove(p));
            h[S_TowerFire] = p => Safe("TowerFire", () => OnTowerFire(p));
            h[S_MobTag] = p => Safe("MobTag", () => OnMobTag(p));
            h[S_MobStatus] = p => Safe("MobStatus", () => OnMobStatus(p));
            h[S_Alert] = p => Safe("Alert", () => OnAlert(p));
            h[S_Result] = p => Safe("Result", () => OnResult(p));
            h[S_MobTarget] = p => Safe("MobTarget", () => OnMobTarget(p));
            h[S_TowerList] = p => Safe("TowerList", () => OnTowerList(p));
            h[S_Respawn] = p => Safe("Respawn", () => OnRespawn(p));
            h[S_Ability] = p => Safe("Ability", () => OnAbility(p));
            h[S_Report] = p => Safe("Report", () => OnReport(p));
        }

        public static void RegisterServer()
        {
            Dictionary<int, Server.PacketHandler> h = Server.PacketHandlers;
            if (h == null) return;
            h[C_Request] = (from, p) => Safe("Request", () => OnRequest(from, p));
            h[C_RequestSync] = (from, p) => Safe("RequestSync", () => OnRequestSync(from));
            h[C_RespawnRequest] = (from, p) => Safe("RespawnRequest", () =>
            {
                if (RespawnManager.Instance != null) RespawnManager.Instance.ServerOnRespawnRequest(from);
            });
        }

        private static void Safe(string what, Action a)
        {
            try
            {
                a();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Packet " + what + " failed: " + e.Message);
            }
        }

        private static bool CanSend
        {
            get
            {
                ResolveDelegates();
                return !NetworkBroken && NetworkController.Instance != null;
            }
        }

        /// <summary>Host -> every connected client except the host itself.</summary>
        private static void ToClients(Packet p, bool reliable = true)
        {
            if (!TD.IsHost || !CanSend || Server.clients == null) return;
            int me = TD.MyId;
            foreach (Client c in Server.clients.Values)
            {
                if (c == null || c.player == null || c.id == me) continue;
                try
                {
                    if (reliable) serverTcp(c.id, p);
                    else serverUdp(c.id, p);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("Send to client " + c.id + " failed: " + e.Message);
                }
            }
        }

        private static void ToClient(int id, Packet p)
        {
            if (!TD.IsHost || !CanSend || Server.clients == null) return;
            Client c;
            if (!Server.clients.TryGetValue(id, out c) || c == null || c.player == null || id == TD.MyId) return;
            try
            {
                serverTcp(id, p);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Send to client " + id + " failed: " + e.Message);
            }
        }

        private static void ToServer(Packet p)
        {
            if (TD.IsHost || !CanSend || LocalClient.instance == null) return;
            try
            {
                clientTcp(p);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Send to host failed: " + e.Message);
            }
        }

        private static bool HasRemoteClients
        {
            get
            {
                if (Server.clients == null) return false;
                int me = TD.MyId;
                foreach (Client c in Server.clients.Values)
                {
                    if (c != null && c.player != null && c.id != me) return true;
                }
                return false;
            }
        }

        // ================================================================ host -> clients

        public static void MarkStateDirty()
        {
            stateDirty = true;
        }

        public static void FlushDirty()
        {
            if (stateDirty) BroadcastState();
        }

        public static void BroadcastState()
        {
            stateDirty = false;
            if (!TD.IsHost || !HasRemoteClients) return;
            CoreManager c = CoreManager.Instance;
            WaveManager w = WaveManager.Instance;
            if (c == null || w == null) return;
            using (Packet p = new Packet(S_State))
            {
                p.Write(c.Exists);
                p.Write(c.Position);
                p.Write(c.Hp);
                p.Write(c.MaxHp);
                p.Write(c.BreakUsed);
                p.Write(c.GameOverTriggered);
                p.Write((int)w.State);
                p.Write(w.WaveDay);
                p.Write(w.EnemiesLeft);
                p.Write(w.CurrentSpike ?? "");
                p.Write(w.TonightSpike ?? "");
                p.Write(w.ClockPaused);
                p.Write(w.PrepPauseLeft);
                p.Write(DayCycle.time);
                p.Write(DayCycle.totalTime);
                p.Write(TowerManager.Instance != null ? TowerManager.Instance.Towers.Count : 0);
                p.Write(Plugin.FreeBuildForTesting.Value);
                p.Write(Plugin.KeepInventory.Value);
                p.Write(w.Entries.Count);
                foreach (Vector3 e in w.Entries) p.Write(e);
                ToClients(p);
            }
        }

        private static void WriteTower(Packet p, TowerEntity t)
        {
            p.Write(t.Id);
            p.Write((int)t.Type);
            p.Write(t.Tier);
            p.Write(t.transform.position);
            p.Write(t.Yaw);
            p.Write(t.Hp);
            p.Write(t.MaxHp);
            p.Write(t.Disabled);
            p.Write((int)t.Mode);
        }

        private static void ReadAndSpawnTower(Packet p)
        {
            int id = p.ReadInt();
            int type = p.ReadInt();
            int tier = p.ReadInt();
            Vector3 pos = p.ReadVector3();
            float yaw = p.ReadFloat();
            int hp = p.ReadInt();
            int max = p.ReadInt();
            bool dis = p.ReadBool();
            TargetMode mode = (TargetMode)p.ReadInt();
            if (type < 0 || type >= TowerDefs.All.Length) return;
            TowerManager.Instance.SpawnLocal(id, (TowerType)type, tier, pos, yaw, hp, max, dis).Mode = mode;
        }

        public static void SendTowerSpawn(TowerEntity t)
        {
            if (!TD.IsHost || !HasRemoteClients) return;
            using (Packet p = new Packet(S_TowerSpawn))
            {
                WriteTower(p, t);
                ToClients(p);
            }
        }

        public static void SendTowerUpdate(TowerEntity t)
        {
            if (!TD.IsHost || !HasRemoteClients) return;
            using (Packet p = new Packet(S_TowerUpdate))
            {
                p.Write(t.Id);
                p.Write(t.Tier);
                p.Write(t.Hp);
                p.Write(t.MaxHp);
                p.Write(t.Disabled);
                p.Write((int)t.Mode);
                ToClients(p);
            }
        }

        public static void SendTowerRemove(int id)
        {
            if (!TD.IsHost || !HasRemoteClients) return;
            using (Packet p = new Packet(S_TowerRemove))
            {
                p.Write(id);
                ToClients(p);
            }
        }

        public static void SendTowerFire(int towerId, List<Vector3> pts)
        {
            if (!TD.IsHost || !HasRemoteClients) return;
            using (Packet p = new Packet(S_TowerFire))
            {
                p.Write(towerId);
                p.Write(pts.Count);
                foreach (Vector3 v in pts) p.Write(v);
                ToClients(p, false); // cosmetic -> unreliable
            }
        }

        public static void SendMobTag(int mobId, float speed, float damage, bool elite, CreatureKind kind)
        {
            if (!TD.IsHost || !HasRemoteClients) return;
            using (Packet p = new Packet(S_MobTag))
            {
                p.Write(mobId);
                p.Write(speed);
                p.Write(damage);
                p.Write(elite);
                p.Write((int)kind);
                ToClients(p);
            }
        }

        /// <summary>Host: play a creature ability here and on every client.</summary>
        public static void Ability(int mobId, AbilityFx fx, Vector3 pos, float value, int extra)
        {
            if (!TD.IsHost) return;
            if (HasRemoteClients)
            {
                using (Packet p = new Packet(S_Ability))
                {
                    p.Write(mobId);
                    p.Write((int)fx);
                    p.Write(pos);
                    p.Write(value);
                    p.Write(extra);
                    ToClients(p);
                }
            }
            Safe("Ability", () => Creature.PlayAbility(mobId, fx, pos, value, extra));
        }

        private static void OnAbility(Packet p)
        {
            if (TD.IsHost) return;
            int mobId = p.ReadInt();
            AbilityFx fx = (AbilityFx)p.ReadInt();
            Vector3 pos = p.ReadVector3();
            float value = p.ReadFloat();
            Creature.PlayAbility(mobId, fx, pos, value, p.ReadInt());
        }

        private static void ApplyTag(Mob m, TagInfo info)
        {
            TDMob.GetOrAdd(m).InitWave(info.Speed, info.Damage, info.Elite);
            if (info.Kind != CreatureKind.None) Creature.Apply(m, info.Kind);
        }

        public static void SendMobStatus(List<int> ids, float slowMult, float slowDur, float freezeDur)
        {
            if (!TD.IsHost || !HasRemoteClients || ids.Count == 0) return;
            using (Packet p = new Packet(S_MobStatus))
            {
                p.Write(slowMult);
                p.Write(slowDur);
                p.Write(freezeDur);
                p.Write(ids.Count);
                foreach (int id in ids) p.Write(id);
                ToClients(p);
            }
        }

        public static void SendMobTarget(int mobId, int code)
        {
            if (!TD.IsHost || !HasRemoteClients) return;
            using (Packet p = new Packet(S_MobTarget))
            {
                p.Write(mobId);
                p.Write(code);
                ToClients(p);
            }
        }

        /// <summary>type: 0 info, 1 emergency break, 2 game over, 3 spike wave, 4 tower disabled (toast)</summary>
        public static void SendAlert(int type, string text)
        {
            if (!TD.IsHost || !HasRemoteClients) return;
            using (Packet p = new Packet(S_Alert))
            {
                p.Write(type);
                p.Write(Ascii(text));
                ToClients(p);
            }
        }

        public static void SendReport()
        {
            if (!TD.IsHost || !HasRemoteClients) return;
            using (Packet p = new Packet(S_Report))
            {
                p.Write(WaveReport.Wave);
                p.Write(WaveReport.CoreLost);
                p.Write(Ascii(WaveReport.Worst));
                p.Write(WaveReport.WorstDamage);
                p.Write(WaveReport.Fallen);
                p.Write(WaveReport.ByPlayers);
                p.Write(WaveReport.ByTower.Count);
                foreach (KeyValuePair<int, int> t in WaveReport.ByTower)
                {
                    p.Write(t.Key);
                    p.Write(t.Value);
                }
                ToClients(p);
            }
        }

        private static void OnReport(Packet p)
        {
            if (TD.IsHost) return;
            int wave = p.ReadInt(), lost = p.ReadInt();
            string worst = p.ReadString();
            int worstDamage = p.ReadInt(), fallen = p.ReadInt(), players = p.ReadInt(), n = p.ReadInt();
            Dictionary<int, int> towers = new Dictionary<int, int>();
            for (int i = 0; i < n; i++)
            {
                int id = p.ReadInt();
                towers[id] = p.ReadInt();
            }
            WaveReport.Set(wave, lost, worst, worstDamage, fallen, players, towers);
        }

        /// <summary>Host -> all clients: player `id` is alive again at `pos`.</summary>
        public static void SendRespawn(int id, Vector3 pos)
        {
            if (!TD.IsHost || !HasRemoteClients) return;
            using (Packet p = new Packet(S_Respawn))
            {
                p.Write(id);
                p.Write(pos);
                ToClients(p);
            }
        }

        /// <summary>Client -> host fail-safe: still dead after the countdown.</summary>
        public static void ClientRequestRespawn()
        {
            if (TD.IsHost) return;
            using (Packet p = new Packet(C_RespawnRequest))
            {
                p.Write(0);
                ToServer(p);
            }
        }

        private static void OnRespawn(Packet p)
        {
            if (TD.IsHost) return;
            int id = p.ReadInt();
            Vector3 pos = p.ReadVector3();
            if (RespawnManager.Instance != null) RespawnManager.Instance.ApplyRespawn(id, pos);
        }

        private static void SendResult(int toClient, int requestId, bool ok, string reason)
        {
            using (Packet p = new Packet(S_Result))
            {
                p.Write(requestId);
                p.Write(ok);
                p.Write(Ascii(reason ?? ""));
                ToClient(toClient, p);
            }
        }

        private static string Ascii(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            char[] c = s.ToCharArray();
            for (int i = 0; i < c.Length; i++) if (c[i] > 127) c[i] = '?';
            return new string(c);
        }

        // ================================================================ client -> host

        public static void ClientSendRequest(int requestId, TowerAction action, int type, int towerId, Vector3 pos, float yaw, int expectedTier)
        {
            using (Packet p = new Packet(C_Request))
            {
                p.Write(requestId);
                p.Write((int)action);
                p.Write(type);
                p.Write(towerId);
                p.Write(pos);
                p.Write(yaw);
                p.Write(expectedTier);
                ToServer(p);
            }
        }

        private static void ClientRequestSync()
        {
            if (Time.unscaledTime - lastSyncRequest < 3f) return;
            lastSyncRequest = Time.unscaledTime;
            using (Packet p = new Packet(C_RequestSync))
            {
                ToServer(p);
            }
        }

        // ================================================================ handlers: server side

        private static void OnRequest(int from, Packet p)
        {
            if (!TD.IsHost || Server.clients == null || !Server.clients.ContainsKey(from) || Server.clients[from].player == null) return;
            int rid = p.ReadInt();
            TowerAction action = (TowerAction)p.ReadInt();
            int type = p.ReadInt();
            int towerId = p.ReadInt();
            Vector3 pos = p.ReadVector3();
            float yaw = p.ReadFloat();
            int expectedTier = p.ReadInt();
            string reason = TowerManager.Instance.ServerHandleRequest(from, action, type, towerId, pos, yaw, expectedTier);
            SendResult(from, rid, reason == null, reason);
        }

        private static void OnRequestSync(int from)
        {
            if (!TD.IsHost || TowerManager.Instance == null) return;
            using (Packet p = new Packet(S_TowerList))
            {
                List<TowerEntity> list = new List<TowerEntity>();
                foreach (TowerEntity t in TowerManager.Instance.Towers.Values) if (t != null) list.Add(t);
                p.Write(list.Count);
                foreach (TowerEntity t in list) WriteTower(p, t);
                ToClient(from, p);
            }
            BroadcastState();
        }

        // ================================================================ handlers: client side

        private static void OnState(Packet p)
        {
            if (TD.IsHost) return;
            bool exists = p.ReadBool();
            Vector3 pos = p.ReadVector3();
            int hp = p.ReadInt();
            int max = p.ReadInt();
            bool brk = p.ReadBool();
            bool over = p.ReadBool();
            int state = p.ReadInt();
            int waveDay = p.ReadInt();
            int left = p.ReadInt();
            string spike = p.ReadString();
            string tonight = p.ReadString();
            bool paused = p.ReadBool();
            float prep = p.ReadFloat();
            float time = p.ReadFloat();
            float total = p.ReadFloat();
            int towerCount = p.ReadInt();
            HostFreeBuild = p.ReadBool();
            HostKeepInventory = p.ReadBool();
            int entries = Mathf.Clamp(p.ReadInt(), 0, 16);
            List<Vector3> ways = new List<Vector3>(entries);
            for (int i = 0; i < entries; i++) ways.Add(p.ReadVector3());
            if (WaveManager.Instance != null)
            {
                WaveManager.Instance.Entries.Clear();
                WaveManager.Instance.Entries.AddRange(ways);
            }

            if (CoreManager.Instance != null) CoreManager.Instance.ClientApplyState(exists, pos, hp, max, brk, over);
            if (WaveManager.Instance != null) WaveManager.Instance.ClientApplyState(state, waveDay, left, spike, tonight, paused, prep);

            // day clock correction (vanilla only resets the clock on NewDay)
            if (Mathf.Abs(DayCycle.time - time) > 0.003f || Mathf.Abs(DayCycle.totalTime - total) > 0.01f)
            {
                WaveManager.SetClock(total, time);
            }
            if (TowerManager.Instance != null && TowerManager.Instance.Towers.Count != towerCount) ClientRequestSync();
        }

        private static void OnTowerSpawn(Packet p)
        {
            if (TD.IsHost) return;
            ReadAndSpawnTower(p);
        }

        private static void OnTowerList(Packet p)
        {
            if (TD.IsHost) return;
            int n = p.ReadInt();
            HashSet<int> keep = new HashSet<int>();
            for (int i = 0; i < n; i++)
            {
                int id = p.ReadInt();
                int type = p.ReadInt();
                int tier = p.ReadInt();
                Vector3 pos = p.ReadVector3();
                float yaw = p.ReadFloat();
                int hp = p.ReadInt();
                int max = p.ReadInt();
                bool dis = p.ReadBool();
                TargetMode mode = (TargetMode)p.ReadInt();
                if (type < 0 || type >= TowerDefs.All.Length) continue;
                TowerManager.Instance.SpawnLocal(id, (TowerType)type, tier, pos, yaw, hp, max, dis).Mode = mode;
                keep.Add(id);
            }
            List<int> remove = new List<int>();
            foreach (int id in TowerManager.Instance.Towers.Keys) if (!keep.Contains(id)) remove.Add(id);
            foreach (int id in remove) TowerManager.Instance.RemoveLocal(id);
        }

        private static void OnTowerUpdate(Packet p)
        {
            if (TD.IsHost) return;
            int id = p.ReadInt();
            int tier = p.ReadInt();
            int hp = p.ReadInt();
            int max = p.ReadInt();
            bool dis = p.ReadBool();
            TargetMode mode = (TargetMode)p.ReadInt();
            TowerEntity t;
            if (TowerManager.Instance.Towers.TryGetValue(id, out t) && t != null)
            {
                t.ApplyUpdate(tier, hp, max, dis);
                t.Mode = mode;
            }
            else ClientRequestSync();
        }

        private static void OnTowerRemove(Packet p)
        {
            if (TD.IsHost) return;
            TowerManager.Instance.RemoveLocal(p.ReadInt());
        }

        private static void OnTowerFire(Packet p)
        {
            if (TD.IsHost) return;
            int id = p.ReadInt();
            int n = Mathf.Clamp(p.ReadInt(), 0, 16);
            List<Vector3> pts = new List<Vector3>(n);
            for (int i = 0; i < n; i++) pts.Add(p.ReadVector3());
            TowerEntity t;
            if (TowerManager.Instance.Towers.TryGetValue(id, out t) && t != null) t.PlayFireFx(pts);
        }

        private static void OnMobTag(Packet p)
        {
            if (TD.IsHost) return;
            int id = p.ReadInt();
            TagInfo info = new TagInfo { Speed = p.ReadFloat(), Damage = p.ReadFloat(), Elite = p.ReadBool(), Kind = (CreatureKind)p.ReadInt() };
            Mob m;
            if (MobManager.Instance != null && MobManager.Instance.mobs.TryGetValue(id, out m) && m != null)
            {
                ApplyTag(m, info);
            }
            else
            {
                pendingTags[id] = info;
            }
        }

        /// <summary>Called from the MobSpawner.SpawnMob postfix: apply a tag that arrived before the mob.</summary>
        public static void ApplyPendingTag(int mobId)
        {
            TagInfo info;
            if (!pendingTags.TryGetValue(mobId, out info)) return;
            pendingTags.Remove(mobId);
            Mob m;
            if (MobManager.Instance != null && MobManager.Instance.mobs.TryGetValue(mobId, out m) && m != null)
            {
                ApplyTag(m, info);
            }
        }

        private static void OnMobStatus(Packet p)
        {
            if (TD.IsHost) return;
            float slow = p.ReadFloat();
            float slowDur = p.ReadFloat();
            float freezeDur = p.ReadFloat();
            int n = p.ReadInt();
            for (int i = 0; i < n; i++)
            {
                int id = p.ReadInt();
                Mob m;
                if (MobManager.Instance != null && MobManager.Instance.mobs.TryGetValue(id, out m) && m != null)
                {
                    TDMob.GetOrAdd(m).ApplyStatus(slow, slowDur, freezeDur);
                }
            }
        }

        private static void OnMobTarget(Packet p)
        {
            if (TD.IsHost) return;
            int id = p.ReadInt();
            int code = p.ReadInt();
            Mob m;
            if (MobManager.Instance == null || !MobManager.Instance.mobs.TryGetValue(id, out m) || m == null) return;
            Transform t = TDMob.ResolveTargetTransform(code);
            if (t != null)
            {
                m.target = t;
                m.targetPlayerId = -1;
            }
        }

        private static void OnAlert(Packet p)
        {
            if (TD.IsHost) return;
            int type = p.ReadInt();
            string text = p.ReadString();
            switch (type)
            {
                case 1: UIManager.ShowAlert(text, new Color(1f, 0.55f, 0.1f), 7f, true); break;
                case 2: UIManager.ShowAlert(text, new Color(1f, 0.2f, 0.2f), 10f, true); break;
                case 3: UIManager.ShowAlert(text, new Color(1f, 0.45f, 0.2f), 5f, true); break;
                case 4: UIManager.ShowToast(text, true); break;
                default: UIManager.ShowAlert(text, new Color(1f, 0.85f, 0.4f), 4f); break;
            }
        }

        private static void OnResult(Packet p)
        {
            if (TD.IsHost) return;
            int rid = p.ReadInt();
            bool ok = p.ReadBool();
            string reason = p.ReadString();
            TowerManager.Instance.ClientOnResult(rid, ok, reason);
        }
    }
}
