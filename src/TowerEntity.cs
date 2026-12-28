using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MuckTD
{
    /// <summary>
    /// One tower. Exists on every machine (visuals); combat/HP logic only runs on the host.
    /// </summary>
    public class TowerEntity : MonoBehaviour
    {
        public int Id;
        public TowerType Type;
        public int Tier = 1;
        public int Hp;
        public int MaxHp;
        public bool Disabled;
        public float Yaw;
        public TargetMode Mode;

        public float AmpDamage;   // received from nearby Amplifiers
        public float AmpRate;

        private float cooldown;
        private float hexedUntil;
        private GameObject hexFx;
        private bool hexIce;
        private int pulseCount;
        private Transform visual;
        private Transform head;
        private Transform spinner;
        private readonly List<Transform> orbiters = new List<Transform>();
        private Vector3 aimDir = Vector3.forward;
        private float ampTimer;
        private float lastHitFlash = -10f;

        public TowerDef Def
        {
            get { return TowerDefs.Get(Type); }
        }

        public float Range
        {
            get { return TowerDefs.Range(Type, Tier); }
        }

        public float Cooldown
        {
            get { return TowerDefs.BaseCooldown(Type, Tier) / (1f + AmpRate); }
        }

        public float Damage
        {
            get
            {
                float day = 1f + 0.03f * TD.Day;
                return TowerDefs.BaseDamage(Type, Tier) * (1f + AmpDamage) * Plugin.TowerDamageMultiplier.Value * day;
            }
        }

        public Vector3 Muzzle
        {
            get { return head != null ? head.position + Vector3.up * 0.2f : transform.position + Vector3.up * 3f; }
        }

        public void Init(int id, TowerType type, int tier, int hp, int maxHp, bool disabled, float yaw)
        {
            Id = id;
            Type = type;
            Tier = TowerDefs.ClampTier(tier);
            Hp = hp;
            MaxHp = maxHp;
            Disabled = disabled;
            Yaw = yaw;
            Mode = Def.Mode;
            aimDir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            cooldown = Random.Range(0.2f, 1f);
            BuildVisual();
        }

        public void ApplyUpdate(int tier, int hp, int maxHp, bool disabled)
        {
            bool rebuild = tier != Tier || disabled != Disabled;
            if (hp < Hp) lastHitFlash = Time.time;
            Tier = TowerDefs.ClampTier(tier);
            Hp = hp;
            MaxHp = maxHp;
            Disabled = disabled;
            if (rebuild) BuildVisual();
        }

        private void Update()
        {
            AnimateVisual();
            ampTimer -= Time.deltaTime;
            if (ampTimer <= 0f)
            {
                ampTimer = 1f;
                RecomputeAmp();
            }
            if (hexFx != null)
            {
                if (!hexIce && UnityEngine.Random.value < 9f * Time.deltaTime * Vfx.Share(transform.position))
                    Vfx.Emit(Vfx.K.Drop, transform.position + new Vector3(UnityEngine.Random.Range(-1.4f, 1.4f), 3f, UnityEngine.Random.Range(-1.4f, 1.4f)), Vector3.zero, 0.3f, new Color(0.10f, 0.05f, 0.22f), 0.9f);
                if (!Hexed) { Destroy(hexFx); hexFx = null; }
            }
            if (TD.IsHost && TD.Active && TD.Playing && !Disabled && !Hexed) ServerTick();
        }

        /// <summary>Cursed or frozen by a creature: stands idle until it wears off.</summary>
        public bool Hexed
        {
            get { return Time.time < hexedUntil; }
        }

        public void Hex(float seconds, bool ice)
        {
            hexedUntil = Mathf.Max(hexedUntil, Time.time + seconds);
            if (hexFx != null) Destroy(hexFx);
            hexIce = ice;
            if (ice)
            {
                hexFx = Fx.IceCluster(1.9f, 3.6f);
                hexFx.transform.SetParent(transform, false);
                Vfx.Spray(Vfx.K.Flake, transform.position + Vector3.up * 2f, 16, 5f, 0.4f, new Color(0.55f, 0.92f, 1f), Color.white, 0.9f, 2f);
                return;
            }
            // a thick coat of ink over the top, running down the sides
            hexFx = new GameObject("Ink");
            hexFx.transform.SetParent(transform, false);
            Material ink = Fx.Mat(new Color(0.10f, 0.05f, 0.22f), 0.5f);
            Fx.MeshPart(Vfx.Rock(), hexFx.transform, Vector3.up * 3.4f, new Vector3(2.9f, 1.7f, 2.9f), ink);
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f, drop = 0.9f + 0.75f * ((i * 3) % 4);
                Fx.MeshPart(Vfx.Rock(), hexFx.transform, new Vector3(Mathf.Cos(a) * 1.25f, 3.1f - drop * 0.5f, Mathf.Sin(a) * 1.25f), new Vector3(0.55f, drop, 0.55f), ink);
            }
        }

        private void RecomputeAmp()
        {
            AmpDamage = 0f;
            AmpRate = 0f;
            if (Type == TowerType.Amplifier || TowerManager.Instance == null) return;
            foreach (TowerEntity t in TowerManager.Instance.Towers.Values)
            {
                if (t == null || t == this || t.Type != TowerType.Amplifier || t.Disabled || t.Hexed) continue;
                if (Vector3.Distance(t.transform.position, transform.position) > t.Range) continue;
                AmpDamage = Mathf.Max(AmpDamage, TowerDefs.AmpDamage[t.Tier]);
                AmpRate = Mathf.Max(AmpRate, TowerDefs.AmpRate[t.Tier]);
            }
        }

        // ================================================================ host combat

        private void ServerTick()
        {
            if (Type == TowerType.Amplifier) return;
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;

            List<Mob> inRange = TowerManager.Instance.MobsInRange(transform.position, Range);
            if (inRange.Count == 0)
            {
                cooldown = 0.2f; // idle re-check
                return;
            }
            cooldown = Cooldown;
            switch (Type)
            {
                case TowerType.Archer: FireSingle(inRange, Tier >= 5 ? 2 : 1, Tier >= 5 ? 0.15f : 0f, 2.5f); break;
                case TowerType.Sniper: FireSingle(inRange, Tier >= 5 ? 2 : 1, Tier >= 5 ? 0.35f : (Tier >= 3 ? 0.2f : 0.1f), 3f); break;
                case TowerType.Repeater: FireSingle(inRange, Tier >= 5 ? 3 : 1, 0f, 1f); break;
                case TowerType.Cannon: FireCannon(inRange); break;
                case TowerType.Ballista: FireBallista(inRange); break;
                case TowerType.Frost: FireFrost(inRange); break;
                case TowerType.Repulsor: FireRepulsor(inRange); break;
            }
        }

        private List<Mob> PickTargets(List<Mob> mobs, int count)
        {
            Vector3 core = CoreManager.Instance != null && CoreManager.Instance.Exists ? CoreManager.Instance.Position : transform.position;
            Vector3 me = transform.position;
            TargetMode mode = Mode;
            List<Mob> sorted = new List<Mob>(mobs);
            sorted.Sort((a, b) =>
            {
                switch (mode)
                {
                    case TargetMode.Boss:
                        int order = IsBoss(b).CompareTo(IsBoss(a));
                        return order != 0 ? order : b.hitable.hp.CompareTo(a.hitable.hp);
                    case TargetMode.Strongest: return b.hitable.hp.CompareTo(a.hitable.hp);
                    case TargetMode.Closest: return (a.transform.position - me).sqrMagnitude.CompareTo((b.transform.position - me).sqrMagnitude);
                    default: return TD.DistXZ(a.transform.position, core).CompareTo(TD.DistXZ(b.transform.position, core));
                }
            });
            if (sorted.Count > count) sorted.RemoveRange(count, sorted.Count - count);
            return sorted;
        }

        public static bool IsBoss(Mob m)
        {
            if (m == null) return false;    // gone within this frame
            Creature c = m.GetComponent<Creature>();
            return m.bossType != Mob.BossType.None || m.mobType.boss || (c != null && c.Def != null && c.Def.Boss);
        }

        private static Vector3 HitPoint(Mob m)
        {
            return m.transform.position + Vector3.up * 1.1f;
        }

        private void FireSingle(List<Mob> mobs, int targets, float critChance, float critMult)
        {
            List<Mob> picks = PickTargets(mobs, targets);
            List<Vector3> pts = new List<Vector3>();
            foreach (Mob m in picks)
            {
                bool crit = critChance > 0f && Random.value < critChance;
                float dmg = Damage * (crit ? critMult : 1f);
                pts.Add(HitPoint(m));
                TowerManager.Instance.ServerDamageMob(m, dmg, crit ? (int)HitEffect.Crit : (int)HitEffect.Normal, this);
            }
            TowerManager.Instance.ServerFireFx(this, pts);
        }

        private void FireCannon(List<Mob> mobs)
        {
            List<Mob> picks = PickTargets(mobs, 1);
            if (picks.Count == 0) return;
            // the shell takes a moment, so aim at where the target will be
            Vector3 impact = picks[0].transform.position;
            if (picks[0].agent != null) impact += TD.XZ(picks[0].agent.velocity) * Mathf.Clamp(Vector3.Distance(Muzzle, impact) / 45f, 0.15f, 0.9f);
            float radius = Def.Splash * (Tier >= 5 ? 1.8f : 1f) + (Tier - 1) * 0.4f;
            float dmg = Damage;
            float delay = Mathf.Clamp(Vector3.Distance(Muzzle, impact) / 45f, 0.15f, 0.9f);
            List<Vector3> pts = new List<Vector3> { impact };
            if (Tier >= 5)
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 120f * Mathf.Deg2Rad + Random.Range(0f, 1f);
                    pts.Add(impact + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 4f);
                }
            }
            TowerManager.Instance.ServerFireFx(this, pts);
            StartCoroutine(CannonImpact(pts, radius, dmg, delay));
        }

        private IEnumerator CannonImpact(List<Vector3> pts, float radius, float dmg, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (TowerManager.Instance == null) yield break;
            for (int i = 0; i < pts.Count; i++)
            {
                float r = i == 0 ? radius : 3f;
                float d = i == 0 ? dmg : dmg * 0.5f;
                foreach (Mob m in TowerManager.Instance.MobsInRange(pts[i], r + 1f))
                {
                    float dist = TD.DistXZ(m.transform.position, pts[i]);
                    float falloff = Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(dist / Mathf.Max(0.1f, r)));
                    TowerManager.Instance.ServerDamageMob(m, d * falloff, (int)HitEffect.Big, this);
                }
            }
        }

        private void FireBallista(List<Mob> mobs)
        {
            int bolts = Tier >= 5 ? 2 : 1;
            float width = Def.Width * (Tier >= 5 ? 2f : 1f) + (Tier - 1) * 0.15f;
            List<Mob> picks = PickTargets(mobs, bolts);
            List<Vector3> pts = new List<Vector3>();
            HashSet<Mob> hit = new HashSet<Mob>();
            Vector3 origin = Muzzle;
            foreach (Mob target in picks)
            {
                Vector3 dir = TD.XZ(HitPoint(target) - origin);
                if (dir.sqrMagnitude < 0.01f) continue;
                dir.Normalize();
                float len = Range + 4f;
                Vector3 end = origin + dir * len;
                end.y = HitPoint(target).y;
                pts.Add(end);
                foreach (Mob m in TowerManager.Instance.MobsInRange(transform.position, len + 2f))
                {
                    if (hit.Contains(m)) continue;
                    Vector3 rel = TD.XZ(m.transform.position - origin);
                    float along = Vector3.Dot(rel, dir);
                    if (along < 0f || along > len) continue;
                    float side = (rel - dir * along).magnitude;
                    if (side > width + 0.8f) continue;
                    hit.Add(m);
                    TowerManager.Instance.ServerDamageMob(m, Damage, (int)HitEffect.Normal, this);
                }
            }
            TowerManager.Instance.ServerFireFx(this, pts);
        }

        private void FireFrost(List<Mob> mobs)
        {
            pulseCount++;
            float slow = Mathf.Lerp(0.6f, 0.35f, (Tier - 1) / 4f); // speed multiplier while slowed
            float slowDur = 2.2f + Tier * 0.15f;
            int freezeEvery = Tier >= 5 ? 2 : 4;
            bool freezePulse = pulseCount % freezeEvery == 0;
            float freezeDur = Tier >= 5 ? 2.5f : 1.2f + (Tier - 1) * 0.25f;

            List<Mob> slowList = new List<Mob>(mobs);
            List<Mob> freezeList = new List<Mob>();
            if (freezePulse)
            {
                if (Tier >= 5)
                {
                    freezeList.AddRange(mobs);
                    // chain: spread to enemies within 6m of a frozen one
                    foreach (Mob extra in TowerManager.Instance.MobsInRange(transform.position, Range + 8f))
                    {
                        if (freezeList.Contains(extra)) continue;
                        foreach (Mob f in mobs)
                        {
                            if (TD.DistXZ(extra.transform.position, f.transform.position) <= 6f)
                            {
                                freezeList.Add(extra);
                                break;
                            }
                        }
                    }
                }
                else
                {
                    freezeList.AddRange(PickTargets(mobs, 1 + Tier));
                }
            }
            foreach (Mob m in mobs) TowerManager.Instance.ServerDamageMob(m, Damage, (int)HitEffect.Electro, this);
            TowerManager.Instance.ServerStatus(slowList, slow, slowDur, 0f);
            if (freezeList.Count > 0) TowerManager.Instance.ServerStatus(freezeList, slow, slowDur, freezeDur);
            TowerManager.Instance.ServerFireFx(this, new List<Vector3> { transform.position + Vector3.up * 0.5f, new Vector3(freezePulse ? 1f : 0f, 0f, 0f) });
        }

        private void FireRepulsor(List<Mob> mobs)
        {
            float strength = Tier >= 5 ? 3f : 1.2f + (Tier - 1) * 0.3f;
            Vector3 away = CoreManager.Instance != null && CoreManager.Instance.Exists ? CoreManager.Instance.Position : transform.position;
            List<Mob> stun = new List<Mob>();
            foreach (Mob m in mobs)
            {
                Vector3 dir = TD.XZ(m.transform.position - away);
                if (dir.sqrMagnitude < 0.01f) dir = TD.XZ(m.transform.position - transform.position);
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                dir.Normalize();
                TowerManager.Instance.ServerDamageMob(m, Damage, (int)HitEffect.Big, this);
                if (m != null && m.hitable != null && m.hitable.hp > 0)
                {
                    TowerManager.Instance.ServerKnockback(m, dir * strength);
                    if (Tier >= 5) stun.Add(m);
                }
            }
            if (stun.Count > 0) TowerManager.Instance.ServerStatus(stun, 1f, 0f, 1.5f);
            TowerManager.Instance.ServerFireFx(this, new List<Vector3> { transform.position + Vector3.up * 0.5f });
        }

        // ================================================================ fx (all machines)

        public void PlayFireFx(List<Vector3> pts)
        {
            if (pts == null || pts.Count == 0) return;
            Color accent = Def.Accent;
            bool elite = Tier >= 5;
            switch (Type)
            {
                case TowerType.Archer:
                case TowerType.Sniper:
                case TowerType.Repeater:
                {
                    float w = Type == TowerType.Sniper ? 0.07f : (Type == TowerType.Repeater ? 0.06f : 0.09f);
                    float life = Type == TowerType.Sniper ? 0.25f : 0.1f;
                    foreach (Vector3 p in pts)
                    {
                        Aim(p);
                        Fx.Tracer(Muzzle, p, new Color(accent.r, accent.g, accent.b, 0.95f), w * (elite ? 1.6f : 1f), life);
                    }
                    break;
                }
                case TowerType.Cannon:
                {
                    Aim(pts[0]);
                    float r = Def.Splash * (elite ? 1.8f : 1f) + (Tier - 1) * 0.4f;
                    float time = Mathf.Clamp(Vector3.Distance(Muzzle, pts[0]) / 45f, 0.15f, 0.9f);
                    for (int i = 0; i < pts.Count; i++) Fx.Lob(Muzzle, pts[i], accent, time + i * 0.05f, i == 0 ? r : 3f);
                    break;
                }
                case TowerType.Ballista:
                {
                    foreach (Vector3 p in pts)
                    {
                        Aim(p);
                        Fx.Tracer(Muzzle, p, new Color(accent.r, accent.g, accent.b, 0.9f), elite ? 0.4f : 0.22f, 0.3f);
                    }
                    break;
                }
                case TowerType.Frost:
                {
                    bool freeze = pts.Count > 1 && pts[1].x > 0.5f;
                    Fx.Pulse(pts[0], Range, new Color(0.5f, 0.9f, 1f, freeze ? 0.95f : 0.5f), freeze ? 0.6f : 0.4f, freeze ? 0.4f : 0.18f);
                    break;
                }
                case TowerType.Repulsor:
                {
                    Fx.Pulse(pts[0], Range, new Color(0.85f, 0.5f, 1f, 0.95f), 0.55f, elite ? 0.6f : 0.35f);
                    Fx.Burst(pts[0] + Vector3.up, 2.5f, new Color(0.85f, 0.5f, 1f, 0.35f), 0.4f);
                    break;
                }
            }
        }

        private void Aim(Vector3 p)
        {
            Vector3 d = TD.XZ(p - transform.position);
            if (d.sqrMagnitude > 0.01f) aimDir = d.normalized;
        }

        // ================================================================ visuals

        private void AnimateVisual()
        {
            if (visual == null) return;
            if (head != null && !Disabled && !Hexed)
            {
                Quaternion want = Quaternion.LookRotation(aimDir, Vector3.up);
                head.rotation = Quaternion.Slerp(head.rotation, want, Time.deltaTime * 10f);
            }
            if (spinner != null && !Disabled) spinner.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
            if (orbiters.Count > 0)
            {
                float t = Time.time;
                for (int i = 0; i < orbiters.Count; i++)
                {
                    float a = t * 1.6f + i * Mathf.PI * 2f / orbiters.Count;
                    orbiters[i].localPosition = new Vector3(Mathf.Cos(a) * 1.6f, 3.4f + Mathf.Sin(t * 2f + i) * 0.25f, Mathf.Sin(a) * 1.6f);
                    orbiters[i].Rotate(45f * Time.deltaTime, 90f * Time.deltaTime, 0f);
                }
            }
            if (Time.time - lastHitFlash < 0.12f) visual.localScale = Vector3.one * VisualScale() * 0.95f;
            else visual.localScale = Vector3.one * VisualScale();
        }

        private float VisualScale()
        {
            return Tier >= 5 ? 1.35f : 1f + (Tier - 1) * 0.05f;
        }

        public void BuildVisual()
        {
            if (visual != null) Destroy(visual.gameObject);
            orbiters.Clear();
            head = null;
            spinner = null;

            GameObject root = new GameObject("Visual");
            root.transform.SetParent(transform, false);
            visual = root.transform;
            visual.localScale = Vector3.one * VisualScale();

            bool elite = Tier >= 5 && !Disabled;
            Color bodyC = Disabled ? new Color(0.18f, 0.18f, 0.2f) : TowerDefs.TierBody[Tier];
            Color trimC = Disabled ? new Color(0.12f, 0.12f, 0.12f) : TowerDefs.TierTrim[Tier];
            Color accentC = Disabled ? new Color(0.25f, 0.1f, 0.1f) : Def.Accent;
            Material body = Fx.Mat(bodyC, elite ? 0.6f : 0f);
            Material trim = Fx.Mat(trimC, Tier >= 3 && !Disabled ? 0.8f : 0f);
            Material accent = Fx.Mat(accentC, Disabled ? 0f : (elite ? 3f : 1.4f));

            Fx.Prim(PrimitiveType.Cylinder, visual, new Vector3(0f, 0.25f, 0f), new Vector3(2.0f, 0.25f, 2.0f), trim);
            Fx.Prim(PrimitiveType.Cylinder, visual, new Vector3(0f, 0.55f, 0f), new Vector3(1.7f, 0.08f, 1.7f), accent);
            float columnH = Type == TowerType.Sniper ? 1.8f : 1.2f;
            Fx.Prim(PrimitiveType.Cylinder, visual, new Vector3(0f, 0.6f + columnH, 0f), new Vector3(1.1f, columnH, 1.1f), body);
            float headY = 0.6f + columnH * 2f + 0.3f;

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(visual, false);
            headGo.transform.localPosition = new Vector3(0f, headY, 0f);
            headGo.transform.rotation = Quaternion.LookRotation(aimDir, Vector3.up);
            Transform h = headGo.transform;

            switch (Type)
            {
                case TowerType.Archer:
                    Fx.Prim(PrimitiveType.Cube, h, Vector3.zero, new Vector3(1.2f, 0.7f, 1.2f), body);
                    Fx.Prim(PrimitiveType.Cube, h, new Vector3(0f, 0.1f, 0.5f), new Vector3(1.6f, 0.12f, 0.15f), accent);
                    Fx.Prim(PrimitiveType.Cube, h, new Vector3(0f, 0.1f, 0.7f), new Vector3(0.1f, 0.1f, 1.2f), trim);
                    head = h;
                    break;
                case TowerType.Sniper:
                    Fx.Prim(PrimitiveType.Cube, h, Vector3.zero, new Vector3(0.7f, 0.7f, 0.9f), body);
                    Fx.Prim(PrimitiveType.Cylinder, h, new Vector3(0f, 0.05f, 1.3f), new Vector3(0.16f, 1.2f, 0.16f), trim).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Fx.Prim(PrimitiveType.Sphere, h, new Vector3(0f, 0.45f, 0f), Vector3.one * 0.3f, accent);
                    head = h;
                    break;
                case TowerType.Repeater:
                    Fx.Prim(PrimitiveType.Cube, h, Vector3.zero, new Vector3(1.3f, 0.7f, 1.1f), body);
                    Fx.Prim(PrimitiveType.Cylinder, h, new Vector3(0.3f, 0f, 0.8f), new Vector3(0.18f, 0.5f, 0.18f), accent).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Fx.Prim(PrimitiveType.Cylinder, h, new Vector3(-0.3f, 0f, 0.8f), new Vector3(0.18f, 0.5f, 0.18f), accent).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    if (Tier >= 5) Fx.Prim(PrimitiveType.Cylinder, h, new Vector3(0f, 0.3f, 0.8f), new Vector3(0.18f, 0.5f, 0.18f), accent).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    head = h;
                    break;
                case TowerType.Cannon:
                    Fx.Prim(PrimitiveType.Sphere, h, Vector3.zero, Vector3.one * 1.5f, body);
                    Fx.Prim(PrimitiveType.Cylinder, h, new Vector3(0f, 0.35f, 0.7f), new Vector3(0.6f, 0.6f, 0.6f), trim).transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
                    Fx.Prim(PrimitiveType.Cylinder, h, new Vector3(0f, 0.62f, 1.15f), new Vector3(0.66f, 0.06f, 0.66f), accent).transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
                    head = h;
                    break;
                case TowerType.Ballista:
                    Fx.Prim(PrimitiveType.Cube, h, Vector3.zero, new Vector3(0.6f, 0.4f, 2.0f), body);
                    Fx.Prim(PrimitiveType.Cube, h, new Vector3(0f, 0.1f, 0.6f), new Vector3(2.2f, 0.15f, 0.25f), trim);
                    Fx.Prim(PrimitiveType.Cube, h, new Vector3(0f, 0.3f, 0.3f), new Vector3(0.12f, 0.12f, 2.2f), accent);
                    head = h;
                    break;
                case TowerType.Frost:
                {
                    GameObject c = Fx.Prim(PrimitiveType.Cube, h, new Vector3(0f, 0.4f, 0f), new Vector3(0.9f, 1.7f, 0.9f), accent);
                    c.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                    Fx.Prim(PrimitiveType.Cube, h, new Vector3(0.6f, -0.1f, 0f), new Vector3(0.35f, 0.8f, 0.35f), accent).transform.localRotation = Quaternion.Euler(0f, 45f, 25f);
                    Fx.Prim(PrimitiveType.Cube, h, new Vector3(-0.6f, -0.1f, 0f), new Vector3(0.35f, 0.8f, 0.35f), accent).transform.localRotation = Quaternion.Euler(0f, 45f, -25f);
                    spinner = h;
                    break;
                }
                case TowerType.Repulsor:
                    Fx.Prim(PrimitiveType.Sphere, h, Vector3.zero, new Vector3(1.9f, 1.1f, 1.9f), body);
                    Fx.Prim(PrimitiveType.Cylinder, h, new Vector3(0f, 0.1f, 0f), new Vector3(2.3f, 0.05f, 2.3f), accent);
                    Fx.Prim(PrimitiveType.Sphere, h, new Vector3(0f, 0.55f, 0f), Vector3.one * 0.5f, accent);
                    spinner = h;
                    break;
                case TowerType.Amplifier:
                    Fx.Prim(PrimitiveType.Sphere, h, new Vector3(0f, 0.3f, 0f), Vector3.one * 0.9f, accent);
                    Fx.Prim(PrimitiveType.Cylinder, h, new Vector3(0f, 0.3f, 0f), new Vector3(2.2f, 0.04f, 2.2f), trim);
                    Fx.Prim(PrimitiveType.Cylinder, h, new Vector3(0f, -0.2f, 0f), new Vector3(1.6f, 0.04f, 1.6f), accent);
                    spinner = h;
                    break;
            }

            if (Tier >= 3 && !Disabled)
            {
                // trim bands per tier
                for (int i = 0; i < Tier - 2; i++)
                {
                    Fx.Prim(PrimitiveType.Cylinder, visual, new Vector3(0f, 1.0f + i * 0.5f, 0f), new Vector3(1.18f, 0.05f, 1.18f), trim);
                }
            }

            if (elite)
            {
                Material crystal = Fx.Mat(new Color(1f, 0.5f, 1f), 3.5f);
                for (int i = 0; i < 3; i++)
                {
                    GameObject o = Fx.Prim(PrimitiveType.Cube, visual, Vector3.zero, Vector3.one * 0.35f, crystal);
                    orbiters.Add(o.transform);
                }
                GameObject lg = new GameObject("EliteLight");
                lg.transform.SetParent(visual, false);
                lg.transform.localPosition = new Vector3(0f, headY + 0.6f, 0f);
                Light l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 9f;
                l.intensity = 2f;
                l.color = Color.Lerp(Def.Accent, new Color(1f, 0.5f, 1f), 0.5f);
                l.shadows = LightShadows.None;
            }

            if (Disabled)
            {
                headGo.transform.localRotation = Quaternion.Euler(28f, 0f, 18f);
                head = null;
                spinner = null;
            }

            if (GetComponent<CapsuleCollider>() == null)
            {
                CapsuleCollider col = gameObject.AddComponent<CapsuleCollider>();
                col.radius = 0.9f;
                col.height = 3.8f;
                col.center = new Vector3(0f, 1.9f, 0f);
            }
        }
    }
}
