using System.Collections.Generic;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>
    /// Tinfoil Hat, Inside Out (SkillId.MindControl): a monster the player takes over fights on the player's side for a while.
    /// While it is held its Team is Player, so the player's weapons, skills and every hostile shot already treat it as the player's
    /// side; checks that mean the player's own body ask "is PlayerController" instead. It walks to the nearest monster still hostile and
    /// strikes it with its plain punch (no special attack, no raid, so it never hurts the player or the base), and follows the player when
    /// none is left. Monsters near it, or one it has just hit, turn on it (MindFoe). SkillLoadout times the hold and lets go.
    /// </summary>
    public partial class Enemy
    {
        /// <summary>Monsters within this many cells of a held monster, and nearer it than the player, fight it instead of the player.</summary>
        public const float MindAggroRadius = 6f;
        /// <summary>Seconds a monster a held one hit keeps coming for it from any distance.</summary>
        public const float MindProvokeSeconds = 3f;
        /// <summary>A held monster with nothing to fight keeps about this far from the player's body.</summary>
        const float MindFollowGap = 1.5f;

        static readonly List<Enemy> mindHeld = new();
        /// <summary>The monsters held right now (alive or not yet let go).</summary>
        public static IReadOnlyList<Enemy> MindHeld => mindHeld;

        Combatant mindMaster;
        Combatant mindFoe;
        Enemy mindProvoker;
        float mindProvokedUntil = -1f;
        MindControlLink mindLink;

        /// <summary>Held by Tinfoil Hat right now. A dead body is never held: its Team is Enemy again in the frame it dies.</summary>
        public bool MindControlled => mindMaster && IsAlive;
        /// <summary>Who holds it (the player), or null.</summary>
        public Combatant MindMaster => MindControlled ? mindMaster : null;
        /// <summary>The monster a held body is going for (tests, presentation), or null.</summary>
        public Combatant MindTarget => MindControlled ? mindFoe : null;

        /// <summary>Whether Tinfoil Hat can take this body over: alive, not a boss, able to move (no Spire), not a void-trial summon, not
        /// held already, and an elite or a monster with an element affix only when <paramref name="elites"/> (max level).</summary>
        public bool CanBeMindControlled(bool elites) =>
            IsAlive && definition && !IsBoss && !Immovable && !IsTrialSummon && !MindControlled && !CorpseActive
            && State is CharacterState.Normal or CharacterState.Knocked
            && (elites || !Elite && Affix == ElementKind.None);

        /// <summary>Takes the body over: whatever it was winding up, charging or raiding is dropped.</summary>
        public void TakeMindControl(Combatant master)
        {
            if (!master || !IsAlive) return;
            CancelWindup();
            charging = rushing = false;
            raidAggro = false;
            raidProvokedUntil = -1f;
            laserTimer = 0f;
            waveOut = false;
            mindMaster = master;
            mindFoe = null;
            mindProvoker = null;
            if (!mindHeld.Contains(this)) mindHeld.Add(this);
            if (!mindLink && !TryGetComponent(out mindLink)) mindLink = gameObject.AddComponent<MindControlLink>();
            RefreshBodyTint();
        }

        /// <summary>Lets the body go: it is a monster again and goes back to the player (or the base) as before.</summary>
        public void ReleaseMindControl()
        {
            mindHeld.Remove(this);
            if (!mindMaster) return;
            mindMaster = null;
            mindFoe = null;
            CancelWindup();
            raidAggro = false;
            raidProvokedUntil = -1f;
            RefreshBodyTint();
        }

        /// <summary>Configure: a pooled body comes back as nobody's.</summary>
        void ResetMindControl()
        {
            mindHeld.Remove(this);
            mindMaster = null;
            mindFoe = null;
            mindProvoker = null;
            mindProvokedUntil = -1f;
        }

        /// <summary>A held monster hit this one: it comes for the held one for MindProvokeSeconds from any distance.</summary>
        void ProvokedByMind(Enemy by)
        {
            if (!by || MindControlled) return;
            mindProvoker = by;
            mindProvokedUntil = Time.time + MindProvokeSeconds;
        }

        /// <summary>For a monster that is not held: the held monster it fights instead of the player, or null. One that hit it lately
        /// first; else the nearest held one within MindAggroRadius that is nearer than the player. Bosses keep to the player.</summary>
        Enemy MindFoeFor(PlayerController player)
        {
            if (mindHeld.Count == 0 || IsBoss || MindControlled) return null;
            if (mindProvoker && mindProvoker.MindControlled && Time.time < mindProvokedUntil) return mindProvoker;
            float playerDistance = player ? Query.Flat(player.Position - Position).magnitude : float.MaxValue;
            Enemy best = null;
            float bestDistance = Mathf.Min(MindAggroRadius, playerDistance);
            foreach (var held in mindHeld)
            {
                if (!held || !held.MindControlled) continue;
                float distance = Query.Flat(held.Position - Position).magnitude;
                if (distance >= bestDistance) continue;
                best = held;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>For a held monster: the nearest monster still hostile (not held, not cloaked), or null.</summary>
        Enemy NearestHostileMonster()
        {
            Enemy best = null;
            float bestDistance = float.MaxValue;
            foreach (var body in All)
            {
                if (body is not Enemy other || other == this || !other.IsAlive || other.Team != Team.Enemy || other.Cloaked || other.CorpseActive) continue;
                float distance = Query.Flat(other.Position - Position).sqrMagnitude;
                if (distance >= bestDistance) continue;
                best = other;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>A held monster's step: wind up and punch the nearest hostile monster, or walk to it, or follow the player.</summary>
        void TickMindControlled(float dt, PlayerController player)
        {
            if (windup)
            {
                Stop();
                windupTimer -= dt;
                if (windupTimer <= 0f)
                {
                    MindStrike();
                    CancelWindup();
                    cooldown = attackInterval;
                }
                return;
            }

            var foe = NearestHostileMonster();
            Vector3 goal;
            float edge;
            if (foe)
            {
                Vector3 to = Query.Flat(foe.Position - Position);
                float distance = to.magnitude;
                if (distance > .01f) facing = to / distance;
                edge = distance - radius - foe.Radius;
                if (edge <= Mathf.Max(triggerRange, attackRange * .5f) && cooldown <= 0f)
                {
                    mindFoe = foe;
                    windup = true;
                    windupTimer = windupTime;
                    V5WeaponAudio.Windup(definition ? definition.kind : EnemyKind.Grunt, Position);
                    if (definition && definition.kind == EnemyKind.Shade) revealTimer = windupTime + 1f;
                    SetLook(true);
                    Stop();
                    return;
                }
                goal = foe.Position;
            }
            else
            {
                mindFoe = null;
                Vector3 to = Query.Flat(player.Position - Position);
                float distance = to.magnitude;
                if (distance > .01f) facing = to / distance;
                edge = distance - radius - player.Radius - MindFollowGap;
                goal = player.Position;
            }

            Vector3 direction = WorldMap.Active ? WorldMap.Active.GetChaseDirection(Position, goal, false, radius) : facing;
            Vector3 v = edge > triggerRange ? direction * moveSpeed : Vector3.zero;
            if (direction.sqrMagnitude > .0001f && edge > triggerRange) facing = Query.Flat(direction).normalized;
            v = KeepOffEdges(v, dt);
            rb.linearVelocity = new Vector3(v.x, rb.linearVelocity.y, v.z);
        }

        /// <summary>A held monster's punch: its own damage, on the monster it wound up at if that is still within its fist.</summary>
        void MindStrike()
        {
            AttackSequence++;
            V5WeaponAudio.Swing(definition ? definition.kind : EnemyKind.Grunt, Position);
            Fx.Telegraph(Position, facing, radius + attackRange, attackArc, new Color(.72f, .36f, 1f, .55f));
            if (!mindFoe || !mindFoe.IsAlive || mindFoe.Team != Team.Enemy || !InFist(mindFoe)) return;
            if (DealHit(mindFoe, attackDamage, mindFoe.Position - Position, attackKnockback) && mindFoe is Enemy struck)
                struck.ProvokedByMind(this);
        }
    }

    /// <summary>The violet line from the player to a monster Tinfoil Hat holds. It reads Enemy.MindMaster each frame and hides itself
    /// once the hold ends; the line lives on the monster so a pooled body takes its line along.</summary>
    [DisallowMultipleComponent]
    public sealed class MindControlLink : MonoBehaviour
    {
        const int Points = 12;
        static Material sharedMaterial;
        Enemy enemy;
        LineRenderer line;

        /// <summary>Whether the line shows now (tests).</summary>
        public bool Showing => line && line.enabled;
        /// <summary>The line's two ends (tests): at the player, at the monster.</summary>
        public Vector3 From => line ? line.GetPosition(0) : Vector3.zero;
        public Vector3 To => line ? line.GetPosition(Points - 1) : Vector3.zero;

        void Awake() => enemy = GetComponent<Enemy>();

        void LateUpdate()
        {
            var master = enemy ? enemy.MindMaster : null;
            if (!master)
            {
                if (line) line.enabled = false;
                return;
            }
            if (!line) Make();
            line.enabled = true;
            Vector3 from = master.Position + Vector3.up * 1.1f, to = enemy.Position + Vector3.up * 1.1f;
            Vector3 side = Vector3.Cross(Query.Flat(to - from).normalized, Vector3.up);
            float time = Time.time;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                // A light wave along the line, still at both ends, so it reads as a signal and not a rope.
                float wave = Mathf.Sin(t * 14f - time * 9f) * .12f * Mathf.Sin(t * Mathf.PI);
                line.SetPosition(i, Vector3.Lerp(from, to, t) + side * wave + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .35f));
            }
            float pulse = .75f + .25f * Mathf.Sin(time * 6f);
            var colour = WhiteboxIcons.MindControlColour;
            line.startColor = new Color(colour.r, colour.g, colour.b, .95f);
            line.endColor = new Color(colour.r, colour.g, colour.b, .55f + .4f * pulse);
            line.widthMultiplier = .14f + .04f * pulse;
        }

        void Make()
        {
            if (!sharedMaterial) sharedMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Mind Control Line" };
            var go = new GameObject("Mind control line");
            go.transform.SetParent(transform, false);
            line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.sharedMaterial = sharedMaterial;
            line.positionCount = Points;
            line.alignment = LineAlignment.View;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingOrder = 50;
        }

        void OnDisable() { if (line) line.enabled = false; }
    }
}
