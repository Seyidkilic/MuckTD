using System;
using UnityEngine;
using UnityEngine.AI;

namespace MuckTD
{
    /// <summary>
    /// The Ancient Core. Host-authoritative HP; every machine builds the visual from synced state.
    /// HP scaling: max HP grows linearly with the day while vanilla mob damage grows ~day^1.55,
    /// so early days are durable and day 20+ waves shred an undefended Core.
    /// </summary>
    public class CoreManager : MonoBehaviour
    {
        public static CoreManager Instance;
        public const float CoreRadius = 3.2f;

        public bool Exists;
        public Vector3 Position;
        public int Hp;
        public int MaxHp;
        public bool BreakUsed;
        public bool GameOverTriggered;
        public bool LocalInAura;
        public float LastDamageTime = -100f;

        private GameObject coreGO;
        private Transform crystal;
        private Transform innerOrb;
        private Transform ringA;
        private Light coreLight;
        private LineRenderer auraRing;
        private Vector3 builtAt = new Vector3(float.NaN, 0f, 0f);
        private bool builtBroken;
        private float autoPlaceTimer = -1f;
        private bool teleportedThisSession;
        private float regenAcc;
        private Renderer crystalRenderer;

        private void Awake()
        {
            Instance = this;
        }

        public void ResetState()
        {
            Exists = false;
            Hp = MaxHp = 0;
            BreakUsed = false;
            GameOverTriggered = false;
            LocalInAura = false;
            autoPlaceTimer = -1f;
            teleportedThisSession = false;
            DestroyVisual();
        }

        public static int ComputeMaxHp(int day)
        {
            float players = 1f + 0.15f * (TD.PlayerCount - 1);
            return Mathf.Max(100, Mathf.RoundToInt((Plugin.CoreBaseHp.Value + Plugin.CoreHpPerDay.Value * Mathf.Max(0, day)) * players));
        }

        private void Update()
        {
            try
            {
                if (!TD.Active || !TD.InGame)
                {
                    LocalInAura = false;
                    return;
                }
                if (TD.IsHost) HostUpdate();
                UpdateVisual();
                UpdateAura();
                TryTeleportToCore();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("CoreManager.Update: " + e);
            }
        }

        // ------------------------------------------------------------------ host

        private void HostUpdate()
        {
            if (!TD.Playing) return;
            if (!Exists)
            {
                if (autoPlaceTimer < 0f) autoPlaceTimer = 4f;
                autoPlaceTimer -= Time.deltaTime;
                if (autoPlaceTimer <= 0f)
                {
                    autoPlaceTimer = 10f; // retry later if search fails
                    Vector3 p;
                    if (FindCenterPosition(out p)) ServerPlaceCore(p, true);
                    else Plugin.Log.LogWarning("Core auto-placement failed; host can press " + Plugin.KeyPlaceCore.Value + ".");
                }
                return;
            }
            if (GameOverTriggered) return;
            int newMax = ComputeMaxHp(TD.Day);
            if (newMax != MaxHp)
            {
                float ratio = MaxHp > 0 ? Hp / (float)MaxHp : 1f;
                MaxHp = newMax;
                Hp = Mathf.Clamp(Mathf.CeilToInt(ratio * newMax), 1, newMax);
                NetworkSync.MarkStateDirty();
            }
        }

        public void ServerPlaceCore(Vector3 pos, bool auto)
        {
            Position = pos;
            if (!Exists)
            {
                MaxHp = ComputeMaxHp(TD.Day);
                Hp = MaxHp;
            }
            Exists = true;
            BuildVisual();
            NetworkSync.BroadcastState();
            string msg = auto ? "The Ancient Core has awakened at the heart of the island!" : "The host moved the Ancient Core.";
            UIManager.ShowAlert(msg, new Color(0.45f, 0.9f, 1f), 4f);
            NetworkSync.SendAlert(0, msg);
            Plugin.Log.LogInfo("Core placed at " + pos + " hp " + Hp + "/" + MaxHp);
        }

        public void ServerDamage(int dmg, string by = null)
        {
            if (!TD.IsHost || !Exists || GameOverTriggered || dmg <= 0) return;
            WaveReport.CoreHit(by, Mathf.Min(dmg, Hp));
            Hp -= dmg;
            LastDamageTime = Time.time;
            if (Hp <= 0)
            {
                Hp = 0;
                if (!BreakUsed) TriggerEmergencyBreak();
                else TriggerGameOver();
            }
            NetworkSync.MarkStateDirty();
        }

        public void ServerHeal(int amount)
        {
            if (!TD.IsHost || !Exists || GameOverTriggered || amount <= 0) return;
            Hp = Mathf.Min(MaxHp, Hp + amount);
            NetworkSync.MarkStateDirty();
        }

        private void TriggerEmergencyBreak()
        {
            BreakUsed = true;
            Hp = MaxHp;
            if (WaveManager.Instance != null) WaveManager.Instance.ServerEmergencyBreak();
            string msg = "EMERGENCY BREAK! The Core shattered its shield: wave purged, Core restored. NEXT BREACH IS FATAL!";
            UIManager.ShowAlert(msg, new Color(1f, 0.55f, 0.1f), 7f, true);
            NetworkSync.SendAlert(1, msg);
            NetworkSync.BroadcastState();
            Plugin.Log.LogWarning("Emergency Break triggered.");
        }

        private void TriggerGameOver()
        {
            GameOverTriggered = true;
            if (WaveManager.Instance != null) WaveManager.Instance.ServerStopAll();
            string msg = "THE ANCIENT CORE HAS FALLEN. GAME OVER.";
            UIManager.ShowAlert(msg, new Color(1f, 0.2f, 0.2f), 10f, true);
            NetworkSync.SendAlert(2, msg);
            NetworkSync.BroadcastState();
            try
            {
                ServerSend.GameOver(-2);
                GameManager.instance.GameOver(-2);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("GameOver call failed: " + e);
            }
        }

        /// <summary>Spiral search from the map center (0,0) for dry, navmesh-reachable ground.</summary>
        public static bool FindCenterPosition(out Vector3 result)
        {
            result = Vector3.zero;
            if (GameManager.instance == null) return false;
            int mask = GameManager.instance.whatIsGround;
            Vector3 sandFallback = Vector3.zero;
            bool haveSand = false;
            for (float r = 0f; r <= 400f; r += 12f)
            {
                int steps = r <= 0f ? 1 : Mathf.Max(8, Mathf.RoundToInt(r / 6f));
                for (int i = 0; i < steps; i++)
                {
                    float a = i / (float)steps * Mathf.PI * 2f;
                    Vector3 probe = new Vector3(Mathf.Cos(a) * r, 600f, Mathf.Sin(a) * r);
                    RaycastHit hit;
                    if (!Physics.Raycast(probe, Vector3.down, out hit, 1500f, mask)) continue;
                    TextureData.TerrainType biome;
                    try { biome = WorldUtility.WorldHeightToBiome(hit.point.y); }
                    catch { biome = TextureData.TerrainType.Grass; }
                    if (biome == TextureData.TerrainType.Water) continue;
                    if (World.Instance != null && World.Instance.water != null && hit.point.y < World.Instance.water.position.y + 1f) continue;
                    if (Vector3.Angle(hit.normal, Vector3.up) > 25f) continue;
                    NavMeshHit nh;
                    if (!NavMesh.SamplePosition(hit.point, out nh, 4f, NavMesh.AllAreas)) continue;
                    if (biome == TextureData.TerrainType.Grass)
                    {
                        result = hit.point;
                        return true;
                    }
                    if (!haveSand)
                    {
                        haveSand = true;
                        sandFallback = hit.point;
                    }
                }
            }
            if (haveSand)
            {
                result = sandFallback;
                return true;
            }
            return false;
        }

        /// <summary>Ground point in front of the local player (used by the host F6 key).</summary>
        public static bool GroundInFrontOfPlayer(float forward, out Vector3 pos)
        {
            pos = Vector3.zero;
            if (PlayerMovement.Instance == null || GameManager.instance == null) return false;
            Transform t = PlayerMovement.Instance.transform;
            Vector3 fwd = PlayerMovement.Instance.orientation != null ? PlayerMovement.Instance.orientation.forward : t.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            Vector3 probe = t.position + fwd.normalized * forward + Vector3.up * 30f;
            RaycastHit hit;
            if (Physics.Raycast(probe, Vector3.down, out hit, 200f, GameManager.instance.whatIsGround))
            {
                pos = hit.point;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ clients

        public void ClientApplyState(bool exists, Vector3 pos, int hp, int maxHp, bool breakUsed, bool gameOver)
        {
            bool wasBroken = BreakUsed;
            Exists = exists;
            Position = pos;
            Hp = hp;
            MaxHp = maxHp;
            BreakUsed = breakUsed;
            GameOverTriggered = gameOver;
            if (!exists) DestroyVisual();
            if (breakUsed && !wasBroken) LastDamageTime = Time.time;
        }

        // ------------------------------------------------------------------ visuals

        private void UpdateVisual()
        {
            if (!Exists)
            {
                if (coreGO != null) DestroyVisual();
                return;
            }
            if (coreGO == null || (builtAt - Position).sqrMagnitude > 0.01f || builtBroken != BreakUsed) BuildVisual();

            float t = Time.time;
            float ratio = MaxHp > 0 ? Mathf.Clamp01(Hp / (float)MaxHp) : 1f;
            if (crystal != null)
            {
                crystal.localPosition = new Vector3(0f, 5.2f + Mathf.Sin(t * 1.4f) * 0.3f, 0f);
                crystal.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
            }
            if (ringA != null) ringA.Rotate(0f, -25f * Time.deltaTime, 0f, Space.World);
            if (innerOrb != null)
            {
                float s = 1.1f + Mathf.Sin(t * 3f) * 0.08f;
                innerOrb.localScale = Vector3.one * s;
                innerOrb.localPosition = new Vector3(0f, 5.2f + Mathf.Sin(t * 1.4f) * 0.3f, 0f);
            }
            if (coreLight != null)
            {
                Color healthy = BreakUsed ? new Color(1f, 0.6f, 0.2f) : new Color(0.35f, 0.85f, 1f);
                Color c = Color.Lerp(new Color(1f, 0.15f, 0.1f), healthy, ratio);
                bool recentlyHit = Time.time - LastDamageTime < 0.25f;
                coreLight.color = c;
                coreLight.intensity = (recentlyHit ? 4f : 2.2f) + (ratio < 0.25f ? Mathf.Abs(Mathf.Sin(t * 8f)) * 2f : 0f);
                if (crystalRenderer != null)
                {
                    crystalRenderer.sharedMaterial = Fx.Mat(QuantizeColor(c), 2.2f);
                }
            }
        }

        private static Color QuantizeColor(Color c)
        {
            // keep the material cache small: 16 steps per channel
            return new Color(Mathf.Round(c.r * 16f) / 16f, Mathf.Round(c.g * 16f) / 16f, Mathf.Round(c.b * 16f) / 16f, 1f);
        }

        private void BuildVisual()
        {
            DestroyVisual();
            builtAt = Position;
            builtBroken = BreakUsed;
            coreGO = new GameObject("MuckTD_AncientCore");
            coreGO.transform.position = Position;

            Color glow = BreakUsed ? new Color(1f, 0.6f, 0.2f) : new Color(0.35f, 0.85f, 1f);
            Material stone = Fx.Mat(new Color(0.18f, 0.19f, 0.24f));
            Material darkStone = Fx.Mat(new Color(0.12f, 0.12f, 0.16f));
            Material glowMat = Fx.Mat(glow, 2.5f);
            Material white = Fx.Mat(new Color(0.85f, 0.97f, 1f), 3f);
            Transform root = coreGO.transform;

            Fx.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 0.3f, 0f), new Vector3(6.4f, 0.3f, 6.4f), darkStone);
            Fx.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 0.65f, 0f), new Vector3(6.8f, 0.06f, 6.8f), glowMat);
            Fx.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 1.0f, 0f), new Vector3(4.6f, 0.35f, 4.6f), stone);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 2.5f, 2.4f, Mathf.Sin(a) * 2.5f);
                GameObject pillar = Fx.Prim(PrimitiveType.Cube, root, p, new Vector3(0.7f, 3.6f, 0.7f), stone);
                pillar.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                Fx.Prim(PrimitiveType.Cube, root, p + new Vector3(0f, 1.95f, 0f), new Vector3(0.8f, 0.3f, 0.8f), glowMat);
            }
            GameObject ring = Fx.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 3.6f, 0f), new Vector3(5.6f, 0.05f, 5.6f), glowMat);
            ringA = ring.transform;

            GameObject cr = Fx.Prim(PrimitiveType.Cube, root, new Vector3(0f, 5.2f, 0f), new Vector3(1.6f, 2.8f, 1.6f), glowMat);
            cr.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            crystal = cr.transform;
            crystalRenderer = cr.GetComponent<Renderer>();
            GameObject orb = Fx.Prim(PrimitiveType.Sphere, root, new Vector3(0f, 5.2f, 0f), Vector3.one * 1.1f, white);
            innerOrb = orb.transform;

            GameObject lightGo = new GameObject("CoreLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 5.5f, 0f);
            coreLight = lightGo.AddComponent<Light>();
            coreLight.type = LightType.Point;
            coreLight.range = 28f;
            coreLight.intensity = 2.2f;
            coreLight.color = glow;
            coreLight.shadows = LightShadows.None;

            // solid body so players can't walk into it (no Hitable => vanilla hit code ignores it)
            CapsuleCollider col = coreGO.AddComponent<CapsuleCollider>();
            col.radius = CoreRadius - 0.4f;
            col.height = 6f;
            col.center = new Vector3(0f, 3f, 0f);

            auraRing = Fx.NewLine(root, 72, 0.18f, new Color(0.35f, 1f, 0.6f, 0.55f));
            Fx.SetCircle(auraRing, Position, Plugin.AuraRadius.Value, true);
        }

        private void DestroyVisual()
        {
            if (coreGO != null) Destroy(coreGO);
            coreGO = null;
            crystal = null;
            innerOrb = null;
            ringA = null;
            coreLight = null;
            auraRing = null;
            crystalRenderer = null;
            builtAt = new Vector3(float.NaN, 0f, 0f);
        }

        // ------------------------------------------------------------------ aura (local player, every machine)

        private void UpdateAura()
        {
            LocalInAura = false;
            if (!Exists || GameOverTriggered || !TD.LocalPlayerAlive) return;
            float d = TD.DistXZ(PlayerMovement.Instance.transform.position, Position);
            if (d > Plugin.AuraRadius.Value) return;
            LocalInAura = true;

            PlayerStatus ps = PlayerStatus.Instance;
            if (ps.hp >= ps.maxHp) { regenAcc = 0f; return; }
            regenAcc += (Plugin.AuraRegenPerSecond.Value + ps.maxHp * 0.01f) * Time.deltaTime;
            if (regenAcc >= 1f)
            {
                int heal = Mathf.FloorToInt(regenAcc);
                regenAcc -= heal;
                ps.Heal(heal);
            }
            if (auraRing != null)
            {
                float a = 0.45f + Mathf.Sin(Time.time * 4f) * 0.2f;
                Color c = new Color(0.35f, 1f, 0.6f, a);
                auraRing.startColor = c;
                auraRing.endColor = c;
            }
        }

        private void TryTeleportToCore()
        {
            if (teleportedThisSession || !Exists || !Plugin.TeleportToCoreOnStart.Value || !TD.LocalPlayerAlive || !TD.Playing) return;
            teleportedThisSession = true;
            Transform pt = PlayerMovement.Instance.transform;
            if (TD.DistXZ(pt.position, Position) < 40f) return;
            Vector2 off = UnityEngine.Random.insideUnitCircle.normalized * (CoreRadius + 6f + UnityEngine.Random.Range(0f, 4f));
            Vector3 dest = Position + new Vector3(off.x, 0f, off.y);
            RaycastHit hit;
            if (Physics.Raycast(dest + Vector3.up * 50f, Vector3.down, out hit, 200f, GameManager.instance.whatIsGround)) dest = hit.point;
            pt.position = dest + Vector3.up * 2f;
            try
            {
                Rigidbody rb = PlayerMovement.Instance.GetRb();
                if (rb != null) rb.velocity = Vector3.zero;
            }
            catch { }
            UIManager.ShowToast("Teleported to the Ancient Core.");
        }
    }
}
