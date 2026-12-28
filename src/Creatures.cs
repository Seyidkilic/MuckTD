using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace MuckTD
{
    public enum CreatureKind
    {
        None = 0,
        EmberMite = 1,
        SiegeBeetle = 2,
        MossShaman = 3,
        HexWraith = 4,
        Gloop = 5,
        Gloopling = 6,
        Broodling = 7,
        GroveTitan = 20,
        FrostMatriarch = 21,
        ForgeTyrant = 22,
        VoidHerald = 23
    }

    /// <summary>
    /// A MuckTD monster: a vanilla mob (AI, navigation, network sync, player hitboxes) wearing one of our models,
    /// with its own stats and abilities.
    /// </summary>
    public class CreatureDef
    {
        public CreatureKind Kind;
        public string Name, Model, BaseMob, Intro;
        public int FromDay;             // first wave (Muck day) it appears in; bosses: their day
        public float Share;             // share of a wave once unlocked
        public int Cap = 99;            // most per wave
        public int Hp;                  // before day scaling
        public float Speed, Scale = 1f, StructureDamage = 1f, Defense;
        public float Reach = 3f;        // melee reach (surface to surface)
        public float TowerAggro = -1f;  // -1 = config value
        public bool IgnoresPlayers, NoMelee, Boss;
        public Color Accent = Color.white;
    }

    public static class Creatures
    {
        public static readonly CreatureDef[] All =
        {
            new CreatureDef { Kind = CreatureKind.EmberMite, Name = "Ember Mite", Model = "ember_mite", BaseMob = "lil Dave", FromDay = 2, Share = 0.18f, Cap = 14,
                Hp = 32, Speed = 11f, NoMelee = true, StructureDamage = 2.2f, TowerAggro = 11f, Accent = new Color(1f, 0.5f, 0.12f), Intro = "explodes on towers - shoot it early" },
            new CreatureDef { Kind = CreatureKind.Gloop, Name = "Gloop", Model = "gloop", BaseMob = "lil Dave", FromDay = 3, Share = 0.14f, Cap = 10,
                Hp = 95, Speed = 6.5f, Scale = 1.1f, Reach = 3f, Accent = new Color(0.35f, 0.95f, 0.7f), Intro = "splits into three when killed" },
            new CreatureDef { Kind = CreatureKind.SiegeBeetle, Name = "Siege Beetle", Model = "siege_beetle", BaseMob = "Stone Golem", FromDay = 6, Share = 0.10f, Cap = 6,
                Hp = 260, Speed = 4.6f, Defense = 45f, StructureDamage = 2.4f, TowerAggro = 14f, IgnoresPlayers = true, Reach = 3.5f, Accent = new Color(0.8f, 0.85f, 0.95f), Intro = "armored, ignores you and rams towers" },
            new CreatureDef { Kind = CreatureKind.MossShaman, Name = "Moss Shaman", Model = "moss_shaman", BaseMob = "Goblin", FromDay = 7, Share = 0.07f, Cap = 4,
                Hp = 110, Speed = 6.2f, Reach = 3f, Accent = new Color(0.45f, 1f, 0.45f), Intro = "heals the wave around it - kill it first" },
            new CreatureDef { Kind = CreatureKind.HexWraith, Name = "Hex Wraith", Model = "hex_wraith", BaseMob = "Dave (Lightning)", FromDay = 9, Share = 0.07f, Cap = 4,
                Hp = 120, Speed = 7f, Reach = 25f, Accent = new Color(0.8f, 0.35f, 1f), Intro = "curses towers so they stop firing" },
            new CreatureDef { Kind = CreatureKind.Gloopling, Name = "Gloopling", Model = "gloop", BaseMob = "lil Dave", FromDay = 999,
                Hp = 26, Speed = 10f, Scale = 0.5f, Reach = 2.5f, StructureDamage = 0.5f, Accent = new Color(0.35f, 0.95f, 0.7f) },
            new CreatureDef { Kind = CreatureKind.Broodling, Name = "Frost Broodling", Model = "frost_matriarch", BaseMob = "lil Dave", FromDay = 999,
                Hp = 34, Speed = 12f, Scale = 0.24f, Reach = 2.5f, StructureDamage = 0.6f, Accent = new Color(0.55f, 0.95f, 1f) },

            new CreatureDef { Kind = CreatureKind.GroveTitan, Name = "Grove Titan", Model = "grove_titan", BaseMob = "Gronk", FromDay = 5, Boss = true,
                Hp = 900, Speed = 8f, Reach = 6f, Defense = 10f, Accent = new Color(0.45f, 1f, 0.4f), Intro = "its stomp wrecks every tower around it" },
            new CreatureDef { Kind = CreatureKind.FrostMatriarch, Name = "Frost Matriarch", Model = "frost_matriarch", BaseMob = "Gronk", FromDay = 10, Boss = true,
                Hp = 1000, Speed = 11f, Reach = 6f, Accent = new Color(0.55f, 0.95f, 1f), Intro = "freezes towers and hatches broodlings" },
            new CreatureDef { Kind = CreatureKind.ForgeTyrant, Name = "Forge Tyrant", Model = "forge_tyrant", BaseMob = "Gronk", FromDay = 15, Boss = true,
                Hp = 1250, Speed = 7.5f, Scale = 1.05f, Reach = 6.5f, Defense = 25f, Accent = new Color(1f, 0.45f, 0.12f), Intro = "calls molten rock onto your towers" },
            new CreatureDef { Kind = CreatureKind.VoidHerald, Name = "Void Herald", Model = "void_herald", BaseMob = "Guardian", FromDay = 20, Boss = true,
                Hp = 1400, Speed = 9f, Reach = 6f, Accent = new Color(0.7f, 0.3f, 1f), Intro = "blinks to the Core and opens rifts" },
        };

        private static readonly Dictionary<CreatureKind, MobType> types = new Dictionary<CreatureKind, MobType>();

        public static CreatureDef Get(CreatureKind kind)
        {
            foreach (CreatureDef d in All) if (d.Kind == kind) return d;
            return null;
        }

        public static MobType BaseType(CreatureDef def)
        {
            if (def == null || MobSpawner.Instance == null || MobSpawner.Instance.allMobs == null) return null;
            foreach (MobType t in MobSpawner.Instance.allMobs) if (t != null && t.name == def.BaseMob) return t;
            return null;
        }

        /// <summary>The base mob's type with this creature's numbers. Cached; same on host and clients.</summary>
        public static MobType TypeOf(CreatureDef def, MobType source)
        {
            MobType t;
            if (types.TryGetValue(def.Kind, out t) && t != null) return t;
            t = UnityEngine.Object.Instantiate(source);
            t.name = def.Name;
            t.id = source.id;
            t.speed = def.Speed;
            t.defense = def.Defense;
            t.sharpDefense = def.Defense * 0.5f;
            t.boss = def.Boss;
            if (def.Kind != CreatureKind.HexWraith)
            {
                // the base mob's throwing animations belong to its own body, so these only fight in melee
                t.startAttackDistance = def.NoMelee ? 0f : def.Reach;
                t.maxAttackDistance = 0f;
                t.startRangedAttackDistance = float.MaxValue;
                t.onlyRangedInRangedPattern = true;
            }
            t.hideFlags = HideFlags.HideAndDontSave;
            types[def.Kind] = t;
            return t;
        }

        /// <summary>Creatures (not bosses) that can appear in the wave of this day.</summary>
        public static List<CreatureDef> Unlocked(int day)
        {
            return All.Where(d => !d.Boss && day >= d.FromDay && BaseType(d) != null).ToList();
        }

        /// <summary>The boss of a milestone day: 5, 10, 15, 20, then a new pick every five days. Null on other days.</summary>
        public static CreatureDef BossOf(int day)
        {
            if (day <= 0 || day % 5 != 0) return null;
            CreatureDef[] bosses = All.Where(d => d.Boss).OrderBy(d => d.FromDay).ToArray();
            CreatureDef def = bosses[(day / 5 - 1) % bosses.Length];
            return BaseType(def) != null ? def : null;
        }

        public static void ResetState()
        {
            foreach (MobType t in types.Values) if (t != null) UnityEngine.Object.Destroy(t);
            types.Clear();
        }
    }

    /// <summary>Loads the embedded model bundle (built by Art/build_assets.ps1).</summary>
    internal static class Models
    {
        private static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        private static bool attempted;

        public static int Count { get { return prefabs.Count; } }

        public static void Load()
        {
            if (attempted) return;
            attempted = true;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                string res = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("mucktdbundle", StringComparison.Ordinal));
                if (res == null)
                {
                    Plugin.Log.LogError("Model bundle is missing from the DLL; creatures keep the look of their base mob.");
                    return;
                }
                byte[] data;
                using (Stream s = asm.GetManifestResourceStream(res))
                using (MemoryStream m = new MemoryStream())
                {
                    s.CopyTo(m);
                    data = m.ToArray();
                }
                AssetBundle bundle = AssetBundle.LoadFromMemory(data);
                if (bundle == null)
                {
                    Plugin.Log.LogError("Model bundle could not be loaded; creatures keep the look of their base mob.");
                    return;
                }
                foreach (GameObject prefab in bundle.LoadAllAssets<GameObject>())
                {
                    // the bundle's copy of the shader lacks the game's fog variants
                    Shader standard = Shader.Find("Standard");
                    foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.sharedMaterial == null) continue;
                        if (standard != null) r.sharedMaterial.shader = standard;
                        r.sharedMaterial.EnableKeyword("_EMISSION");
                    }
                    prefabs[prefab.name] = prefab;
                }
                bundle.Unload(false);
                Plugin.Log.LogInfo("Loaded " + prefabs.Count + " creature models.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Model bundle: " + e);
            }
        }

        public static GameObject Get(string name)
        {
            GameObject g;
            return prefabs.TryGetValue(name, out g) && g != null ? g : null;
        }
    }

    /// <summary>Turns a spawned base mob into a creature: stats on all machines, model and animations, abilities on the host.</summary>
    public class Creature : MonoBehaviour
    {
        public CreatureDef Def;
        public Mob Mob;

        private TDMob td;
        private GameObject model;
        private Animation clips;
        private string current;
        private float busyUntil, speed;
        private Vector3 lastPos;
        private bool frozen;

        // host
        private float abilityTimer;
        private float secondTimer;
        private bool acting;
        private bool halfDone;
        private bool exploded;

        public static Creature Apply(Mob mob, CreatureKind kind)
        {
            CreatureDef def = Creatures.Get(kind);
            if (mob == null || def == null) return null;
            Creature c = mob.GetComponent<Creature>();
            if (c != null) return c;
            c = mob.gameObject.AddComponent<Creature>();
            c.Setup(mob, def);
            return c;
        }

        private void Setup(Mob mob, CreatureDef def)
        {
            Mob = mob;
            Def = def;
            td = TDMob.GetOrAdd(mob);
            mob.mobType = Creatures.TypeOf(def, mob.mobType);
            if (mob.agent != null) mob.agent.speed = def.Speed;
            td.ResetBaseSpeed();

            HitableMob h = mob.hitable as HitableMob;
            if (h != null)
            {
                bool scaled = h.mob != null;    // HitableMob.Start already multiplied the base HP
                int max = scaled ? (int)(def.Hp * GameManager.instance.MobHpMultiplier() * mob.multiplier * mob.bossMultiplier) : def.Hp;
                float ratio = h.maxHp > 0 ? h.hp / (float)h.maxHp : 1f;
                h.maxHp = max;
                h.hp = Mathf.Max(1, Mathf.RoundToInt(max * ratio));
                h.entityName = def.Name;
            }
            abilityTimer = UnityEngine.Random.Range(3f, 6f);
            secondTimer = UnityEngine.Random.Range(6f, 9f);
            lastPos = transform.position;
            if (Models.Get(def.Model) != null)
            {
                foreach (Renderer r in mob.GetComponentsInChildren<Renderer>(true))
                    if (r is MeshRenderer || r is SkinnedMeshRenderer) r.enabled = false;
                // the base animations drive the attack hitboxes, so they must run although nothing of them is visible
                if (mob.animator != null) mob.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        }

        // one frame after spawning, when Mob.Start has applied the elite size
        private IEnumerator Start()
        {
            yield return null;
            if (Mob == null) yield break;
            GameObject prefab = Models.Get(Def.Model);
            if (prefab != null)
            {
                float offset = Mob.agent != null ? Mob.agent.baseOffset * transform.lossyScale.y : 0f;
                model = Instantiate(prefab, transform.position + Vector3.down * offset, transform.rotation);
                model.name = Def.Model;
                model.transform.localScale = Vector3.one * Def.Scale * (Mob.IsBuff() ? 1.3f : 1f);
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
                Bounds b = new Bounds(model.transform.position, Vector3.zero);
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                model.transform.SetParent(transform, true);
                clips = model.GetComponentInChildren<Animation>();

                // hit it where it is seen: the base mob's collider has a different size
                float s = Mathf.Max(0.01f, model.transform.lossyScale.y);
                CapsuleCollider cap = model.AddComponent<CapsuleCollider>();
                cap.height = b.size.y / s;
                cap.radius = Mathf.Min(b.size.y * 0.35f, Mathf.Min(b.size.x, b.size.z) * 0.45f) / s;
                cap.center = Vector3.up * (b.size.y * 0.5f / s);
                Show("Idle", 1f, 0f);
            }
            if (Def.Boss)
            {
                yield return null;
                if (BossUI.Instance != null && BossUI.Instance.currentBoss == null) BossUI.Instance.SetBoss(Mob);
            }
        }

        // ================================================================ animation

        private void Show(string clip, float rate, float fade = 0.15f, bool restart = false)
        {
            if (clips == null || clips[clip] == null || (clip == current && !restart)) return;
            current = clip;
            AnimationState st = clips[clip];
            st.speed = rate;
            if (restart) st.time = 0f;
            clips.CrossFade(clip, fade);
        }

        public void PlayAction(string clip, float seconds)
        {
            if (clips == null) return;
            if (clips[clip] == null) clip = "Attack";
            AnimationState st = clips[clip];
            if (st == null) return;
            busyUntil = Time.time + seconds;
            Show(clip, st.length / Mathf.Max(0.1f, seconds), 0.1f, true);
        }

        public void OnAttack(int index)
        {
            if (acting || Mob.attackTimes == null || index < 0 || index >= Mob.attackTimes.Length) return;
            PlayAction("Attack", Mathf.Clamp(Mob.attackTimes[index], 0.5f, 2.2f));
        }

        private void Update()
        {
            if (Mob == null) return;
            float step = Time.deltaTime > 0f ? (transform.position - lastPos).magnitude / Time.deltaTime : 0f;
            lastPos = transform.position;
            speed = Mathf.Lerp(speed, Mathf.Min(step, 30f), Time.deltaTime * 8f);
            if (clips != null)
            {
                if (td.Frozen != frozen)
                {
                    frozen = td.Frozen;
                    clips.enabled = !frozen;
                }
                if (Time.time >= busyUntil)
                {
                    if (speed > 0.6f) Show("Walk", Mathf.Clamp(speed / Mathf.Max(3f, Def.Speed * 0.8f), 0.6f, 1.8f));
                    else Show("Idle", 1f);
                }
            }
            if (TD.IsHost && TD.Playing && !td.Frozen && Mob.hitable != null && Mob.hitable.hp > 0) HostUpdate();
        }

        /// <summary>Leaves the model behind to play its death, sink and vanish.</summary>
        public void Die()
        {
            if (model == null) return;
            GameObject body = model;
            model = null;
            body.transform.SetParent(null, true);
            foreach (Collider c in body.GetComponentsInChildren<Collider>()) Destroy(c);
            Vector3 mid = body.transform.position + Vector3.up * Def.Scale;
            Fx.Sparks(mid, Def.Accent, Def.Boss ? 60 : 14, Def.Boss ? 14f : 6f, Def.Boss ? 0.45f : 0.2f);
            if (exploded || clips == null || clips["Death"] == null)
            {
                Destroy(body);
                return;
            }
            clips.enabled = true;
            clips["Death"].speed = 1f;
            clips.CrossFade("Death", 0.08f);
            body.AddComponent<Corpse>().SinkAfter = clips["Death"].length + (Def.Boss ? 3f : 1.2f);
        }

        private void OnDestroy()
        {
            if (model != null) Destroy(model);
        }

        // ================================================================ host: abilities

        private void HostUpdate()
        {
            if (acting) return;
            abilityTimer -= Time.deltaTime;
            secondTimer -= Time.deltaTime;
            switch (Def.Kind)
            {
                case CreatureKind.EmberMite:
                    if (NearSomething(2.6f)) StartCoroutine(Explode());
                    break;
                case CreatureKind.MossShaman:
                    if (abilityTimer <= 0f)
                    {
                        abilityTimer = 6f;
                        if (WoundedNearby(12f)) StartCoroutine(Heal());
                    }
                    break;
                case CreatureKind.HexWraith:
                    if (abilityTimer <= 0f)
                    {
                        TowerEntity t = Towers(24f, 1).FirstOrDefault();
                        abilityTimer = t != null ? 8f : 1f;
                        if (t != null) StartCoroutine(Hex(new List<TowerEntity> { t }, 5f));
                    }
                    break;
                case CreatureKind.GroveTitan:
                    if (abilityTimer <= 0f)
                    {
                        abilityTimer = 1f;
                        if (NearSomething(9f)) { abilityTimer = 10f; StartCoroutine(Slam(11f, 1.1f, 14, "Cast", 0f)); }
                    }
                    else if (!halfDone && Mob.hitable.hp < Mob.hitable.maxHp / 2)
                    {
                        halfDone = true;
                        Summon(CreatureKind.MossShaman, 2, transform.position, 5f);
                        Shout("The Grove Titan calls its shamans!");
                    }
                    break;
                case CreatureKind.FrostMatriarch:
                    if (abilityTimer <= 0f)
                    {
                        abilityTimer = 1f;
                        if (Towers(16f, 1).Count > 0) { abilityTimer = 12f; StartCoroutine(Slam(16f, 0.3f, 8, "Cast", 5f)); }
                    }
                    else if (secondTimer <= 0f)
                    {
                        secondTimer = 13f;
                        StartCoroutine(Hatch());
                    }
                    break;
                case CreatureKind.ForgeTyrant:
                    if (abilityTimer <= 0f)
                    {
                        bool enraged = Mob.hitable.hp < Mob.hitable.maxHp * 0.4f;
                        abilityTimer = enraged ? 7f : 11f;
                        StartCoroutine(Meteors(enraged ? 7 : 4));
                    }
                    break;
                case CreatureKind.VoidHerald:
                    if (abilityTimer <= 0f)
                    {
                        abilityTimer = 9f;
                        StartCoroutine(Blink());
                    }
                    else if (secondTimer <= 0f)
                    {
                        secondTimer = 12f;
                        List<TowerEntity> three = Towers(30f, 3);
                        if (three.Count > 0) StartCoroutine(Hex(three, 6f));
                    }
                    break;
            }
        }

        private bool Alive { get { return this != null && Mob != null && Mob.hitable != null && Mob.hitable.hp > 0 && TD.Playing; } }

        private static bool AbilitiesHitCore { get { return CoreManager.Instance != null && CoreManager.Instance.Exists && !CoreManager.Instance.GameOverTriggered; } }

        private bool NearSomething(float dist)
        {
            Vector3 p = transform.position;
            if (AbilitiesHitCore && TD.DistXZ(p, CoreManager.Instance.Position) < CoreManager.CoreRadius + dist) return true;
            if (Towers(dist + TowerDefs.TowerRadius, 1).Count > 0) return true;
            foreach (PlayerManager pm in GameManager.players.Values)
                if (pm != null && !pm.dead && Vector3.Distance(pm.transform.position, p) < dist) return true;
            return false;
        }

        private List<TowerEntity> Towers(float range, int max)
        {
            List<TowerEntity> list = new List<TowerEntity>();
            if (TowerManager.Instance == null) return list;
            foreach (TowerEntity t in TowerManager.Instance.Towers.Values)
                if (t != null && !t.Disabled && TD.DistXZ(t.transform.position, transform.position) <= range) list.Add(t);
            return list.OrderBy(t => TD.DistXZ(t.transform.position, transform.position)).Take(max).ToList();
        }

        private IEnumerator Act(string clip, float seconds)
        {
            acting = true;
            if (Mob.agent != null && Mob.agent.isOnNavMesh) Mob.agent.isStopped = true;
            NetworkSync.Ability(Mob.GetId(), AbilityFx.Cast, transform.position, seconds, clip == "Cast" ? 1 : 0);
            yield break;
        }

        private void EndAct()
        {
            acting = false;
            if (this != null && Mob != null && Mob.agent != null && Mob.agent.isOnNavMesh) Mob.agent.isStopped = false;
        }

        private IEnumerator Explode()
        {
            yield return Act("Attack", 0.7f);
            yield return new WaitForSeconds(0.65f);
            if (!Alive) yield break;
            const float radius = 4.5f;
            Vector3 p = transform.position;
            HurtStructures(p, radius, 1f);
            NetworkSync.Ability(Mob.GetId(), AbilityFx.Explosion, p, radius, 16);
            TowerManager.Instance.ServerKillMob(Mob);
        }

        private bool WoundedNearby(float radius)
        {
            return WaveMobs(transform.position, radius).Any(m => m != Mob && m.hitable.hp < m.hitable.maxHp * 0.95f);
        }

        private IEnumerator Heal()
        {
            yield return Act("Cast", 1.1f);
            yield return new WaitForSeconds(0.5f);
            if (Alive) NetworkSync.Ability(Mob.GetId(), AbilityFx.Heal, transform.position, 12f, 14);
            yield return new WaitForSeconds(0.6f);
            EndAct();
        }

        private IEnumerator Hex(List<TowerEntity> targets, float seconds)
        {
            yield return Act("Cast", 1.1f);
            yield return new WaitForSeconds(0.5f);
            if (Alive)
                foreach (TowerEntity t in targets)
                    if (t != null) NetworkSync.Ability(Mob.GetId(), AbilityFx.Hex, t.transform.position, seconds, t.Id);
            yield return new WaitForSeconds(0.6f);
            EndAct();
        }

        /// <summary>Area attack around the boss, announced by a ring on the ground.</summary>
        private IEnumerator Slam(float radius, float structureDamage, int playerDamage, string clip, float freezeSeconds)
        {
            yield return Act(clip, 1.7f);
            Vector3 p = transform.position;
            NetworkSync.Ability(Mob.GetId(), AbilityFx.Warn, p, radius, 90);
            yield return new WaitForSeconds(0.95f);
            if (Alive)
            {
                HurtStructures(p, radius, structureDamage);
                if (freezeSeconds > 0f)
                    foreach (TowerEntity t in Towers(radius, 99)) NetworkSync.Ability(Mob.GetId(), AbilityFx.Freeze, t.transform.position, freezeSeconds, t.Id);
                NetworkSync.Ability(Mob.GetId(), freezeSeconds > 0f ? AbilityFx.Nova : AbilityFx.Slam, p, radius, playerDamage);
            }
            yield return new WaitForSeconds(0.7f);
            EndAct();
        }

        private IEnumerator Hatch()
        {
            yield return Act("Cast", 1.4f);
            yield return new WaitForSeconds(0.7f);
            if (Alive) Summon(CreatureKind.Broodling, 3 + Mathf.Min(3, TD.Day / 10), transform.position - transform.forward * 3f, 3f);
            yield return new WaitForSeconds(0.7f);
            EndAct();
        }

        private IEnumerator Meteors(int count)
        {
            yield return Act("Cast", 1.8f);
            List<Vector3> spots = new List<Vector3>();
            List<TowerEntity> towers = Towers(60f, 99).OrderBy(t => UnityEngine.Random.value).ToList();
            foreach (PlayerManager pm in GameManager.players.Values) if (pm != null && !pm.dead && spots.Count < count / 2) spots.Add(pm.transform.position);
            foreach (TowerEntity t in towers) if (spots.Count < count) spots.Add(t.transform.position);
            while (spots.Count < count)
            {
                Vector2 r = UnityEngine.Random.insideUnitCircle * 10f;
                spots.Add((AbilitiesHitCore ? CoreManager.Instance.Position : transform.position) + new Vector3(r.x, 0f, r.y));
            }
            const float radius = 4.5f;
            foreach (Vector3 s in spots)
            {
                NetworkSync.Ability(Mob.GetId(), AbilityFx.Meteor, Ground(s), radius, 150);
                WaveManager.Instance.StartCoroutine(MeteorHit(Ground(s), radius, td.ComputeStructureDamage()));
                yield return new WaitForSeconds(0.18f);
            }
            yield return new WaitForSeconds(0.9f);
            EndAct();
        }

        // runs on the wave manager: the rock still falls when its caller dies
        private static IEnumerator MeteorHit(Vector3 p, float radius, int damage)
        {
            yield return new WaitForSeconds(1.5f);
            if (!TD.Playing) yield break;
            HurtStructures(p, radius, damage);
            NetworkSync.Ability(-1, AbilityFx.Explosion, p, radius, 18);
        }

        private IEnumerator Blink()
        {
            yield return Act("Cast", 1.3f);
            yield return new WaitForSeconds(0.6f);
            if (Alive && AbilitiesHitCore)
            {
                Vector3 from = transform.position, core = CoreManager.Instance.Position;
                float dist = TD.DistXZ(from, core);
                Vector3 dir = TD.XZ(core - from).normalized;
                Vector3 to = from;
                NavMeshHit nh;
                if (dist > 14f && NavMesh.SamplePosition(from + dir * Mathf.Min(18f, dist - 10f), out nh, 12f, NavMesh.AllAreas)) to = nh.position;
                if (to != from)
                {
                    Mob.agent.Warp(to);
                    NetworkSync.Ability(Mob.GetId(), AbilityFx.Blink, to, 0f, 0);
                }
                Summon(UnityEngine.Random.value < 0.5f ? CreatureKind.EmberMite : CreatureKind.HexWraith, 2, to, 5f);
            }
            yield return new WaitForSeconds(0.6f);
            EndAct();
        }

        private void HurtStructures(Vector3 p, float radius, float factor)
        {
            HurtStructures(p, radius, Mathf.Max(1, Mathf.RoundToInt(td.ComputeStructureDamage() * factor)));
        }

        private static void HurtStructures(Vector3 p, float radius, int damage)
        {
            foreach (int id in TowerManager.Instance.Towers.Where(kv => kv.Value != null && TD.DistXZ(kv.Value.transform.position, p) <= radius + TowerDefs.TowerRadius).Select(kv => kv.Key).ToList())
                TowerManager.Instance.ServerDamageTower(id, damage);
            if (AbilitiesHitCore && TD.DistXZ(CoreManager.Instance.Position, p) <= radius + CoreManager.CoreRadius) CoreManager.Instance.ServerDamage(damage);
        }

        private void Summon(CreatureKind kind, int count, Vector3 around, float spread)
        {
            if (WaveManager.Instance != null) WaveManager.Instance.ServerSummon(kind, count, around, spread);
        }

        private static void Shout(string msg)
        {
            UIManager.ShowAlert(msg, new Color(1f, 0.6f, 0.3f), 3.5f);
            NetworkSync.SendAlert(0, msg);
        }

        internal static Vector3 Ground(Vector3 p)
        {
            RaycastHit hit;
            if (GameManager.instance != null && Physics.Raycast(p + Vector3.up * 40f, Vector3.down, out hit, 120f, GameManager.instance.whatIsGround)) return hit.point;
            return p;
        }

        internal static IEnumerable<Mob> WaveMobs(Vector3 p, float radius)
        {
            if (MobManager.Instance == null) yield break;
            foreach (Mob m in MobManager.Instance.mobs.Values.ToList())
            {
                if (m == null || m.hitable == null || m.hitable.hp <= 0) continue;
                TDMob t = m.GetComponent<TDMob>();
                if (t != null && t.IsWaveMob && TD.DistXZ(m.transform.position, p) <= radius) yield return m;
            }
        }

        /// <summary>Host: called when any wave creature dies (not when the Emergency Break purges the wave).</summary>
        public void ServerOnDeath()
        {
            if (Def.Kind == CreatureKind.Gloop) WaveManager.Instance.ServerSummon(CreatureKind.Gloopling, 3, transform.position, 1.6f);
        }

        // ================================================================ effects on every machine

        internal static void PlayAbility(int mobId, AbilityFx fx, Vector3 pos, float value, int extra)
        {
            Mob mob = null;
            if (mobId >= 0 && MobManager.Instance != null) MobManager.Instance.mobs.TryGetValue(mobId, out mob);
            Creature c = mob != null ? mob.GetComponent<Creature>() : null;
            Color accent = c != null ? c.Def.Accent : new Color(1f, 0.45f, 0.12f);
            switch (fx)
            {
                case AbilityFx.Cast:
                    if (c != null) c.PlayAction(extra == 1 ? "Cast" : "Attack", value);
                    break;
                case AbilityFx.Warn:
                    Fx.Warning(pos, value, accent, extra / 100f);
                    break;
                case AbilityFx.Explosion:
                    if (c != null) c.exploded = true;
                    Fx.Burst(pos + Vector3.up * 0.6f, value, new Color(1f, 0.5f, 0.12f, 0.4f), 0.3f);
                    Fx.Sparks(pos + Vector3.up * 0.6f, new Color(1f, 0.55f, 0.15f), 26, 11f, 0.28f);
                    Fx.Pulse(pos + Vector3.up * 0.3f, value * 1.2f, new Color(1f, 0.75f, 0.3f), 0.4f);
                    HurtLocalPlayer(pos, value, extra, 9f);
                    Shake(pos, 30f, 0.5f);
                    break;
                case AbilityFx.Slam:
                case AbilityFx.Nova:
                    Fx.Pulse(pos + Vector3.up * 0.4f, value, accent, 0.5f, 0.8f);
                    Fx.Pulse(pos + Vector3.up * 1.2f, value * 0.8f, Color.white, 0.4f, 0.3f);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * Mathf.PI / 5f;
                        Vector3 p = Ground(pos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * value * 0.7f);
                        Fx.Sparks(p, accent, 7, fx == AbilityFx.Slam ? 9f : 6f, 0.35f);
                        Fx.Spike(p, accent, fx == AbilityFx.Slam ? 2.6f : 3.4f, 0.9f);
                    }
                    HurtLocalPlayer(pos, value, extra, fx == AbilityFx.Slam ? 17f : 6f);
                    Shake(pos, 45f, 0.9f);
                    break;
                case AbilityFx.Heal:
                    Fx.Pulse(pos + Vector3.up * 0.5f, value, accent, 0.7f, 0.5f);
                    foreach (Mob m in WaveMobs(pos, value))
                    {
                        m.hitable.hp = Mathf.Min(m.hitable.maxHp, m.hitable.hp + Mathf.CeilToInt(m.hitable.maxHp * extra / 100f));
                        Fx.Sparks(m.transform.position + Vector3.up * 1.5f, accent, 5, 2.5f, 0.16f);
                    }
                    break;
                case AbilityFx.Hex:
                case AbilityFx.Freeze:
                {
                    TowerEntity t;
                    if (TowerManager.Instance == null || !TowerManager.Instance.Towers.TryGetValue(extra, out t) || t == null) break;
                    t.Hex(value, fx == AbilityFx.Freeze);
                    if (c != null && fx == AbilityFx.Hex) Fx.Tracer(mob.transform.position + Vector3.up * 2.5f, t.transform.position + Vector3.up * 2.5f, accent, 0.35f, 0.5f);
                    break;
                }
                case AbilityFx.Meteor:
                    Fx.Warning(pos, value, accent, extra / 100f);
                    Fx.Meteor(pos, accent, extra / 100f);
                    break;
                case AbilityFx.Blink:
                    if (mob == null) break;
                    Fx.Burst(mob.transform.position + Vector3.up * 3f, 4f, new Color(0.6f, 0.25f, 1f, 0.45f), 0.4f);
                    if (!TD.IsHost && mob.agent != null) mob.agent.Warp(pos);
                    Fx.Burst(pos + Vector3.up * 3f, 5f, new Color(0.6f, 0.25f, 1f, 0.45f), 0.5f);
                    Fx.Sparks(pos + Vector3.up * 3f, accent, 40, 10f, 0.35f);
                    break;
            }
        }

        /// <summary>Like vanilla mob hitboxes, every machine reports hits on its own player only.</summary>
        private static void HurtLocalPlayer(Vector3 pos, float radius, int damage, float push)
        {
            if (!TD.LocalPlayerAlive) return;
            Vector3 d = PlayerMovement.Instance.transform.position - pos;
            if (new Vector3(d.x, d.y * 0.5f, d.z).magnitude > radius) return;
            ClientSend.PlayerHit(damage, TD.MyId, 0f, 0, PlayerMovement.Instance.transform.position);
            PlayerMovement.Instance.grounded = false;
            PlayerMovement.Instance.GetRb().velocity += TD.XZ(d).normalized * push + Vector3.up * push * 0.7f;
            PlayerMovement.Instance.PushPlayer();
        }

        private static void Shake(Vector3 pos, float range, float strength)
        {
            if (CameraShaker.Instance == null || PlayerMovement.Instance == null) return;
            float k = 1f - Vector3.Distance(PlayerMovement.Instance.transform.position, pos) / range;
            if (k > 0f) CameraShaker.Instance.StepShake(strength * k);
        }

        private sealed class Corpse : MonoBehaviour
        {
            public float SinkAfter;
            private float age;

            private void Update()
            {
                age += Time.deltaTime;
                if (age < SinkAfter) return;
                transform.position += Vector3.down * (2f * Time.deltaTime);
                if (age > SinkAfter + 2.5f) Destroy(gameObject);
            }
        }
    }

    public enum AbilityFx
    {
        Cast = 0,       // value = seconds, extra 1 = Cast clip
        Warn = 1,       // value = radius, extra = seconds * 100
        Explosion = 2,  // value = radius, extra = player damage
        Slam = 3,
        Nova = 4,
        Heal = 5,       // extra = percent
        Hex = 6,        // value = seconds, extra = tower id
        Freeze = 7,
        Meteor = 8,     // like Warn
        Blink = 9
    }

    [HarmonyPatch(typeof(Mob), nameof(Mob.Attack))]
    internal static class Patch_CreatureAttack
    {
        private static void Postfix(Mob __instance, int attackAnimationIndex)
        {
            Creature c = __instance.GetComponent<Creature>();
            if (c != null) c.OnAttack(attackAnimationIndex);
        }
    }

    [HarmonyPatch(typeof(HitableMob), nameof(HitableMob.OnKill))]
    internal static class Patch_CreatureKill
    {
        private static void Prefix(HitableMob __instance)
        {
            Creature c = __instance.GetComponent<Creature>();
            if (c == null) return;
            try
            {
                if (TD.IsHost && WaveManager.Instance != null && WaveManager.Instance.IsAliveWaveMob(__instance.GetId())) c.ServerOnDeath();
                c.Die();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Creature death: " + e.Message);
            }
        }
    }

    /// <summary>The hidden base body must not fall out of the model as an invisible ragdoll.</summary>
    [HarmonyPatch(typeof(TestRagdoll), nameof(TestRagdoll.MakeRagdoll))]
    internal static class Patch_CreatureRagdoll
    {
        private static bool Prefix(TestRagdoll __instance)
        {
            Creature c = __instance.GetComponent<Creature>();
            return c == null || Models.Get(c.Def.Model) == null;
        }
    }
}
