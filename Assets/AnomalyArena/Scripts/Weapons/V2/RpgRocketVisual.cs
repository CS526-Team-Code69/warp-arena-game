using System.Collections.Generic;
using UnityEngine;

namespace AnomalyArena
{
    /// Pure presentation for the Rocket Launcher strike. The owning AttackActor still controls all timing,
    /// targeting and damage; this component only replaces its generic in-flight renderer. - H.
    
    public sealed class RpgRocketVisual : MonoBehaviour
    {
        static Mesh rocketMesh;
        static Material rocketMaterial;
        static Material smokeMaterial;

        AttackActor actor;
        Transform rocket;
        TrailRenderer smoke;
        ParticleSystem smokePuffs;

        void Awake()
        {
            actor=GetComponent<AttackActor>();
            Build();
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if(!rocket)Build();
            rocket.gameObject.SetActive(visible);
            smoke.emitting=visible;
            smoke.Clear();
            if(visible)
            {
                Align();
                smokePuffs.Clear(true);
                smokePuffs.Play(true);
            }
            else smokePuffs.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void LateUpdate()
        {
            if(rocket&&rocket.gameObject.activeSelf)Align();
        }

        void OnDisable()
        {
            if(smoke){smoke.emitting=false;smoke.Clear();}
            if(smokePuffs)smokePuffs.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            if(rocket)rocket.gameObject.SetActive(false);
        }

        void Align()
        {
            Vector3 dir=actor?actor.direction:Vector3.forward;
            if(dir.sqrMagnitude<.0001f)dir=Vector3.forward;
            dir.Normalize();
            Vector3 up=Mathf.Abs(Vector3.Dot(dir,Vector3.up))>.95f?Vector3.forward:Vector3.up;
            rocket.SetPositionAndRotation(transform.position,Quaternion.LookRotation(dir,up));
            // AttackActor scales its generic projectile renderer down; cancel that inherited scale for this dedicated model.
            Vector3 scale=transform.lossyScale;
            rocket.localScale=new Vector3(1f/Mathf.Max(.001f,Mathf.Abs(scale.x)),1f/Mathf.Max(.001f,Mathf.Abs(scale.y)),1f/Mathf.Max(.001f,Mathf.Abs(scale.z)));
        }

        void Build()
        {
            if(!rocketMesh)rocketMesh=BuildRocketMesh();
            if(!rocketMaterial)
            {
                var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard")??Shader.Find("Sprites/Default");
                rocketMaterial=new Material(shader){name="Runtime RPG Rocket",color=new Color(.28f,.34f,.18f)};
            }
            if(!smokeMaterial)
            {
                var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit")??Shader.Find("Sprites/Default")??Shader.Find("Standard");
                smokeMaterial=new Material(shader){name="Runtime RPG Smoke",color = new Color(.68f, .68f, .68f, .65f)};
            }

            rocket=new GameObject("Military RPG Rocket (Visual Only)").transform;
            rocket.SetParent(transform,false);
            var filter=rocket.gameObject.AddComponent<MeshFilter>();filter.sharedMesh=rocketMesh;
            var renderer=rocket.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=rocketMaterial;

            var exhaust=new GameObject("Smoke Trail").transform;
            exhaust.SetParent(rocket,false);exhaust.localPosition=new Vector3(0,0,-.48f);exhaust.localRotation=Quaternion.Euler(0,180,0);
            smoke=exhaust.gameObject.AddComponent<TrailRenderer>();
            smoke.sharedMaterial=smokeMaterial;
            smoke.time=.50f;
            smoke.minVertexDistance=.025f;
            smoke.startWidth=.22f;smoke.endWidth=.055f;
            smoke.alignment=LineAlignment.View;
            smoke.textureMode=LineTextureMode.Stretch;
            smoke.numCapVertices=4;
            smoke.colorGradient=new Gradient
            {
                colorKeys=new[]{new GradientColorKey(new Color(.5f,.5f,.5f),0f),new GradientColorKey(new Color(.8f,.8f,.8f),1f)},
                alphaKeys=new[]{new GradientAlphaKey(.82f,0f),new GradientAlphaKey(.35f,.55f),new GradientAlphaKey(0f,1f)}
            };

            // Soft puffs break up the ribbon silhouette and make the exhaust read as dense, drifting gray smoke.
            smokePuffs=exhaust.gameObject.AddComponent<ParticleSystem>();
            var main=smokePuffs.main;
            main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.38f,.68f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(.18f,.5f);
            main.startSize=new ParticleSystem.MinMaxCurve(.13f,.3f);
            main.startRotation=new ParticleSystem.MinMaxCurve(0f,Mathf.PI*2f);
            main.startColor=new ParticleSystem.MinMaxGradient(new Color(.52f,.52f,.52f,.72f),new Color(.82f,.82f,.82f,.52f));
            main.maxParticles=127;
            var emission=smokePuffs.emission;emission.rateOverTime=42f;
            var shape=smokePuffs.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=9f;shape.radius=.035f;
            var noise=smokePuffs.noise;noise.enabled=true;noise.strength=.12f;noise.frequency=.55f;noise.scrollSpeed=.25f;noise.damping=true;
            var size=smokePuffs.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(new Keyframe(0f,.55f),new Keyframe(.35f,1f),new Keyframe(1f,1.5f)));
            var fade=smokePuffs.colorOverLifetime;fade.enabled=true;fade.color=new ParticleSystem.MinMaxGradient(new Gradient
            {
                colorKeys=new[]{new GradientColorKey(new Color(.52f,.52f,.52f),0f),new GradientColorKey(new Color(.82f,.82f,.82f),1f)},
                alphaKeys=new[]{new GradientAlphaKey(.72f,0f),new GradientAlphaKey(.5f,.45f),new GradientAlphaKey(0f,1f)}
            });
            var particleRenderer=smokePuffs.GetComponent<ParticleSystemRenderer>();
            particleRenderer.renderMode=ParticleSystemRenderMode.Billboard;particleRenderer.sharedMaterial=smokeMaterial;
        }

        static Mesh BuildRocketMesh()
        {
            const int sides=12;
            var vertices=new List<Vector3>();
            var triangles=new List<int>();

            // Three rings form the exhaust end, cylindrical body and pointed warhead along local +Z.
            AddRing(vertices,sides,.085f,-.42f);
            AddRing(vertices,sides,.11f,.20f);
            int tip=vertices.Count;vertices.Add(new Vector3(0,0,.55f));
            int back=vertices.Count;vertices.Add(new Vector3(0,0,-.42f));
            for(int i=0;i<sides;i++)
            {
                int next=(i+1)%sides;
                AddQuad(triangles,i,next,sides+next,sides+i);
                triangles.Add(sides+i);triangles.Add(sides+next);triangles.Add(tip);
                triangles.Add(back);triangles.Add(next);triangles.Add(i);
            }

            // Four low-poly fins at the rear. Each fin is double-sided and has no collider.
            AddFin(vertices,triangles,new Vector3(.075f,0,-.34f),new Vector3(.24f,0,-.50f),new Vector3(.075f,0,-.10f));
            AddFin(vertices,triangles,new Vector3(-.075f,0,-.34f),new Vector3(-.24f,0,-.50f),new Vector3(-.075f,0,-.10f));
            AddFin(vertices,triangles,new Vector3(0,.075f,-.34f),new Vector3(0,.24f,-.50f),new Vector3(0,.075f,-.10f));
            AddFin(vertices,triangles,new Vector3(0,-.075f,-.34f),new Vector3(0,-.24f,-.50f),new Vector3(0,-.075f,-.10f));

            var mesh=new Mesh{name="Procedural Military RPG Rocket"};
            mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }

        static void AddRing(List<Vector3> vertices,int sides,float radius,float z)
        {
            for(int i=0;i<sides;i++)
            {
                float angle=Mathf.PI*2f*i/sides;
                vertices.Add(new Vector3(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius,z));
            }
        }

        static void AddQuad(List<int> triangles,int a,int b,int c,int d)
        {
            triangles.Add(a);triangles.Add(b);triangles.Add(c);
            triangles.Add(a);triangles.Add(c);triangles.Add(d);
        }

        static void AddFin(List<Vector3> vertices,List<int> triangles,Vector3 a,Vector3 b,Vector3 c)
        {
            int start=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(a);vertices.Add(c);vertices.Add(b);
            triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);
            triangles.Add(start+3);triangles.Add(start+4);triangles.Add(start+5);
        }
    }
}
