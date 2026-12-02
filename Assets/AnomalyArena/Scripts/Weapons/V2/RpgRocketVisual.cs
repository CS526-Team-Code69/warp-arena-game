using System.Collections.Generic;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>
    /// The Rocket Launcher Strike's rocket, presentation only: it leaves the weapon's muzzle when the strike is fired, climbs on an arc
    /// and comes down on the marked point exactly when the strike's blast resolves. The strike itself is unchanged (a Blast field with a
    /// delay: its damage, self damage, upgrades and reach over walls). The rocket reads the strike's remaining delay every frame, so it
    /// stops with the world (pause, the void trial's freeze) and goes away with the strike. A few rockets are shared and made on first use.
    /// </summary>
    public sealed class RpgRocketVisual : MonoBehaviour
    {
        /// <summary>The top of the arc above the line from muzzle to target: this share of the distance, kept between ArcMin and ArcMax cells.</summary>
        public const float ArcShare = .45f, ArcMin = 2.5f, ArcMax = 7f;
        const int MaxRockets = 8;

        static readonly List<RpgRocketVisual> pool = new();
        static Transform poolRoot;
        static Mesh rocketMesh;
        static Material smokeMaterial;

        AttackActor strike;
        int sequence;
        float total, arcHeight;
        Vector3 from, to;
        Transform rocket;
        TrailRenderer smoke;

        /// <summary>The strike this rocket follows while it flies, or null.</summary>
        public AttackActor Strike => isActiveAndEnabled ? strike : null;
        /// <summary>Where the rocket is drawn now.</summary>
        public Vector3 Position => rocket ? rocket.position : transform.position;

        /// <summary>Sends a rocket from the muzzle to a freshly fired strike; it lands when the strike's delay runs out.</summary>
        public static RpgRocketVisual Launch(AttackActor fired, Vector3 muzzle)
        {
            if (!fired || fired.delay <= 0f) return null;
            pool.RemoveAll(r => !r);
            var rocket = pool.Find(r => !r.gameObject.activeSelf);
            if (!rocket)
            {
                if (pool.Count >= MaxRockets) return null;
                if (!poolRoot) poolRoot = new GameObject("Strike Rockets (visual only)").transform;
                rocket = new GameObject("Strike Rocket").AddComponent<RpgRocketVisual>();
                rocket.transform.SetParent(poolRoot, false);
                rocket.Build();
                pool.Add(rocket);
            }
            rocket.Follow(fired, muzzle);
            return rocket;
        }

        /// <summary>True while a rocket of this pool is flying to the strike (the art's falling rocket then stays undrawn).</summary>
        public static bool Carries(AttackActor fired)
        {
            foreach (var rocket in pool)
                if (rocket && rocket.Strike == fired && fired.Sequence == rocket.sequence) return true;
            return false;
        }

        /// <summary>Where the arc is at progress t (0 at the muzzle, 1 on the target), and its direction there.</summary>
        public static (Vector3 at, Vector3 heading) Arc(Vector3 start, Vector3 end, float height, float t)
        {
            t = Mathf.Clamp01(t);
            Vector3 at = Vector3.Lerp(start, end, t) + Vector3.up * (4f * height * t * (1f - t));
            Vector3 heading = end - start + Vector3.up * (4f * height * (1f - 2f * t));
            return (at, heading.sqrMagnitude > .0001f ? heading.normalized : Vector3.down);
        }

        public static float ArcHeightFor(Vector3 start, Vector3 end) => Mathf.Clamp(Query.Flat(end - start).magnitude * ArcShare, ArcMin, ArcMax);

        void Follow(AttackActor fired, Vector3 muzzle)
        {
            strike = fired;
            sequence = fired.Sequence;
            total = Mathf.Max(.05f, fired.delay);
            from = muzzle;
            to = Query.Flat(fired.transform.position) + Vector3.up * .1f;
            arcHeight = ArcHeightFor(from, to);
            gameObject.SetActive(true);
            Place(0f);
            smoke.Clear();
            smoke.emitting = true;
        }

        void LateUpdate()
        {
            if (!strike || !strike.gameObject.activeInHierarchy || strike.Sequence != sequence || strike.delay <= 0f)
            {
                strike = null;
                smoke.emitting = false;
                gameObject.SetActive(false);
                return;
            }
            Place(1f - strike.delay / total);
        }

        void Place(float progress)
        {
            var (at, heading) = Arc(from, to, arcHeight, progress);
            Vector3 up = Mathf.Abs(Vector3.Dot(heading, Vector3.up)) > .95f ? Vector3.forward : Vector3.up;
            rocket.SetPositionAndRotation(at, Quaternion.LookRotation(heading, up));
            if (V5Vfx.On) V5Vfx.I.RocketTrail(at - heading * .45f, -heading);
        }

        void Build()
        {
            if (!rocketMesh) rocketMesh = BuildRocketMesh();
            if (!smokeMaterial) smokeMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Strike Rocket Smoke" };

            rocket = new GameObject("Rocket").transform;
            rocket.SetParent(transform, false);
            rocket.gameObject.AddComponent<MeshFilter>().sharedMesh = rocketMesh;
            var body = rocket.gameObject.AddComponent<MeshRenderer>();
            body.sharedMaterial = GameManager.Instance ? GameManager.Instance.Mat(new Color(.28f, .34f, .18f)) : smokeMaterial;
            body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var exhaust = new GameObject("Smoke Trail").transform;
            exhaust.SetParent(rocket, false);
            exhaust.localPosition = new Vector3(0, 0, -.48f);
            smoke = exhaust.gameObject.AddComponent<TrailRenderer>();
            smoke.sharedMaterial = smokeMaterial;
            smoke.time = .5f;
            smoke.minVertexDistance = .025f;
            smoke.startWidth = .22f;
            smoke.endWidth = .055f;
            smoke.alignment = LineAlignment.View;
            smoke.textureMode = LineTextureMode.Stretch;
            smoke.numCapVertices = 4;
            smoke.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            smoke.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(.5f, .5f, .5f), 0f), new GradientColorKey(new Color(.8f, .8f, .8f), 1f) },
                alphaKeys = new[] { new GradientAlphaKey(.82f, 0f), new GradientAlphaKey(.35f, .55f), new GradientAlphaKey(0f, 1f) }
            };
            smoke.emitting = false;
            gameObject.SetActive(false);
        }

        /// <summary>A low-poly rocket along local +Z: exhaust end, body, pointed warhead and four double-sided fins.</summary>
        static Mesh BuildRocketMesh()
        {
            const int sides = 12;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            AddRing(vertices, sides, .085f, -.42f);
            AddRing(vertices, sides, .11f, .20f);
            int tip = vertices.Count; vertices.Add(new Vector3(0, 0, .55f));
            int back = vertices.Count; vertices.Add(new Vector3(0, 0, -.42f));
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                AddQuad(triangles, i, next, sides + next, sides + i);
                triangles.Add(sides + i); triangles.Add(sides + next); triangles.Add(tip);
                triangles.Add(back); triangles.Add(next); triangles.Add(i);
            }
            AddFin(vertices, triangles, new Vector3(.075f, 0, -.34f), new Vector3(.24f, 0, -.50f), new Vector3(.075f, 0, -.10f));
            AddFin(vertices, triangles, new Vector3(-.075f, 0, -.34f), new Vector3(-.24f, 0, -.50f), new Vector3(-.075f, 0, -.10f));
            AddFin(vertices, triangles, new Vector3(0, .075f, -.34f), new Vector3(0, .24f, -.50f), new Vector3(0, .075f, -.10f));
            AddFin(vertices, triangles, new Vector3(0, -.075f, -.34f), new Vector3(0, -.24f, -.50f), new Vector3(0, -.075f, -.10f));
            var mesh = new Mesh { name = "Strike Rocket" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        static void AddRing(List<Vector3> vertices, int sides, float radius, float z)
        {
            for (int i = 0; i < sides; i++)
            {
                float angle = Mathf.PI * 2f * i / sides;
                vertices.Add(new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, z));
            }
        }

        static void AddQuad(List<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }

        static void AddFin(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
        {
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(a); vertices.Add(c); vertices.Add(b);
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start + 3); triangles.Add(start + 4); triangles.Add(start + 5);
        }
    }
}
