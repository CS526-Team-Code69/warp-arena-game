using UnityEngine;

namespace AnomalyArena
{
    /// <summary>
    /// Ground marks of the Tyrant's moves (system doc 13.2), drawn like V2BossGroundMarks draws the Nash Prophet's: flat line renderers in the
    /// material of the enemy's own warning, so no scene objects or art files are needed. The landing circle at the end of the Rampage Charge,
    /// the tail crossing the Tail Sweep's fan, the Ground Pound's rectangle with the band its shockwave has reached, the Star Throw's impact
    /// circle filling from the rim as the meteor nears (and the meteor itself in the air), the reach of the Astral Guard while it
    /// channels, and the fan of each blow of its close combo while the blow winds up, filling from its body toward the fan's edge. The
    /// charge line and the sweep fan of the wind-ups stay on the saved warning sprite. Added to the Tyrant at runtime.
    /// </summary>
    public sealed class V2TyrantGroundMarks : MonoBehaviour
    {
        [Tooltip("Rims of the charge's landing circle, the Ground Pound's rectangle and the meteor's impact circle.")]
        public Color rimColor = new(1f, .55f, .2f, .95f);
        [Tooltip("Fill of the meteor's impact circle (it closes from the rim to the centre as the meteor nears) and the shockwave's band.")]
        public Color fillColor = new(1f, .3f, .1f, .5f);
        [Tooltip("The tail crossing the Tail Sweep's fan, and the fan's rim while it does.")]
        public Color tailColor = new(1f, .85f, .4f, .95f);
        [Tooltip("Ring of the Astral Guard's reach while it channels.")]
        public Color astralColor = new(.6f, .75f, 1f, .9f);
        [Tooltip("The meteor in the air.")]
        public Color meteorColor = new(1f, .7f, .35f, 1f);
        [Tooltip("Rim of the fan of a blow of the close combo while it winds up, with the art on.")]
        public Color blowColor = new(1f, .5f, .2f, .95f);
        [Tooltip("Fill of that fan, growing from its body to the fan's edge as the blow nears, with the art on.")]
        public Color blowFillColor = new(1f, .32f, .12f, .38f);
        [Tooltip("Rim of the fan in the whitebox look, in the red of the other enemies' warnings; its fill is the same colour, fainter.")]
        public Color blowWhiteboxColor = new(1f, .25f, .2f, .8f);
        [Min(.01f), Tooltip("Width of the rims, cells.")] public float lineWidth = .14f;
        [Min(.05f), Tooltip("Diameter of the meteor in the air, cells.")] public float meteorSize = 1.4f;
        const int Segments = 72;

        Enemy enemy;
        Material material;
        int sortingLayer, sortingOrder;
        LineRenderer landing, tail, fanRim, pound, poundBand, impactRim, impactFill, meteor, astral, blowRim, blowFill;

        void LateUpdate()
        {
            if (!enemy) enemy = GetComponent<Enemy>();
            bool on = enemy && enemy.IsAlive && enemy.definition && enemy.definition.kind == EnemyKind.Tyrant;
            if (on && !material) FindMaterial();
            if (!material) on = false;
            DrawLanding(on && enemy.RushLandingShown);
            DrawSweep(on && enemy.TailSweeping);
            DrawPound(on && enemy.PoundShown);
            DrawMeteor(on && enemy.MeteorFlying);
            DrawAstral(on && enemy.AstralChanneling);
            DrawBlow(on && enemy.BlowWarningShown);
        }

        void OnDisable()
        {
            foreach (var line in new[] { landing, tail, fanRim, pound, poundBand, impactRim, impactFill, meteor, astral, blowRim, blowFill })
                if (line)
                    line.enabled = false;
        }

        /// <summary>The sprite material the enemy's own warning uses: it takes vertex colours, as the Spire circle does.</summary>
        void FindMaterial()
        {
            var telegraph = GetComponentInChildren<V2EnemyTelegraphPresentation>(true);
            SpriteRenderer source = telegraph && telegraph.illustration ? telegraph.illustration : GetComponentInChildren<SpriteRenderer>(true);
            if (!source) return;
            material = source.sharedMaterial;
            sortingLayer = source.sortingLayerID;
            sortingOrder = source.sortingOrder;
        }

        void DrawLanding(bool show)
        {
            if (!Show(ref landing, "TyrantLandingRim", Segments, true, show)) return;
            Circle(landing, enemy.RushLanding, enemy.RushSlamReach, .055f);
            Style(landing, lineWidth, rimColor);
        }

        // The tail's direction last frame, so the V5 art sets the arc crossed since then burning.
        Vector3 lastTail;
        bool sweepTracked;

        void DrawSweep(bool show)
        {
            if (!show) sweepTracked = false;
            bool rim = Show(ref fanRim, "TyrantSweepRim", Segments, false, show);
            if (!Show(ref tail, "TyrantTail", 2, false, show) || !rim) return;
            Vector3 centre = Query.Flat(enemy.Position), facing = Query.Flat(enemy.TelegraphFacing).normalized;
            float reach = enemy.TailReach, half = enemy.SweepArc * .5f;
            for (int i = 0; i < Segments; i++)
            {
                float angle = Mathf.Lerp(-half, half, i / (Segments - 1f));
                fanRim.SetPosition(i, centre + Quaternion.Euler(0f, angle, 0f) * facing * reach + Vector3.up * .06f);
            }

            Flatten(fanRim);
            Style(fanRim, lineWidth, tailColor);
            tail.SetPosition(0, centre + Vector3.up * .07f);
            tail.SetPosition(1, centre + enemy.TailDirection * reach + Vector3.up * .07f);
            Flatten(tail);
            if (V5Vfx.On)
            {
                // The V5 art: a tapering burning blade instead of a flat bar, and the arc it crossed since the last frame set burning
                // behind it (V5Vfx.TyrantSweepTrail); the hit shape is unchanged.
                Style(fanRim, lineWidth * .6f, new Color(1f, .62f, .28f, .6f));
                tail.sharedMaterial = V5Vfx.I.TailMaterial;
                tail.startWidth = Mathf.Max(lineWidth, enemy.TailHalfWidth * 3f);
                tail.endWidth = .14f;
                tail.widthMultiplier = 1f;
                tail.startColor = tail.endColor = new Color(1f, .8f, .5f, 1f);
                Vector3 swungTo = enemy.TailDirection;
                V5Vfx.I.TyrantSweepTrail(centre, sweepTracked ? lastTail : swungTo, swungTo, reach);
                lastTail = swungTo;
                sweepTracked = true;
                return;
            }
            Style(tail, Mathf.Max(lineWidth, enemy.TailHalfWidth * 2f), tailColor);
        }

        void DrawPound(bool show)
        {
            bool outline = Show(ref pound, "TyrantPoundRect", 4, true, show);
            bool band = Show(ref poundBand, "TyrantPoundWave", 2, false, show && enemy.PoundStep >= 0);
            if (!outline) return;
            Vector3 origin = enemy.PoundOrigin, ahead = enemy.PoundFacing, side = Vector3.Cross(Vector3.up, ahead) * (enemy.PoundWidth * .5f);
            Vector3 lift = Vector3.up * .06f, far = ahead * enemy.PoundLength;
            pound.SetPosition(0, origin - side + lift);
            pound.SetPosition(1, origin + side + lift);
            pound.SetPosition(2, origin + side + far + lift);
            pound.SetPosition(3, origin - side + far + lift);
            Flatten(pound);
            Style(pound, lineWidth, rimColor);
            if (!band) return;
            // The band the shockwave is crossing, drawn as one ribbon as long as a step.
            float step = enemy.PoundLength / enemy.PoundSteps, middle = step * (enemy.PoundStep + .5f);
            poundBand.SetPosition(0, origin - side + ahead * middle + lift);
            poundBand.SetPosition(1, origin + side + ahead * middle + lift);
            Flatten(poundBand);
            Style(poundBand, Mathf.Max(lineWidth, step), fillColor);
        }

        void DrawMeteor(bool show)
        {
            bool rim = Show(ref impactRim, "TyrantMeteorRim", Segments, true, show);
            bool fill = Show(ref impactFill, "TyrantMeteorFill", Segments, true, show);
            bool body = Show(ref meteor, "TyrantMeteor", Segments, true, show);
            if (!rim || !fill || !body) return;
            float reach = enemy.MeteorReach, filled = Mathf.Max(.02f, reach * enemy.MeteorFill01);
            Circle(impactRim, enemy.MeteorTarget, reach, .055f);
            Style(impactRim, lineWidth, rimColor);
            // A band as wide as the filled part, hugging the rim; when the meteor lands it covers the whole circle.
            Circle(impactFill, enemy.MeteorTarget, reach - filled * .5f, .05f);
            Style(impactFill, filled, V5Vfx.On ? new Color(.7f, .12f, .03f, .3f) : fillColor);
            DrawMeteorBody(enemy.MeteorPosition);
        }

        /// <summary>The meteor in the air: a disc facing the camera (a ring half the meteor wide, so its middle closes).</summary>
        Vector3 meteorLast;

        void DrawMeteorBody(Vector3 at)
        {
            if (V5Vfx.On)
            {
                // The V5 art: a real falling rock wrapped in fire, not a flat disc.
                meteor.enabled = false;
                V5Vfx.I.MeteorBody(at, meteorSize * 1.25f);
                V5Vfx.I.MeteorTick(at, at - meteorLast, meteorSize);
                meteorLast = at;
                return;
            }
            var cam = GameManager.Instance ? GameManager.Instance.cam : null;
            if (!cam)
            {
                meteor.enabled = false;
                return;
            }

            float r = meteorSize * .25f;
            Vector3 right = cam.transform.right * r, up = cam.transform.up * r;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                meteor.SetPosition(i, at + right * Mathf.Cos(a) + up * Mathf.Sin(a));
            }

            meteor.alignment = LineAlignment.View;
            Style(meteor, meteorSize * .5f, meteorColor);
        }

        void DrawAstral(bool show)
        {
            if (!Show(ref astral, "TyrantAstralRing", Segments, true, show)) return;
            Circle(astral, enemy.Position, enemy.AstralReach, .055f);
            Style(astral, lineWidth, astralColor);
        }

        /// <summary>A blow of the close combo winding up: the outline of its fan from the edge of its body out to the blow's reach, and a
        /// band that fills the fan from its body outward as the blow nears; the last fifth of a second blinks, as the other enemies' warnings
        /// do (V2EnemyTelegraphPresentation). The whitebox look draws it too, in the red of the other warnings.</summary>
        void DrawBlow(bool show)
        {
            bool rim = Show(ref blowRim, "TyrantBlowRim", Segments + 2, true, show);
            bool fill = Show(ref blowFill, "TyrantBlowFill", Segments, false, show);
            if (!rim || !fill) return;
            Vector3 centre = Query.Flat(enemy.Position), facing = Query.Flat(enemy.TelegraphFacing).normalized;
            float body = enemy.Radius, reach = Mathf.Max(body + .1f, enemy.BlowReach), half = enemy.BlowArc * .5f;
            Vector3 lift = Vector3.up * .06f;
            // From the body's edge out along the left side, round the arc, and back in along the right side.
            blowRim.SetPosition(0, centre + Quaternion.Euler(0f, -half, 0f) * facing * body + lift);
            for (int i = 0; i < Segments; i++)
                blowRim.SetPosition(i + 1, centre + Quaternion.Euler(0f, Mathf.Lerp(-half, half, i / (Segments - 1f)), 0f) * facing * reach + lift);
            blowRim.SetPosition(Segments + 1, centre + Quaternion.Euler(0f, half, 0f) * facing * body + lift);
            Flatten(blowRim);
            // One band along the arc, as wide as the part filled so far, its inner side on the body's edge.
            float filled = (reach - body) * enemy.BlowWindup01, middle = body + filled * .5f;
            for (int i = 0; i < Segments; i++)
                blowFill.SetPosition(i, centre + Quaternion.Euler(0f, Mathf.Lerp(-half, half, i / (Segments - 1f)), 0f) * facing * middle + Vector3.up * .05f);
            Flatten(blowFill);
            float left = enemy.WindupSecondsRemaining, blink = left <= .2f && Mathf.Sin((.2f - left) * Mathf.PI * 20f) < 0f ? .45f : 1f;
            Color edge = Art.Enabled ? blowColor : blowWhiteboxColor;
            Color inside = Art.Enabled ? blowFillColor : new Color(blowWhiteboxColor.r, blowWhiteboxColor.g, blowWhiteboxColor.b, blowWhiteboxColor.a * .4f);
            edge.a *= blink;
            inside.a *= blink;
            Style(blowRim, lineWidth, edge);
            Style(blowFill, Mathf.Max(.02f, filled), inside);
        }

        /// <summary>Makes the line on first use and shows or hides it; true when it should be drawn this frame.</summary>
        bool Show(ref LineRenderer line, string name, int points, bool loop, bool show)
        {
            if (!show)
            {
                if (line) line.enabled = false;
                return false;
            }

            if (!line) line = Make(name, points, loop);
            line.enabled = true;
            return true;
        }

        LineRenderer Make(string name, int points, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = loop;
            line.positionCount = points;
            line.sharedMaterial = material;
            line.sortingLayerID = sortingLayer;
            line.sortingOrder = sortingOrder;
            line.alignment = LineAlignment.TransformZ; // flat on the ground, not turned toward the camera
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCapVertices = 0;
            line.enabled = false;
            return line;
        }

        static void Style(LineRenderer line, float width, Color colour)
        {
            line.widthMultiplier = width;
            line.startColor = line.endColor = colour;
        }

        static void Circle(LineRenderer line, Vector3 centre, float radius, float height)
        {
            radius = Mathf.Max(.01f, radius);
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                line.SetPosition(i, new Vector3(centre.x + Mathf.Cos(a) * radius, height, centre.z + Mathf.Sin(a) * radius));
            }

            Flatten(line);
        }

        /// <summary>The body turns every frame; keep each ribbon facing straight up.</summary>
        static void Flatten(LineRenderer line) => line.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
    }
}
