using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MuckTD
{
    /// <summary>
    /// Attached to wave mobs (host + clients) and on demand to any mob hit by slow/freeze.
    /// Host: structure targeting (Core/towers) through a surface proxy transform, and structure damage.
    /// All: speed multipliers, slow and freeze visuals.
    /// </summary>
    public class TDMob : MonoBehaviour
    {
        public const int CodeNone = -1;
        public const int CodeCore = -2;

        public Mob mob;
        public bool IsWaveMob;
        public bool Elite;
        public float WaveSpeedMult = 1f;
        public float WaveDamageMult = 1f;

        public float SlowMult = 1f;
        public float SlowUntil;
        public float FreezeUntil;
        public float RootedUntil;           // a creature standing still while it appears or uses an ability

        public int TargetCode = CodeNone;   // host: current structure target, -2 core, >=0 tower id
        private int sentCode = int.MinValue;
        private Transform proxy;
        private float baseSpeed = -1f;
        private float lastAppliedSpeed = -1f;
        private GameObject iceFx;
        private bool animatorFrozen;
        private float lastAttackTime;
        private Vector3 structPos;
        private float structRadius;

        private static readonly Dictionary<int, float> baseDamageCache = new Dictionary<int, float>();

        public bool Frozen
        {
            get { return Time.time < FreezeUntil; }
        }

        public static TDMob GetOrAdd(Mob m)
        {
            if (m == null) return null;
            TDMob td = m.GetComponent<TDMob>();
            if (td == null)
            {
                td = m.gameObject.AddComponent<TDMob>();
                td.mob = m;
            }
            return td;
        }

        private void Awake()
        {
            if (mob == null) mob = GetComponent<Mob>();
        }

        public void InitWave(float speedMult, float damageMult, bool elite)
        {
            if (mob == null) mob = GetComponent<Mob>();
            IsWaveMob = true;
            WaveSpeedMult = speedMult;
            WaveDamageMult = damageMult;
            Elite = elite;
            lastAppliedSpeed = -1f;
        }

        /// <summary>Re-read the walking speed after a creature changed it.</summary>
        public void ResetBaseSpeed()
        {
            baseSpeed = mob != null && mob.agent != null ? mob.agent.speed : -1f;
            lastAppliedSpeed = -1f;
        }

        private CreatureDef CreatureDef
        {
            get
            {
                if (creature == null) creature = GetComponent<Creature>();
                return creature != null ? creature.Def : null;
            }
        }

        private Creature creature;

        public void ApplyStatus(float slowMult, float slowDuration, float freezeDuration)
        {
            float now = Time.time;
            if (slowDuration > 0f)
            {
                SlowMult = Mathf.Min(now < SlowUntil ? SlowMult : 1f, slowMult);
                SlowUntil = Mathf.Max(SlowUntil, now + slowDuration);
            }
            if (freezeDuration > 0f)
            {
                bool wasFrozen = Frozen;
                FreezeUntil = Mathf.Max(FreezeUntil, now + freezeDuration);
                if (!wasFrozen && mob != null && mob.agent != null && mob.agent.isOnNavMesh) mob.agent.velocity = Vector3.zero;
            }
            lastAppliedSpeed = -1f;
        }

        private void Update()
        {
            if (mob == null || mob.agent == null) return;
            if (baseSpeed < 0f) baseSpeed = mob.agent.speed;

            bool frozen = Frozen;
            float mult = WaveSpeedMult;
            if (Time.time < SlowUntil) mult *= SlowMult;
            else SlowMult = 1f;
            float desired = frozen || Time.time < RootedUntil ? 0f : baseSpeed * mult;
            if (Mathf.Abs(desired - lastAppliedSpeed) > 0.01f)
            {
                mob.agent.speed = desired;
                lastAppliedSpeed = desired;
            }
            UpdateFreezeVisual(frozen);

            if (TD.IsHost && IsWaveMob && TargetCode != CodeNone) HostStructureUpdate();
        }

        private void UpdateFreezeVisual(bool frozen)
        {
            if (frozen && iceFx == null)
            {
                float h = 2f, w = 1.4f;
                Collider c = GetComponent<Collider>();
                if (c != null)
                {
                    h = Mathf.Clamp(c.bounds.size.y, 1f, 8f);
                    w = Mathf.Clamp(Mathf.Max(c.bounds.size.x, c.bounds.size.z), 1f, 6f);
                }
                CreatureDef cd = CreatureDef;
                if (cd != null)
                {
                    h = cd.Height * cd.Scale;
                    w = cd.Radius * cd.Scale * 2f;
                }
                iceFx = Fx.IceCluster(w * 0.62f, h * 0.75f);
            }
            if (iceFx != null)
            {
                if (!frozen)
                {
                    Destroy(iceFx);
                    iceFx = null;
                }
                else
                {
                    iceFx.transform.position = transform.position;
                }
            }
            if (mob.animator != null)
            {
                if (frozen && !animatorFrozen)
                {
                    mob.animator.speed = 0f;
                    animatorFrozen = true;
                }
                else if (!frozen && animatorFrozen)
                {
                    mob.animator.speed = 1f;
                    animatorFrozen = false;
                }
            }
        }

        private void OnDestroy()
        {
            if (proxy != null) Destroy(proxy.gameObject);
            if (iceFx != null) Destroy(iceFx);
        }

        // ================================================================ host: targeting

        /// <summary>Replacement for MobServerEnemy.FindNextPosition for wave mobs (host only).</summary>
        public Vector3 ServerFindNextPosition(MobServerEnemy srv)
        {
            CoreManager core = CoreManager.Instance;
            Vector3 p = transform.position;
            float coreDist = TD.DistXZ(p, core.Position);
            srv.Invoke("SyncFindNextPosition", coreDist < 45f ? 0.6f : 1.5f);

            if ((mob.IsAttacking() && mob.stopOnAttack) || mob.knocked || !mob.ready || Frozen || Time.time < RootedUntil) return Vector3.zero;

            // 1) players close by pull aggro (vanilla-like behaviour)
            PlayerManager bestPlayer = null;
            CreatureDef cd = CreatureDef;
            float best = cd != null && cd.IgnoresPlayers ? 0f : Plugin.PlayerAggroRange.Value;
            foreach (PlayerManager pm in GameManager.players.Values)
            {
                if (pm == null || pm.dead) continue;
                float d = Vector3.Distance(pm.transform.position, p);
                if (d < best)
                {
                    best = d;
                    bestPlayer = pm;
                }
            }
            if (bestPlayer != null)
            {
                mob.target = bestPlayer.transform;
                mob.targetPlayerId = bestPlayer.id;
                SetTargetCode(CodeNone);
                return bestPlayer.transform.position;
            }

            // 2) towers in the path, 3) the Core
            TowerEntity tower = TowerManager.Instance != null ? TowerManager.Instance.NearestActiveTower(p, cd != null && cd.TowerAggro >= 0f ? cd.TowerAggro : Plugin.TowerAggroRange.Value) : null;
            int code;
            if (tower != null)
            {
                code = tower.Id;
                structPos = tower.transform.position;
                structRadius = TowerDefs.TowerRadius;
            }
            else
            {
                code = CodeCore;
                structPos = core.Position;
                structRadius = CoreManager.CoreRadius;
            }
            Vector3 surface = SurfacePoint(p);
            EnsureProxy();
            proxy.position = new Vector3(surface.x, TargetHeight(p.y), surface.z);
            mob.target = proxy;
            mob.targetPlayerId = -1;
            SetTargetCode(code);
            return surface;
        }

        private Vector3 SurfacePoint(Vector3 from)
        {
            Vector3 dir = TD.XZ(from - structPos);
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();
            return structPos + dir * (structRadius + 0.3f);
        }

        /// <summary>Walkers aim at their own height. Flyers keep a distance above their target, so for them it has to stand on the ground or they climb for ever.</summary>
        private float TargetHeight(float own)
        {
            return mob is MobFlying ? structPos.y + 1.5f : own + 0.4f;
        }

        private void EnsureProxy()
        {
            if (proxy == null)
            {
                GameObject go = new GameObject("TDTargetProxy");
                proxy = go.transform;
            }
        }

        private void SetTargetCode(int code)
        {
            TargetCode = code;
            if (code == sentCode) return;
            sentCode = code;
            if (code != CodeNone) NetworkSync.SendMobTarget(mob.GetId(), code);
        }

        public static Transform ResolveTargetTransform(int code)
        {
            if (code == CodeCore) return CoreManager.Instance != null && CoreManager.Instance.Exists ? CoreManagerAnchor() : null;
            if (code >= 0 && TowerManager.Instance != null)
            {
                TowerEntity t;
                if (TowerManager.Instance.Towers.TryGetValue(code, out t) && t != null) return t.transform;
            }
            return null;
        }

        private static Transform coreAnchor;

        private static Transform CoreManagerAnchor()
        {
            if (coreAnchor == null)
            {
                GameObject go = new GameObject("TDCoreAnchor");
                DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                coreAnchor = go.transform;
            }
            coreAnchor.position = CoreManager.Instance.Position + Vector3.up * 2f;
            return coreAnchor;
        }

        private void HostStructureUpdate()
        {
            // keep the proxy on the structure surface facing the mob; drop invalid tower targets
            if (TargetCode >= 0)
            {
                TowerEntity t;
                if (TowerManager.Instance == null || !TowerManager.Instance.Towers.TryGetValue(TargetCode, out t) || t == null || t.Disabled)
                {
                    TargetCode = CodeCore;
                    structPos = CoreManager.Instance.Position;
                    structRadius = CoreManager.CoreRadius;
                }
                else structPos = t.transform.position;
            }
            else if (TargetCode == CodeCore)
            {
                structPos = CoreManager.Instance.Position;
                structRadius = CoreManager.CoreRadius;
            }
            if (proxy != null && mob.target == proxy)
            {
                Vector3 s = SurfacePoint(transform.position);
                proxy.position = new Vector3(s.x, TargetHeight(transform.position.y), s.z);
            }

            // Fallback: some mob types never satisfy the vanilla attack-angle check against a static
            // structure; if a mob is in contact and idle for a while, force a melee swing.
            if (Frozen || Time.time < RootedUntil || mob.IsAttacking() || mob.attackAnimations == null) return;
            if (CreatureDef != null && CreatureDef.NoMelee) return;
            int melee = mob.attackAnimations.Length - mob.nRangedAttacks;
            if (melee <= 0) return;
            float surfaceDist = Mathf.Max(0f, TD.DistXZ(transform.position, structPos) - structRadius);
            if (surfaceDist > mob.mobType.startAttackDistance + 1.5f) return;
            if (Time.time - lastAttackTime < Mathf.Max(2.5f, mob.attackCooldown + 1.5f)) return;
            int idx = Random.Range(0, melee);
            lastAttackTime = Time.time;
            mob.Attack(-1, idx);
            ServerSend.MobAttack(mob.GetId(), -1, idx);
        }

        // ================================================================ host: structure damage

        /// <summary>Called from the Mob.Attack postfix on the host.</summary>
        public void OnServerAttack(int animIdx)
        {
            lastAttackTime = Time.time;
            if (!IsWaveMob || TargetCode == CodeNone) return;
            StartCoroutine(StructureHit(animIdx, TargetCode));
        }

        private IEnumerator StructureHit(int animIdx, int code)
        {
            bool ranged = mob.nRangedAttacks > 0 && mob.attackAnimations != null && animIdx >= mob.attackAnimations.Length - mob.nRangedAttacks;
            float animLen = mob.attackTimes != null && animIdx >= 0 && animIdx < mob.attackTimes.Length ? mob.attackTimes[animIdx] : 0.8f;
            float own = CreatureDef != null ? creature.HitDelay(animIdx) : -1f;
            yield return new WaitForSeconds(own >= 0f ? own : Mathf.Clamp(animLen * 0.45f, 0.2f, 1.2f));
            if (mob == null || mob.hitable == null || mob.hitable.hp <= 0 || Frozen) yield break;
            if (CoreManager.Instance == null || !CoreManager.Instance.Exists) yield break;

            Vector3 sp;
            float sr;
            if (code == CodeCore)
            {
                sp = CoreManager.Instance.Position;
                sr = CoreManager.CoreRadius;
            }
            else
            {
                TowerEntity t;
                if (!TowerManager.Instance.Towers.TryGetValue(code, out t) || t == null || t.Disabled) yield break;
                sp = t.transform.position;
                sr = TowerDefs.TowerRadius;
            }
            float reach = ranged ? Mathf.Max(mob.mobType.maxAttackDistance, 6f) + 2f : mob.mobType.startAttackDistance + 2.5f;
            float surfaceDist = Mathf.Max(0f, TD.DistXZ(transform.position, sp) - sr);
            if (surfaceDist > reach) yield break;

            int dmg = ComputeStructureDamage();
            if (code == CodeCore) CoreManager.Instance.ServerDamage(dmg, CreatureDef != null ? CreatureDef.Name : mob.mobType.name);
            else TowerManager.Instance.ServerDamageTower(code, dmg);
        }

        public int ComputeStructureDamage()
        {
            float baseDmg = BaseDamage(mob.mobType);
            float dayMult = 1f;
            try { dayMult = GameManager.instance.MobDamageMultiplier(); } catch { }
            float boss = mob.mobType.boss ? 1.5f : 1f;
            float own = CreatureDef != null ? CreatureDef.StructureDamage : 1f;
            float d = baseDmg * dayMult * mob.multiplier * boss * own * WaveDamageMult * Plugin.MobStructureDamageMultiplier.Value;
            return Mathf.Max(1, Mathf.RoundToInt(d));
        }

        /// <summary>Mob base hit damage read from the prefab's HitboxDamage components (fallback 20).</summary>
        public static float BaseDamage(MobType t)
        {
            if (t == null) return 20f;
            float v;
            if (baseDamageCache.TryGetValue(t.id, out v)) return v;
            v = 0f;
            if (t.mobPrefab != null)
            {
                foreach (HitboxDamage h in t.mobPrefab.GetComponentsInChildren<HitboxDamage>(true))
                {
                    if (h != null && h.baseDamage > v) v = h.baseDamage;
                }
            }
            if (v <= 0f) v = 20f;
            v = Mathf.Clamp(v, 5f, 150f);
            baseDamageCache[t.id] = v;
            return v;
        }
    }
}
