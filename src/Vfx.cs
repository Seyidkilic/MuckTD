using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MuckTD
{
    /// <summary>
    /// Every particle of the mod comes out of one shared system per look, so hundreds of effects cost a dozen draw calls.
    /// The amount follows distance, the EffectDensity setting and, when the game gets slow, the frame rate.
    /// </summary>
    internal static class Vfx
    {
        public enum K { Glow, Flame, Smoke, Spark, Star, Ring, Crack, Splat, Leaf, Flake, Chunk, Drop, Mark }

        private const float RingEdge = 0.86f;   // where the ring sits in its texture
        private const float SeenFrom = 95f;

        private static readonly Dictionary<K, ParticleSystem> systems = new Dictionary<K, ParticleSystem>();
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        private static Shader particle, chunk;
        private static GameObject root;
        private static AudioSource[] voices;
        private static int nextVoice;
        private static Mesh splinter, spike, rock;
        private static Material trailMaterial;
        private static float slow = 1f;
        private static float frame = 0.01f;

        public static float Density { get { return Mathf.Clamp(Plugin.EffectDensity.Value, 0f, 2f) * slow; } }

        public static int Alive
        {
            get
            {
                int n = 0;
                foreach (ParticleSystem p in systems.Values) if (p != null) n += p.particleCount;
                return n;
            }
        }

        public static void Load(AssetBundle bundle)
        {
            foreach (Texture2D t in bundle.LoadAllAssets<Texture2D>()) textures[t.name] = t;
            foreach (AudioClip c in bundle.LoadAllAssets<AudioClip>()) clips[c.name] = c;
            foreach (Shader s in bundle.LoadAllAssets<Shader>())
            {
                if (s.name == "MuckTD/Particle") particle = s;
                else if (s.name == "MuckTD/Chunk") chunk = s;
            }
        }

        /// <summary>Called every frame: fewer particles below 50 FPS, all of them again once it runs smoothly.</summary>
        public static void Tick()
        {
            frame = Mathf.Lerp(frame, Mathf.Min(Time.unscaledDeltaTime, 0.1f), 0.04f);
            float want = Mathf.Clamp01(Mathf.InverseLerp(1f / 22f, 1f / 50f, frame));
            slow = Mathf.MoveTowards(slow, Mathf.Lerp(0.15f, 1f, want), Time.unscaledDeltaTime * 0.4f);
        }

        // ---------------------------------------------------------------- particles

        /// <summary>Share of the full amount of particles for something at this place; 0 = do not bother.</summary>
        public static float Share(Vector3 pos)
        {
            Camera cam = Camera.main;
            if (cam == null) return 0f;
            float d = Vector3.Distance(cam.transform.position, pos);
            return d > SeenFrom ? 0f : Density * Mathf.Clamp01(1.25f - d / SeenFrom);
        }

        private static int Count(int n, float share)
        {
            float k = n * share;
            return (int)k + (UnityEngine.Random.value < k - (int)k ? 1 : 0);
        }

        public static void Emit(K kind, Vector3 pos, Vector3 velocity, float size, Color color, float life, float rotation = float.NaN)
        {
            ParticleSystem ps = Get(kind);
            if (ps == null) return;
            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = velocity,
                startSize = size,
                startColor = color,
                startLifetime = life,
            };
            if (kind == K.Chunk)
            {
                p.rotation3D = UnityEngine.Random.insideUnitSphere * 180f;
                p.angularVelocity3D = UnityEngine.Random.insideUnitSphere * 540f;
            }
            else if (kind != K.Spark) p.rotation = float.IsNaN(rotation) ? UnityEngine.Random.Range(0f, 360f) : rotation;
            ps.Emit(p, 1);
        }

        /// <summary>A burst flying apart from one point; up lifts it, cone 1 = all directions, 0 = only along dir.</summary>
        public static void Spray(K kind, Vector3 pos, int count, float speed, float size, Color a, Color b, float life, float up = 0f, float radius = 0.2f)
        {
            float share = Share(pos);
            if (share <= 0f) return;
            for (int i = Count(count, share); i > 0; i--)
            {
                Vector3 d = UnityEngine.Random.onUnitSphere;
                Vector3 v = d * speed * UnityEngine.Random.Range(0.35f, 1f);
                v.y = Mathf.Abs(v.y) * (up > 0f ? 1f : 0.6f) + up * UnityEngine.Random.Range(0.6f, 1f);
                Emit(kind, pos + d * radius, v, size * UnityEngine.Random.Range(0.55f, 1.15f), Color.Lerp(a, b, UnityEngine.Random.value), life * UnityEngine.Random.Range(0.6f, 1.15f));
            }
        }

        /// <summary>Particles running outwards along the ground.</summary>
        public static void Wave(K kind, Vector3 pos, int count, float radius, float size, Color a, Color b, float life, float up = 1f)
        {
            float share = Share(pos);
            if (share <= 0f) return;
            int n = Count(count, share);
            for (int i = 0; i < n; i++)
            {
                float w = (i + UnityEngine.Random.value) / n * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w));
                Emit(kind, pos + d * radius * 0.25f, d * (radius * 0.85f / life) * UnityEngine.Random.Range(0.6f, 1.1f) + Vector3.up * up, size * UnityEngine.Random.Range(0.6f, 1.2f), Color.Lerp(a, b, UnityEngine.Random.value), life * UnityEngine.Random.Range(0.7f, 1.1f));
            }
        }

        public static void Ring(Vector3 pos, float radius, Color color, float life)
        {
            if (Share(pos) <= 0f) return;
            Emit(K.Ring, pos + Vector3.up * 0.7f, Vector3.zero, 2f * radius / RingEdge, color, life);
        }

        /// <summary>Flash, shockwave, fire, smoke and splinters.</summary>
        public static void Explosion(Vector3 pos, float radius, Color hot, Color edge, float smoke = 1f)
        {
            if (Share(pos) <= 0f) return;
            Emit(K.Star, pos, Vector3.zero, radius * 3.4f, new Color(1f, 0.95f, 0.8f, 0.9f), 0.16f);
            Emit(K.Glow, pos, Vector3.zero, radius * 3.2f, hot, 0.30f);
            Ring(pos, radius * 1.15f, hot, 0.38f);
            Spray(K.Flame, pos, 16, radius * 1.5f, radius * 0.55f, hot, edge, 0.5f, 1.5f, radius * 0.2f);
            Spray(K.Spark, pos, 18, radius * 4.2f, 0.16f, hot, new Color(1f, 0.9f, 0.6f), 0.7f, 3f);
            if (smoke > 0f) Spray(K.Smoke, pos, (int)(9 * smoke), radius * 0.6f, radius * 0.8f, new Color(0.22f, 0.20f, 0.24f, 0.65f), new Color(0.42f, 0.38f, 0.38f, 0.5f), 1.3f, 1.8f, radius * 0.35f);
        }

        /// <summary>Something heavy hits the ground: cracks, dust ring, stones.</summary>
        public static void GroundHit(Vector3 pos, float radius, Color glow, Color stone)
        {
            if (Share(pos) <= 0f) return;
            Emit(K.Crack, pos + Vector3.up * 0.35f, Vector3.zero, radius * 2.0f, new Color(glow.r, glow.g, glow.b, 0.95f), 1.8f);
            Ring(pos, radius, new Color(glow.r, glow.g, glow.b, 0.8f), 0.42f);
            Color dust = new Color(0.62f, 0.56f, 0.48f, 0.55f);
            Wave(K.Smoke, pos + Vector3.up * 0.4f, 20, radius, radius * 0.32f, dust, new Color(0.75f, 0.70f, 0.62f, 0.4f), 0.9f, 1.2f);
            Spray(K.Chunk, pos + Vector3.up * 0.3f, 18, radius * 0.9f, 0.34f, stone, stone * 0.65f, 1.1f, 7f, radius * 0.4f);
        }

        // ---------------------------------------------------------------- systems

        private static ParticleSystem Get(K kind)
        {
            ParticleSystem ps;
            if (systems.TryGetValue(kind, out ps) && ps != null) return ps;
            if (particle == null) return null;
            if (root == null)
            {
                root = new GameObject("MuckTD_Vfx");
                UnityEngine.Object.DontDestroyOnLoad(root);
            }
            GameObject go = new GameObject("Vfx " + kind);
            go.transform.SetParent(root.transform, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = kind == K.Chunk ? 700 : 1500;
            main.startRotation3D = kind == K.Chunk;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 6f;
            r.sortingFudge = kind == K.Smoke ? 40f : 0f;

            bool covering = kind == K.Smoke || kind == K.Splat || kind == K.Leaf || kind == K.Drop;
            float gravity = 0f;
            float[] size = { 1f, 1f }, alpha = { 1f, 0f };
            string texture = "dot";
            switch (kind)
            {
                case K.Glow: size = new[] { 0.7f, 1f, 0.2f }; break;
                case K.Flame: texture = "flame"; size = new[] { 0.45f, 1f, 0.75f, 0.1f }; alpha = new[] { 0.9f, 0.9f, 0f }; break;
                case K.Smoke: texture = "puff"; size = new[] { 0.35f, 0.8f, 1f, 1.15f }; alpha = new[] { 0f, 1f, 0.55f, 0f }; break;
                case K.Spark: gravity = 1.1f; size = new[] { 1f, 0.1f }; alpha = new[] { 1f, 1f, 0f }; break;
                case K.Star: texture = "star"; size = new[] { 0.2f, 1f, 0.5f, 0f }; alpha = new[] { 1f, 1f }; break;
                case K.Ring: texture = "ring"; size = new[] { 0.12f, 0.62f, 0.86f, 1f }; alpha = new[] { 1f, 0.8f, 0f }; break;
                case K.Crack: texture = "crack"; size = new[] { 0.75f, 1f, 1f, 1f, 1f, 1f }; alpha = new[] { 1f, 0.9f, 0.6f, 0f }; break;
                case K.Splat: texture = "splat"; size = new[] { 0.4f, 0.95f, 1f, 1f, 1f, 1f }; alpha = new[] { 1f, 1f, 0.9f, 0f }; break;
                case K.Leaf: texture = "leaf"; gravity = 0.12f; alpha = new[] { 1f, 1f, 1f, 0f }; break;
                case K.Flake: texture = "flake"; gravity = 0.05f; alpha = new[] { 0f, 1f, 1f, 0f }; break;
                case K.Drop: texture = "splat"; gravity = 1.7f; alpha = new[] { 1f, 1f, 1f }; break;
                case K.Chunk: gravity = 2.0f; size = new[] { 1f, 1f, 0.9f, 0f }; alpha = new[] { 1f, 1f }; break;
                case K.Mark: texture = "mark"; size = new[] { 0.9f, 1f, 1f, 1f }; alpha = new[] { 0f, 0.8f, 0.8f, 1f, 0f }; break;
            }
            main.gravityModifier = gravity;
            ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, Curve(size));
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = kind != K.Chunk;
            fade.color = new ParticleSystem.MinMaxGradient(Fade(alpha));
            if (kind == K.Smoke || kind == K.Leaf || kind == K.Mark)
            {
                ParticleSystem.RotationOverLifetimeModule turn = ps.rotationOverLifetime;
                turn.enabled = true;
                float w = kind == K.Smoke ? 0.5f : (kind == K.Mark ? 0.7f : 2.5f);
                turn.z = kind == K.Mark ? new ParticleSystem.MinMaxCurve(w) : new ParticleSystem.MinMaxCurve(-w, w);
            }
            if (kind == K.Smoke || kind == K.Flame)
            {
                ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.limit = 1.2f;
                drag.dampen = 0.08f;
            }

            if (kind == K.Chunk)
            {
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.mesh = Splinter();
                r.sharedMaterial = new Material(chunk != null ? chunk : Shader.Find("Standard"));
            }
            else
            {
                r.renderMode = kind == K.Spark ? ParticleSystemRenderMode.Stretch : (kind == K.Ring || kind == K.Crack || kind == K.Splat || kind == K.Mark ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard);
                if (kind == K.Spark)
                {
                    r.lengthScale = 1.5f;
                    r.velocityScale = 0.045f;
                }
                Material m = NewMaterial(texture, covering);
                m.SetFloat("_Boost", covering ? 1f : (kind == K.Glow || kind == K.Mark ? 1.3f : 1.8f));
                if (r.renderMode == ParticleSystemRenderMode.HorizontalBillboard) m.SetFloat("_Pull", -6f);
                r.sharedMaterial = m;
            }
            ps.Play();
            systems[kind] = ps;
            return ps;
        }

        private static Material NewMaterial(string texture, bool covering)
        {
            Material m = new Material(particle);
            Texture2D t;
            if (textures.TryGetValue("fx_" + texture, out t)) m.mainTexture = t;
            m.SetFloat("_Src", (float)BlendMode.SrcAlpha);
            m.SetFloat("_Dst", (float)(covering ? BlendMode.OneMinusSrcAlpha : BlendMode.One));
            return m;
        }

        private static AnimationCurve Curve(float[] v)
        {
            Keyframe[] k = new Keyframe[v.Length];
            for (int i = 0; i < v.Length; i++) k[i] = new Keyframe(i / (float)(v.Length - 1), v[i]);
            AnimationCurve c = new AnimationCurve(k);
            for (int i = 0; i < v.Length; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        private static Gradient Fade(float[] v)
        {
            GradientAlphaKey[] k = new GradientAlphaKey[v.Length];
            for (int i = 0; i < v.Length; i++) k[i] = new GradientAlphaKey(v[i], i / (float)(v.Length - 1));
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, k);
            return g;
        }

        public static Material TrailMaterial
        {
            get
            {
                if (trailMaterial == null && particle != null)
                {
                    trailMaterial = NewMaterial("trail", false);
                    trailMaterial.SetFloat("_Boost", 1.7f);
                }
                return trailMaterial;
            }
        }

        public static TrailRenderer Trail(Transform parent, Vector3 localPos, float width, Color color, float seconds)
        {
            GameObject go = new GameObject("Trail");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            TrailRenderer t = go.AddComponent<TrailRenderer>();
            t.sharedMaterial = TrailMaterial;
            t.time = seconds;
            t.minVertexDistance = 0.08f;
            t.widthCurve = new AnimationCurve(new Keyframe(0f, width), new Keyframe(1f, width * 0.15f));
            t.startColor = color;
            t.endColor = new Color(color.r, color.g, color.b, 0f);
            t.shadowCastingMode = ShadowCastingMode.Off;
            t.receiveShadows = false;
            t.emitting = false;
            return t;
        }

        // ---------------------------------------------------------------- meshes

        private static Mesh Flat(string name, Vector3[] corners, int[] triangles)
        {
            Vector3[] v = new Vector3[triangles.Length];
            int[] order = new int[triangles.Length];
            for (int i = 0; i < triangles.Length; i++)
            {
                v[i] = corners[triangles[i]];
                order[i] = i;
            }
            Mesh m = new Mesh { name = name, vertices = v, triangles = order, uv = new Vector2[v.Length] };
            m.RecalculateNormals();
            m.RecalculateBounds();
            m.hideFlags = HideFlags.HideAndDontSave;
            return m;
        }

        /// <summary>Irregular shard for flying pieces.</summary>
        public static Mesh Splinter()
        {
            if (splinter == null)
                splinter = Flat("TDSplinter", new[] { new Vector3(-0.42f, -0.20f, 0.28f), new Vector3(0.38f, -0.26f, 0.22f), new Vector3(0.05f, -0.18f, -0.46f), new Vector3(0.10f, 0.55f, 0.05f), new Vector3(-0.18f, 0.12f, 0.34f) },
                    new[] { 0, 2, 1, 1, 2, 3, 2, 0, 3, 0, 1, 4, 1, 3, 4, 3, 0, 4 });
            return splinter;
        }

        /// <summary>Bent thorn, one unit high, standing on the origin.</summary>
        public static Mesh Spike()
        {
            if (spike != null) return spike;
            const int sides = 6, rings = 4;
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            for (int i = 0; i < rings; i++)
            {
                float k = i / (float)rings, r = 0.5f * (1f - k) * (i == 1 ? 1.1f : 1f);
                for (int s = 0; s < sides; s++)
                {
                    float a = (s + 0.5f * (i % 2)) / sides * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(a) * r + k * k * 0.35f, k, Mathf.Sin(a) * r));
                }
            }
            v.Add(new Vector3(0.42f, 1f, 0f));
            for (int i = 0; i < rings; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = i * sides + s, b = i * sides + (s + 1) % sides;
                    if (i == rings - 1)
                    {
                        t.AddRange(new[] { a, v.Count - 1, b });
                        continue;
                    }
                    t.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                }
            return spike = Flat("TDSpike", v.ToArray(), t.ToArray());
        }

        /// <summary>Rough boulder of radius 0.5.</summary>
        public static Mesh Rock()
        {
            if (rock != null) return rock;
            const int rings = 5, sides = 8;
            System.Random rng = new System.Random(4);
            List<Vector3> v = new List<Vector3> { Vector3.down * 0.5f };
            List<int> t = new List<int>();
            for (int i = 1; i < rings; i++)
                for (int s = 0; s < sides; s++)
                {
                    float p = Mathf.PI * i / rings, a = (s + 0.5f * (i % 2)) / sides * Mathf.PI * 2f, r = 0.5f * (0.82f + 0.32f * (float)rng.NextDouble());
                    v.Add(new Vector3(Mathf.Sin(p) * Mathf.Cos(a), -Mathf.Cos(p), Mathf.Sin(p) * Mathf.Sin(a)) * r);
                }
            v.Add(Vector3.up * 0.5f);
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides, top = 1 + (rings - 2) * sides;
                t.AddRange(new[] { 0, 1 + s, 1 + n });
                t.AddRange(new[] { top + s, v.Count - 1, top + n });
                for (int i = 0; i < rings - 2; i++)
                {
                    int a = 1 + i * sides + s, b = 1 + i * sides + n;
                    t.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                }
            }
            return rock = Flat("TDRock", v.ToArray(), t.ToArray());
        }

        // ---------------------------------------------------------------- sound

        public static void Sound(string name, Vector3 pos, float volume = 1f, float pitch = 1f)
        {
            AudioClip clip;
            float master = Mathf.Clamp01(Plugin.CreatureVolume.Value);
            if (master <= 0f || !clips.TryGetValue("snd_" + name, out clip) || clip == null) return;
            Camera cam = Camera.main;
            if (cam == null || Vector3.Distance(cam.transform.position, pos) > 110f) return;
            float last;
            if (lastPlayed.TryGetValue(name, out last) && Time.unscaledTime - last < 0.05f) return;     // a whole wave being hit at once
            lastPlayed[name] = Time.unscaledTime;
            if (voices == null || voices[0] == null)
            {
                voices = new AudioSource[16];
                GameObject box = new GameObject("MuckTD_Sounds");
                UnityEngine.Object.DontDestroyOnLoad(box);
                for (int i = 0; i < voices.Length; i++)
                {
                    GameObject go = new GameObject("Voice " + i);
                    go.transform.SetParent(box.transform, false);
                    AudioSource s = go.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.spatialBlend = 1f;
                    s.rolloffMode = AudioRolloffMode.Linear;
                    s.dopplerLevel = 0f;
                    voices[i] = s;
                }
            }
            AudioSource voice = null;
            for (int i = 0; i < voices.Length && voice == null; i++)
            {
                AudioSource s = voices[(nextVoice + i) % voices.Length];
                if (!s.isPlaying) voice = s;
            }
            if (voice == null)
            {
                if (volume < 0.7f) return;
                voice = voices[nextVoice];
            }
            nextVoice = (Array.IndexOf(voices, voice) + 1) % voices.Length;
            voice.transform.position = pos;
            voice.clip = clip;
            voice.volume = Mathf.Clamp01(volume) * master;
            voice.pitch = pitch * UnityEngine.Random.Range(0.94f, 1.06f);
            voice.minDistance = volume >= 0.9f ? 12f : 6f;
            voice.maxDistance = volume >= 0.9f ? 105f : 55f;
            voice.Play();
        }
    }

    /// <summary>Something thrown along an arc: ink, lava bombs. Runs on every machine by itself.</summary>
    internal sealed class Bolt : MonoBehaviour
    {
        public Vector3 From, To;
        public float Height, Seconds;
        public Action<Bolt, float> Fly;     // every frame, with the elapsed share of the way
        public Action<Vector3> Arrive;
        private float t;

        public static Bolt Throw(Vector3 from, Vector3 to, float height, float seconds, float size, Material material, Action<Bolt, float> fly, Action<Vector3> arrive)
        {
            GameObject go = new GameObject("TDBolt");
            go.transform.position = from;
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = Vfx.Rock();
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Bolt b = go.AddComponent<Bolt>();
            b.From = from;
            b.To = to;
            b.Height = height;
            b.Seconds = Mathf.Max(0.05f, seconds);
            b.Fly = fly;
            b.Arrive = arrive;
            return b;
        }

        private void Update()
        {
            t += Time.deltaTime / Seconds;
            float k = Mathf.Min(1f, t);
            transform.position = Vector3.Lerp(From, To, k) + Vector3.up * (Height * 4f * k * (1f - k));
            transform.Rotate(320f * Time.deltaTime, 210f * Time.deltaTime, 0f);
            if (Fly != null) Fly(this, k);
            if (t < 1f) return;
            if (Arrive != null) Arrive(To);
            Destroy(gameObject);
        }
    }
}
