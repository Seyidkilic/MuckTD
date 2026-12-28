using System.Collections.Generic;
using UnityEngine;

namespace MuckTD
{
    /// <summary>By day, floating arrows show where the enemies of the coming night will reach the Core.</summary>
    public static class WaveGuide
    {
        private const int PerEntry = 3;
        private static readonly List<LineRenderer> arrows = new List<LineRenderer>();
        private static readonly List<Vector3> drawn = new List<Vector3>();
        private static Vector3 drawnCore;
        private static float nextAfford;
        private static bool afford;

        private static bool Wanted
        {
            get
            {
                WaveManager w = WaveManager.Instance;
                return Plugin.ShowEnemyPaths.Value && TD.Active && TD.InGame && w != null && w.Entries.Count > 0
                    && CoreManager.Instance != null && CoreManager.Instance.Exists && !CoreManager.Instance.GameOverTriggered
                    && (w.State == WaveState.Spawning || (!w.WaveActive && DayCycle.time < 0.5f));
            }
        }

        /// <summary>The one line a new player needs: no tower yet, but enough material for one.</summary>
        public static bool FirstTowerHint
        {
            get
            {
                if (TowerManager.Instance == null || TowerManager.Instance.Towers.Count > 0 || CoreManager.Instance == null || !CoreManager.Instance.Exists) return false;
                if (Time.unscaledTime > nextAfford)
                {
                    nextAfford = Time.unscaledTime + 0.5f;
                    afford = Items.CanAfford(TowerDefs.TierCost(TowerType.Archer, 1));
                }
                return afford;
            }
        }

        public static void Tick()
        {
            if (!Wanted)
            {
                if (arrows.Count > 0) Clear();
                return;
            }
            List<Vector3> entries = WaveManager.Instance.Entries;
            Vector3 core = CoreManager.Instance.Position;
            if (arrows.Count == 0 || arrows[0] == null || !Same(entries) || (core - drawnCore).sqrMagnitude > 1f) Build(entries, core);
            for (int i = 0; i < arrows.Count; i++)
            {
                // a light that runs towards the Core
                float k = Mathf.Repeat(Time.time * 0.9f + (i % PerEntry) / (float)PerEntry, 1f);
                Color c = new Color(1f, 0.55f, 0.1f, Mathf.Lerp(1f, 0.35f, k));
                arrows[i].startColor = c;
                arrows[i].endColor = c;
            }
        }

        private static bool Same(List<Vector3> entries)
        {
            if (entries.Count != drawn.Count) return false;
            for (int i = 0; i < entries.Count; i++) if ((entries[i] - drawn[i]).sqrMagnitude > 0.25f) return false;
            return true;
        }

        private static void Clear()
        {
            foreach (LineRenderer a in arrows) if (a != null) Object.Destroy(a.gameObject);
            arrows.Clear();
            drawn.Clear();
        }

        private static void Build(List<Vector3> entries, Vector3 core)
        {
            Clear();
            drawnCore = core;
            drawn.AddRange(entries);
            foreach (Vector3 e in entries)
            {
                Vector3 inward = TD.XZ(core - e).normalized, side = Vector3.Cross(Vector3.up, inward);
                for (int i = 0; i < PerEntry; i++)
                {
                    Vector3 c = e - inward * (i * 3.2f);
                    LineRenderer lr = Fx.NewLine(null, 3, 0.6f, Color.clear);
                    lr.numCornerVertices = 2;
                    lr.SetPosition(0, Above(c - inward * 1.1f + side * 2.4f));
                    lr.SetPosition(1, Above(c + inward * 1.2f));
                    lr.SetPosition(2, Above(c - inward * 1.1f - side * 2.4f));
                    arrows.Add(lr);
                }
            }
        }

        /// <summary>High enough to be seen over the grass.</summary>
        private static Vector3 Above(Vector3 p)
        {
            return Creature.Ground(p) + Vector3.up * 1.4f;
        }
    }
}
