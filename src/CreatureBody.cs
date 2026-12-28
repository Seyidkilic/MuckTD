using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using K = MuckTD.Vfx.K;

namespace MuckTD
{
    /// <summary>What a creature is made of: decides splinters and sound when it is hit.</summary>
    public enum Stuff { Clay, Bell, Wood, Ink, Gourd, Ice, Rock, Void }

    /// <summary>
    /// The visible creature: animations, body effects, weapon trails, hit flash, and the burning away at the end.
    /// Lives on the model, so it goes on by itself after the mob is gone.
    /// </summary>
    internal sealed class CreatureBody : MonoBehaviour
    {
        private sealed class Emitter
        {
            public K Kind;
            public Transform Bone;
            public Vector3 Offset, Velocity;
            public float Rate, Size, Life, Jitter, Spread, Waiting;
            public Color A, B;
            public string During;       // only while this clip plays; "-Walk" = not while it plays
        }

        private static readonly int FlashId = Shader.PropertyToID("_Flash"), DissolveId = Shader.PropertyToID("_Dissolve"), GlowId = Shader.PropertyToID("_Glow"),
            EdgeId = Shader.PropertyToID("_EdgeColor"), RimId = Shader.PropertyToID("_Rim"), TintId = Shader.PropertyToID("_Tint"), GrainId = Shader.PropertyToID("_Grain"), FlashColorId = Shader.PropertyToID("_FlashColor");

        public CreatureDef Def;
        public string Current { get; private set; }

        private readonly List<Emitter> emitters = new List<Emitter>();
        private readonly List<TrailRenderer> trails = new List<TrailRenderer>();
        private readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        private Animation clips;
        private SkinnedMeshRenderer skin;
        private MaterialPropertyBlock block;
        private Transform inner;
        private Quaternion innerRotation;
        private Vector3 innerPosition;
        private Light lamp;
        private float flash, dissolve, dissolveTarget, dissolveSpeed, glow = 1.4f, trailsUntil, scale = 1f;
        private float lean, leanSpeed;      // hit reaction, a damped spring
        private Vector3 leanAxis = Vector3.right;
        private float lastStep, deadFor = -1f, deathLength;
        private Color tint = Color.white;
        private bool shown;
        private float nextShadow;

        // ================================================================ setup

        /// <summary>Model coordinates as in the Blender files (x left, -y forward, z up).</summary>
        private static Vector3 P(float x, float y, float z)
        {
            return new Vector3(-x, z, -y);
        }

        public void Setup(CreatureDef def)
        {
            Def = def;
            scale = transform.lossyScale.y;
            clips = GetComponentInChildren<Animation>();
            skin = GetComponentInChildren<SkinnedMeshRenderer>();
            inner = clips != null ? clips.transform : transform;
            innerRotation = inner.localRotation;
            innerPosition = inner.localPosition;
            block = new MaterialPropertyBlock();
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            if (clips != null) clips.cullingType = AnimationCullingType.BasedOnRenderers;
            Shadow();
            if (def.Kind == CreatureKind.Totterling)
            {
                Color[] coats = { Color.white, new Color(0.35f, 1.15f, 1.5f), new Color(1.1f, 1.6f, 0.45f) };
                tint = coats[UnityEngine.Random.Range(0, coats.Length)];
            }
            Dress();
            dissolve = 1f;
            Dissolve(0f, 0.55f);
        }

        /// <summary>Place on a bone, given in the coordinates of the model at rest.</summary>
        private Transform Bone(string name, Vector3 at, out Vector3 offset)
        {
            offset = Vector3.zero;
            Transform b;
            if (!bones.TryGetValue(name, out b))
            {
                Plugin.Log.LogWarning(Def.Name + " has no bone " + name);
                return transform;
            }
            int i = skin != null ? Array.IndexOf(skin.bones, b) : -1;
            if (i >= 0) offset = skin.sharedMesh.bindposes[i].MultiplyPoint3x4(skin.transform.InverseTransformPoint(transform.TransformPoint(at)));
            return b;
        }

        private void Add(K kind, string bone, Vector3 at, float rate, float size, Color a, Color b, Vector3 velocity, float life, float jitter = 0.1f, float spread = 0.3f, string during = null)
        {
            Vector3 offset;
            Transform t = Bone(bone, at, out offset);
            emitters.Add(new Emitter { Kind = kind, Bone = t, Offset = offset, Rate = rate, Size = size, A = a, B = b, Velocity = velocity, Life = life, Jitter = jitter, Spread = spread, During = during, Waiting = UnityEngine.Random.value });
        }

        private void Trail(string bone, Vector3 at, float width, Color c, float seconds = 0.22f)
        {
            Vector3 offset;
            Transform t = Bone(bone, at, out offset);
            trails.Add(Vfx.Trail(t, offset, width * scale, c, seconds));
        }

        private void Lamp(string bone, Vector3 at, float range, float intensity)
        {
            Vector3 offset;
            Transform t = Bone(bone, at, out offset);
            GameObject go = new GameObject("Lamp");
            go.transform.SetParent(t, false);
            go.transform.localPosition = offset;
            lamp = go.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = Def.Accent;
            lamp.range = range;
            lamp.intensity = intensity;
            lamp.shadows = LightShadows.None;
            lamp.renderMode = LightRenderMode.Auto;
        }

        public Vector3 Point(string bone)
        {
            Transform t;
            return bones.TryGetValue(bone, out t) && t != null ? t.position : transform.position + Vector3.up * 2f;
        }

        private static Color C(float r, float g, float b, float a = 1f)
        {
            return new Color(r, g, b, a);
        }

        private void Dress()
        {
            Color fire = C(1f, 0.5f, 0.12f), hot = C(1f, 0.85f, 0.35f), soot = C(0.16f, 0.14f, 0.17f, 0.5f);
            Vector3 up = Vector3.up;
            switch (Def.Kind)
            {
                case CreatureKind.Fusepot:
                    Add(K.Flame, "Fuse2", P(0, 1.55f, 2.28f), 16, 0.42f, hot, fire, up * 1.5f, 0.42f, 0.05f);
                    Add(K.Spark, "Fuse2", P(0, 1.55f, 2.28f), 9, 0.07f, hot, fire, up * 2.2f, 0.45f, 0.03f, 2.2f);
                    Add(K.Smoke, "Fuse2", P(0, 1.55f, 2.35f), 3, 0.5f, soot, soot, up * 1.2f, 0.9f);
                    Add(K.Flame, "Flame", P(0, 0, 1.85f), 7, 0.6f, fire, C(1f, 0.25f, 0.05f), up * 1.4f, 0.4f, 0.22f);
                    break;
                case CreatureKind.Totterstack:
                    Add(K.Leaf, "Leaf1", P(0, 0, 3.5f), 1.2f, 0.22f, C(0.5f, 0.85f, 0.3f), C(0.8f, 0.9f, 0.3f), up * 0.6f, 1.3f, 0.2f, 0.8f);
                    Add(K.Smoke, "Root", P(0, 0, 0.15f), 6, 0.45f, C(0.7f, 0.62f, 0.5f, 0.35f), C(0.6f, 0.55f, 0.45f, 0.3f), up * 0.5f, 0.6f, 0.3f, 0.5f, "Walk");
                    Trail("ArmCR1", P(-0.78f, -0.74f, 3.8f), 0.45f, C(1f, 0.9f, 0.55f, 0.75f));
                    break;
                case CreatureKind.Totterling:
                    Add(K.Leaf, "Leaf1", P(0, 0, 1.6f), 0.8f, 0.16f, C(0.5f, 0.85f, 0.3f), C(0.8f, 0.9f, 0.3f), up * 0.5f, 1.0f, 0.15f, 0.7f);
                    break;
                case CreatureKind.Tollback:
                    Add(K.Glow, "Bell", P(0, 0, 2.6f), 7, 0.16f, C(0.45f, 1f, 0.88f), C(0.3f, 0.8f, 1f), up * 0.9f, 1.4f, 1.35f);
                    Add(K.Smoke, "Head", P(0, -2.15f, 1.1f), 1.6f, 0.5f, C(0.85f, 0.9f, 0.95f, 0.35f), C(0.85f, 0.9f, 0.95f, 0.25f), up * 0.3f, 0.8f, 0.1f, 0.5f);
                    break;
                case CreatureKind.SpindleMender:
                    Add(K.Glow, "Spool", P(0, 0, 1.9f), 12, 0.17f, C(0.5f, 1f, 0.5f), C(0.8f, 1f, 0.6f), up * 0.8f, 1.1f, 0.85f);
                    Add(K.Star, "ArmUL1", P(1.35f, -1.75f, 2.55f), 2.5f, 0.45f, C(0.7f, 1f, 0.7f), Color.white, Vector3.zero, 0.3f, 0.02f, 0f);
                    Add(K.Star, "ArmUR1", P(-1.35f, -1.75f, 2.55f), 2.5f, 0.45f, C(0.7f, 1f, 0.7f), Color.white, Vector3.zero, 0.3f, 0.02f, 0f);
                    foreach (int s in new[] { 1, -1 })
                    {
                        Trail(s > 0 ? "ArmUL1" : "ArmUR1", P(s * 1.35f, -1.75f, 2.55f), 0.16f, C(0.55f, 1f, 0.6f, 0.9f), 0.45f);
                        Trail(s > 0 ? "ArmDL1" : "ArmDR1", P(s * 0.85f, -1.6f, 1.4f), 0.16f, C(0.55f, 1f, 0.6f, 0.9f), 0.45f);
                    }
                    break;
                case CreatureKind.Inkheron:
                    Add(K.Drop, "Beak", P(0, -2.2f, 3.85f), 4, 0.16f, C(0.14f, 0.07f, 0.28f), C(0.25f, 0.10f, 0.45f), Vector3.zero, 0.7f, 0.03f, 0.3f);
                    Add(K.Drop, "Tail1", P(0, 1.6f, 2.0f), 5, 0.15f, C(0.14f, 0.07f, 0.28f), C(0.25f, 0.10f, 0.45f), Vector3.zero, 0.6f, 0.3f, 0.4f);
                    Add(K.Smoke, "Body", P(0, 0.4f, 2.1f), 5, 0.9f, C(0.12f, 0.06f, 0.25f, 0.4f), C(0.3f, 0.12f, 0.5f, 0.35f), Vector3.down * 0.4f, 1.0f, 0.4f);
                    Add(K.Glow, "Head", P(0, -0.9f, 4.6f), 4, 0.14f, C(0.8f, 0.35f, 1f), C(0.95f, 0.7f, 1f), up * 0.7f, 0.9f, 0.3f);
                    Trail("Beak", P(0, -2.2f, 3.87f), 0.42f, C(0.7f, 0.3f, 1f, 0.9f), 0.3f);
                    break;
                case CreatureKind.Rimeling:
                    Add(K.Flake, "Shell", P(0, 0.2f, 1.2f), 2.2f, 0.18f, C(0.7f, 0.95f, 1f), Color.white, up * 0.2f, 0.9f, 0.5f);
                    break;
                case CreatureKind.Hollowhorn:
                    foreach (string l in new[] { "LampL0", "LampL1", "LampR0", "LampR1" })
                    {
                        float s = l[4] == 'L' ? 1f : -1f;
                        bool far = l[5] == '1';
                        Vector3 at = far ? P(s * 3.45f, -2.95f, 8.7f) : P(s * 2.1f, -2.75f, 8.3f);
                        Add(K.Glow, l, at, 5, 0.75f, C(1f, 0.8f, 0.4f, 0.5f), C(1f, 0.7f, 0.3f, 0.4f), Vector3.zero, 0.5f, 0.05f, 0f);
                        Add(K.Glow, l, at, 2.5f, 0.13f, C(1f, 0.95f, 0.5f), C(0.7f, 1f, 0.5f), up * 0.3f, 1.8f, 0.9f, 0.9f);
                    }
                    Add(K.Glow, "Heart", P(0, -0.75f, 4.1f), 10, 1.6f, C(0.4f, 1f, 0.35f, 0.5f), C(0.6f, 1f, 0.45f, 0.4f), Vector3.zero, 0.5f, 0.15f, 0.1f);
                    Add(K.Glow, "Heart", P(0, -0.75f, 4.1f), 8, 0.2f, C(0.5f, 1f, 0.4f), C(0.9f, 1f, 0.6f), up * 1.1f, 1.4f, 0.8f, 0.8f);
                    Add(K.Leaf, "Head", P(0, -2.6f, 9.6f), 5, 0.34f, C(0.55f, 0.85f, 0.25f), C(1f, 0.6f, 0.75f), Vector3.down * 0.3f, 2.6f, 2.6f, 0.7f);
                    foreach (int s in new[] { 1, -1 }) Trail("Head", P(s * 3.35f, -3.1f, 10.7f), 1.1f, C(0.6f, 1f, 0.4f, 0.7f), 0.35f);
                    Lamp("Heart", P(0, -0.75f, 4.1f), 17f, 2.2f);
                    break;
                case CreatureKind.RimeMother:
                    Add(K.Smoke, "Root", P(0, -0.3f, 0.4f), 9, 2.4f, C(0.75f, 0.9f, 1f, 0.28f), C(0.9f, 0.97f, 1f, 0.22f), up * 0.15f, 1.8f, 2.6f, 0.5f);
                    Add(K.Flake, "Shell", P(0, 1.2f, 5.2f), 14, 0.30f, C(0.7f, 0.95f, 1f), Color.white, Vector3.down * 0.5f, 2.0f, 2.6f, 0.8f);
                    Add(K.Star, "Shell", P(0, 1.2f, 5.4f), 3, 1.0f, C(0.6f, 0.95f, 1f), Color.white, Vector3.zero, 0.35f, 1.9f, 0f);
                    Add(K.Smoke, "Beak", P(0, -2.9f, 1.5f), 3, 0.9f, C(0.85f, 0.97f, 1f, 0.4f), C(0.85f, 0.97f, 1f, 0.3f), Vector3.down * 0.2f, 0.9f, 0.1f, 0.6f);
                    Trail("WhipL4", P(1.1f, -5.5f, 2.9f), 0.9f, C(0.5f, 0.95f, 1f, 0.85f), 0.32f);
                    Trail("WhipR4", P(-1.1f, -5.5f, 2.9f), 0.9f, C(0.5f, 0.95f, 1f, 0.85f), 0.32f);
                    Lamp("Shell", P(0, 0, 3.6f), 16f, 1.7f);
                    break;
                case CreatureKind.OldCaldera:
                    Add(K.Smoke, "Lava", P(0, 1.55f, 6.5f), 7, 2.4f, C(0.20f, 0.17f, 0.19f, 0.6f), C(0.38f, 0.30f, 0.30f, 0.5f), up * 2.6f, 2.4f, 0.4f, 0.5f);
                    Add(K.Flame, "Lava", P(0, 1.55f, 6.2f), 14, 1.2f, C(1f, 0.65f, 0.15f), C(1f, 0.25f, 0.05f), up * 2.2f, 0.6f, 0.4f);
                    Add(K.Spark, "Lava", P(0, 1.55f, 6.3f), 10, 0.13f, hot, fire, up * 7f, 1.1f, 0.35f, 2.4f);
                    Add(K.Spark, "Lava", P(0, 1.55f, 6.4f), 90, 0.22f, hot, fire, up * 15f, 1.3f, 0.4f, 4.5f, "Cast");
                    Add(K.Smoke, "Lava", P(0, 1.55f, 6.6f), 14, 3.4f, C(0.16f, 0.13f, 0.15f, 0.75f), C(0.42f, 0.25f, 0.2f, 0.6f), up * 6f, 2.2f, 0.5f, 1.2f, "Cast");
                    Add(K.Drop, "Jaw", P(0, -3.0f, 2.3f), 3, 0.24f, C(1f, 0.45f, 0.08f), C(1f, 0.7f, 0.2f), Vector3.zero, 0.7f, 0.8f, 0.2f);
                    Add(K.Smoke, "Root", P(0, 0.2f, 0.3f), 4, 1.4f, C(0.35f, 0.3f, 0.3f, 0.3f), C(0.5f, 0.42f, 0.4f, 0.25f), up * 0.6f, 1.2f, 2.4f, 0.4f);
                    Trail("Tongue3", P(0, -3.3f, 2.46f), 1.1f, C(1f, 0.45f, 0.1f, 0.9f), 0.25f);
                    Lamp("Lava", P(0, 1.55f, 6.8f), 20f, 2.4f);
                    break;
                case CreatureKind.Eclipse:
                    Add(K.Flame, "Corona", P(0, 0.05f, 7.55f), 26, 1.1f, C(1f, 0.72f, 0.3f), C(1f, 0.4f, 0.1f), up * 0.8f, 0.7f, 1.35f, 0.5f);
                    Add(K.Smoke, "Body", P(0, 0, 1.6f), 9, 2.0f, C(0.07f, 0.05f, 0.16f, 0.6f), C(0.25f, 0.12f, 0.45f, 0.45f), Vector3.down * 0.7f, 1.5f, 1.2f, 0.5f);
                    Add(K.Star, "Body", P(0, 0, 3.2f), 10, 0.5f, C(1f, 0.95f, 0.8f), C(0.7f, 0.5f, 1f), Vector3.down * 0.6f, 0.9f, 2.0f, 0.4f);
                    foreach (string n in new[] { "L", "R" })
                    {
                        float s = n == "L" ? 1f : -1f;
                        Add(K.Smoke, "Hand" + n + "0", P(s * 2.75f, -1.2f, 4.9f), 5, 0.9f, C(0.35f, 0.15f, 0.65f, 0.45f), C(0.1f, 0.06f, 0.25f, 0.5f), up * 0.3f, 0.8f, 0.2f);
                        Trail("Tips" + n + "0", P(s * 2.75f, -3.9f, 4.7f), 1.5f, C(0.65f, 0.35f, 1f, 0.8f), 0.32f);
                    }
                    Lamp("Head", P(0, -1.2f, 7.6f), 18f, 2.0f);
                    break;
            }
        }

        // ================================================================ animation

        public bool Has(string clip)
        {
            return clips != null && clips[clip] != null;
        }

        public float Length(string clip)
        {
            return Has(clip) ? clips[clip].length : 0f;
        }

        public void Show(string clip, float rate, float fade = 0.15f, bool restart = false)
        {
            if (!Has(clip)) return;
            AnimationState st = clips[clip];
            st.speed = rate;
            if (clip == Current && !restart) return;
            Current = clip;
            if (restart) st.time = 0f;
            clips.CrossFade(clip, fade);
            lastStep = 0f;
        }

        public void Freeze(bool frozen)
        {
            if (clips != null) clips.enabled = !frozen;
        }

        public void Swing(float seconds)
        {
            trailsUntil = Time.time + seconds;
        }

        private void Dissolve(float to, float seconds)
        {
            dissolveTarget = to;
            dissolveSpeed = 1f / Mathf.Max(0.05f, seconds);
        }

        // ================================================================ hits and death

        /// <summary>White flash, a jolt away from the attacker, splinters of its own material.</summary>
        public void Hit(Vector3 pos, Vector3 towardsAttacker)
        {
            flash = 1f;
            Vector3 away = -TD.XZ(towardsAttacker).normalized;
            if (away.sqrMagnitude > 0.1f)
            {
                leanAxis = Vector3.Cross(Vector3.up, away);
                leanSpeed += Def.Boss ? 28f : 190f;
            }
            Splinters(pos, 1f);
        }

        public void Splinters(Vector3 pos, float k)
        {
            Color dark, light;
            string sound;
            K extra = K.Spark;
            switch (Def.Stuff)
            {
                case Stuff.Clay: dark = C(0.5f, 0.24f, 0.15f, 0f); light = C(0.85f, 0.45f, 0.28f, 0f); sound = "hit_clay"; break;
                case Stuff.Bell: dark = C(0.45f, 0.3f, 0.14f, 0f); light = C(1f, 0.75f, 0.3f, 0.15f); sound = "hit_bell"; break;
                case Stuff.Wood: dark = C(0.32f, 0.21f, 0.14f, 0f); light = C(0.6f, 0.42f, 0.26f, 0f); sound = "hit_wood"; break;
                case Stuff.Ink: dark = C(0.12f, 0.07f, 0.24f, 1f); light = C(0.34f, 0.18f, 0.58f, 1f); sound = "hit_ink"; extra = K.Drop; break;
                case Stuff.Gourd: dark = C(0.75f, 0.3f, 0.25f, 0f); light = C(1f, 0.75f, 0.4f, 0f); sound = "hit_gourd"; break;
                case Stuff.Ice: dark = C(0.4f, 0.65f, 0.95f, 0.1f); light = C(0.8f, 0.97f, 1f, 0.35f); sound = "hit_ice"; extra = K.Flake; break;
                case Stuff.Rock: dark = C(0.2f, 0.18f, 0.22f, 0f); light = C(1f, 0.4f, 0.08f, 1f); sound = "hit_rock"; break;
                default: dark = C(0.12f, 0.08f, 0.26f, 0.1f); light = C(0.6f, 0.35f, 1f, 0.9f); sound = "hit_void"; extra = K.Star; break;
            }
            Color shine = Color.Lerp(Def.Accent, Color.white, 0.35f);
            Vfx.Spray(K.Chunk, pos, (int)(6 * k), 4.5f, 0.24f, dark, light, 0.7f, 2.5f);
            Vfx.Spray(extra, pos, (int)(7 * k), extra == K.Spark ? 8f : 4f, extra == K.Spark ? 0.10f : (extra == K.Star ? 0.5f : 0.26f), extra == K.Drop ? dark : shine, extra == K.Drop ? light : Color.white, 0.4f, 1.5f);
            if (Vfx.Share(pos) > 0f) Vfx.Emit(K.Star, pos, Vector3.zero, 1.3f + 0.5f * k, shine, 0.12f);
            Vfx.Sound(sound, pos, 0.5f, Def.Boss ? 0.8f : 1f / Mathf.Clamp(scale, 0.7f, 1.4f));
        }

        /// <summary>The mob is gone; play the end, burn away, vanish. Quick = no body left (it blew up).</summary>
        public void Die(bool quick)
        {
            transform.SetParent(null, true);
            foreach (Collider c in GetComponentsInChildren<Collider>()) Destroy(c);
            Vector3 mid = transform.position + Vector3.up * Def.Height * 0.45f * scale;
            Splinters(mid, Def.Boss ? 5f : 2.2f);
            if (quick || !Has("Death"))
            {
                Destroy(gameObject);
                return;
            }
            Freeze(false);
            clips.cullingType = AnimationCullingType.AlwaysAnimate;
            Show("Death", 1f, 0.08f, true);
            deadFor = 0f;
            deathLength = clips["Death"].length;
            leanSpeed = lean = 0f;
            if (Def.Boss) Vfx.Sound("die_boss", mid, 1f, Def.Kind == CreatureKind.OldCaldera ? 0.8f : 1.05f);
            else if (Def.Kind == CreatureKind.Tollback) Vfx.Sound("toll", mid, 0.9f, 0.7f);
            else if (Def.Kind == CreatureKind.Totterstack || Def.Kind == CreatureKind.Totterling) Vfx.Sound("pop", mid, 0.6f);
            else if (Def.Kind == CreatureKind.Inkheron) Vfx.Sound("splash", mid, 0.7f, 0.8f);
        }

        private void DeadUpdate()
        {
            float before = deadFor;
            deadFor += Time.deltaTime;
            float burn = deathLength * (Def.Boss ? 0.85f : 0.8f), seconds = Def.Boss ? 1.8f : 0.7f;
            if (before < burn && deadFor >= burn) Dissolve(1f, seconds);
            Vector3 mid = transform.position + Vector3.up * Def.Height * 0.3f * scale;
            if (deadFor > burn && deadFor < burn + seconds * 0.8f)
            {
                float share = Vfx.Share(mid) * Time.deltaTime * (Def.Boss ? 90f : 26f), r = Def.Radius * scale;
                for (float n = share; UnityEngine.Random.value < n; n -= 1f)
                    Vfx.Emit(UnityEngine.Random.value < 0.75f ? K.Glow : K.Star, mid + Vector3.Scale(UnityEngine.Random.insideUnitSphere, new Vector3(r * 1.3f, Def.Height * 0.3f * scale, r * 1.3f)), Vector3.up * UnityEngine.Random.Range(1f, 3.5f), Def.Boss ? 0.45f : 0.22f, Def.Accent, 1.1f);
            }
            if (Def.Boss)       // the big ones do not go quietly
            {
                foreach (float at in new[] { 0.12f, 0.34f, 0.58f })
                    if (before < at * deathLength && deadFor >= at * deathLength)
                    {
                        Vector3 p = mid + UnityEngine.Random.insideUnitSphere * Def.Radius * scale;
                        Vfx.Explosion(p, 2.4f, Def.Accent, Def.Accent * 0.6f, 0.4f);
                        Splinters(p, 2f);
                    }
                if (before < 0.72f * deathLength && deadFor >= 0.72f * deathLength)
                {
                    Vfx.GroundHit(Creature.Ground(transform.position), Def.Radius * 2.6f, Def.Accent, C(0.5f, 0.45f, 0.4f, 0f));
                    Vfx.Sound("slam", transform.position, 0.9f, 0.8f);
                    Creature.Shake(transform.position, 40f, 0.7f);
                }
            }
            if (lamp != null) lamp.intensity = Mathf.MoveTowards(lamp.intensity, 0f, Time.deltaTime * 1.5f);
            if (deadFor > burn + seconds + 0.1f) Destroy(gameObject);
        }

        /// <summary>Shadows are the dearest part of a crowd, so small creatures only cast them nearby.</summary>
        private void Shadow()
        {
            nextShadow = Time.time + UnityEngine.Random.Range(0.4f, 0.6f);
            if (skin == null) return;
            Camera cam = Camera.main;
            bool on = Def.Boss || Plugin.CreatureShadows.Value && cam != null && (cam.transform.position - transform.position).sqrMagnitude < 28f * 28f;
            skin.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ================================================================ every frame

        private void LateUpdate()
        {
            if (Def == null) return;
            if (deadFor >= 0f) DeadUpdate();
            if (Time.time > nextShadow) Shadow();
            bool near = skin != null && skin.isVisible;

            // hit spring
            if (lean != 0f || leanSpeed != 0f)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.03f);
                leanSpeed += (-lean * 260f - leanSpeed * 15f) * dt;
                lean = Mathf.Clamp(lean + leanSpeed * dt, -26f, 26f);
                if (Mathf.Abs(lean) < 0.02f && Mathf.Abs(leanSpeed) < 0.5f) lean = leanSpeed = 0f;
                Vector3 axis = transform.InverseTransformDirection(leanAxis);
                inner.localRotation = Quaternion.AngleAxis(lean, axis) * innerRotation;
                inner.localPosition = innerPosition;
            }

            // look
            float f = flash;
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 7f);
            dissolve = Mathf.MoveTowards(dissolve, dissolveTarget, Time.deltaTime * dissolveSpeed);
            if (skin != null && (near || !shown))
            {
                shown = true;
                block.SetFloat(FlashId, f * f * (Def.Boss ? 0.45f : 0.8f));
                block.SetColor(FlashColorId, Color.Lerp(Color.white, Def.Accent, 0.15f));
                block.SetFloat(DissolveId, dissolve);
                block.SetFloat(GrainId, (Def.Boss ? 0.9f : 2.6f) * GrainScale());
                block.SetFloat(GlowId, glow * (1f + 0.18f * Mathf.Sin(Time.time * 3.1f + GetInstanceID())));
                block.SetColor(EdgeId, Def.Accent);
                block.SetColor(RimId, new Color(Def.Accent.r * 0.55f + 0.2f, Def.Accent.g * 0.55f + 0.2f, Def.Accent.b * 0.55f + 0.2f, Def.Boss ? 0.42f : 0.28f));
                block.SetColor(TintId, tint);
                skin.SetPropertyBlock(block);
            }

            bool swinging = Time.time < trailsUntil && deadFor < 0f;
            foreach (TrailRenderer t in trails) if (t != null && t.emitting != swinging) t.emitting = swinging;
            if (deadFor < 0f || deadFor < deathLength * 0.4f) EmitBody();
            if (deadFor < 0f) Steps();
        }

        private float grain;

        /// <summary>The mesh may be stored in centimetres; the pattern should have the same size on every creature.</summary>
        private float GrainScale()
        {
            if (grain <= 0f) grain = skin.transform.lossyScale.y / Mathf.Max(0.01f, scale);
            return grain;
        }

        private void EmitBody()
        {
            float share = Vfx.Share(transform.position);
            if (share <= 0f) return;
            float dt = Time.deltaTime;
            foreach (Emitter e in emitters)
            {
                if (e.During != null && e.During != Current) continue;
                e.Waiting += e.Rate * share * dt;
                if (e.Waiting < 1f || e.Bone == null) continue;
                Vector3 at = e.Bone.TransformPoint(e.Offset);
                for (int guard = 0; e.Waiting >= 1f && guard < 6; guard++)
                {
                    e.Waiting -= 1f;
                    Vfx.Emit(e.Kind, at + UnityEngine.Random.insideUnitSphere * e.Jitter * scale, (e.Velocity + UnityEngine.Random.insideUnitSphere * e.Spread) * scale, e.Size * scale * UnityEngine.Random.Range(0.6f, 1.15f), Color.Lerp(e.A, e.B, UnityEngine.Random.value), e.Life * UnityEngine.Random.Range(0.7f, 1.2f), e.Kind == K.Flame ? UnityEngine.Random.Range(-25f, 25f) : float.NaN);
                }
                e.Waiting = Mathf.Min(e.Waiting, 1f);
            }
        }

        /// <summary>Heavy ones raise dust and shake the ground with every step of the walk.</summary>
        private void Steps()
        {
            if (Def.StepTimes == null || Current != "Walk" || clips == null || !clips.enabled) return;
            float at = Mathf.Repeat(clips["Walk"].normalizedTime, 1f), before = lastStep;
            lastStep = at;
            foreach (float s in Def.StepTimes)
            {
                bool crossed = before <= at ? before < s && s <= at : s > before || s <= at;
                if (!crossed) continue;
                Vector3 p = transform.position + transform.right * UnityEngine.Random.Range(-1f, 1f) * Def.Radius * 0.7f * scale + transform.forward * UnityEngine.Random.Range(-1f, 1f) * Def.Radius * scale;
                Color dust = Def.Stuff == Stuff.Ice ? C(0.85f, 0.95f, 1f, 0.4f) : C(0.66f, 0.6f, 0.5f, 0.45f);
                Vfx.Wave(K.Smoke, p + Vector3.up * 0.25f, Def.Boss ? 9 : 4, Def.Radius * 0.9f, Def.Radius * 0.55f, dust, dust, 0.7f, 0.6f);
                Vfx.Sound("step", p, Def.Boss ? 0.8f : 0.45f, Def.Boss ? 0.9f : 1.35f);
                if (Def.Boss) Creature.Shake(p, 28f, 0.22f);
            }
        }
    }
}
