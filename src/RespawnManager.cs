using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuckTD
{
    /// <summary>
    /// Core-based respawn. While the Ancient Core stands (and the final Game Over hasn't fired), a dead player
    /// gets a short pull-back death camera and is respawned next to the Core after RespawnSeconds.
    ///
    /// Host-authoritative: the host watches GameManager.players[*].dead (set by vanilla ServerHandle.PlayerDied),
    /// runs the timer, clears the server-side dead flags, picks the spawn point, applies it locally and broadcasts
    /// S_Respawn to every client. Clients only run the camera/overlay and, as a fail-safe, ask the host again if
    /// the respawn never arrives.
    /// </summary>
    internal class RespawnManager : MonoBehaviour
    {
        public static RespawnManager Instance;

        // host
        private readonly Dictionary<int, float> deadSince = new Dictionary<int, float>();
        private float hostPollTimer;

        // local player
        private bool localDead;
        private float localDeathTime;
        private Vector3 deathPos;
        private Vector3 camBackDir;
        private Vector3 camVel;
        private float orbitYaw;
        private bool camActive;
        private float requestTimer;

        private GUIStyle bigStyle, smallStyle;
        private float styleScale = -1f;

        /// <summary>True when dying should lead to a Core respawn instead of (potential) Game Over.</summary>
        public static bool CoreRespawnAvailable
        {
            get
            {
                if (!Plugin.EnableCoreRespawn.Value || !TD.Active || GameManager.instance == null) return false;
                if (GameManager.state == GameManager.GameState.GameOver) return false;
                CoreManager c = CoreManager.Instance;
                return c != null && c.Exists && !c.GameOverTriggered;
            }
        }

        public static float RespawnDelay
        {
            get { return Mathf.Max(1f, Plugin.RespawnSeconds.Value); }
        }

        /// <summary>MoveCamera.LateUpdate is skipped while this is true (see Patch_MoveCameraLateUpdate).</summary>
        public bool CameraOverride
        {
            get { return camActive; }
        }

        private void Awake()
        {
            Instance = this;
        }

        public void ResetState()
        {
            deadSince.Clear();
            localDead = false;
            camActive = false;
            camVel = Vector3.zero;
        }

        private void Update()
        {
            try
            {
                if (!TD.Active || !TD.InGame)
                {
                    if (localDead || camActive || deadSince.Count > 0) ResetState();
                    return;
                }
                if (TD.IsHost) HostUpdate();
                LocalUpdate();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("RespawnManager.Update: " + e.Message);
            }
        }

        // ================================================================ host

        private void HostUpdate()
        {
            if (GameManager.players == null) return;
            hostPollTimer -= Time.unscaledDeltaTime;
            if (hostPollTimer > 0f) return;
            hostPollTimer = 0.2f;

            List<int> due = null;
            List<int> gone = null;
            foreach (KeyValuePair<int, PlayerManager> kv in GameManager.players)
            {
                PlayerManager pm = kv.Value;
                if (pm == null || pm.disconnected || !pm.dead)
                {
                    if (deadSince.ContainsKey(kv.Key))
                    {
                        if (gone == null) gone = new List<int>();
                        gone.Add(kv.Key);
                    }
                    continue;
                }
                float since;
                if (!deadSince.TryGetValue(kv.Key, out since))
                {
                    deadSince[kv.Key] = Time.time;
                    continue;
                }
                // the timer keeps running while respawn is unavailable (e.g. Core not placed yet); it fires once it is
                if (CoreRespawnAvailable && Time.time - since >= RespawnDelay)
                {
                    if (due == null) due = new List<int>();
                    due.Add(kv.Key);
                }
            }
            if (gone != null) foreach (int id in gone) deadSince.Remove(id);
            // ids that left the game entirely
            if (deadSince.Count > 0)
            {
                List<int> stale = null;
                foreach (int id in deadSince.Keys)
                {
                    if (!GameManager.players.ContainsKey(id))
                    {
                        if (stale == null) stale = new List<int>();
                        stale.Add(id);
                    }
                }
                if (stale != null) foreach (int id in stale) deadSince.Remove(id);
            }
            if (due != null) foreach (int id in due) ServerRespawn(id);
        }

        /// <summary>Host: a client says its local player is still dead after the countdown.</summary>
        public void ServerOnRespawnRequest(int fromClient)
        {
            if (!TD.IsHost || !CoreRespawnAvailable || GameManager.players == null) return;
            PlayerManager pm;
            if (!GameManager.players.TryGetValue(fromClient, out pm) || pm == null) return;
            float since;
            bool known = deadSince.TryGetValue(fromClient, out since);
            // host already considers them alive (missed packet) -> just resend; otherwise respect the timer
            if (!pm.dead || !known || Time.time - since >= RespawnDelay - 1f) ServerRespawn(fromClient);
        }

        private void ServerRespawn(int id)
        {
            deadSince.Remove(id);
            PlayerManager pm;
            if (GameManager.players == null || !GameManager.players.TryGetValue(id, out pm) || pm == null) return;

            // server-side flags: without clearing Player.dead the next ServerHandle.PlayerDied would be ignored
            try
            {
                Client c;
                if (Server.clients != null && Server.clients.TryGetValue(id, out c) && c != null && c.player != null)
                    c.player.dead = false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Respawn: server flag reset failed: " + e.Message);
            }

            Vector3 pos = FindRespawnPoint(id);
            ApplyRespawn(id, pos);
            NetworkSync.SendRespawn(id, pos);
            Plugin.Log.LogInfo("Respawned player " + id + " at the Core " + pos);
        }

        /// <summary>Ground point on a ring around the Core, clear of towers, not in water.</summary>
        public static Vector3 FindRespawnPoint(int id)
        {
            CoreManager core = CoreManager.Instance;
            Vector3 center = core.Position;
            int mask = GameManager.instance != null ? (int)GameManager.instance.whatIsGround : Physics.DefaultRaycastLayers;
            float baseAngle = (id * 97f + Time.time * 37f) % 360f;
            for (int ring = 0; ring < 3; ring++)
            {
                float r = CoreManager.CoreRadius + 3f + ring * 2.5f;
                for (int i = 0; i < 12; i++)
                {
                    float a = (baseAngle + i * 30f) * Mathf.Deg2Rad;
                    Vector3 probe = center + new Vector3(Mathf.Cos(a) * r, 40f, Mathf.Sin(a) * r);
                    RaycastHit hit;
                    if (!Physics.Raycast(probe, Vector3.down, out hit, 120f, mask)) continue;
                    if (Vector3.Angle(hit.normal, Vector3.up) > 40f) continue;
                    if (World.Instance != null && World.Instance.water != null && hit.point.y < World.Instance.water.position.y + 0.5f) continue;
                    if (Mathf.Abs(hit.point.y - center.y) > 8f) continue;
                    if (NearTower(hit.point, 2.2f)) continue;
                    return hit.point + Vector3.up * 1.5f;
                }
            }
            return center + new Vector3(CoreManager.CoreRadius + 3f, 2f, 0f);
        }

        private static bool NearTower(Vector3 p, float dist)
        {
            if (TowerManager.Instance == null) return false;
            foreach (TowerEntity t in TowerManager.Instance.Towers.Values)
            {
                if (t != null && TD.DistXZ(t.transform.position, p) < dist) return true;
            }
            return false;
        }

        // ================================================================ all machines

        /// <summary>Bring player `id` back at `pos` (host locally, clients from S_Respawn).</summary>
        public void ApplyRespawn(int id, Vector3 pos)
        {
            PlayerManager pm;
            if (GameManager.players == null || !GameManager.players.TryGetValue(id, out pm) || pm == null) return;
            pm.dead = false;
            RemoveGraveSafe(pm);

            if (id == TD.MyId)
            {
                PlayerMovement mv = PlayerMovement.Instance;
                if (mv == null || PlayerStatus.Instance == null) return;
                mv.transform.position = pos;
                mv.gameObject.SetActive(true);
                Rigidbody rb = mv.GetRb();
                if (rb != null)
                {
                    rb.position = pos;
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                if (PlayerStatus.Instance.IsPlayerDead())
                {
                    // vanilla: full hp/shield/stamina/hunger, 3s invincibility, camera back to first person
                    PlayerStatus.Instance.Respawn();
                }
                EndDeathCam();
                if (MoveCamera.Instance != null)
                {
                    MoveCamera.Instance.CancelInvoke("StartSpectating");
                    MoveCamera.Instance.PlayerRespawn(pos);
                }
                UIManager.ShowToast("Respawned at the Ancient Core");
            }
            else
            {
                pm.gameObject.SetActive(true);
                pm.transform.position = pos;
                if (pm.onlinePlayer != null)
                {
                    pm.onlinePlayer.desiredPos = pos;
                    if (pm.onlinePlayer.rb != null)
                    {
                        pm.onlinePlayer.rb.position = pos;
                        pm.onlinePlayer.rb.velocity = Vector3.zero;
                    }
                }
                UIManager.ShowToast((pm.username ?? "A player") + " respawned at the Core");
            }
        }

        /// <summary>
        /// PlayerManager.graveId defaults to 0 (not -1) before the first death, so only remove an id that really
        /// is this player's grave; vanilla RemoveInteractItem would throw on a non-interactable object.
        /// </summary>
        private static void RemoveGraveSafe(PlayerManager pm)
        {
            try
            {
                int gid = pm.graveId;
                if (gid < 0 || ResourceManager.Instance == null) return;
                GameObject go;
                if (!ResourceManager.Instance.list.TryGetValue(gid, out go) || go == null)
                {
                    return;
                }
                GraveInteract grave = go.GetComponentInChildren<GraveInteract>();
                if (grave == null || grave.playerId != pm.id) return;
                pm.RemoveGrave();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Respawn: grave removal failed: " + e.Message);
            }
        }

        // ================================================================ local player: camera + overlay

        private void LocalUpdate()
        {
            bool dead = PlayerStatus.Instance != null && PlayerStatus.Instance.IsPlayerDead();
            if (dead && !localDead)
            {
                localDead = true;
                localDeathTime = Time.time;
                requestTimer = 3f;
                if (CoreRespawnAvailable) BeginDeathCam();
            }
            else if (!dead && localDead)
            {
                // respawned by us, or revived by vanilla (grave / totem)
                localDead = false;
                EndDeathCam();
            }
            if (!localDead) return;

            if (!CoreRespawnAvailable)
            {
                if (camActive) EndDeathCam();   // final Game Over: hand the camera back to vanilla
                return;
            }

            float elapsed = Time.time - localDeathTime;
            // camera fail-safe: if the host never answers, fall back to vanilla spectating
            if (camActive && elapsed > RespawnDelay + 15f) EndDeathCam();

            if (!TD.IsHost && elapsed > RespawnDelay + 2f)
            {
                requestTimer -= Time.unscaledDeltaTime;
                if (requestTimer <= 0f)
                {
                    requestTimer = 3f;
                    NetworkSync.ClientRequestRespawn();
                }
            }
        }

        private void BeginDeathCam()
        {
            MoveCamera mc = MoveCamera.Instance;
            if (mc == null) return;
            Vector3 p = PlayerMovement.Instance != null ? PlayerMovement.Instance.transform.position : mc.transform.position;
            if (p.y < -100f && CoreManager.Instance != null) p = CoreManager.Instance.Position;
            deathPos = p;
            Vector3 fwd = mc.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            camBackDir = -fwd.normalized;
            camVel = Vector3.zero;
            orbitYaw = 0f;
            camActive = true;
        }

        private void EndDeathCam()
        {
            if (!camActive) return;
            camActive = false;
            MoveCamera mc = MoveCamera.Instance;
            if (mc != null && mc.transform.parent != null) mc.transform.parent = null;
        }

        /// <summary>Called instead of MoveCamera.LateUpdate while the death camera is active.</summary>
        public void DriveCamera(MoveCamera mc)
        {
            Transform t = mc.transform;
            if (t.parent != null) t.parent = null;
            float e = Time.time - localDeathTime;
            float dt = Time.deltaTime;
            int mask = mc.whatIsGround;

            float k = 1f - Mathf.Exp(-e * 0.9f);            // eased 0 -> 1 over ~4s
            orbitYaw += dt * 7f;                             // slow drift around the corpse
            Vector3 back = Quaternion.Euler(0f, orbitYaw, 0f) * camBackDir;
            Vector3 focus = deathPos + Vector3.up * 1f;
            float dist = Mathf.Lerp(2f, 14f, k);
            float height = Mathf.Lerp(1.5f, 10f, k);
            Vector3 desired = focus + back * dist + Vector3.up * height;

            // don't clip into terrain/rocks between the corpse and the camera
            Vector3 dir = desired - focus;
            float len = dir.magnitude;
            RaycastHit hit;
            if (len > 0.01f && Physics.SphereCast(focus, 0.4f, dir / len, out hit, len, mask, QueryTriggerInteraction.Ignore))
            {
                desired = focus + dir / len * Mathf.Max(1f, hit.distance - 0.3f);
            }
            // keep above the ground directly below the camera
            if (Physics.Raycast(desired + Vector3.up * 60f, Vector3.down, out hit, 120f, mask, QueryTriggerInteraction.Ignore)
                && desired.y < hit.point.y + 1.2f)
            {
                desired.y = hit.point.y + 1.2f;
            }

            t.position = Vector3.SmoothDamp(t.position, desired, ref camVel, 0.45f, Mathf.Infinity, dt);
            Vector3 look = focus - t.position;
            if (look.sqrMagnitude > 0.01f)
            {
                t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-4f * dt));
            }
        }

        private void OnGUI()
        {
            if (!localDead || !TD.Active || !CoreRespawnAvailable || PlayerStatus.Instance == null || !PlayerStatus.Instance.IsPlayerDead()) return;
            EnsureStyles();
            float remaining = RespawnDelay - (Time.time - localDeathTime);
            string text = remaining > 0f
                ? "RESPAWNING AT CORE IN " + Mathf.CeilToInt(remaining) + "..."
                : "RESPAWNING AT CORE...";
            float s = styleScale;
            float w = 620f * s, h = 86f * s;
            Rect r = new Rect((Screen.width - w) / 2f, Screen.height * 0.68f, w, h);
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(r.x, r.y + 8f * s, r.width, 44f * s), text, bigStyle);
            float frac = Mathf.Clamp01(1f - remaining / RespawnDelay);
            Rect bar = new Rect(r.x + 40f * s, r.y + 56f * s, (r.width - 80f * s), 6f * s);
            GUI.color = new Color(1f, 1f, 1f, 0.2f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(0.45f, 0.9f, 1f, 0.95f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * frac, bar.height), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(r.x, r.y + 64f * s, r.width, 20f * s), "The Ancient Core still stands", smallStyle);
        }

        private void EnsureStyles()
        {
            float s = Mathf.Max(0.6f, Screen.height / 1080f);
            if (bigStyle != null && Mathf.Approximately(s, styleScale)) return;
            styleScale = s;
            bigStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(30 * s),
                fontStyle = FontStyle.Bold,
                richText = false
            };
            bigStyle.normal.textColor = new Color(0.85f, 0.97f, 1f);
            smallStyle = new GUIStyle(bigStyle)
            {
                fontSize = Mathf.RoundToInt(14 * s),
                fontStyle = FontStyle.Normal
            };
            smallStyle.normal.textColor = new Color(0.7f, 0.85f, 0.9f, 0.85f);
        }
    }
}
