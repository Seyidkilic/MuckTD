using System.Collections.Generic;
using UnityEngine;

namespace MuckTD
{
    /// <summary>Primitive/material/effect helpers. Everything is built from Unity primitives at runtime.</summary>
    internal static class Fx
    {
        private static Shader litShader;
        private static Shader alphaShader;
        private static bool shadersResolved;
        private static readonly Dictionary<long, Material> litCache = new Dictionary<long, Material>();
        private static readonly Dictionary<long, Material> alphaCache = new Dictionary<long, Material>();
        private static Material lineMat;

        private static void ResolveShaders()
        {
            if (shadersResolved && litShader != null && alphaShader != null) return;
            shadersResolved = true;
            litShader = Find("Standard", "Legacy Shaders/Diffuse", "Diffuse", "Unlit/Color", "Sprites/Default");
            alphaShader = Find("Sprites/Default", "Legacy Shaders/Particles/Alpha Blended", "Particles/Alpha Blended", "Unlit/Transparent", "Unlit/Color");
            if (litShader == null || alphaShader == null)
            {
                MeshRenderer any = Object.FindObjectOfType<MeshRenderer>();
                Shader borrowed = any != null && any.sharedMaterial != null ? any.sharedMaterial.shader : null;
                if (litShader == null) litShader = borrowed;
                if (alphaShader == null) alphaShader = litShader;
                Plugin.Log.LogWarning("Fx: fallback shader in use: " + (borrowed != null ? borrowed.name : "none"));
            }
        }

        private static Shader Find(params string[] names)
        {
            foreach (string n in names)
            {
                Shader s = Shader.Find(n);
                if (s != null) return s;
            }
            return null;
        }

        private static long Key(Color c, float e)
        {
            Color32 k = c;
            int ei = Mathf.Clamp(Mathf.RoundToInt(e * 10f), 0, 255);
            return ((long)k.r << 32) | ((long)k.g << 24) | ((long)k.b << 16) | ((long)k.a << 8) | (long)ei;
        }

        /// <summary>Opaque material, optionally emissive (Standard shader emission when available).</summary>
        public static Material Mat(Color c, float emission = 0f)
        {
            ResolveShaders();
            long key = Key(c, emission);
            Material m;
            if (litCache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(litShader);
            if (m.HasProperty("_Color")) m.color = c;
            if (emission > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * emission);
            }
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.35f);
            litCache[key] = m;
            return m;
        }

        /// <summary>Unlit transparent material (vertex/tint color, alpha respected).</summary>
        public static Material AlphaMat(Color c)
        {
            ResolveShaders();
            long key = Key(c, 0f);
            Material m;
            if (alphaCache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(alphaShader);
            if (m.HasProperty("_Color")) m.color = c;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c);
            alphaCache[key] = m;
            return m;
        }

        public static Material LineMat()
        {
            ResolveShaders();
            if (lineMat == null) lineMat = new Material(alphaShader);
            return lineMat;
        }

        public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material m, bool keepCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && m != null)
            {
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        public static void SetColor(GameObject go, Material m)
        {
            if (go == null) return;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = m;
        }

        public static LineRenderer NewLine(Transform parent, int points, float width, Color c, bool world = true)
        {
            GameObject go = new GameObject("TDLine");
            if (parent != null) go.transform.SetParent(parent, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = LineMat();
            lr.positionCount = points;
            lr.useWorldSpace = world;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = c;
            lr.endColor = c;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        /// <summary>Ground-hugging circle (sampled with raycasts) — used for the Core aura and tower ranges.</summary>
        public static void SetCircle(LineRenderer lr, Vector3 center, float radius, bool groundSnap)
        {
            int n = lr.positionCount;
            lr.loop = true;
            int mask = GameManager.instance != null ? (int)GameManager.instance.whatIsGround : ~0;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                Vector3 p = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                if (groundSnap)
                {
                    RaycastHit hit;
                    if (Physics.Raycast(p + Vector3.up * 40f, Vector3.down, out hit, 120f, mask)) p.y = hit.point.y + 0.25f;
                    else p.y = center.y + 0.25f;
                }
                lr.SetPosition(i, p);
            }
        }

        // ---------------------------------------------------------------- transient effects

        public static void Tracer(Vector3 a, Vector3 b, Color c, float width, float life)
        {
            LineRenderer lr = NewLine(null, 2, width, c);
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            FxRunner r = lr.gameObject.AddComponent<FxRunner>();
            r.kind = FxRunner.Kind.FadeLine;
            r.life = life;
            r.color = c;
            r.line = lr;
            r.width = width;
        }

        public static void Pulse(Vector3 center, float radius, Color c, float life, float width = 0.25f)
        {
            LineRenderer lr = NewLine(null, 40, width, c);
            SetCircle(lr, center, 0.5f, false);
            FxRunner r = lr.gameObject.AddComponent<FxRunner>();
            r.kind = FxRunner.Kind.Ring;
            r.life = life;
            r.color = c;
            r.line = lr;
            r.width = width;
            r.center = center;
            r.radius = radius;
        }

        public static void Burst(Vector3 pos, float radius, Color c, float life)
        {
            GameObject go = Prim(PrimitiveType.Sphere, null, pos, Vector3.one * 0.3f, AlphaMat(c));
            FxRunner r = go.AddComponent<FxRunner>();
            r.kind = FxRunner.Kind.Burst;
            r.life = life;
            r.radius = radius;
            r.color = c;
        }

        /// <summary>Glowing low-poly splinters flying apart.</summary>
        public static void Sparks(Vector3 pos, Color c, int count, float speed, float size)
        {
            GameObject go = new GameObject("TDSparks");
            go.SetActive(false);
            go.transform.position = pos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.4f;
            ParticleSystem.SizeOverLifetimeModule shrink = ps.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = CubeMesh();
            r.sharedMaterial = Mat(c, 1.6f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(true);
            ps.Play();
        }

        private static Mesh cubeMesh;

        private static Mesh CubeMesh()
        {
            if (cubeMesh == null)
            {
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubeMesh = g.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(g);
            }
            return cubeMesh;
        }

        /// <summary>Ring on the ground that closes in until an area attack lands.</summary>
        public static void Warning(Vector3 center, float radius, Color c, float seconds)
        {
            LineRenderer edge = NewLine(null, 48, 0.35f, c);
            SetCircle(edge, center, radius, true);
            Object.Destroy(edge.gameObject, seconds);
            LineRenderer lr = NewLine(null, 40, 0.25f, c);
            FxRunner r = lr.gameObject.AddComponent<FxRunner>();
            r.kind = FxRunner.Kind.Closing;
            r.life = seconds;
            r.color = c;
            r.line = lr;
            r.center = center;
            r.radius = radius;
        }

        /// <summary>Rock falling from the sky, arriving after the given time.</summary>
        public static void Meteor(Vector3 target, Color c, float seconds)
        {
            GameObject go = Prim(PrimitiveType.Sphere, null, target + new Vector3(14f, 60f, 6f), Vector3.one * 2.2f, Mat(new Color(0.25f, 0.12f, 0.08f)));
            Prim(PrimitiveType.Cube, go.transform, Vector3.zero, Vector3.one * 0.78f, Mat(c, 3f)).transform.localRotation = Quaternion.Euler(35f, 20f, 45f);
            FxRunner r = go.AddComponent<FxRunner>();
            r.kind = FxRunner.Kind.Fall;
            r.life = seconds;
            r.from = go.transform.position;
            r.to = target;
            r.color = c;
        }

        /// <summary>Root or ice spike shooting out of the ground.</summary>
        public static void Spike(Vector3 pos, Color c, float height, float seconds)
        {
            GameObject go = Prim(PrimitiveType.Cube, null, pos, new Vector3(0.7f, height, 0.7f), Mat(c, 0.7f));
            go.transform.rotation = Quaternion.Euler(Random.Range(-22f, 22f), Random.Range(0f, 360f), Random.Range(-22f, 22f));
            FxRunner r = go.AddComponent<FxRunner>();
            r.kind = FxRunner.Kind.Spike;
            r.life = seconds;
            r.center = pos;
            r.radius = height;
        }

        public static void Lob(Vector3 from, Vector3 to, Color c, float time, float burstRadius)
        {
            GameObject go = Prim(PrimitiveType.Sphere, null, from, Vector3.one * 0.55f, Mat(c, 1.5f));
            FxRunner r = go.AddComponent<FxRunner>();
            r.kind = FxRunner.Kind.Lob;
            r.life = Mathf.Max(0.05f, time);
            r.from = from;
            r.to = to;
            r.color = c;
            r.radius = burstRadius;
        }

        public static void ClearCaches()
        {
            litCache.Clear();
            alphaCache.Clear();
            lineMat = null;
            shadersResolved = false;
        }
    }

    internal class FxRunner : MonoBehaviour
    {
        public enum Kind { FadeLine, Ring, Burst, Lob, Closing, Fall, Spike }

        public Kind kind;
        public float life = 0.2f;
        public float width;
        public float radius;
        public Color color;
        public Vector3 center, from, to;
        public LineRenderer line;
        private float t;

        private void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);
            switch (kind)
            {
                case Kind.FadeLine:
                {
                    Color c = color;
                    c.a = color.a * (1f - k);
                    line.startColor = c;
                    line.endColor = c;
                    line.startWidth = width * (1f - k * 0.6f);
                    line.endWidth = line.startWidth;
                    break;
                }
                case Kind.Ring:
                {
                    Color c = color;
                    c.a = color.a * (1f - k);
                    line.startColor = c;
                    line.endColor = c;
                    Fx.SetCircle(line, center, Mathf.Lerp(0.5f, radius, Mathf.Sqrt(k)), false);
                    break;
                }
                case Kind.Closing:
                {
                    Fx.SetCircle(line, center, Mathf.Max(0.2f, radius * (1f - k)), true);
                    break;
                }
                case Kind.Fall:
                {
                    transform.position = Vector3.Lerp(from, to, k * k);
                    transform.Rotate(260f * Time.deltaTime, 90f * Time.deltaTime, 0f);
                    break;
                }
                case Kind.Spike:
                {
                    float up = k < 0.15f ? k / 0.15f : 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
                    transform.localScale = new Vector3(0.7f * up, radius, 0.7f * up);
                    transform.position = center + transform.up * (radius * (up - 0.6f) * 0.8f);
                    break;
                }
                case Kind.Burst:
                {
                    transform.localScale = Vector3.one * Mathf.Lerp(0.3f, radius * 2f, Mathf.Sqrt(k));
                    break;
                }
                case Kind.Lob:
                {
                    Vector3 p = Vector3.Lerp(from, to, k);
                    p.y += Mathf.Sin(k * Mathf.PI) * Mathf.Max(3f, Vector3.Distance(from, to) * 0.35f);
                    transform.position = p;
                    if (k >= 1f)
                    {
                        Fx.Burst(to, radius, new Color(color.r, color.g, color.b, 0.45f), 0.35f);
                        Destroy(gameObject);
                        return;
                    }
                    break;
                }
            }
            if (t >= life) Destroy(gameObject);
        }
    }
}
