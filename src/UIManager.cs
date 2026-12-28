using System;
using System.Collections.Generic;
using UnityEngine;

namespace MuckTD
{
    /// <summary>Minimal IMGUI: Core HUD, alerts/toasts, tower panel (T), placement ghost, world labels, hotkeys.</summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance;

        public bool PanelOpen;
        public bool Placing;
        private TowerType placingType;
        private GameObject ghost;
        private LineRenderer ghostRange;
        private Vector3 ghostPos;
        private bool ghostValid;
        private string ghostReason;
        private float ghostYaw;

        private TowerEntity selected;
        private Vector2 scroll;

        private class Msg
        {
            public string Text;
            public Color Color;
            public float Start;
            public float Duration;
            public bool Big;
        }

        private Msg alert;
        private readonly List<Msg> toasts = new List<Msg>();

        private Texture2D whiteTex;
        private GUIStyle boxStyle, titleStyle, textStyle, smallStyle, centerStyle, alertStyle, buttonStyle, headerStyle, labelStyle;
        private float stylesScale = -1f;

        public static bool CapturesInput
        {
            get { return Instance != null && (Instance.PanelOpen || Instance.Placing); }
        }

        private void Awake()
        {
            Instance = this;
        }

        public void ResetState()
        {
            if (PanelOpen) ClosePanel();
            CancelPlacing();
            selected = null;
            alert = null;
            toasts.Clear();
        }

        // ================================================================ messages

        public static void ShowAlert(string text, Color color, float duration, bool big = false)
        {
            if (Instance == null) return;
            Instance.alert = new Msg { Text = text, Color = color, Start = Time.unscaledTime, Duration = duration, Big = big };
        }

        public static void ShowToast(string text, bool warn = false)
        {
            if (Instance == null) return;
            Instance.toasts.Add(new Msg { Text = text, Color = warn ? new Color(1f, 0.6f, 0.45f) : new Color(0.85f, 0.95f, 1f), Start = Time.unscaledTime, Duration = 3f });
            if (Instance.toasts.Count > 4) Instance.toasts.RemoveAt(0);
        }

        // ================================================================ input

        private static bool Typing
        {
            get
            {
                try
                {
                    return (ChatBox.Instance != null && ChatBox.Instance.typing) || (OtherInput.Instance != null && OtherInput.Instance.paused);
                }
                catch { return false; }
            }
        }

        private void Update()
        {
            try
            {
                Vfx.Tick();
                WaveGuide.Tick();
                if (!TD.Active || !TD.InGame || GameManager.state == GameManager.GameState.GameOver)
                {
                    if (PanelOpen) ClosePanel();
                    if (Placing) CancelPlacing();
                    return;
                }
                if (!TD.LocalPlayerAlive)
                {
                    if (PanelOpen) ClosePanel();
                    if (Placing) CancelPlacing();
                }

                if (!Typing)
                {
                    if (Input.GetKeyDown(Plugin.KeyTogglePanel.Value))
                    {
                        if (Placing) CancelPlacing();
                        else if (PanelOpen) ClosePanel();
                        else if (TD.LocalPlayerAlive) OpenPanel();
                    }
                    if (Input.GetKeyDown(Plugin.KeyPlaceCore.Value)) HotkeyPlaceCore();
                    if (Input.GetKeyDown(Plugin.KeySkipWave.Value)) HotkeySkip();
                }
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (PanelOpen) ClosePanel();
                    if (Placing) CancelPlacing();
                }

                if (PanelOpen)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    OtherInput.lockCamera = true;
                }
                if (Placing) UpdatePlacing();
                UpdateSelection();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("UIManager.Update: " + e);
            }
        }

        private void HotkeyPlaceCore()
        {
            if (!TD.IsHost) { ShowToast("Only the host can place the Core.", true); return; }
            if (!TD.Playing || !TD.LocalPlayerAlive) return;
            Vector3 p;
            if (CoreManager.GroundInFrontOfPlayer(7f, out p)) CoreManager.Instance.ServerPlaceCore(p, false);
            else ShowToast("No valid ground in front of you.", true);
        }

        private void HotkeySkip()
        {
            if (!TD.IsHost) { ShowToast("Only the host can call the next wave.", true); return; }
            WaveManager.Instance.ServerSkip();
        }

        private void OpenPanel()
        {
            PanelOpen = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            OtherInput.lockCamera = true;
        }

        private void ClosePanel()
        {
            PanelOpen = false;
            bool otherUi = false;
            try
            {
                otherUi = (InventoryUI.Instance != null && InventoryUI.Instance.gameObject.activeInHierarchy) || (OtherInput.Instance != null && OtherInput.Instance.paused);
            }
            catch { }
            if (!otherUi)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                OtherInput.lockCamera = false;
            }
        }

        private void UpdateSelection()
        {
            if (TowerManager.Instance == null || PlayerMovement.Instance == null)
            {
                selected = null;
                return;
            }
            if (PanelOpen && selected != null && Vector3.Distance(selected.transform.position, PlayerMovement.Instance.transform.position) < 14f) return;
            selected = TowerManager.Instance.NearestTower(PlayerMovement.Instance.transform.position, 12f);
        }

        // ================================================================ placement

        private void BeginPlacing(TowerType type)
        {
            if (!Items.CanAfford(TowerDefs.TierCost(type, 1)))
            {
                ShowToast("Not enough materials: " + Items.Describe(TowerDefs.TierCost(type, 1), false), true);
                return;
            }
            ClosePanel();
            Placing = true;
            placingType = type;
            ghost = new GameObject("MuckTD_Ghost");
            Fx.Prim(PrimitiveType.Cylinder, ghost.transform, new Vector3(0f, 1.75f, 0f), new Vector3(1.8f, 1.75f, 1.8f), Fx.AlphaMat(new Color(0.4f, 1f, 0.5f, 0.35f)));
            ghostRange = Fx.NewLine(null, 64, 0.12f, new Color(1f, 1f, 1f, 0.6f));
            ShowToast("Placing " + TowerDefs.Get(type).Name + ": LMB place, RMB/" + Plugin.KeyTogglePanel.Value + " cancel");
        }

        private void CancelPlacing()
        {
            Placing = false;
            if (ghost != null) Destroy(ghost);
            if (ghostRange != null) Destroy(ghostRange.gameObject);
            ghost = null;
            ghostRange = null;
        }

        private void UpdatePlacing()
        {
            if (ghost == null || PlayerMovement.Instance == null) { CancelPlacing(); return; }
            Transform cam = PlayerMovement.Instance.playerCam;
            RaycastHit hit;
            ghostValid = false;
            ghostReason = "Look at the ground";
            if (cam != null && Physics.Raycast(cam.position, cam.forward, out hit, 30f, GameManager.instance.whatIsGround))
            {
                ghostPos = hit.point;
                ghostReason = TowerManager.Instance.ValidatePlacement(ghostPos);
                if (ghostReason == null && Vector3.Angle(hit.normal, Vector3.up) > 35f) ghostReason = "Too steep";
                ghostValid = ghostReason == null;
                ghost.SetActive(true);
                ghost.transform.position = ghostPos;
                Vector3 f = TD.XZ(cam.forward);
                ghostYaw = f.sqrMagnitude > 0.01f ? Quaternion.LookRotation(f).eulerAngles.y : 0f;
                Fx.SetColor(ghost.transform.GetChild(0).gameObject, Fx.AlphaMat(ghostValid ? new Color(0.4f, 1f, 0.5f, 0.35f) : new Color(1f, 0.3f, 0.3f, 0.35f)));
                Fx.SetCircle(ghostRange, ghostPos, TowerDefs.Range(placingType, 1), true);
                ghostRange.gameObject.SetActive(true);
            }
            else
            {
                ghost.SetActive(false);
                if (ghostRange != null) ghostRange.gameObject.SetActive(false);
            }

            if (Input.GetMouseButtonDown(1))
            {
                CancelPlacing();
                return;
            }
            if (Input.GetMouseButtonDown(0))
            {
                if (!ghostValid)
                {
                    ShowToast(ghostReason ?? "Invalid spot", true);
                    return;
                }
                TowerType t = placingType;
                Vector3 pos = ghostPos;
                float yaw = ghostYaw;
                CancelPlacing();
                TowerManager.Instance.RequestBuild(t, pos, yaw);
            }
        }

        // ================================================================ drawing

        private void EnsureStyles()
        {
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.75f, 2f);
            if (whiteTex == null)
            {
                whiteTex = new Texture2D(1, 1);
                whiteTex.SetPixel(0, 0, Color.white);
                whiteTex.Apply();
                whiteTex.hideFlags = HideFlags.HideAndDontSave;
            }
            if (Mathf.Abs(scale - stylesScale) < 0.01f && boxStyle != null) return;
            stylesScale = scale;
            Texture2D bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.05f, 0.06f, 0.09f, 0.82f));
            bg.Apply();
            bg.hideFlags = HideFlags.HideAndDontSave;

            boxStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8) };
            boxStyle.normal.background = bg;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15 * scale), fontStyle = FontStyle.Bold, richText = true, clipping = TextClipping.Overflow };
            titleStyle.normal.textColor = new Color(0.85f, 0.95f, 1f);
            headerStyle = new GUIStyle(titleStyle) { fontSize = Mathf.RoundToInt(13 * scale) };
            headerStyle.normal.textColor = new Color(1f, 0.82f, 0.45f);
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(13 * scale), richText = true, wordWrap = true, clipping = TextClipping.Overflow };
            textStyle.normal.textColor = Color.white;
            smallStyle = new GUIStyle(textStyle) { fontSize = Mathf.RoundToInt(11 * scale) };
            smallStyle.normal.textColor = new Color(0.78f, 0.8f, 0.85f);
            centerStyle = new GUIStyle(textStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            labelStyle = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false, fontStyle = FontStyle.Bold };
            alertStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(26 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(12 * scale), richText = true };
        }

        private void OnGUI()
        {
            try
            {
                if (!TD.Active || !TD.InGame) return;
                EnsureStyles();
                GUI.depth = -50;
                DrawWorldLabels();
                DrawBossMarkers();
                DrawHud();
                if (!PanelOpen && Time.unscaledTime - WaveReport.ShownAt < 16f) DrawReport();
                DrawAlert();
                DrawToasts();
                if (Placing) DrawPlacingHint();
                if (PanelOpen) DrawPanel();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("UIManager.OnGUI: " + e.Message);
            }
        }

        private void Bar(Rect r, float ratio, Color fill, Color back)
        {
            Color old = GUI.color;
            GUI.color = back;
            GUI.DrawTexture(r, whiteTex);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(ratio), r.height), whiteTex);
            GUI.color = old;
        }

        private readonly Vector3[] corners = new Vector3[4];

        /// <summary>Distance from the top of the screen to the lower edge of the game's boss bar; 0 while no boss is shown.</summary>
        private float BossBarBottom()
        {
            BossUI boss = BossUI.Instance;
            if (boss == null || boss.currentBoss == null || boss.hpBar == null || !boss.layout.gameObject.activeInHierarchy) return 0f;
            boss.hpBar.rectTransform.GetWorldCorners(corners);
            return Mathf.Clamp(Screen.height - corners[0].y, 0f, Screen.height * 0.25f);
        }

        private void DrawHud()
        {
            CoreManager core = CoreManager.Instance;
            WaveManager wave = WaveManager.Instance;
            float s = stylesScale;
            float w = 480f * s;
            float x = (Screen.width - w) * 0.5f;
            float y = Mathf.Max(8f * s, BossBarBottom() + 6f * s);
            float lineH = 20f * s;

            List<string> extra = new List<string>();
            bool active = wave.State == WaveState.Spawning || wave.State == WaveState.Fighting;
            string spikeLine = null;
            if (active && wave.CurrentSpike.Length > 0) spikeLine = "!! SPIKE WAVE: " + wave.CurrentSpike + " !!";
            else if (!active && wave.TonightSpike.Length > 0 && DayCycle.time < 0.5f) spikeLine = "WARNING - TONIGHT: " + wave.TonightSpike;
            float h = 3 * lineH + 16f * s + (spikeLine != null ? lineH : 0f) + (core.LocalInAura ? lineH : 0f) + (wave.ClockPaused ? lineH : 0f) + 10f * s;

            GUI.Box(new Rect(x, y, w, h), GUIContent.none, boxStyle);
            float cx = x + 10f * s;
            float cw = w - 20f * s;
            float cy = y + 6f * s;

            if (!core.Exists)
            {
                GUI.Label(new Rect(cx, cy, cw, lineH), "<b>ANCIENT CORE</b> - not placed" + (TD.IsHost ? " (press " + Plugin.KeyPlaceCore.Value + ")" : " (waiting for host)"), textStyle);
            }
            else
            {
                GUI.Label(new Rect(cx, cy, cw * 0.6f, lineH), "<b>ANCIENT CORE</b>", titleStyle);
                string shield = core.GameOverTriggered ? "<color=#FF4444><b>DESTROYED</b></color>"
                    : core.BreakUsed ? "<color=#FF8844><b>[ ] SHIELD BROKEN - LAST LIFE</b></color>"
                    : "<color=#66E0FF><b>[#] SHIELD x1</b></color>";
                GUI.Label(new Rect(cx + cw * 0.4f, cy, cw * 0.6f, lineH), shield, new GUIStyle(textStyle) { alignment = TextAnchor.UpperRight });
            }
            cy += lineH + 2f * s;

            float ratio = core.MaxHp > 0 ? core.Hp / (float)core.MaxHp : 0f;
            Color fill = Color.Lerp(new Color(1f, 0.2f, 0.15f), core.BreakUsed ? new Color(1f, 0.6f, 0.2f) : new Color(0.3f, 0.85f, 1f), ratio);
            if (Time.time - core.LastDamageTime < 0.15f) fill = Color.white;
            Rect bar = new Rect(cx, cy, cw, 16f * s);
            Bar(bar, ratio, fill, new Color(0.15f, 0.15f, 0.18f, 0.9f));
            GUI.Label(bar, core.Exists ? core.Hp.ToString("N0") + " / " + core.MaxHp.ToString("N0") : "-", centerStyle);
            cy += 16f * s + 4f * s;

            int day = GameManager.instance.currentDay;
            string phase;
            if (wave.State == WaveState.Over) phase = "<color=#FF4444>GAME OVER</color>";
            else if (wave.ClockPaused) phase = "<color=#9EE493>EXTRA PREP</color>";
            else if (active) phase = "<color=#FF9966>WAVE ACTIVE</color>";
            else if (wave.State == WaveState.Cleared) phase = "<color=#9EE493>WAVE CLEARED</color>";
            else phase = DayCycle.time < 0.5f ? "<color=#FFE08A>DAY - PREP</color>" : "<color=#AABBFF>NIGHT</color>";
            int waveNo = active ? wave.WaveDay + 1 : Mathf.Max(0, day) + 1;
            string line = "DAY <b>" + day + "</b>   |   WAVE <b>" + waveNo + "</b>   |   " + phase + (active ? "   |   ENEMIES <b>" + wave.EnemiesLeft + "</b>" : "");
            GUI.Label(new Rect(cx, cy, cw, lineH), line, centerStyle);
            cy += lineH;

            if (spikeLine != null)
            {
                float a = 0.55f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 0.45f;
                Color c = active ? new Color(1f, 0.4f, 0.2f, a) : new Color(1f, 0.75f, 0.3f, a);
                GUIStyle st = new GUIStyle(centerStyle) { fontStyle = FontStyle.Bold };
                st.normal.textColor = c;
                GUI.Label(new Rect(cx, cy, cw, lineH), spikeLine, st);
                cy += lineH;
            }
            if (wave.ClockPaused)
            {
                GUI.Label(new Rect(cx, cy, cw, lineH), "<color=#9EE493>Clock frozen - extra prep time: <b>" + Mathf.CeilToInt(wave.PrepPauseLeft) + "s</b></color>", centerStyle);
                cy += lineH;
            }
            if (core.LocalInAura)
            {
                GUI.Label(new Rect(cx, cy, cw, lineH), "<color=#7CFFA0><b>CORE AURA</b>  +" + Plugin.AuraRegenPerSecond.Value.ToString("0") + " HP/s (+1%)   x" + Plugin.AuraDamageMultiplier.Value.ToString("0.00") + " damage</color>", centerStyle);
            }

            if (!active && wave.State != WaveState.Over && !PanelOpen && !Placing && WaveGuide.FirstTowerHint)
            {
                GUI.Label(new Rect(x - 200f * s, y + h + 4f * s, w + 400f * s, 26f * s), "<color=#FFD27A><b>Press [" + Plugin.KeyTogglePanel.Value + "] to build your first tower</b>" + (Plugin.ShowEnemyPaths.Value ? " - enemies come along the orange arrows" : "") + "</color>", centerStyle);
                return;
            }

            // small hint under the HUD
            GUI.Label(new Rect(x, y + h + 2f * s, w, lineH), "<color=#AAB4C8>[" + Plugin.KeyTogglePanel.Value + "] Towers" + (TD.IsHost ? "   [" + Plugin.KeyPlaceCore.Value + "] Move Core   [" + Plugin.KeySkipWave.Value + "] Call Next Wave" : "") + "</color>", new GUIStyle(smallStyle) { alignment = TextAnchor.UpperCenter });
        }

        private void DrawAlert()
        {
            if (alert == null) return;
            float t = Time.unscaledTime - alert.Start;
            if (t > alert.Duration)
            {
                alert = null;
                return;
            }
            float a = Mathf.Clamp01((alert.Duration - t) / 1f) * Mathf.Clamp01(t / 0.2f);
            if (alert.Big && t < 1.5f)
            {
                Color old = GUI.color;
                GUI.color = new Color(alert.Color.r, alert.Color.g, alert.Color.b, 0.18f * (1f - t / 1.5f) * (0.6f + 0.4f * Mathf.Sin(t * 20f)));
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), whiteTex);
                GUI.color = old;
            }
            float w = Mathf.Min(Screen.width * 0.8f, 1100f * stylesScale);
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.24f, w, 90f * stylesScale);
            GUIStyle st = new GUIStyle(alertStyle);
            if (!alert.Big) st.fontSize = Mathf.RoundToInt(20 * stylesScale);
            st.normal.textColor = new Color(0f, 0f, 0f, a * 0.8f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), alert.Text, st);
            st.normal.textColor = new Color(alert.Color.r, alert.Color.g, alert.Color.b, a);
            GUI.Label(r, alert.Text, st);
        }

        private void DrawToasts()
        {
            float s = stylesScale;
            float y = Screen.height - 150f * s;
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                Msg m = toasts[i];
                float t = Time.unscaledTime - m.Start;
                if (t > m.Duration)
                {
                    toasts.RemoveAt(i);
                    continue;
                }
                float a = Mathf.Clamp01((m.Duration - t) / 0.6f);
                GUIStyle st = new GUIStyle(centerStyle) { fontStyle = FontStyle.Bold };
                st.normal.textColor = new Color(m.Color.r, m.Color.g, m.Color.b, a);
                GUI.Label(new Rect(0, y, Screen.width, 22f * s), m.Text, st);
                y -= 24f * s;
            }
        }

        private void DrawPlacingHint()
        {
            string txt = "Placing <b>" + TowerDefs.Get(placingType).Name + "</b>  -  " + (ghostValid ? "<color=#9EE493>valid spot</color>" : "<color=#FF7A7A>" + (ghostReason ?? "invalid") + "</color>") + "    LMB place  |  RMB cancel   Cost: " + Items.Describe(TowerDefs.TierCost(placingType, 1), true);
            GUI.Label(new Rect(0, Screen.height - 190f * stylesScale, Screen.width, 24f * stylesScale), txt, centerStyle);
        }

        private void DrawWorldLabels()
        {
            Camera cam = Camera.main;
            if (cam == null || TowerManager.Instance == null) return;
            Vector3 camPos = cam.transform.position;
            float s = stylesScale;
            foreach (TowerEntity t in TowerManager.Instance.Towers.Values)
            {
                if (t == null) continue;
                Vector3 wp = t.transform.position + Vector3.up * (t.Tier >= 5 ? 6.2f : 5f);
                float d = Vector3.Distance(camPos, wp);
                if (d > 45f) continue;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0f) continue;
                float gx = sp.x, gy = Screen.height - sp.y;
                float w = 120f * s;
                string name = t.Def.Name + " <color=#FFD27A>T" + t.Tier + "</color>";
                if (t.Disabled) name = "<color=#FF5555>DISABLED</color> " + t.Def.Name;
                GUI.Label(new Rect(gx - w, gy - 30f * s, w * 2f, 18f * s), name, labelStyle);
                if (t.Disabled || t.Hp < t.MaxHp || t == selected)
                {
                    float r = t.MaxHp > 0 ? t.Hp / (float)t.MaxHp : 0f;
                    Bar(new Rect(gx - 30f * s, gy - 12f * s, 60f * s, 5f * s), r, Color.Lerp(Color.red, Color.green, r), new Color(0f, 0f, 0f, 0.7f));
                }
            }
        }

        private readonly List<Mob> bosses = new List<Mob>();
        private float nextBossLook;

        /// <summary>Where bosses and the last enemies of a wave are while they are far away; at the edge of the screen when out of sight.</summary>
        private void DrawBossMarkers()
        {
            Camera cam = Camera.main;
            if (cam == null || !WaveManager.Instance.WaveActive) return;
            if (Time.unscaledTime > nextBossLook)
            {
                nextBossLook = Time.unscaledTime + 0.5f;
                bosses.Clear();
                bool last = WaveManager.Instance.State == WaveState.Fighting && WaveManager.Instance.EnemiesLeft <= 3;
                foreach (Mob m in TowerManager.Instance.HostileMobs())
                {
                    TDMob td = last ? m.GetComponent<TDMob>() : null;
                    if (TowerEntity.IsBoss(m) || (td != null && td.IsWaveMob)) bosses.Add(m);
                }
            }
            float s = stylesScale;
            foreach (Mob m in bosses)
            {
                if (m == null || m.hitable == null || m.hitable.hp <= 0) continue;
                float d = Vector3.Distance(cam.transform.position, m.transform.position);
                if (d < 22f) continue;
                Vector3 p = cam.WorldToScreenPoint(m.transform.position + Vector3.up * 6f);
                float x = p.x, y = Screen.height - p.y;
                if (p.z < 0f)
                {
                    x = p.x > Screen.width * 0.5f ? 0f : Screen.width;
                    y = Screen.height * 0.5f;
                }
                x = Mathf.Clamp(x, 110f * s, Screen.width - 110f * s);
                y = Mathf.Clamp(y, 170f * s, Screen.height - 220f * s);
                Creature c = m.GetComponent<Creature>();
                string name = c != null && c.Def != null ? c.Def.Name : m.mobType.name;
                GUI.Label(new Rect(x - 150f * s, y - 32f * s, 300f * s, 22f * s), (TowerEntity.IsBoss(m) ? "<color=#FF7A50><b>" : "<color=#FFC46B><b>") + name.ToUpperInvariant() + "</b></color>  " + Mathf.RoundToInt(d) + " m", centerStyle);
                Bar(new Rect(x - 40f * s, y - 9f * s, 80f * s, 5f * s), m.hitable.hp / (float)Mathf.Max(1, m.hitable.maxHp), new Color(1f, 0.4f, 0.25f), new Color(0f, 0f, 0f, 0.6f));
            }
        }

        private void DrawReport()
        {
            float s = stylesScale, w = 400f * s, line = 23f * s;
            List<string> l = WaveReport.Lines();
            float h = 46f * s + l.Count * line, x = Screen.width - w - 20f * s, y = Screen.height * 0.3f;
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, boxStyle);
            GUI.Label(new Rect(x + 14f * s, y + 8f * s, w, line), "<b>WAVE " + WaveReport.Wave + " REPORT</b>", headerStyle);
            for (int i = 0; i < l.Count; i++) GUI.Label(new Rect(x + 14f * s, y + 36f * s + i * line, w - 24f * s, line), l[i], textStyle);
        }

        private void DrawPanel()
        {
            float s = stylesScale;
            float w = 440f * s;
            float h = Mathf.Min(Screen.height - 160f * s, 860f * s);
            Rect area = new Rect(16f * s, 130f * s, w, h);
            GUI.Box(area, GUIContent.none, boxStyle);
            GUILayout.BeginArea(new Rect(area.x + 8f * s, area.y + 6f * s, area.width - 16f * s, area.height - 12f * s));
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>TOWER WORKSHOP</b>", titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close [" + Plugin.KeyTogglePanel.Value + "]", buttonStyle, GUILayout.Width(90f * s))) ClosePanel();
            GUILayout.EndHorizontal();
            if (Items.FreeBuild) GUILayout.Label("<color=#7CFC00>FreeBuildForTesting is ON - no material costs.</color>", smallStyle);

            scroll = GUILayout.BeginScrollView(scroll);

            // ---- build list
            GUILayout.Label("BUILD (Tier 1: Wood + Rock)", headerStyle);
            foreach (TowerDef d in TowerDefs.All)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button((d.Special ? "* " : "") + d.Name, buttonStyle, GUILayout.Width(140f * s))) BeginPlacing(d.Type);
                GUILayout.BeginVertical();
                GUILayout.Label(StatLine(d.Type, 1), smallStyle);
                GUILayout.Label(Items.Describe(TowerDefs.TierCost(d.Type, 1), true), smallStyle);
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
                GUILayout.Label("<i>" + d.Role + "</i>", smallStyle);
                GUILayout.Space(2f * s);
            }

            // ---- selected tower
            GUILayout.Space(6f * s);
            GUILayout.Label("SELECTED TOWER", headerStyle);
            TowerEntity t = selected;
            if (t == null)
            {
                GUILayout.Label("Walk within 12m of a tower to select it.", smallStyle);
            }
            else
            {
                GUILayout.Label("<b>" + t.Def.Name + "</b>  T" + t.Tier + " <color=#FFD27A>" + TowerDefs.TierNames[t.Tier] + "</color>" + (t.Disabled ? "  <color=#FF5555><b>DISABLED</b></color>" : ""), textStyle);
                Rect hr = GUILayoutUtility.GetRect(w - 40f * s, 14f * s);
                float r = t.MaxHp > 0 ? t.Hp / (float)t.MaxHp : 0f;
                Bar(hr, r, Color.Lerp(Color.red, new Color(0.3f, 0.9f, 0.4f), r), new Color(0.15f, 0.15f, 0.18f, 0.9f));
                GUI.Label(hr, "HP " + t.Hp + " / " + t.MaxHp, centerStyle);
                GUILayout.Label(StatLine(t.Type, t.Tier) + (t.AmpDamage > 0f ? "  <color=#FFD27A>(amp +" + Mathf.RoundToInt(t.AmpDamage * 100f) + "% dmg, +" + Mathf.RoundToInt(t.AmpRate * 100f) + "% rate)</color>" : ""), smallStyle);
                GUILayout.Label((t.Tier >= 5 ? "<color=#FF99FF>ELITE: " : "<color=#C9A0FF>T5 Elite: ") + t.Def.EliteText + "</color>", smallStyle);

                if (t.Tier < TowerDefs.MaxTier)
                {
                    List<Cost> up = TowerDefs.TierCost(t.Type, t.Tier + 1);
                    GUILayout.BeginHorizontal();
                    GUI.enabled = !t.Disabled;
                    if (GUILayout.Button("Upgrade -> T" + (t.Tier + 1) + " " + TowerDefs.TierNames[t.Tier + 1], buttonStyle, GUILayout.Width(210f * s))) TowerManager.Instance.RequestUpgrade(t);
                    GUI.enabled = true;
                    GUILayout.Label(Items.Describe(up, true), smallStyle);
                    GUILayout.EndHorizontal();
                    GUILayout.Label("Next: " + StatLine(t.Type, t.Tier + 1), smallStyle);
                }
                else
                {
                    GUILayout.Label("<color=#FF99FF>Max tier reached.</color>", smallStyle);
                }
                if (t.Disabled || t.Hp < t.MaxHp)
                {
                    List<Cost> rc = TowerDefs.RepairCost(t.Type, t.Tier, t.Hp, t.MaxHp);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button(t.Disabled ? "Repair (re-enable)" : "Repair to full", buttonStyle, GUILayout.Width(210f * s))) TowerManager.Instance.RequestRepair(t);
                    GUILayout.Label(Items.Describe(rc, true), smallStyle);
                    GUILayout.EndHorizontal();
                }
                int dealt;
                if (WaveReport.ByTower.TryGetValue(t.Id, out dealt)) GUILayout.Label("Last wave: " + dealt.ToString("N0") + " damage (" + Mathf.RoundToInt(100f * dealt / Mathf.Max(1, WaveReport.Total)) + "% of all)", smallStyle);
                if (TowerDefs.HasModes(t.Type))
                {
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Target: " + TowerDefs.ModeNames[(int)t.Mode], buttonStyle, GUILayout.Width(205f * s))) TowerManager.Instance.RequestTarget(t, (TargetMode)(((int)t.Mode + 1) % TowerDefs.ModeNames.Length), false);
                    if (GUILayout.Button("Apply to all of this type", buttonStyle, GUILayout.Width(172f * s))) TowerManager.Instance.RequestTarget(t, t.Mode, true);
                    GUILayout.EndHorizontal();
                }
                if (GUILayout.Button("Demolish (no refund)", buttonStyle, GUILayout.Width(210f * s))) TowerManager.Instance.RequestDemolish(t);
            }

            // ---- core
            GUILayout.Space(6f * s);
            GUILayout.Label("ANCIENT CORE", headerStyle);
            CoreManager core = CoreManager.Instance;
            if (core != null && core.Exists)
            {
                List<Cost> cc = TowerDefs.CoreRepairCost(TD.Day);
                GUILayout.BeginHorizontal();
                GUI.enabled = core.Hp < core.MaxHp && !core.GameOverTriggered;
                if (GUILayout.Button("Repair Core +20%", buttonStyle, GUILayout.Width(210f * s))) TowerManager.Instance.RequestRepairCore();
                GUI.enabled = true;
                GUILayout.Label(Items.Describe(cc, true), smallStyle);
                GUILayout.EndHorizontal();
                GUILayout.Label("Aura " + Plugin.AuraRadius.Value.ToString("0") + "m: +" + Plugin.AuraRegenPerSecond.Value.ToString("0") + " HP/s (+1% max), x" + Plugin.AuraDamageMultiplier.Value.ToString("0.00") + " damage.  Emergency Break: " + (core.BreakUsed ? "<color=#FF8844>USED</color>" : "<color=#66E0FF>READY</color>"), smallStyle);
            }
            else GUILayout.Label("Not placed yet.", smallStyle);

            // ---- the last wave
            if (WaveReport.Wave > 0)
            {
                GUILayout.Space(6f * s);
                GUILayout.Label("WAVE " + WaveReport.Wave + " REPORT", headerStyle);
                foreach (string line in WaveReport.Lines()) GUILayout.Label(line, smallStyle);
            }

            // ---- waves
            GUILayout.Space(6f * s);
            GUILayout.Label("WAVES", headerStyle);
            if (TD.IsHost)
            {
                GUI.enabled = !WaveManager.Instance.WaveActive;
                if (GUILayout.Button("Call Next Wave [" + Plugin.KeySkipWave.Value + "]", buttonStyle, GUILayout.Width(300f * s))) WaveManager.Instance.ServerSkip();
                GUI.enabled = true;
            }
            else GUILayout.Label("Only the host can call the next wave.", smallStyle);
            string tonight = WaveManager.Instance.TonightSpike;
            GUILayout.Label("Spikes: Day 4/6 rush, 8 check, 12 swarm, 16 armored, every 5th day bosses, 20+ chaos." + (tonight.Length > 0 ? "  <color=#FF9966>Tonight: " + tonight + "</color>" : ""), smallStyle);

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private static string StatLine(TowerType type, int tier)
        {
            TowerDef d = TowerDefs.Get(type);
            float hp = TowerDefs.MaxHp(type, tier);
            float range = TowerDefs.Range(type, tier);
            float cd = TowerDefs.BaseCooldown(type, tier);
            float dmg = TowerDefs.BaseDamage(type, tier) * Plugin.TowerDamageMultiplier.Value * (1f + 0.03f * TD.Day);
            switch (type)
            {
                case TowerType.Amplifier:
                    return "Buff +" + Mathf.RoundToInt(TowerDefs.AmpDamage[tier] * 100f) + "% dmg / +" + Mathf.RoundToInt(TowerDefs.AmpRate[tier] * 100f) + "% rate  RNG " + range.ToString("0") + "  HP " + hp.ToString("0");
                case TowerType.Frost:
                    return "Slow " + Mathf.RoundToInt((1f - Mathf.Lerp(0.6f, 0.35f, (tier - 1) / 4f)) * 100f) + "%, freeze every " + (tier >= 5 ? 2 : 4) + " pulses  RNG " + range.ToString("0") + "  HP " + hp.ToString("0");
                case TowerType.Repulsor:
                    return "Knockback x" + (tier >= 5 ? 3f : 1.2f + (tier - 1) * 0.3f).ToString("0.0") + "  CD " + cd.ToString("0") + "s  RNG " + range.ToString("0") + "  DMG " + dmg.ToString("0") + "  HP " + hp.ToString("0");
                case TowerType.Cannon:
                    return "DMG " + dmg.ToString("0") + " AoE " + (d.Splash * (tier >= 5 ? 1.8f : 1f) + (tier - 1) * 0.4f).ToString("0.0") + "m  CD " + cd.ToString("0.00") + "s  RNG " + range.ToString("0") + "  HP " + hp.ToString("0");
                default:
                    return "DMG " + dmg.ToString("0") + "  CD " + cd.ToString("0.00") + "s (" + (dmg / cd).ToString("0") + " dps)  RNG " + range.ToString("0") + "  HP " + hp.ToString("0");
            }
        }
    }
}
