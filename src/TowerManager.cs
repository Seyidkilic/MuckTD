using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuckTD
{
    public enum TowerAction
    {
        Build = 0,
        Upgrade = 1,
        Repair = 2,
        Demolish = 3,
        RepairCore = 4,
        Target = 5      // type is the new mode, yaw 1 = every tower of this kind
    }

    /// <summary>
    /// Tower registry + host authority (validation, HP, damage to mobs) + local request flow.
    /// Clients pay materials locally (Muck inventories are client-side), send a request with an id,
    /// and are refunded automatically if the host rejects it.
    /// </summary>
    public class TowerManager : MonoBehaviour
    {
        public static TowerManager Instance;

        public readonly Dictionary<int, TowerEntity> Towers = new Dictionary<int, TowerEntity>();
        private int nextId = 1;
        private int nextRequestId = 1;
        private readonly Dictionary<int, List<Cost>> pendingRequests = new Dictionary<int, List<Cost>>();
        private readonly HashSet<int> dirty = new HashSet<int>();
        private float syncTimer;

        private readonly List<Mob> mobCache = new List<Mob>();
        private int mobCacheFrame = -1;

        public const float MinSpacing = 3.2f;
        public const float MaxDistanceFromCore = 160f;

        private void Awake()
        {
            Instance = this;
        }

        public void ResetState()
        {
            foreach (TowerEntity t in Towers.Values)
            {
                if (t != null) Destroy(t.gameObject);
            }
            Towers.Clear();
            pendingRequests.Clear();
            dirty.Clear();
            nextId = 1;
            mobCache.Clear();
            mobCacheFrame = -1;
        }

        private void Update()
        {
            try
            {
                if (!TD.Active || !TD.InGame || !TD.IsHost) return;
                syncTimer -= Time.deltaTime;
                if (syncTimer <= 0f && dirty.Count > 0)
                {
                    syncTimer = 0.25f;
                    foreach (int id in dirty)
                    {
                        TowerEntity t;
                        if (Towers.TryGetValue(id, out t) && t != null) NetworkSync.SendTowerUpdate(t);
                    }
                    dirty.Clear();
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("TowerManager.Update: " + e);
            }
        }

        // ================================================================ queries

        public List<Mob> HostileMobs()
        {
            if (mobCacheFrame == Time.frameCount) return mobCache;
            mobCacheFrame = Time.frameCount;
            mobCache.Clear();
            if (MobManager.Instance == null || MobManager.Instance.mobs == null) return mobCache;
            foreach (Mob m in MobManager.Instance.mobs.Values)
            {
                if (m == null || m.hitable == null || m.hitable.hp <= 0 || m.mobType == null) continue;
                if (m.mobType.behaviour == MobType.MobBehaviour.Neutral) continue;
                if (m.mobType.name == "Woodman") continue;
                mobCache.Add(m);
            }
            return mobCache;
        }

        public List<Mob> MobsInRange(Vector3 center, float range)
        {
            List<Mob> result = new List<Mob>();
            float r2 = range * range;
            foreach (Mob m in HostileMobs())
            {
                if (m == null || m.hitable == null || m.hitable.hp <= 0) continue;
                Vector3 d = m.transform.position - center;
                if (d.x * d.x + d.z * d.z <= r2 && Mathf.Abs(d.y) < range) result.Add(m);
            }
            return result;
        }

        public TowerEntity NearestActiveTower(Vector3 p, float maxDist)
        {
            TowerEntity best = null;
            float bd = maxDist + TowerDefs.TowerRadius;
            foreach (TowerEntity t in Towers.Values)
            {
                if (t == null || t.Disabled) continue;
                float d = TD.DistXZ(t.transform.position, p);
                if (d < bd)
                {
                    bd = d;
                    best = t;
                }
            }
            return best;
        }

        public TowerEntity NearestTower(Vector3 p, float maxDist)
        {
            TowerEntity best = null;
            float bd = maxDist;
            foreach (TowerEntity t in Towers.Values)
            {
                if (t == null) continue;
                float d = Vector3.Distance(t.transform.position, p);
                if (d < bd)
                {
                    bd = d;
                    best = t;
                }
            }
            return best;
        }

        /// <summary>Shared placement rules (client pre-check and host validation). Null = valid.</summary>
        public string ValidatePlacement(Vector3 pos)
        {
            if (Towers.Count >= Plugin.MaxTowers.Value) return "Tower limit reached (" + Plugin.MaxTowers.Value + ")";
            CoreManager core = CoreManager.Instance;
            if (core != null && core.Exists)
            {
                float dc = TD.DistXZ(pos, core.Position);
                if (dc < CoreManager.CoreRadius + 2.2f) return "Too close to the Core";
                if (dc > MaxDistanceFromCore) return "Too far from the Core (max " + (int)MaxDistanceFromCore + "m)";
            }
            foreach (TowerEntity t in Towers.Values)
            {
                if (t != null && TD.DistXZ(t.transform.position, pos) < MinSpacing) return "Too close to another tower";
            }
            if (World.Instance != null && World.Instance.water != null && pos.y < World.Instance.water.position.y + 0.3f) return "Can't build in water";
            return null;
        }

        // ================================================================ local requests (UI)

        public void RequestBuild(TowerType type, Vector3 pos, float yaw)
        {
            string err = ValidatePlacement(pos);
            if (err != null) { UIManager.ShowToast(err, true); return; }
            List<Cost> paid = Items.Pay(TowerDefs.TierCost(type, 1));
            if (paid == null) { UIManager.ShowToast("Not enough materials: " + Items.Describe(TowerDefs.TierCost(type, 1), false), true); return; }
            Submit(TowerAction.Build, paid, (int)type, -1, pos, yaw);
        }

        public void RequestUpgrade(TowerEntity t)
        {
            if (t == null) return;
            if (t.Tier >= TowerDefs.MaxTier) { UIManager.ShowToast("Already at max tier.", true); return; }
            if (t.Disabled) { UIManager.ShowToast("Repair the tower first.", true); return; }
            List<Cost> cost = TowerDefs.TierCost(t.Type, t.Tier + 1);
            List<Cost> paid = Items.Pay(cost);
            if (paid == null) { UIManager.ShowToast("Not enough materials: " + Items.Describe(cost, false), true); return; }
            Submit(TowerAction.Upgrade, paid, (int)t.Type, t.Id, t.transform.position, 0f, t.Tier);
        }

        public void RequestRepair(TowerEntity t)
        {
            if (t == null) return;
            if (t.Hp >= t.MaxHp && !t.Disabled) { UIManager.ShowToast("Tower is at full HP.", true); return; }
            List<Cost> cost = TowerDefs.RepairCost(t.Type, t.Tier, t.Hp, t.MaxHp);
            List<Cost> paid = Items.Pay(cost);
            if (paid == null) { UIManager.ShowToast("Not enough materials: " + Items.Describe(cost, false), true); return; }
            Submit(TowerAction.Repair, paid, (int)t.Type, t.Id, t.transform.position, 0f);
        }

        public void RequestDemolish(TowerEntity t)
        {
            if (t == null) return;
            Submit(TowerAction.Demolish, new List<Cost>(), (int)t.Type, t.Id, t.transform.position, 0f);
        }

        public void RequestTarget(TowerEntity t, TargetMode mode, bool all)
        {
            if (t != null) Submit(TowerAction.Target, new List<Cost>(), (int)mode, t.Id, t.transform.position, all ? 1f : 0f);
        }

        public void RequestRepairCore()
        {
            CoreManager core = CoreManager.Instance;
            if (core == null || !core.Exists) { UIManager.ShowToast("No Core.", true); return; }
            if (core.Hp >= core.MaxHp) { UIManager.ShowToast("Core is at full HP.", true); return; }
            List<Cost> cost = TowerDefs.CoreRepairCost(TD.Day);
            List<Cost> paid = Items.Pay(cost);
            if (paid == null) { UIManager.ShowToast("Not enough materials: " + Items.Describe(cost, false), true); return; }
            Submit(TowerAction.RepairCore, paid, 0, -1, core.Position, 0f);
        }

        private void Submit(TowerAction action, List<Cost> paid, int type, int towerId, Vector3 pos, float yaw, int expectedTier = 0)
        {
            if (TD.IsHost)
            {
                string reason = ServerHandleRequest(TD.MyId, action, type, towerId, pos, yaw, expectedTier);
                if (reason != null)
                {
                    Items.Refund(paid);
                    UIManager.ShowToast(reason, true);
                }
                return;
            }
            int rid = nextRequestId++;
            pendingRequests[rid] = paid;
            NetworkSync.ClientSendRequest(rid, action, type, towerId, pos, yaw, expectedTier);
        }

        public void ClientOnResult(int requestId, bool ok, string reason)
        {
            List<Cost> paid;
            if (pendingRequests.TryGetValue(requestId, out paid))
            {
                pendingRequests.Remove(requestId);
                if (!ok) Items.Refund(paid);
            }
            if (!ok) UIManager.ShowToast((reason ?? "Rejected") + " (refunded)", true);
        }

        // ================================================================ host authority

        /// <summary>
        /// Applies a request on the host. Returns null on success, else the rejection reason.
        /// expectedTier is the tier the player saw (and paid for) when upgrading; if someone else upgraded the tower in the
        /// meantime the request is rejected and refunded instead of granting a more expensive tier for the old price.
        /// </summary>
        public string ServerHandleRequest(int fromClient, TowerAction action, int type, int towerId, Vector3 pos, float yaw, int expectedTier)
        {
            if (!TD.IsHost) return "Not host";
            if (!TD.Active || !TD.Playing) return "Game not running";
            if (CoreManager.Instance != null && CoreManager.Instance.GameOverTriggered) return "Game over";
            TowerEntity t = null;
            if (action != TowerAction.Build && action != TowerAction.RepairCore)
            {
                if (!Towers.TryGetValue(towerId, out t) || t == null) return "Tower no longer exists";
            }
            switch (action)
            {
                case TowerAction.Build:
                {
                    if (type < 0 || type >= TowerDefs.All.Length) return "Invalid tower type";
                    string err = ValidatePlacement(pos);
                    if (err != null) return err;
                    int id = nextId++;
                    int max = TowerDefs.MaxHp((TowerType)type, 1);
                    TowerEntity nt = SpawnLocal(id, (TowerType)type, 1, pos, yaw, max, max, false);
                    NetworkSync.SendTowerSpawn(nt);
                    return null;
                }
                case TowerAction.Upgrade:
                {
                    if (t.Tier != expectedTier) return "Tower was already upgraded";
                    if (t.Tier >= TowerDefs.MaxTier) return "Already max tier";
                    if (t.Disabled) return "Repair the tower first";
                    int newTier = t.Tier + 1;
                    int newMax = TowerDefs.MaxHp(t.Type, newTier);
                    int newHp = Mathf.Clamp(t.Hp + (newMax - t.MaxHp), 1, newMax);
                    t.ApplyUpdate(newTier, newHp, newMax, false);
                    NetworkSync.SendTowerUpdate(t);
                    if (newTier >= 5) AnnounceElite(t, fromClient);
                    return null;
                }
                case TowerAction.Repair:
                {
                    if (t.Hp >= t.MaxHp && !t.Disabled) return "Already at full HP";
                    t.ApplyUpdate(t.Tier, t.MaxHp, t.MaxHp, false);
                    NetworkSync.SendTowerUpdate(t);
                    return null;
                }
                case TowerAction.Target:
                {
                    if (type < 0 || type >= TowerDefs.ModeNames.Length || !TowerDefs.HasModes(t.Type)) return "This tower has no targets to choose";
                    foreach (TowerEntity o in Towers.Values)
                    {
                        if (o == null || (o != t && (yaw < 0.5f || o.Type != t.Type))) continue;
                        o.Mode = (TargetMode)type;
                        NetworkSync.SendTowerUpdate(o);
                    }
                    return null;
                }
                case TowerAction.Demolish:
                {
                    RemoveLocal(t.Id);
                    NetworkSync.SendTowerRemove(t.Id);
                    return null;
                }
                case TowerAction.RepairCore:
                {
                    CoreManager core = CoreManager.Instance;
                    if (core == null || !core.Exists) return "No Core";
                    if (core.Hp >= core.MaxHp) return "Core already at full HP";
                    core.ServerHeal(Mathf.CeilToInt(core.MaxHp * 0.2f));
                    NetworkSync.BroadcastState();
                    return null;
                }
            }
            return "Unknown action";
        }

        private void AnnounceElite(TowerEntity t, int fromClient)
        {
            string who = "Someone";
            try
            {
                PlayerManager pm;
                if (GameManager.players.TryGetValue(fromClient, out pm) && pm != null) who = pm.username;
            }
            catch { }
            string msg = who + " forged an ELITE " + t.Def.Name + "! (" + t.Def.EliteText + ")";
            UIManager.ShowAlert(msg, new Color(1f, 0.55f, 1f), 4f);
            NetworkSync.SendAlert(0, msg);
        }

        public void ServerDamageTower(int id, int dmg)
        {
            TowerEntity t;
            if (!TD.IsHost || !Towers.TryGetValue(id, out t) || t == null || t.Disabled || dmg <= 0) return;
            int hp = t.Hp - dmg;
            if (hp <= 0)
            {
                t.ApplyUpdate(t.Tier, 0, t.MaxHp, true);
                WaveReport.TowerDown();
                NetworkSync.SendTowerUpdate(t);
                string msg = t.Def.Name + " (T" + t.Tier + ") was DISABLED - repair it in the tower panel!";
                UIManager.ShowToast(msg, true);
                NetworkSync.SendAlert(4, msg);
                return;
            }
            t.ApplyUpdate(t.Tier, hp, t.MaxHp, false);
            dirty.Add(id);
        }

        /// <summary>Host: tower damage to a mob, mirroring vanilla ServerHandle.PlayerDamageMob without player-only side effects.</summary>
        public void ServerDamageMob(Mob m, float rawDamage, int hitEffect, TowerEntity source = null)
        {
            if (!TD.IsHost || m == null) return;
            HitableMob h = m.hitable as HitableMob;
            if (h == null || h.hp <= 0) return;
            int host = TD.MyId;
            int mobId = m.GetId();
            int dealt = GameManager.instance.CalculateDamage(rawDamage, m.mobType.defense, 0f, m.mobType.sharpDefense);
            if (dealt < 1) dealt = 1;
            WaveReport.Hit(source, Mathf.Min(dealt, h.hp));
            int newHp = h.hp - dealt;
            if (newHp > h.maxHp) newHp = h.maxHp;
            Vector3 pos = m.transform.position + Vector3.up * 1.2f;
            if (newHp <= 0)
            {
                newHp = 0;
                if (Plugin.TowerKillsDropLoot.Value)
                {
                    try
                    {
                        if (h.dropTable != null) LootExtra.DropMobLoot(h.transform, h.dropTable, host, m.IsBuff() ? 1.25f : 1f);
                        if (m.bossType != Mob.BossType.None) LootExtra.BossLoot(h.transform, m.bossType);
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning("Loot drop failed: " + e.Message);
                    }
                }
            }
            ApplyLocalDamage(h, newHp, hitEffect, pos);
            ServerSend.PlayerHitMob(host, mobId, newHp, hitEffect, pos, (int)PlayerStatus.WeaponHitType.Undefined);
        }

        /// <summary>Vanilla Hitable.Damage (numbers, particles, kill). If it throws, still keep host state consistent with clients.</summary>
        private static void ApplyLocalDamage(HitableMob h, int newHp, int hitEffect, Vector3 pos)
        {
            try
            {
                WaveReport.TowerHit = true;
                h.hp = h.Damage(newHp, TD.MyId, hitEffect, pos);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Local mob damage failed, applying fallback: " + e.Message);
                h.hp = newHp;
                if (newHp <= 0)
                {
                    try { h.OnKill(Vector3.up); } catch { }
                }
            }
            finally
            {
                WaveReport.TowerHit = false;
            }
        }

        /// <summary>Host: kill without loot (Emergency Break purge).</summary>
        public void ServerKillMob(Mob m)
        {
            if (!TD.IsHost || m == null) return;
            HitableMob h = m.hitable as HitableMob;
            if (h == null || h.hp <= 0) return;
            int mobId = m.GetId();
            Vector3 pos = m.transform.position + Vector3.up;
            ApplyLocalDamage(h, 0, (int)HitEffect.Big, pos);
            ServerSend.PlayerHitMob(TD.MyId, mobId, 0, (int)HitEffect.Big, pos, (int)PlayerStatus.WeaponHitType.Undefined);
        }

        public void ServerKnockback(Mob m, Vector3 dir)
        {
            if (!TD.IsHost || m == null) return;
            // vanilla KnockbackMob is broadcast to everyone including the host's own client
            ServerSend.KnockbackMob(m.GetId(), dir);
        }

        public void ServerStatus(List<Mob> mobs, float slowMult, float slowDur, float freezeDur)
        {
            if (!TD.IsHost || mobs == null || mobs.Count == 0) return;
            List<int> ids = new List<int>(mobs.Count);
            foreach (Mob m in mobs)
            {
                if (m == null || m.hitable == null || m.hitable.hp <= 0) continue;
                TDMob.GetOrAdd(m).ApplyStatus(slowMult, slowDur, freezeDur);
                ids.Add(m.GetId());
            }
            NetworkSync.SendMobStatus(ids, slowMult, slowDur, freezeDur);
        }

        public void ServerFireFx(TowerEntity t, List<Vector3> pts)
        {
            t.PlayFireFx(pts);
            NetworkSync.SendTowerFire(t.Id, pts);
        }

        // ================================================================ local registry (all machines)

        public TowerEntity SpawnLocal(int id, TowerType type, int tier, Vector3 pos, float yaw, int hp, int maxHp, bool disabled)
        {
            TowerEntity existing;
            if (Towers.TryGetValue(id, out existing) && existing != null)
            {
                existing.transform.position = pos;
                existing.ApplyUpdate(tier, hp, maxHp, disabled);
                return existing;
            }
            GameObject go = new GameObject("MuckTD_Tower_" + id + "_" + type);
            go.transform.position = pos;
            TowerEntity t = go.AddComponent<TowerEntity>();
            t.Init(id, type, tier, hp, maxHp, disabled, yaw);
            Towers[id] = t;
            if (id >= nextId) nextId = id + 1;
            return t;
        }

        public void RemoveLocal(int id)
        {
            TowerEntity t;
            if (Towers.TryGetValue(id, out t))
            {
                Towers.Remove(id);
                if (t != null) Destroy(t.gameObject);
            }
        }

        public void ClientClearAll()
        {
            foreach (TowerEntity t in Towers.Values)
            {
                if (t != null) Destroy(t.gameObject);
            }
            Towers.Clear();
        }
    }
}
