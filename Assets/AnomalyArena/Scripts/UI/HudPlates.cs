using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AnomalyArena
{
    /// <summary>
    /// The screen rects of the HUD's plates now shown: the screen-space overlay images of a panel's size that stand at the screen's edges
    /// (the vitals, the goal plate, the day plate and its HOME strip, the wallet, the dock, the lamp box; a flash or a banner in the middle
    /// is not one), gathered again at most once a second. A number drawn at a point of the world (the base's damage numbers) asks Covers
    /// before it shows, so it never lands on a panel.
    /// </summary>
    public static class HudPlates
    {
        static readonly List<Rect> plates = new();
        static readonly Vector3[] corners = new Vector3[4];
        static float gatheredAt = -10f;
        static int gatheredFrame = -1;
        // The smallest plate counted, and the largest (a full-screen layer is no plate), in pixels of a 1920 x 1080 screen.
        const float MinWidth = 120f, MinHeight = 36f, MaxShare = .85f;
        // A plate counts when it reaches within this share of the screen's width or height of one of its edges.
        const float EdgeShare = .12f;

        /// <summary>For automated checks: the plates as last gathered.</summary>
        public static IReadOnlyList<Rect> DebugPlates { get { Gather(true); return plates; } }

        /// <summary>The screen point lies on a plate, or within margin pixels of one.</summary>
        public static bool Covers(Vector2 screenPoint, float margin = 12f)
        {
            Gather(false);
            foreach (var r in plates)
                if (screenPoint.x >= r.xMin - margin && screenPoint.x <= r.xMax + margin && screenPoint.y >= r.yMin - margin && screenPoint.y <= r.yMax + margin)
                    return true;
            return false;
        }

        static void Gather(bool now)
        {
            float t = Time.unscaledTime;
            if (!now && gatheredFrame >= 0 && t - gatheredAt < 1f && t >= gatheredAt) return;
            if (gatheredFrame == Time.frameCount) return;
            gatheredAt = t;
            gatheredFrame = Time.frameCount;
            plates.Clear();
            float w = Mathf.Max(1f, Screen.width), h = Mathf.Max(1f, Screen.height);
            foreach (var image in Object.FindObjectsByType<Image>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!image.isActiveAndEnabled || image.color.a < .2f) continue;
                var canvas = image.canvas;
                if (!canvas || !canvas.isActiveAndEnabled || canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                image.rectTransform.GetWorldCorners(corners);
                float xMin = Mathf.Min(corners[0].x, corners[2].x), xMax = Mathf.Max(corners[0].x, corners[2].x);
                float yMin = Mathf.Min(corners[0].y, corners[2].y), yMax = Mathf.Max(corners[0].y, corners[2].y);
                float rw = xMax - xMin, rh = yMax - yMin;
                if (rw < MinWidth * w / 1920f || rh < MinHeight * h / 1080f || rw > w * MaxShare || rh > h * MaxShare) continue;
                bool atEdge = xMin < w * EdgeShare || xMax > w * (1f - EdgeShare) || yMin < h * EdgeShare || yMax > h * (1f - EdgeShare);
                if (!atEdge) continue;
                plates.Add(Rect.MinMaxRect(xMin, yMin, xMax, yMax));
            }
        }
    }
}
