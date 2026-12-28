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
        Fusepot = 1,
        Tollback = 2,
        SpindleMender = 3,
        Inkheron = 4,
        Totterstack = 5,
        Totterling = 6,
        Rimeling = 7,
        Hollowhorn = 20,
        RimeMother = 21,
        OldCaldera = 22,
        Eclipse = 23
    }

    /// <summary>What happens where a blow lands.</summary>
    internal enum Blow { Club, Bite, Toll, Needle, Ink, Antlers, Ice, Sweep, Tongue, Belly, Slap, Clap }

    /// <summary>One attack: which clip, when it lands, whom it reaches.</summary>
    internal sealed class Move
    {
        public string Clip = "Attack", Swing = "swing";
        public float[] Hits;            // shares of the clip at which it lands
        public Blow Blow;
        public float Range, Arc = 120f; // in front, measured from the middle of the creature
        public float Damage = 1f;       // times the base damage of the mob it replaces
        public float Push = 8f;
        public bool Around;             // hits all around instead of in front
        public string[] Tips;           // bones that show where it lands
    }

    /// <summary>
    /// A MuckTD monster. The game only lends it navigation, health and network sync;
    /// body, animations, attacks, effects and sounds are its own.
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
        public Stuff Stuff;
        public float Height = 2f, Radius = 1f;      // size of the body at Scale 1
        internal float[] StepTimes;                 // when feet touch the ground, for the heavy ones
        internal Move[] Moves = new Move[0];
        internal string Roar;
    }

    public static class Creatures
    {
        public static readonly CreatureDef[] All =
        {
            new CreatureDef { Kind = CreatureKind.Fusepot, Name = "Fusepot", Model = "fusepot", BaseMob = "lil Dave", FromDay = 2, Share = 0.18f, Cap = 14, Stuff = Stuff.Clay, Height = 2.5f, Radius = 0.75f,
                Hp = 32, Speed = 11f, NoMelee = true, StructureDamage = 2.2f, TowerAggro = 11f, Accent = new Color(1f, 0.5f, 0.12f), Intro = "bursts against towers - shoot it early" },
            new CreatureDef { Kind = CreatureKind.Totterstack, Name = "Totterstack", Model = "totterstack", BaseMob = "lil Dave", FromDay = 3, Share = 0.14f, Cap = 10, Stuff = Stuff.Gourd, Height = 4.1f, Radius = 0.8f,
                Hp = 95, Speed = 6.5f, Reach = 3.2f, Accent = new Color(1f, 0.75f, 0.35f), Intro = "falls apart into three when beaten",
                Moves = new[] { new Move { Hits = new[] { 0.58f }, Blow = Blow.Club, Range = 4.6f, Arc = 100f, Swing = "swing_big", Tips = new[] { "ArmCR1" } } } },
            new CreatureDef { Kind = CreatureKind.Tollback, Name = "Tollback", Model = "tollback", BaseMob = "Stone Golem", FromDay = 6, Share = 0.10f, Cap = 6, Stuff = Stuff.Bell, Height = 4f, Radius = 1.4f, StepTimes = new[] { 0.05f, 0.55f },
                Hp = 260, Speed = 4.6f, Defense = 45f, StructureDamage = 2.4f, TowerAggro = 14f, IgnoresPlayers = true, Reach = 3.5f, Accent = new Color(0.45f, 1f, 0.88f), Intro = "armored, ignores you and rings its bell against towers",
                Moves = new[] { new Move { Hits = new[] { 0.56f }, Blow = Blow.Toll, Range = 5.2f, Arc = 130f, Push = 14f, Swing = "swing_big" } } },
            new CreatureDef { Kind = CreatureKind.SpindleMender, Name = "Spindle Mender", Model = "spindle_mender", BaseMob = "Goblin", FromDay = 7, Share = 0.07f, Cap = 4, Stuff = Stuff.Wood, Height = 4.5f, Radius = 0.8f,
                Hp = 110, Speed = 6.2f, Reach = 3.2f, Accent = new Color(0.45f, 1f, 0.5f), Intro = "stitches up the wave around it - kill it first",
                Moves = new[] { new Move { Hits = new[] { 0.35f, 0.48f, 0.62f, 0.75f }, Blow = Blow.Needle, Range = 4.2f, Arc = 80f, Damage = 0.35f, Push = 2.5f, Swing = "stab", Tips = new[] { "ArmUL1", "ArmDR1", "ArmUR1", "ArmDL1" } } } },
            new CreatureDef { Kind = CreatureKind.Inkheron, Name = "Inkheron", Model = "inkheron", BaseMob = "Dave (Lightning)", FromDay = 9, Share = 0.07f, Cap = 4, Stuff = Stuff.Ink, Height = 4.9f, Radius = 0.8f,
                Hp = 120, Speed = 7f, Reach = 18f, Accent = new Color(0.8f, 0.35f, 1f), Intro = "blots out towers so they stop firing",
                Moves = new[] { new Move { Hits = new[] { 0.52f }, Blow = Blow.Ink, Range = 2.4f, Damage = 0.8f, Push = 5f, Swing = "spit", Tips = new[] { "Beak" } } } },
            new CreatureDef { Kind = CreatureKind.Totterling, Name = "Totterling", Model = "totterling", BaseMob = "lil Dave", FromDay = 999, Stuff = Stuff.Gourd, Height = 1.9f, Radius = 0.6f,
                Hp = 26, Speed = 10f, Reach = 2.5f, StructureDamage = 0.5f, Accent = new Color(1f, 0.75f, 0.35f),
                Moves = new[] { new Move { Hits = new[] { 0.5f }, Blow = Blow.Bite, Range = 3.3f, Arc = 100f, Damage = 0.6f, Push = 5f, Tips = new[] { "Body" } } } },
            new CreatureDef { Kind = CreatureKind.Rimeling, Name = "Rimeling", Model = "rimeling", BaseMob = "lil Dave", FromDay = 999, Stuff = Stuff.Ice, Height = 1.8f, Radius = 0.65f,
                Hp = 34, Speed = 12f, Reach = 2.5f, StructureDamage = 0.6f, Accent = new Color(0.55f, 0.95f, 1f),
                Moves = new[] { new Move { Hits = new[] { 0.5f }, Blow = Blow.Bite, Range = 3.3f, Arc = 100f, Damage = 0.7f, Push = 5f, Tips = new[] { "Shell" } } } },

            new CreatureDef { Kind = CreatureKind.Hollowhorn, Name = "Hollowhorn", Model = "hollowhorn", BaseMob = "Gronk", FromDay = 5, Boss = true, Stuff = Stuff.Wood, Height = 8.6f, Radius = 1.7f, StepTimes = new[] { 0.02f, 0.27f, 0.52f, 0.77f }, Roar = "roar_hollowhorn",
                Hp = 900, Speed = 8f, Reach = 6f, Defense = 10f, Accent = new Color(0.45f, 1f, 0.4f), Intro = "its hooves raise roots under every tower around it",
                Moves = new[] {
                    new Move { Hits = new[] { 0.55f }, Blow = Blow.Antlers, Range = 8f, Arc = 90f, Push = 20f, Swing = "swing_big", Tips = new[] { "Head" } },
                    new Move { Clip = "Attack2", Hits = new[] { 0.55f }, Blow = Blow.Antlers, Range = 8.5f, Arc = 170f, Push = 15f, Damage = 0.85f, Swing = "swing_big", Tips = new[] { "Head" } } } },
            new CreatureDef { Kind = CreatureKind.RimeMother, Name = "Rime Mother", Model = "rime_mother", BaseMob = "Gronk", FromDay = 10, Boss = true, Stuff = Stuff.Ice, Height = 7f, Radius = 2.4f, StepTimes = new[] { 0.1f, 0.6f }, Roar = "roar_rime",
                Hp = 1000, Speed = 11f, Reach = 6f, Accent = new Color(0.55f, 0.95f, 1f), Intro = "freezes towers and hatches rimelings",
                Moves = new[] {
                    new Move { Hits = new[] { 0.55f }, Blow = Blow.Ice, Range = 8.5f, Arc = 70f, Push = 9f, Swing = "swing_big", Tips = new[] { "WhipL4", "WhipR4" } },
                    new Move { Clip = "Attack2", Hits = new[] { 0.5f }, Blow = Blow.Sweep, Range = 7f, Around = true, Push = 17f, Damage = 0.8f, Swing = "swing_big" } } },
            new CreatureDef { Kind = CreatureKind.OldCaldera, Name = "Old Caldera", Model = "old_caldera", BaseMob = "Gronk", FromDay = 15, Boss = true, Stuff = Stuff.Rock, Height = 5.8f, Radius = 2.7f, StepTimes = new[] { 0.7f }, Roar = "roar_caldera",
                Hp = 1250, Speed = 7.5f, Scale = 1.05f, Reach = 6.5f, Defense = 25f, Accent = new Color(1f, 0.45f, 0.12f), Intro = "a walking volcano that aims at your towers",
                Moves = new[] {
                    new Move { Hits = new[] { 0.5f }, Blow = Blow.Tongue, Range = 9f, Arc = 50f, Push = -9f, Swing = "tongue", Tips = new[] { "Tongue3" } },
                    new Move { Clip = "Attack2", Hits = new[] { 0.57f }, Blow = Blow.Belly, Range = 7.5f, Around = true, Push = 16f, Swing = "swing_big" } } },
            new CreatureDef { Kind = CreatureKind.Eclipse, Name = "The Eclipse", Model = "eclipse", BaseMob = "Guardian", FromDay = 20, Boss = true, Stuff = Stuff.Void, Height = 10f, Radius = 1.7f, Roar = "roar_eclipse",
                Hp = 1400, Speed = 9f, Reach = 6f, Accent = new Color(1f, 0.62f, 0.25f), Intro = "blinks to the Core and tears the sky open",
                Moves = new[] {
                    new Move { Hits = new[] { 0.48f, 0.62f }, Blow = Blow.Slap, Range = 7.5f, Arc = 100f, Damage = 0.65f, Push = 10f, Swing = "swing_big", Tips = new[] { "HandL0", "HandR0" } },
                    new Move { Clip = "Attack2", Hits = new[] { 0.55f }, Blow = Blow.Clap, Range = 8f, Arc = 110f, Push = 18f, Swing = "swing_big", Tips = new[] { "HandL0", "HandR0" } } } },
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
            t.startAttackDistance = def.NoMelee ? 0f : def.Reach;
            t.maxAttackDistance = 0f;                           // no throwing: that belongs to the base mob's body
            t.startRangedAttackDistance = float.MaxValue;
            t.onlyRangedInRangedPattern = true;
            t.minAttackAngle = Mathf.Max(t.minAttackAngle, def.Boss ? 30f : 25f);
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
                foreach (GameObject prefab in bundle.LoadAllAssets<GameObject>()) prefabs[prefab.name] = prefab;
                Vfx.Load(bundle);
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
        private CreatureBody body;
        private float busyUntil, speed;
        private Vector3 lastPos;
        private bool frozen, own;           // own = our model is there, so nothing of the base mob is used
        private static readonly AccessTools.FieldRef<Mob, bool> attackingField = AccessTools.FieldRefAccess<Mob, bool>("attacking");

        internal CreatureBody Body { get { return body; } }

        /// <summary>Standing still on purpose: appearing or using an ability.</summary>
        public bool Busy { get { return acting || Time.time < td.RootedUntil; } }

        /// <summary>An ability is due: no new swing now, or quick attackers would never get to it.</summary>
        internal bool AbilityDue
        {
            get
            {
                bool timed = Def.Boss || Def.Kind == CreatureKind.SpindleMender || Def.Kind == CreatureKind.Inkheron;
                bool second = Def.Kind == CreatureKind.RimeMother || Def.Kind == CreatureKind.Eclipse;
                return timed && (abilityTimer <= 0f || second && secondTimer <= 0f);
            }
        }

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
            own = Models.Get(def.Model) != null;
            if (!own) return;
            foreach (Renderer r in mob.GetComponentsInChildren<Renderer>(true))
                if (r is MeshRenderer || r is SkinnedMeshRenderer || r is ParticleSystemRenderer || r is TrailRenderer) r.enabled = false;
            foreach (Light l in mob.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (AudioSource a in mob.GetComponentsInChildren<AudioSource>(true)) a.enabled = false;
            // without its animator the base mob makes no attacks, sounds or steps of its own
            if (mob.animator != null) mob.animator.enabled = false;
            mob.footstepFx = null;
            int n = Mathf.Max(1, def.Moves.Length);
            mob.attackAnimations = new AnimationClip[n];
            mob.attackTimes = new float[n];
            mob.nRangedAttacks = 0;
            Animation clips = Models.Get(def.Model).GetComponentInChildren<Animation>(true);
            for (int i = 0; i < n; i++)
            {
                AnimationClip clip = clips != null && def.Moves.Length > 0 ? clips.GetClip(def.Moves[i].Clip) : null;
                mob.attackTimes[i] = clip != null ? clip.length : 1f;
            }
            if (mob.agent != null && def.Reach > 12f) mob.agent.stoppingDistance = def.Reach * 0.7f;
            td.RootedUntil = Time.time + 0.3f;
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
                GameObject model = Instantiate(prefab, transform.position + Vector3.down * offset, transform.rotation);
                model.name = Def.Model;
                model.transform.localScale = Vector3.one * Def.Scale * (Mob.IsBuff() ? 1.3f : 1f);
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
                model.transform.SetParent(transform, true);

                // hit it where it is seen: the base mob's collider has a different size
                CapsuleCollider cap = model.AddComponent<CapsuleCollider>();
                cap.height = Def.Height;
                cap.radius = Def.Radius;
                cap.center = Vector3.up * Def.Height * 0.5f;
                body = model.AddComponent<CreatureBody>();
                body.Setup(Def);
                float seconds = body.Length("Spawn");
                td.RootedUntil = Time.time + seconds * 0.9f;
                PlayAction("Spawn", seconds, 0f);
                if (Def.Roar != null)
                {
                    Vfx.Sound(Def.Roar, transform.position, 1f);
                    Shake(transform.position, 60f, 0.8f);
                    Vfx.GroundHit(Ground(transform.position), Def.Radius * 2.2f, Def.Accent, new Color(0.5f, 0.45f, 0.4f, 0f));
                }
                else Vfx.Wave(Vfx.K.Smoke, transform.position, 7, Def.Radius * 1.6f, Def.Radius * 0.8f, new Color(0.65f, 0.6f, 0.52f, 0.4f), Def.Accent * new Color(1f, 1f, 1f, 0.3f), 0.8f);
            }
            if (Def.Boss)
            {
                yield return null;
                if (BossUI.Instance != null && BossUI.Instance.currentBoss == null) BossUI.Instance.SetBoss(Mob);
            }
        }

        // ================================================================ animation

        public void PlayAction(string clip, float seconds, float fade = 0.1f)
        {
            if (body == null) return;
            if (!body.Has(clip)) clip = "Attack";
            busyUntil = Time.time + seconds;
            body.Show(clip, body.Length(clip) / Mathf.Max(0.1f, seconds), fade, true);
        }

        /// <summary>Replaces Mob.Attack. Runs on every machine; the host picked the move.</summary>
        internal bool OwnAttack(int targetPlayerId, int index)
        {
            if (!own) return false;
            Mob.targetPlayerId = targetPlayerId;
            if (Def.Moves.Length == 0) return true;
            int i = Mathf.Clamp(index, 0, Def.Moves.Length - 1);
            attackingField(Mob) = true;
            if (Mob.agent != null && Mob.agent.isOnNavMesh) Mob.agent.isStopped = true;
            Mob.CancelInvoke("FinishAttacking");
            Mob.Invoke("FinishAttacking", Mob.attackTimes[i]);
            if (body == null) return true;
            PlayAction(Def.Moves[i].Clip, Mob.attackTimes[i]);
            StartCoroutine(Strike(Def.Moves[i], Mob.attackTimes[i]));
            return true;
        }

        /// <summary>Host: seconds until the blow reaches a structure.</summary>
        internal float HitDelay(int index)
        {
            if (!own || Def.Moves.Length == 0) return -1f;
            int i = Mathf.Clamp(index, 0, Def.Moves.Length - 1);
            return Def.Moves[i].Hits[0] * Mob.attackTimes[i] + (Def.Moves[i].Blow == Blow.Ink ? InkSeconds : 0f);
        }

        private const float InkSeconds = 0.4f;

        private IEnumerator Strike(Move move, float seconds)
        {
            float at = 0f;
            for (int h = 0; h < move.Hits.Length; h++)
            {
                float lands = move.Hits[h] * seconds, lead = Mathf.Min(0.16f, lands - at);
                yield return new WaitForSeconds(lands - lead - at);
                if (body == null || td.Frozen) yield break;
                body.Swing(lead + 0.18f);
                Vfx.Sound(move.Swing, transform.position + Vector3.up * Def.Height * 0.5f, Def.Boss ? 0.9f : 0.5f, Def.Boss ? 0.85f : 1f);
                yield return new WaitForSeconds(lead);
                at = lands;
                if (body == null || td.Frozen || Mob.hitable.hp <= 0) yield break;
                Land(move, h);
            }
        }

        private int BaseHit(Move move)
        {
            return Mathf.Max(1, Mathf.RoundToInt(TDMob.BaseDamage(Mob.mobType) * move.Damage));
        }

        private void Land(Move move, int hit)
        {
            float k = transform.lossyScale.y;
            Vector3 at = transform.position, tip = move.Tips != null ? body.Point(move.Tips[hit % move.Tips.Length]) : at + Vector3.up;
            Vector3 ground = Ground(move.Around || move.Tips == null ? at + transform.forward * (move.Around ? 0f : move.Range * 0.6f) : tip);
            Color c = Def.Accent;
            switch (move.Blow)
            {
                case Blow.Ink:
                    Spit(move, tip);
                    return;
                case Blow.Club:
                    Vfx.Wave(Vfx.K.Smoke, ground + Vector3.up * 0.3f, 7, 1.8f, 0.9f, new Color(0.7f, 0.62f, 0.5f, 0.5f), new Color(0.6f, 0.55f, 0.45f, 0.4f), 0.6f);
                    Vfx.Spray(Vfx.K.Chunk, ground, 7, 4f, 0.2f, new Color(0.45f, 0.33f, 0.22f, 0f), new Color(0.6f, 0.5f, 0.38f, 0f), 0.6f, 4f);
                    Vfx.Sound("hit_wood", ground, 0.7f, 0.7f);
                    break;
                case Blow.Bite:
                    Vfx.Spray(Vfx.K.Spark, tip + transform.forward * 0.6f, 6, 5f, 0.08f, c, Color.white, 0.3f, 1f);
                    Vfx.Sound("bite", tip, 0.45f, 1.2f);
                    break;
                case Blow.Toll:
                    Vfx.Ring(ground, 5.5f, new Color(c.r, c.g, c.b, 0.9f), 0.5f);
                    Vfx.Ring(ground + Vector3.up * 0.8f, 3.6f, new Color(1f, 0.85f, 0.5f, 0.8f), 0.7f);
                    Vfx.GroundHit(ground, 2.6f, c, new Color(0.5f, 0.45f, 0.4f, 0f));
                    Vfx.Sound("toll", ground, 0.9f);
                    Shake(ground, 22f, 0.35f);
                    break;
                case Blow.Needle:
                    Vfx.Emit(Vfx.K.Star, tip, Vector3.zero, 1.1f, new Color(0.7f, 1f, 0.7f), 0.14f);
                    Vfx.Spray(Vfx.K.Glow, tip, 4, 3f, 0.16f, c, Color.white, 0.4f, 0.5f);
                    break;
                case Blow.Antlers:
                    Vfx.Wave(Vfx.K.Smoke, ground + Vector3.up * 0.4f, 14, 4.5f, 1.8f, new Color(0.62f, 0.56f, 0.45f, 0.5f), new Color(0.5f, 0.5f, 0.35f, 0.4f), 0.9f, 1.5f);
                    Vfx.Spray(Vfx.K.Leaf, tip, 22, 8f, 0.45f, new Color(0.45f, 0.85f, 0.25f), new Color(1f, 0.6f, 0.75f), 1.6f, 3f, 1.2f);
                    Vfx.Spray(Vfx.K.Chunk, ground, 14, 7f, 0.35f, new Color(0.35f, 0.25f, 0.17f, 0f), new Color(0.5f, 0.42f, 0.3f, 0f), 1f, 8f);
                    Vfx.Sound("hit_wood", tip, 0.9f, 0.55f);
                    Shake(ground, 25f, 0.4f);
                    break;
                case Blow.Ice:
                    foreach (string b in move.Tips) IceHit(Ground(body.Point(b)), 2.6f * k);
                    Vfx.Sound("hit_ice", ground, 0.9f, 0.6f);
                    Vfx.Sound("slam", ground, 0.6f, 1.2f);
                    Shake(ground, 28f, 0.45f);
                    break;
                case Blow.Sweep:
                    Vfx.Ring(ground, move.Range, new Color(c.r, c.g, c.b, 0.9f), 0.45f);
                    Vfx.Wave(Vfx.K.Smoke, ground + Vector3.up * 0.6f, 26, move.Range, 2.2f, new Color(0.8f, 0.94f, 1f, 0.45f), new Color(0.95f, 1f, 1f, 0.3f), 0.8f, 0.8f);
                    Vfx.Wave(Vfx.K.Flake, ground + Vector3.up, 24, move.Range, 0.45f, c, Color.white, 0.9f, 3f);
                    Vfx.Sound("slam", ground, 0.7f, 1.1f);
                    Shake(ground, 28f, 0.45f);
                    break;
                case Blow.Tongue:
                    Vfx.Explosion(tip, 1.7f, c, new Color(1f, 0.25f, 0.05f), 0.5f);
                    Vfx.Spray(Vfx.K.Drop, tip, 12, 6f, 0.4f, new Color(1f, 0.45f, 0.08f), new Color(1f, 0.75f, 0.2f), 0.9f, 4f);
                    Vfx.Sound("splash", tip, 0.8f, 0.7f);
                    break;
                case Blow.Belly:
                    Vfx.GroundHit(ground, move.Range, c, new Color(0.25f, 0.2f, 0.22f, 0f));
                    Vfx.Wave(Vfx.K.Flame, ground + Vector3.up * 0.5f, 20, move.Range * 0.8f, 1.6f, c, new Color(1f, 0.25f, 0.05f), 0.6f, 2f);
                    Vfx.Sound("slam", ground, 1f, 0.8f);
                    Shake(ground, 40f, 0.8f);
                    break;
                case Blow.Slap:
                    Vfx.GroundHit(ground, 3f, c, new Color(0.15f, 0.1f, 0.3f, 0.2f));
                    Vfx.Spray(Vfx.K.Smoke, ground + Vector3.up, 8, 4f, 2f, new Color(0.1f, 0.06f, 0.25f, 0.6f), new Color(0.35f, 0.15f, 0.6f, 0.5f), 0.9f, 2f);
                    Vfx.Sound("slam", ground, 0.8f, 1.15f);
                    Shake(ground, 30f, 0.45f);
                    break;
                case Blow.Clap:
                {
                    Vector3 mid = (body.Point("HandL0") + body.Point("HandR0")) * 0.5f;
                    Vfx.Emit(Vfx.K.Star, mid, Vector3.zero, 11f, new Color(1f, 0.85f, 0.55f), 0.25f);
                    Vfx.Emit(Vfx.K.Glow, mid, Vector3.zero, 9f, new Color(0.7f, 0.35f, 1f, 0.8f), 0.4f);
                    Vfx.Spray(Vfx.K.Spark, mid, 30, 20f, 0.2f, c, new Color(0.75f, 0.45f, 1f), 0.6f, 1f);
                    Vfx.Ring(Ground(mid), move.Range, new Color(0.75f, 0.45f, 1f, 0.95f), 0.4f);
                    Vfx.Sound("clap", mid, 1f);
                    Shake(mid, 40f, 0.7f);
                    break;
                }
            }
            float range = move.Range * (Mob.IsBuff() ? 1.3f : 1f);
            HurtLocalPlayer(at, range, BaseHit(move), move.Push, move.Around ? 360f : move.Arc, transform.forward);
            HurtBuilds(move.Around ? at + Vector3.up : at + Vector3.up + transform.forward * range * 0.5f, move.Around ? range : range * 0.55f, BaseHit(move));
        }

        internal static void IceHit(Vector3 p, float size)
        {
            Vfx.GroundHit(p, size, new Color(0.55f, 0.95f, 1f), new Color(0.6f, 0.85f, 1f, 0.25f));
            for (int i = 0; i < 4; i++)
            {
                Vector2 o = UnityEngine.Random.insideUnitCircle * size * 0.5f;
                Fx.Spike(p + new Vector3(o.x, 0f, o.y), new Color(0.6f, 0.92f, 1f), size * UnityEngine.Random.Range(0.6f, 1.1f), 1.1f);
            }
        }

        private static readonly Color InkDark = new Color(0.10f, 0.05f, 0.22f), InkLight = new Color(0.36f, 0.16f, 0.62f);

        private static void InkSplash(Vector3 p, float size)
        {
            Vfx.Emit(Vfx.K.Splat, p + Vector3.up * 0.25f, Vector3.zero, size * 2f, InkDark, 3.5f);
            Vfx.Spray(Vfx.K.Drop, p + Vector3.up * 0.3f, 14, 6f, 0.35f, InkDark, InkLight, 0.8f, 5f);
            Vfx.Spray(Vfx.K.Glow, p + Vector3.up * 0.5f, 7, 3f, 0.4f, new Color(0.8f, 0.35f, 1f), new Color(0.5f, 0.2f, 1f), 0.5f, 1f);
            Vfx.Sound("splash", p, 0.6f);
        }

        private static void InkTrail(Bolt b, float k)
        {
            if (UnityEngine.Random.value < 60f * Time.deltaTime * Vfx.Share(b.transform.position)) Vfx.Emit(Vfx.K.Drop, b.transform.position, UnityEngine.Random.insideUnitSphere, 0.28f, InkDark, 0.5f);
        }

        /// <summary>A gob of ink aimed at where the target stood; it can be dodged.</summary>
        private void Spit(Move move, Vector3 from)
        {
            Vector3 to = Mob.target != null ? Mob.target.position : transform.position + transform.forward * 12f;
            if (Mob.targetPlayerId < 0 && Mob.target != null) to += Vector3.up * 1.5f;
            Vector3 way = to - from;
            if (TD.XZ(way).magnitude > Def.Reach * 1.35f) to = from + way.normalized * Def.Reach * 1.35f;
            int damage = BaseHit(move);
            float radius = move.Range, push = move.Push;
            Vfx.Spray(Vfx.K.Drop, from, 6, 3f, 0.22f, InkDark, InkLight, 0.5f, 1f);
            Bolt.Throw(from, to, 0.8f, InkSeconds, 0.7f, Fx.Mat(InkDark, 0.6f), InkTrail, p =>
            {
                InkSplash(p, 1.7f);
                HurtLocalPlayer(p, radius, damage, push);
                HurtBuilds(p, radius, damage);
            });
        }

        /// <summary>Host: blows also break what players built themselves, at half strength as in the base game.</summary>
        private static void HurtBuilds(Vector3 p, float radius, int damage)
        {
            if (!TD.IsHost) return;
            HashSet<Hitable> done = new HashSet<Hitable>();
            foreach (Collider c in Physics.OverlapSphere(p, radius))
            {
                if (!c.CompareTag("Build")) continue;
                Hitable h = c.transform.root.GetComponentInChildren<Hitable>();
                if (h != null && done.Add(h)) h.Hit(damage / 2, 0f, 0, c.ClosestPointOnBounds(p), -1);
                if (done.Count >= 3) return;
            }
        }

        private void Update()
        {
            if (Mob == null) return;
            float step = Time.deltaTime > 0f ? (transform.position - lastPos).magnitude / Time.deltaTime : 0f;
            lastPos = transform.position;
            speed = Mathf.Lerp(speed, Mathf.Min(step, 30f), Time.deltaTime * 8f);
            if (body != null)
            {
                if (td.Frozen != frozen)
                {
                    frozen = td.Frozen;
                    body.Freeze(frozen);
                }
                if (Time.time >= busyUntil)
                {
                    if (speed > 0.6f) body.Show("Walk", Mathf.Clamp(speed / Mathf.Max(3f, Def.Speed * 0.8f), 0.6f, 1.8f));
                    else body.Show("Idle", 1f);
                }
            }
            if (TD.IsHost && TD.Playing && !td.Frozen && Mob.hitable != null && Mob.hitable.hp > 0) HostUpdate();
        }

        /// <summary>Leaves the body behind to play its end and burn away.</summary>
        public void Die()
        {
            if (body == null) return;
            CreatureBody left = body;
            body = null;
            left.Die(exploded);
        }

        private void OnDestroy()
        {
            if (body != null) Destroy(body.gameObject);
        }

        // ================================================================ host: abilities

        private void HostUpdate()
        {
            if (Busy) return;
            abilityTimer -= Time.deltaTime;
            secondTimer -= Time.deltaTime;
            if (Mob.IsAttacking()) return;
            switch (Def.Kind)
            {
                case CreatureKind.Fusepot:
                    if (NearSomething(2.6f)) StartCoroutine(Explode());
                    break;
                case CreatureKind.SpindleMender:
                    if (abilityTimer <= 0f)
                    {
                        abilityTimer = 6f;
                        if (WoundedNearby(12f)) StartCoroutine(Heal());
                    }
                    break;
                case CreatureKind.Inkheron:
                    if (abilityTimer <= 0f)
                    {
                        TowerEntity t = Towers(24f, 1).FirstOrDefault();
                        abilityTimer = t != null ? 8f : 1f;
                        if (t != null) StartCoroutine(Hex(new List<TowerEntity> { t }, 5f));
                    }
                    break;
                case CreatureKind.Hollowhorn:
                    if (abilityTimer <= 0f)
                    {
                        abilityTimer = 1f;
                        if (NearSomething(9f)) { abilityTimer = 10f; StartCoroutine(Slam(11f, 1.1f, 14, "Cast", 0f)); }
                    }
                    else if (!halfDone && Mob.hitable.hp < Mob.hitable.maxHp / 2)
                    {
                        halfDone = true;
                        Summon(CreatureKind.SpindleMender, 2, transform.position, 5f);
                        Shout("The Hollowhorn calls its menders!");
                    }
                    break;
                case CreatureKind.RimeMother:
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
                case CreatureKind.OldCaldera:
                    if (abilityTimer <= 0f)
                    {
                        bool enraged = Mob.hitable.hp < Mob.hitable.maxHp * 0.4f;
                        abilityTimer = enraged ? 7f : 11f;
                        StartCoroutine(Meteors(enraged ? 7 : 4));
                    }
                    break;
                case CreatureKind.Eclipse:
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
            yield return Act("Cast", 1.33f);
            yield return new WaitForSeconds(0.65f);
            if (Alive) NetworkSync.Ability(Mob.GetId(), AbilityFx.Heal, transform.position, 12f, 14);
            yield return new WaitForSeconds(0.6f);
            EndAct();
        }

        private IEnumerator Hex(List<TowerEntity> targets, float seconds)
        {
            yield return Act("Cast", Def.Boss ? 1.73f : 1.33f);
            yield return new WaitForSeconds(0.65f);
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
            if (Alive) Summon(CreatureKind.Rimeling, 3 + Mathf.Min(3, TD.Day / 10), transform.position - transform.forward * 3f, 3f);
            yield return new WaitForSeconds(0.7f);
            EndAct();
        }

        private IEnumerator Meteors(int count)
        {
            yield return Act("Cast", 2f + Mathf.Max(0, count - 4) * 0.1f);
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
            yield return new WaitForSeconds(0.75f);         // until the crater goes off
            foreach (Vector3 s in spots)
            {
                NetworkSync.Ability(Mob.GetId(), AbilityFx.Meteor, Ground(s), radius, 150);
                WaveManager.Instance.StartCoroutine(MeteorHit(Ground(s), radius, td.ComputeStructureDamage()));
                yield return new WaitForSeconds(0.18f);
            }
            yield return new WaitForSeconds(0.5f);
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
            yield return Act("Cast", 1.73f);
            yield return new WaitForSeconds(0.7f);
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
                Summon(UnityEngine.Random.value < 0.5f ? CreatureKind.Fusepot : CreatureKind.Inkheron, 2, to, 5f);
            }
            yield return new WaitForSeconds(0.6f);
            EndAct();
        }

        private void HurtStructures(Vector3 p, float radius, float factor)
        {
            HurtStructures(p, radius, Mathf.Max(1, Mathf.RoundToInt(td.ComputeStructureDamage() * factor)), Def.Name);
        }

        private static void HurtStructures(Vector3 p, float radius, int damage, string by = null)
        {
            foreach (int id in TowerManager.Instance.Towers.Where(kv => kv.Value != null && TD.DistXZ(kv.Value.transform.position, p) <= radius + TowerDefs.TowerRadius).Select(kv => kv.Key).ToList())
                TowerManager.Instance.ServerDamageTower(id, damage);
            if (AbilitiesHitCore && TD.DistXZ(CoreManager.Instance.Position, p) <= radius + CoreManager.CoreRadius) CoreManager.Instance.ServerDamage(damage, by);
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
            if (Def.Kind == CreatureKind.Totterstack) WaveManager.Instance.ServerSummon(CreatureKind.Totterling, 3, transform.position, 1.6f);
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
                    if (c == null) break;
                    c.td.RootedUntil = Mathf.Max(c.td.RootedUntil, Time.time + value);
                    c.PlayAction(extra == 1 ? "Cast" : "Attack", value);
                    if (c.body != null) c.body.Swing(value * 0.8f);
                    if (c.Def.Kind == CreatureKind.Fusepot) Vfx.Sound("fuse", pos, 0.7f);
                    else if (c.Def.Kind == CreatureKind.OldCaldera) Vfx.Sound("erupt", pos, 1f);
                    break;
                case AbilityFx.Warn:
                    Fx.Warning(pos, value, accent, extra / 100f);
                    Vfx.Emit(Vfx.K.Mark, pos + Vector3.up * 0.4f, Vector3.zero, value * 2.1f, new Color(accent.r, accent.g, accent.b, 0.8f), extra / 100f, 0f);
                    break;
                case AbilityFx.Explosion:
                {
                    if (c != null) c.exploded = true;
                    Vector3 mid = pos + Vector3.up * 0.8f;
                    Vfx.Explosion(mid, value, new Color(1f, 0.6f, 0.18f), new Color(1f, 0.22f, 0.05f));
                    Vfx.GroundHit(pos, value * 0.8f, new Color(1f, 0.45f, 0.1f), c != null ? new Color(0.7f, 0.36f, 0.22f, 0f) : new Color(0.25f, 0.2f, 0.22f, 0.1f));
                    Vfx.Sound("explode", mid, 1f, c != null ? 1.15f : 0.9f);
                    HurtLocalPlayer(pos, value, extra, 9f);
                    Shake(pos, 30f, 0.5f);
                    break;
                }
                case AbilityFx.Slam:
                case AbilityFx.Nova:
                {
                    bool ice = fx == AbilityFx.Nova;
                    Color stone = ice ? new Color(0.6f, 0.85f, 1f, 0.25f) : new Color(0.38f, 0.27f, 0.18f, 0f);
                    Vfx.GroundHit(pos, value * 0.6f, accent, stone);
                    Vfx.Ring(pos, value, accent, 0.55f);
                    Vfx.Ring(pos + Vector3.up * 0.6f, value * 0.75f, Color.white, 0.4f);
                    Vfx.Wave(ice ? Vfx.K.Flake : Vfx.K.Leaf, pos + Vector3.up, 40, value, 0.55f, ice ? accent : new Color(0.45f, 0.8f, 0.25f), ice ? Color.white : new Color(0.8f, 0.9f, 0.4f), 1.2f, 4f);
                    Color thorn = ice ? new Color(0.6f, 0.92f, 1f) : new Color(0.36f, 0.26f, 0.17f);
                    for (int ring = 0; ring < 3; ring++)
                    {
                        int n = 7 + ring * 5;
                        for (int i = 0; i < n; i++)
                        {
                            float a = (i + UnityEngine.Random.value * 0.6f) / n * Mathf.PI * 2f;
                            Fx.Spike(Ground(pos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * value * (0.35f + 0.28f * ring)), thorn, (ice ? 2.2f : 1.8f) + ring * 0.7f, 1.2f, ring * 0.07f);
                        }
                    }
                    Vfx.Sound(ice ? "freeze" : "roots", pos, 1f);
                    Vfx.Sound("slam", pos, 0.9f);
                    HurtLocalPlayer(pos, value, extra, ice ? 6f : 17f);
                    Shake(pos, 45f, 0.9f);
                    break;
                }
                case AbilityFx.Heal:
                {
                    Vfx.Ring(pos, value, new Color(accent.r, accent.g, accent.b, 0.7f), 0.8f);
                    Vfx.Sound("mend", pos, 0.8f);
                    Vector3 spool = c != null && c.body != null ? c.body.Point("Spool") : pos + Vector3.up * 2f;
                    int threads = 0;
                    foreach (Mob m in WaveMobs(pos, value))
                    {
                        m.hitable.hp = Mathf.Min(m.hitable.maxHp, m.hitable.hp + Mathf.CeilToInt(m.hitable.maxHp * extra / 100f));
                        if (m == mob || ++threads > 12) continue;
                        Vector3 at = m.transform.position + Vector3.up * 1.4f;
                        Fx.Thread(spool, m.transform, 1.4f, accent, 0.7f);
                        Vfx.Spray(Vfx.K.Glow, at, 6, 2f, 0.25f, accent, Color.white, 0.8f, 1.5f, 0.8f);
                        Vfx.Emit(Vfx.K.Star, at, Vector3.zero, 1.6f, new Color(0.7f, 1f, 0.7f), 0.3f);
                    }
                    break;
                }
                case AbilityFx.Hex:
                case AbilityFx.Freeze:
                {
                    TowerEntity t;
                    if (TowerManager.Instance == null || !TowerManager.Instance.Towers.TryGetValue(extra, out t) || t == null) break;
                    if (fx == AbilityFx.Freeze || c == null || c.body == null)
                    {
                        t.Hex(value, fx == AbilityFx.Freeze);
                        break;
                    }
                    Vector3 from = c.body.Point(c.Def.Kind == CreatureKind.Inkheron ? "Beak" : "Head");
                    Vfx.Sound("curse", from, c.Def.Boss ? 1f : 0.7f, c.Def.Boss ? 0.8f : 1f);
                    Bolt.Throw(from, t.transform.position + Vector3.up * 3f, 3f, 0.45f, 0.9f, Fx.Mat(InkDark, 0.6f), InkTrail, p =>
                    {
                        InkSplash(p, 2f);
                        if (t != null) t.Hex(value, false);
                    });
                    break;
                }
                case AbilityFx.Meteor:
                {
                    float seconds = extra / 100f;
                    Fx.Warning(pos, value, accent, seconds);
                    Vfx.Emit(Vfx.K.Mark, pos + Vector3.up * 0.4f, Vector3.zero, value * 2.1f, new Color(1f, 0.4f, 0.1f, 0.8f), seconds, 0f);
                    Vector3 from = c != null && c.body != null ? c.body.Point("Lava") + Vector3.up * 1.5f : pos + new Vector3(14f, 60f, 6f);
                    Vfx.Spray(Vfx.K.Spark, from, 16, 12f, 0.22f, new Color(1f, 0.85f, 0.35f), accent, 0.8f, 9f);
                    Vfx.Emit(Vfx.K.Glow, from, Vector3.zero, 6f, accent, 0.25f);
                    Vfx.Sound("fall", pos, 0.7f);
                    Bolt.Throw(from, pos, 16f + Vector3.Distance(from, pos) * 0.15f, seconds, 2.1f, Fx.Mat(new Color(0.30f, 0.12f, 0.08f), 1.6f), LavaTrail, null);
                    break;
                }
                case AbilityFx.Blink:
                    if (mob == null) break;
                    Tear(mob.transform.position, accent);
                    if (!TD.IsHost && mob.agent != null) mob.agent.Warp(pos);
                    Tear(pos, accent);
                    Vfx.Sound("tear", pos, 1f);
                    break;
            }
        }

        private static void LavaTrail(Bolt b, float k)
        {
            Vector3 p = b.transform.position;
            float share = Vfx.Share(p);
            if (UnityEngine.Random.value < 55f * Time.deltaTime * share) Vfx.Emit(Vfx.K.Flame, p, UnityEngine.Random.insideUnitSphere * 1.5f, 2.2f, new Color(1f, 0.55f, 0.12f), 0.45f);
            if (UnityEngine.Random.value < 26f * Time.deltaTime * share) Vfx.Emit(Vfx.K.Smoke, p, UnityEngine.Random.insideUnitSphere, 2.2f, new Color(0.25f, 0.2f, 0.2f, 0.6f), 1.2f);
        }

        /// <summary>The Eclipse steps through the sky.</summary>
        private static void Tear(Vector3 pos, Color c)
        {
            Vector3 mid = pos + Vector3.up * 4.5f;
            Vfx.Emit(Vfx.K.Star, mid, Vector3.zero, 16f, new Color(1f, 0.85f, 0.6f), 0.35f);
            Vfx.Emit(Vfx.K.Glow, mid, Vector3.zero, 12f, new Color(0.55f, 0.25f, 1f, 0.9f), 0.5f);
            Vfx.Spray(Vfx.K.Smoke, mid, 18, 7f, 3.2f, new Color(0.06f, 0.04f, 0.16f, 0.75f), new Color(0.35f, 0.15f, 0.6f, 0.55f), 1.2f, 0f, 2f);
            Vfx.Spray(Vfx.K.Star, mid, 26, 9f, 0.8f, c, new Color(0.75f, 0.5f, 1f), 0.9f, 0f, 2f);
            Vfx.Ring(pos, 7f, new Color(0.7f, 0.4f, 1f), 0.6f);
        }

        /// <summary>Like vanilla mob hitboxes, every machine reports hits on its own player only.</summary>
        private static void HurtLocalPlayer(Vector3 pos, float radius, int damage, float push, float arc = 360f, Vector3 forward = default(Vector3))
        {
            if (!TD.LocalPlayerAlive) return;
            Vector3 d = PlayerMovement.Instance.transform.position - pos;
            if (new Vector3(d.x, d.y * 0.5f, d.z).magnitude > radius) return;
            if (arc < 360f && TD.XZ(d).magnitude > 1.8f && Vector3.Angle(forward, TD.XZ(d)) > arc * 0.5f) return;
            ClientSend.PlayerHit(damage, TD.MyId, 0f, 0, PlayerMovement.Instance.transform.position);
            PlayerMovement.Instance.grounded = false;
            PlayerMovement.Instance.GetRb().velocity += TD.XZ(d).normalized * push + Vector3.up * Mathf.Abs(push) * 0.6f;
            PlayerMovement.Instance.PushPlayer();
        }

        internal static void Shake(Vector3 pos, float range, float strength)
        {
            if (CameraShaker.Instance == null || PlayerMovement.Instance == null) return;
            float k = 1f - Vector3.Distance(PlayerMovement.Instance.transform.position, pos) / range;
            if (k > 0f) CameraShaker.Instance.StepShake(strength * k);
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
        private static bool Prefix(Mob __instance, int targetPlayerId, int attackAnimationIndex)
        {
            Creature c = __instance.GetComponent<Creature>();
            return c == null || !c.OwnAttack(targetPlayerId, attackAnimationIndex);
        }
    }

    /// <summary>Host: no attack while it appears or uses an ability.</summary>
    [HarmonyPatch(typeof(MobServerEnemy), "TryAttack")]
    internal static class Patch_CreatureTryAttack
    {
        private static bool Prefix(MobServerEnemy __instance)
        {
            Creature c = __instance.GetComponent<Creature>();
            return c == null || !c.Busy && !c.AbilityDue;
        }
    }

    /// <summary>Being hit shows the creature's own material and sound instead of the game's effect.</summary>
    [HarmonyPatch(typeof(Hitable), "SpawnParticles")]
    internal static class Patch_CreatureHit
    {
        private static bool Prefix(Hitable __instance, Vector3 pos, Vector3 dir)
        {
            Creature c = __instance is HitableMob ? __instance.GetComponent<Creature>() : null;
            if (c == null || c.Body == null) return true;
            c.Body.Hit(pos, dir);
            return false;
        }
    }

    [HarmonyPatch(typeof(Hitable), "SpawnDeathParticles")]
    internal static class Patch_CreatureDeathParticles
    {
        private static bool Prefix(Hitable __instance)
        {
            Creature c = __instance is HitableMob ? __instance.GetComponent<Creature>() : null;
            return c == null || c.Body == null;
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
