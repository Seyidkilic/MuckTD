using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace MuckTD
{
    public enum WaveState
    {
        Prep = 0,
        Spawning = 1,
        Fighting = 2,
        Cleared = 3,
        Over = 4
    }

    /// <summary>
    /// Host-side wave director replacing vanilla night spawns. One wave per night (Muck "day" N).
    /// Pacing: early game Day 0-8 (rush spikes 4/6, check 8), mid 9-19 (swarm 12, armored 16),
    /// late 20+ (chaos every night, apocalypse on multiples of 5). Milestone bosses every 5 days.
    /// </summary>
    public class WaveManager : MonoBehaviour
    {
        public static WaveManager Instance;

        // synced view state (host writes, clients read from NetworkSync)
        public WaveState State = WaveState.Prep;
        public int WaveDay = -1;
        public int EnemiesLeft;
        public string CurrentSpike = "";
        public string TonightSpike = "";
        public bool ClockPaused;
        public float PrepPauseLeft;

        // host-only
        private readonly HashSet<int> aliveWave = new HashSet<int>();
        private readonly Queue<SpawnEntry> queue = new Queue<SpawnEntry>();
        private readonly List<Vector3> lanes = new List<Vector3>();
        private int lanesDay = -1;
        private Vector3 lanesCore;
        /// <summary>Where the enemies of the coming (or running) wave get close to the Core. Known on every machine.</summary>
        public readonly List<Vector3> Entries = new List<Vector3>();
        private WavePlan plan;
        private float spawnTimer;
        private float pruneTimer;
        private static MethodInfo totalTimeSetter;

        private class SpawnEntry
        {
            public MobType Type;
            public bool Boss;
            public bool Elite;
            public float HpMult;
            public float SpeedMult;
            public float DamageMult;
            public CreatureKind Kind;
        }

        private class WavePlan
        {
            public int Day;
            public string Spike = "";
            public float Interval;
            public int GroupSize;
            public bool HasBoss;
        }

        private void Awake()
        {
            Instance = this;
        }

        public void ResetState()
        {
            State = WaveState.Prep;
            WaveDay = -1;
            EnemiesLeft = 0;
            CurrentSpike = "";
            TonightSpike = "";
            ClockPaused = false;
            PrepPauseLeft = 0f;
            aliveWave.Clear();
            queue.Clear();
            lanes.Clear();
            lanesDay = -1;
            Entries.Clear();
            plan = null;
            WaveReport.ResetState();
        }

        private void Update()
        {
            try
            {
                if (!TD.Active || !TD.InGame || !TD.IsHost) return;
                HostUpdate();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("WaveManager.Update: " + e);
            }
        }

        // ================================================================ host loop

        private void HostUpdate()
        {
            if (CoreManager.Instance != null && CoreManager.Instance.GameOverTriggered)
            {
                State = WaveState.Over;
                return;
            }
            if (ClockPaused)
            {
                PrepPauseLeft -= Time.deltaTime;
                if (PrepPauseLeft <= 0f)
                {
                    ClockPaused = false;
                    PrepPauseLeft = 0f;
                    NetworkSync.MarkStateDirty();
                }
            }

            if (!WaveActive && TD.Playing && DayCycle.time < 0.5f && CoreManager.Instance != null && CoreManager.Instance.Exists) PlanLanes(TD.Day, false);

            TonightSpike = SpikeName(TD.Day);
            CreatureDef boss = Plugin.NewCreatures.Value ? Creatures.BossOf(TD.Day) : null;
            if (boss != null) TonightSpike += " - " + boss.Name.ToUpperInvariant();

            pruneTimer -= Time.deltaTime;
            if (pruneTimer <= 0f)
            {
                pruneTimer = 0.5f;
                Prune();
            }

            if (State == WaveState.Spawning)
            {
                spawnTimer -= Time.deltaTime;
                if (spawnTimer <= 0f && plan != null)
                {
                    spawnTimer = plan.Interval;
                    int cap = Mathf.Max(5, Plugin.MaxAliveWaveMobs.Value);
                    for (int i = 0; i < plan.GroupSize && queue.Count > 0 && aliveWave.Count < cap; i++)
                    {
                        SpawnEntry e = queue.Dequeue();
                        SpawnOne(e);
                    }
                }
                if (queue.Count == 0)
                {
                    State = WaveState.Fighting;
                    NetworkSync.MarkStateDirty();
                }
            }

            int left = aliveWave.Count + queue.Count;
            if (left != EnemiesLeft)
            {
                EnemiesLeft = left;
                NetworkSync.MarkStateDirty();
            }

            if (State == WaveState.Fighting && aliveWave.Count == 0)
            {
                State = WaveState.Cleared;
                if (CoreManager.Instance != null && CoreManager.Instance.Exists)
                {
                    CoreManager.Instance.ServerHeal(Mathf.CeilToInt(CoreManager.Instance.MaxHp * 0.15f));
                }
                WaveReport.Finish(WaveDay);
                string msg = "WAVE " + (WaveDay + 1) + " CLEARED! Core repaired +15%.";
                UIManager.ShowAlert(msg, new Color(0.5f, 1f, 0.55f), 4f);
                NetworkSync.SendAlert(0, msg);
                NetworkSync.MarkStateDirty();
            }

            if (State == WaveState.Cleared && DayCycle.time < 0.5f && WaveDay != TD.Day)
            {
                State = WaveState.Prep;
                NetworkSync.MarkStateDirty();
            }
        }

        private void Prune()
        {
            if (MobManager.Instance == null) return;
            List<int> dead = null;
            List<Mob> stray = null;
            Vector3 core = CoreManager.Instance != null && CoreManager.Instance.Exists ? CoreManager.Instance.Position : Vector3.zero;
            float maxDist = Mathf.Max(250f, Plugin.SpawnRadius.Value * 4f);
            foreach (int id in aliveWave)
            {
                Mob m;
                if (!MobManager.Instance.mobs.TryGetValue(id, out m) || m == null || m.hitable == null || m.hitable.hp <= 0)
                {
                    if (dead == null) dead = new List<int>();
                    dead.Add(id);
                }
                else if (m.transform.position.y < -100f || m.transform.position.y > core.y + 200f || TD.DistXZ(m.transform.position, core) > maxDist)
                {
                    // fell out of the world or wandered off: don't let it block the wave from clearing
                    if (stray == null) stray = new List<Mob>();
                    stray.Add(m);
                }
            }
            if (dead != null) foreach (int id in dead) aliveWave.Remove(id);
            if (stray != null)
            {
                foreach (Mob m in stray)
                {
                    aliveWave.Remove(m.GetId());
                    TowerManager.Instance.ServerKillMob(m);
                }
            }
        }

        // ================================================================ wave start (night)

        /// <summary>Called from the GameLoop.StartNight prefix on the host.</summary>
        public void OnNightStarted(int day)
        {
            if (CoreManager.Instance == null || !CoreManager.Instance.Exists)
            {
                Plugin.Log.LogWarning("Night started without a Core; placing one now.");
                Vector3 p;
                if (CoreManager.FindCenterPosition(out p)) CoreManager.Instance.ServerPlaceCore(p, true);
            }
            if (CoreManager.Instance != null && CoreManager.Instance.GameOverTriggered) return;
            StartWave(Mathf.Max(0, day));
        }

        private void StartWave(int day)
        {
            // enemies of an unfinished wave that have not spawned yet join the new one instead of vanishing
            List<SpawnEntry> leftovers = new List<SpawnEntry>(queue);
            WaveDay = day;
            BuildPlan(day);
            foreach (SpawnEntry e in leftovers) queue.Enqueue(e);
            State = WaveState.Spawning;
            WaveReport.Begin();
            CurrentSpike = plan.Spike;
            spawnTimer = 1.5f;
            string msg = "WAVE " + (day + 1) + " INCOMING" + (plan.Spike.Length > 0 ? "  -  " + plan.Spike : "") + "  (" + queue.Count + " enemies)";
            Color col = plan.Spike.Length > 0 ? new Color(1f, 0.45f, 0.2f) : new Color(1f, 0.85f, 0.4f);
            UIManager.ShowAlert(msg, col, 5f, plan.Spike.Length > 0);
            NetworkSync.SendAlert(plan.Spike.Length > 0 ? 3 : 0, msg);
            NetworkSync.BroadcastState();
            try
            {
                if (MusicController.Instance != null)
                {
                    MusicController.Instance.PlaySong(plan.HasBoss ? MusicController.SongType.Boss : MusicController.SongType.Night, !plan.HasBoss);
                }
            }
            catch { }
            Announce(day);
            Plugin.Log.LogInfo("Wave day " + day + " spike='" + plan.Spike + "' count=" + queue.Count + " lanes=" + lanes.Count);
        }

        /// <summary>Tells everyone which new creature or boss tonight brings.</summary>
        private void Announce(int day)
        {
            if (!Plugin.NewCreatures.Value) return;
            CreatureDef def = Creatures.BossOf(day) ?? Creatures.All.FirstOrDefault(d => !d.Boss && d.FromDay == day && Creatures.BaseType(d) != null);
            if (def == null) return;
            string msg = (def.Boss ? "BOSS: " : "NEW ENEMY: ") + def.Name.ToUpperInvariant() + " - " + def.Intro;
            UIManager.ShowAlert(msg, def.Accent, 7f, def.Boss);
            NetworkSync.SendAlert(def.Boss ? 3 : 0, msg);
        }

        public static string SpikeName(int day)
        {
            List<string> parts = new List<string>();
            if (day == 4 || day == 6) parts.Add("EARLY RUSH");
            if (day == 8) parts.Add("MID-GAME CHECK");
            if (day == 12) parts.Add("SWARM RUSH");
            if (day == 16) parts.Add("ARMORED ASSAULT");
            if (day >= 20) parts.Add(day % 5 == 0 ? "APOCALYPSE" : "LATE-GAME CHAOS");
            else if (day > 0 && day % 5 == 0) parts.Add("MILESTONE BOSS");
            return string.Join(" + ", parts.ToArray());
        }

        private void BuildPlan(int day)
        {
            queue.Clear();
            plan = new WavePlan { Day = day, Spike = SpikeName(day) };
            int L = day + 1;
            int players = TD.PlayerCount;
            float playerScale = 1f + 0.35f * (players - 1);

            float count = (6f + 3f * L + 0.10f * L * L) * playerScale * Plugin.WaveSizeMultiplier.Value;
            float hpMult = 1f + 0.03f * L;
            float speed = Mathf.Min(1.25f, 1f + 0.01f * L);
            float dmgMult = 1f;
            float elite = Mathf.Clamp(0.02f + 0.015f * L, 0f, 0.45f);
            float interval = Mathf.Clamp(1.6f - 0.04f * L, 0.35f, 1.6f);
            int group = 1 + L / 6;
            int bosses = 0;
            float bossHp = 1f;
            int preferFast = 0, preferHeavy = 0; // 0 = none, else weight %

            // more than this and the rush nights need more towers than the boss between them
            if (day == 4 || day == 6) { count *= 1.3f; interval *= 0.7f; speed *= 1.15f; }
            if (day == 8) { count *= 1.4f; bosses += 1; bossHp = 0.6f; elite += 0.15f; }
            if (day == 12) { count *= 2.2f; preferFast = 70; speed *= 1.35f; hpMult *= 0.75f; interval *= 0.4f; group += 1; }
            if (day == 16) { count *= 0.9f; preferHeavy = 70; hpMult *= 1.8f; elite += 0.2f; }
            if (day > 0 && day % 5 == 0) { count *= 1.25f; bosses += 1 + day / 10; }
            if (day >= 20)
            {
                elite += 0.2f;
                speed *= 1.1f;
                dmgMult *= 1.2f;
                if (day % 2 == 0) bosses += 1;
                if (day % 5 == 0) bosses += 1;
                group += 1;
            }
            bosses = Mathf.Min(bosses, 6);
            elite = Mathf.Clamp01(elite);
            plan.Interval = interval;
            plan.GroupSize = group;

            List<MobType> pool = EnemyPool(day + (plan.Spike.Length > 0 ? 2 : 0));
            List<MobType> bossPool = BossPool();
            if (pool.Count == 0)
            {
                Plugin.Log.LogError("No enemy mob types available for waves.");
                return;
            }
            List<MobType> fast = pool.OrderByDescending(m => m.speed).Take(Mathf.Min(2, pool.Count)).ToList();
            List<MobType> heavy = pool.OrderByDescending(PrefabHp).Take(Mathf.Min(2, pool.Count)).ToList();

            int n = Mathf.Max(3, Mathf.RoundToInt(count));
            List<SpawnEntry> entries = new List<SpawnEntry>();
            for (int i = 0; i < n; i++)
            {
                MobType t;
                int roll = UnityEngine.Random.Range(0, 100);
                if (preferFast > 0 && roll < preferFast) t = fast[UnityEngine.Random.Range(0, fast.Count)];
                else if (preferHeavy > 0 && roll < preferHeavy) t = heavy[UnityEngine.Random.Range(0, heavy.Count)];
                else t = WeightedPick(pool, day);
                bool isElite = UnityEngine.Random.value < elite;
                entries.Add(new SpawnEntry { Type = t, Elite = isElite, HpMult = hpMult, SpeedMult = speed, DamageMult = dmgMult });
            }
            if (Plugin.NewCreatures.Value) AddCreatures(entries, day, hpMult, speed, dmgMult, elite);
            CreatureDef ownBoss = Plugin.NewCreatures.Value ? Creatures.BossOf(day) : null;
            if (bosses > 0 && (bossPool.Count > 0 || ownBoss != null))
            {
                plan.HasBoss = true;
                float bossPlayers = 0.85f + 0.15f * players;
                for (int b = 0; b < bosses; b++)
                {
                    // the milestone boss comes first, extra bosses are base game ones
                    CreatureDef own = b == 0 || bossPool.Count == 0 ? ownBoss : null;
                    MobType bt = own != null ? Creatures.BaseType(own) : bossPool[UnityEngine.Random.Range(0, bossPool.Count)];
                    var be = new SpawnEntry { Type = bt, Kind = own != null ? own.Kind : CreatureKind.None, Boss = true, HpMult = bossHp * bossPlayers * (1f + 0.02f * L), SpeedMult = Mathf.Min(speed, 1.15f), DamageMult = dmgMult };
                    // bosses arrive after ~60% of the wave, spread out
                    int at = Mathf.Clamp(Mathf.RoundToInt(entries.Count * (0.6f + 0.35f * b / Mathf.Max(1, bosses))), 0, entries.Count);
                    entries.Insert(at, be);
                }
            }
            foreach (SpawnEntry e in entries) queue.Enqueue(e);

            PlanLanes(day, true);
        }

        /// <summary>Replaces part of the wave with the creatures unlocked so far. A creature's first night always has some.</summary>
        private static void AddCreatures(List<SpawnEntry> entries, int day, float hp, float speed, float dmg, float elite)
        {
            int total = entries.Count, slot = 0;
            foreach (CreatureDef d in Creatures.Unlocked(day))
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(total * d.Share * UnityEngine.Random.Range(0.8f, 1.2f)), day == d.FromDay ? 2 : 1, d.Cap + day / 5);
                for (int i = 0; i < n && slot < total * 0.7f; i++, slot++)
                {
                    entries[slot] = new SpawnEntry { Type = Creatures.BaseType(d), Kind = d.Kind, Elite = UnityEngine.Random.value < elite * 0.6f, HpMult = hp, SpeedMult = speed, DamageMult = dmg };
                }
            }
            for (int i = entries.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                SpawnEntry t = entries[i];
                entries[i] = entries[j];
                entries[j] = t;
            }
        }

        private static float PrefabHp(MobType t)
        {
            if (t == null || t.mobPrefab == null) return 0f;
            HitableMob h = t.mobPrefab.GetComponent<HitableMob>();
            return (h != null ? h.maxHp : 0f) * (1f + t.defense * 0.02f + t.sharpDefense * 0.01f);
        }

        private static bool IsWaveEligible(MobType t)
        {
            if (t == null || t.mobPrefab == null) return false;
            if (t.behaviour != MobType.MobBehaviour.Enemy && t.behaviour != MobType.MobBehaviour.EnemyMeleeAndRanged) return false;
            if (t.name == "Woodman") return false;
            if (t.mobPrefab.GetComponent<BobMob>() != null) return false;
            return true;
        }

        private List<MobType> EnemyPool(int unlockDay)
        {
            List<MobType> result = new List<MobType>();
            GameLoop gl = GameLoop.Instance;
            if (gl != null && gl.mobs != null)
            {
                List<GameLoop.MobSpawn> sorted = gl.mobs.Where(s => s != null && IsWaveEligible(s.mob) && !s.mob.boss).OrderBy(s => s.dayStart).ToList();
                foreach (GameLoop.MobSpawn s in sorted)
                {
                    if (s.dayStart <= unlockDay + 1 && !result.Contains(s.mob)) result.Add(s.mob);
                }
                // always at least two types for variety
                foreach (GameLoop.MobSpawn s in sorted)
                {
                    if (result.Count >= 2) break;
                    if (!result.Contains(s.mob)) result.Add(s.mob);
                }
            }
            if (result.Count == 0 && MobSpawner.Instance != null && MobSpawner.Instance.allMobs != null)
            {
                foreach (MobType t in MobSpawner.Instance.allMobs)
                {
                    if (IsWaveEligible(t) && !t.boss) result.Add(t);
                }
            }
            return result;
        }

        private List<MobType> BossPool()
        {
            List<MobType> result = new List<MobType>();
            GameLoop gl = GameLoop.Instance;
            if (gl != null && gl.bosses != null)
            {
                foreach (MobType t in gl.bosses)
                {
                    if (IsWaveEligible(t)) result.Add(t);
                }
            }
            return result;
        }

        private static MobType WeightedPick(List<MobType> pool, int day)
        {
            // newer unlocks start rarer and ramp up; older types stay common
            float total = 0f;
            float[] w = new float[pool.Count];
            GameLoop gl = GameLoop.Instance;
            for (int i = 0; i < pool.Count; i++)
            {
                int start = 0;
                if (gl != null && gl.mobs != null)
                {
                    foreach (GameLoop.MobSpawn s in gl.mobs)
                    {
                        if (s != null && s.mob == pool[i]) { start = s.dayStart; break; }
                    }
                }
                w[i] = Mathf.Clamp(1f + (day - start) * 0.25f, 0.4f, 3f);
                total += w[i];
            }
            float r = UnityEngine.Random.value * total;
            for (int i = 0; i < pool.Count; i++)
            {
                r -= w[i];
                if (r <= 0f) return pool[i];
            }
            return pool[pool.Count - 1];
        }

        /// <summary>The ways of a night are chosen in the morning, so that players can see them and build there.</summary>
        private void PlanLanes(int day, bool starting)
        {
            Vector3 core = CoreManager.Instance != null ? CoreManager.Instance.Position : Vector3.zero;
            if (lanesDay == day && (core - lanesCore).sqrMagnitude < 1f && (lanes.Count > 0 || !starting)) return;
            BuildLanes(day);
            lanesDay = day;
            lanesCore = core;
            Entries.Clear();
            foreach (Vector3 lane in lanes)
            {
                Vector3 e = Entry(lane, core);
                if (Entries.All(o => TD.DistXZ(o, e) > 8f)) Entries.Add(e);
            }
            NetworkSync.MarkStateDirty();
        }

        /// <summary>The point where the way from a lane comes within reach of the Core.</summary>
        private static Vector3 Entry(Vector3 lane, Vector3 core)
        {
            float reach = Mathf.Min(Plugin.AuraRadius.Value + 5f, TD.DistXZ(lane, core) * 0.6f);
            NavMeshHit end;
            NavMeshPath path = new NavMeshPath();
            if (NavMesh.SamplePosition(core, out end, 15f, NavMesh.AllAreas) && NavMesh.CalculatePath(lane, end.position, NavMesh.AllAreas, path))
            {
                Vector3[] c = path.corners;
                for (int i = c.Length - 1; i > 0; i--)
                {
                    float near = TD.DistXZ(c[i], core), far = TD.DistXZ(c[i - 1], core);
                    if (near > reach || far < reach) continue;
                    for (float k = 0f; k <= 1f; k += 0.05f)
                    {
                        Vector3 p = Vector3.Lerp(c[i], c[i - 1], k);
                        if (TD.DistXZ(p, core) >= reach) return p;
                    }
                    return c[i - 1];
                }
            }
            return core + TD.XZ(lane - core).normalized * reach;
        }

        private void BuildLanes(int day)
        {
            lanes.Clear();
            CoreManager core = CoreManager.Instance;
            if (core == null || !core.Exists) return;
            int laneCount = Mathf.Clamp(2 + day / 8, 2, 5);
            float baseAngle = UnityEngine.Random.Range(0f, 360f);
            for (int i = 0; i < laneCount; i++)
            {
                float angle = baseAngle + i * (360f / laneCount) + UnityEngine.Random.Range(-15f, 15f);
                Vector3 p;
                if (FindLanePoint(core.Position, angle, Plugin.SpawnRadius.Value, out p)) lanes.Add(p);
            }
            if (lanes.Count == 0)
            {
                // closer ring as a fallback (e.g. a small island)
                for (int i = 0; i < 8 && lanes.Count < 2; i++)
                {
                    Vector3 p;
                    if (FindLanePoint(core.Position, i * 45f, Plugin.SpawnRadius.Value * 0.5f, out p)) lanes.Add(p);
                }
            }
        }

        private static bool FindLanePoint(Vector3 center, float angleDeg, float radius, out Vector3 result)
        {
            result = Vector3.zero;
            int mask = GameLoop.Instance != null ? (int)GameLoop.Instance.whatIsSpawnable : (int)GameManager.instance.whatIsGround;
            for (int tryI = 0; tryI < 24; tryI++)
            {
                float a = (angleDeg + tryI * 15f * ((tryI % 2 == 0) ? 1f : -1f)) * Mathf.Deg2Rad;
                float r = radius * (1f - 0.02f * tryI);
                Vector3 probe = center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r) + Vector3.up * 400f;
                RaycastHit hit;
                if (!Physics.Raycast(probe, Vector3.down, out hit, 1200f, mask)) continue;
                if (World.Instance != null && World.Instance.water != null && hit.point.y < World.Instance.water.position.y + 0.5f) continue;
                NavMeshHit nh;
                if (!NavMesh.SamplePosition(hit.point, out nh, 10f, NavMesh.AllAreas)) continue;
                result = nh.position;
                return true;
            }
            return false;
        }

        private void SpawnOne(SpawnEntry e)
        {
            if (MobSpawner.Instance == null || MobManager.Instance == null || e.Type == null) return;
            Vector3 pos;
            if (lanes.Count > 0)
            {
                Vector3 lane = lanes[UnityEngine.Random.Range(0, lanes.Count)];
                Vector2 j = UnityEngine.Random.insideUnitCircle * 5f;
                pos = lane + new Vector3(j.x, 0f, j.y);
                NavMeshHit nh;
                if (NavMesh.SamplePosition(pos + Vector3.up * 2f, out nh, 6f, NavMesh.AllAreas)) pos = nh.position;
                else pos = lane;
            }
            else
            {
                Vector2 j = UnityEngine.Random.insideUnitCircle.normalized * 40f;
                pos = CoreManager.Instance.Position + new Vector3(j.x, 5f, j.y);
            }

            SpawnAt(e, pos);
        }

        public bool IsAliveWaveMob(int id)
        {
            return aliveWave.Contains(id);
        }

        /// <summary>Host: reinforcements called by a creature. They count towards clearing the wave.</summary>
        public void ServerSummon(CreatureKind kind, int count, Vector3 around, float spread)
        {
            CreatureDef d = Creatures.Get(kind);
            MobType type = Creatures.BaseType(d);
            if (!TD.IsHost || type == null || !WaveActive) return;
            int L = WaveDay + 1;
            for (int i = 0; i < count && aliveWave.Count < Plugin.MaxAliveWaveMobs.Value + 20; i++)
            {
                Vector2 r = UnityEngine.Random.insideUnitCircle * spread;
                Vector3 p = Creature.Ground(around + new Vector3(r.x, 0f, r.y));
                NavMeshHit nh;
                if (NavMesh.SamplePosition(p, out nh, 6f, NavMesh.AllAreas)) p = nh.position;
                SpawnAt(new SpawnEntry { Type = type, Kind = kind, HpMult = 1f + 0.03f * L, SpeedMult = Mathf.Min(1.25f, 1f + 0.01f * L), DamageMult = 1f }, p);
            }
        }

        private void SpawnAt(SpawnEntry e, Vector3 pos)
        {
            float multiplier = e.Elite ? 1.5f : 1f;
            int id = MobManager.Instance.GetNextId();
            try
            {
                MobSpawner.Instance.ServerSpawnNewMob(id, e.Type.id, pos, multiplier, e.HpMult, e.Boss ? Mob.BossType.BossNight : Mob.BossType.None);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Spawn failed for " + e.Type.name + ": " + ex.Message);
                return;
            }
            Mob m;
            if (MobManager.Instance.mobs.TryGetValue(id, out m) && m != null)
            {
                TDMob td = TDMob.GetOrAdd(m);
                td.InitWave(e.SpeedMult, e.DamageMult, e.Elite);
                if (e.Kind != CreatureKind.None) Creature.Apply(m, e.Kind);
                aliveWave.Add(id);
                NetworkSync.SendMobTag(id, e.SpeedMult, e.DamageMult, e.Elite, e.Kind);
            }
        }

        // ================================================================ skip / break / stop

        public static float TotalTime
        {
            get { return DayCycle.totalTime; }
        }

        public static void SetClock(float totalTime, float time)
        {
            try
            {
                if (totalTimeSetter == null) totalTimeSetter = AccessTools.PropertySetter(typeof(DayCycle), "totalTime");
                totalTimeSetter.Invoke(null, new object[] { totalTime });
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("SetClock(totalTime) failed: " + e.Message);
            }
            DayCycle.time = time;
        }

        public bool WaveActive
        {
            get { return State == WaveState.Spawning || State == WaveState.Fighting; }
        }

        /// <summary>
        /// Host: Call Next Wave. Day phase -> tonight's wave now; cleared night -> next day's wave now.
        /// Refused while a wave is running: calling the next one would discard enemies that have not spawned yet.
        /// </summary>
        public void ServerSkip()
        {
            if (!TD.IsHost || !TD.Active || !TD.Playing) return;
            if (CoreManager.Instance == null || !CoreManager.Instance.Exists)
            {
                UIManager.ShowToast("Place the Core first (" + Plugin.KeyPlaceCore.Value + ").");
                return;
            }
            if (CoreManager.Instance.GameOverTriggered) return;
            if (WaveActive)
            {
                UIManager.ShowToast("Clear the current wave first (" + EnemiesLeft + " enemies left).", true);
                return;
            }
            float tt = DayCycle.totalTime;
            if (DayCycle.time < 0.5f) SetClock(Mathf.Floor(tt) + 0.502f, 0.502f);
            else SetClock(Mathf.Floor(tt) + 1.502f, 0.502f);
            ClockPaused = false;
            PrepPauseLeft = 0f;
            string msg = "The host called the next wave!";
            UIManager.ShowAlert(msg, new Color(1f, 0.8f, 0.3f), 3f);
            NetworkSync.SendAlert(0, msg);
            NetworkSync.BroadcastState();
        }

        /// <summary>
        /// Host: first Core breach. Purge the active wave and freeze the clock for extra prep. Only a breach during
        /// tonight's own wave jumps to the next morning; a daytime breach (stragglers) must not swallow tonight's wave.
        /// </summary>
        public void ServerEmergencyBreak()
        {
            queue.Clear();
            List<int> ids = new List<int>(aliveWave);
            aliveWave.Clear();
            foreach (int id in ids)
            {
                Mob m;
                if (MobManager.Instance != null && MobManager.Instance.mobs.TryGetValue(id, out m) && m != null)
                {
                    TowerManager.Instance.ServerKillMob(m);
                }
            }
            State = WaveState.Cleared;
            EnemiesLeft = 0;
            if (IsNight && WaveDay >= TD.Day) SetClock(Mathf.Floor(DayCycle.totalTime) + 1.0f, 0.0f);
            ClockPaused = true;
            PrepPauseLeft = Mathf.Max(0f, Plugin.ExtraPrepSeconds.Value);
            NetworkSync.MarkStateDirty();
        }

        public void ServerStopAll()
        {
            queue.Clear();
            State = WaveState.Over;
            NetworkSync.MarkStateDirty();
        }

        public bool IsNight
        {
            get { return DayCycle.time >= 0.5f; }
        }

        // ================================================================ clients

        public void ClientApplyState(int state, int waveDay, int enemiesLeft, string spike, string tonight, bool paused, float prepLeft)
        {
            State = (WaveState)state;
            WaveDay = waveDay;
            EnemiesLeft = enemiesLeft;
            CurrentSpike = spike ?? "";
            TonightSpike = tonight ?? "";
            ClockPaused = paused;
            PrepPauseLeft = prepLeft;
        }
    }
}
