using UnityEngine;

namespace AnomalyArena
{
    /// <summary>
    /// The mimic: from rules.crateMimicFromDay, the first afternoon crate is always a mimic (rules.crateMimicFirstDaySure)
    /// and the later ones are at rules.crateMimicChance.
    /// E at it does not open a panel: the crate bites the player (rules.crateMimicBiteDamage and a push of rules.crateMimicBiteKnockback
    /// away from it) and becomes a monster (rules.crateMimicKind): the crate bursts into splinters and the monster keeps its own look. Once that monster is gone (killed,
    /// fallen, or sent away by the night's DismissStragglers) the real crate lies where it last stood, in the afternoon or the night; a
    /// crate a mimic left is never a mimic again. Gone at dawn, it leaves nothing: the next afternoon brings its own crate.
    /// The roll is made at E, not when the crate is placed, so a save holds no mimic and a continued save rolls again.
    /// </summary>
    public sealed partial class V2Campaign
    {
        sealed class Mimic
        {
            public Enemy body; public int version; public Vector3 lastSeen;
        }

        Mimic mimic;

        /// <summary>For automated checks: the monster a mimic became, while it stands; null otherwise.</summary>
        public Enemy MimicBody => mimic != null && mimic.body && mimic.body.IsAlive && mimic.body.SpawnVersion == mimic.version ? mimic.body : null;

        /// <summary>E at a crate: true when it was a mimic (it bit and became a monster, and the crate is gone); false to open it as usual.</summary>
        bool TrySpringMimic(Crate crate)
        {
            // Only in the afternoon, the day's fight: the night's crate (one left unopened) opens as usual.
            if (crate == null || crate.kind != CrateKind.Afternoon || crate.fromMimic || mimic != null || Stage != CampaignStage.Dusk) return false;
            if (Day < rules.crateMimicFromDay) return false;
            // The first such day's crate is always one (crateMimicFirstDaySure), so every player meets the mimic; later days roll.
            bool sure = rules.crateMimicFirstDaySure && Day == rules.crateMimicFromDay;
            if (!sure && (rules.crateMimicChance <= 0f || rules.crateMimicChance < 1f && Random.value >= rules.crateMimicChance)) return false;
            if (!gm || !gm.waves || !gm.player) return false;
            var body = gm.waves.SpawnCampaign(rules.crateMimicKind, FindOpen(crate.position, .6f, 4f));
            if (!body) return false;
            body.Raider = false; // it comes for the player, not the base
            RemoveCrate(crate, false);
            mimic = new Mimic { body = body, version = body.SpawnVersion, lastSeen = body.Position };

            MimicBite(gm.player, body, crate.position, rules);
            ui.Flash(ArenaText.Pair("是宝箱怪！打倒它，真正的武器箱才会出现", "A mimic! Defeat it to find the real crate"), 3f);
            CampaignEvents.RaiseMilestone(CampaignEvents.MilestoneCrate, crate.kind + ":" + CampaignEvents.CrateMimic, 0f, Day);
            AfternoonCombat = true; // weapons fire at once, rather than from TickDusk's next frame
            return true;
        }

        /// <summary>The bite as a mimic's crate at crateAt opens, the same in the story and in the enemy lab (EnemyLab.Mimic.cs): the hit
        /// through the usual damage rules (hit protection, shields), then a push of its own, since an ordinary monster's hit never pushes
        /// the player (Combatant.ReceiveDamage). The crate bursts into splinters as the monster comes out of it; the monster keeps its own look.</summary>
        internal static void MimicBite(PlayerController p, Enemy body, Vector3 crateAt, CampaignRules rules)
        {
            Vector3 away = Query.Flat(p.Position - crateAt);
            if (away.sqrMagnitude < .01f) away = -p.transform.forward;
            away = Query.Flat(away).normalized;
            p.ReceiveDamage(DamageInfo.Attack(rules.crateMimicBiteDamage, body, away, 0f, HitKind.Blunt));
            if (p.IsAlive && rules.crateMimicBiteKnockback > 0f) p.Knockback(away, rules.crateMimicBiteKnockback, KnockKind.Push, body);
            V3WorldAudio.Instance?.Play(ArenaWorldCue.NpcSwing, crateAt);
            Fx.Burst(crateAt + Vector3.up * .8f, Vector3.up, new Color(.62f, .42f, .22f), 22, 8f, 360f, .45f);
            Fx.Burst(crateAt + Vector3.up * .8f, away, new Color(.75f, .2f, .25f), 16, 7f, 120f, .35f);
        }

        /// <summary>Every frame of the crate loop: where the monster stands; once it is gone, the real crate is put down.</summary>
        void TickMimic()
        {
            if (mimic == null) return;
            var body = MimicBody;
            if (body) { mimic.lastSeen = body.Position; return; }
            Vector3 at = mimic.lastSeen;
            ForgetMimic();
            if (!Running || Stage is not (CampaignStage.Dusk or CampaignStage.Night)) return;
            var crate = PlaceCrate(RealCrateSpot(at), CrateKind.Afternoon);
            crate.fromMimic = true;
            Fx.Burst(crate.position + Vector3.up * .8f, Vector3.up, new Color(1f, .82f, .4f), 14, 6f, 360f, .3f);
            ui.Flash(ArenaText.Pair("真正的武器箱出现了", "The real weapon crate appears"), 2.5f);
        }

        /// <summary>Where the real crate goes: where the mimic fell if a crate may lie there, else the nearest such ground, else open ground.</summary>
        Vector3 RealCrateSpot(Vector3 at)
        {
            at = Query.Flat(at);
            for (float r = 0f; r <= 8f; r += 1f)
                for (int i = 0; i < (r == 0f ? 1 : 12); i++)
                {
                    float a = i * Mathf.PI * 2f / 12f;
                    var candidate = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (CrateSpotOk(candidate)) return candidate;
                }
            return FindOpen(at, 1.2f, 8f);
        }

        void ForgetMimic()
        {
            mimic = null;
        }
    }
}
