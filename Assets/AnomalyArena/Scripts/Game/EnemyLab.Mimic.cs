using UnityEngine;
using UnityEngine.UI;

namespace AnomalyArena
{
    /// <summary>
    /// The enemy lab's mimic (the panel's mimic button): a weapon crate spawnDistance cells ahead of the player. E beside it springs the
    /// mimic as a story afternoon's crate does from Day 2, with the same bite (V2Campaign.MimicBite): the crate bites the player, pushes
    /// them away and becomes a monster, and once that monster is dead the real crate lies where it fell. E at the real crate takes it
    /// away, since the lab has no weapon panel. The bite and the monster come from the story's rules asset (Data/Campaign/V2CampaignRules,
    /// "Weapon crates: the mimic"), read at each bite, so an edit there in the Inspector shows at the next crate; outside the editor the
    /// rules' defaults stand in. Clearing (F6, F7) takes the crate and the mimic away.
    /// </summary>
    public sealed partial class EnemyLab
    {
        const float MimicReach = 2.4f; // cells from the crate within which E opens it
        const string MimicRulesPath = "Assets/AnomalyArena/Data/Campaign/V2CampaignRules.asset";
        const string MimicArtPath = "Assets/AnomalyArena/Data/Campaign/V2CampaignArt.asset";
        Transform labCrate;
        bool labCrateReal, mimicStanding;
        Enemy mimicBody;
        int mimicVersion;
        Vector3 mimicLastSeen;
        CampaignRules mimicRules;
        CampaignArt mimicArt;
        Text mimicFlash;
        float mimicFlashUntil;

        CampaignRules MimicRules
        {
            get
            {
#if UNITY_EDITOR
                if (!mimicRules) mimicRules = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignRules>(MimicRulesPath);
#endif
                if (!mimicRules) mimicRules = ScriptableObject.CreateInstance<CampaignRules>();
                return mimicRules;
            }
        }

        CampaignArt MimicArt
        {
            get
            {
#if UNITY_EDITOR
                if (!mimicArt) mimicArt = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignArt>(MimicArtPath);
#endif
                return mimicArt;
            }
        }

        /// <summary>The panel's mimic button, and the line in the middle of the screen that says what the crate did.</summary>
        void BuildMimicButton(RectTransform panel)
        {
            Live(MakeButton(panel, "", PlaceLabCrate), () => labCrate || mimicStanding
                ? ArenaText.Pair("宝箱怪：再放一个武器箱", "Mimic: put down another weapon crate")
                : ArenaText.Pair("宝箱怪：放一个武器箱，走过去按 E 打开", "Mimic: put down a weapon crate, then press E beside it"));
            mimicFlash = MakeLabel(panelCanvas.transform, "", 30, FontStyle.Bold);
            var rect = mimicFlash.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -150f);
            rect.sizeDelta = new Vector2(900f, 60f);
            mimicFlash.alignment = TextAnchor.MiddleCenter;
            mimicFlash.color = new Color(1f, .85f, .35f);
            mimicFlash.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .8f);
            mimicFlash.enabled = false;
        }

        /// <summary>A crate that is a mimic, spawnDistance cells ahead of the player, or round the player at that distance where the
        /// ground ahead is blocked; one crate at a time.</summary>
        void PlaceLabCrate()
        {
            if (!gm || !gm.player || !gm.IsCombatActive) return;
            var world = WorldMap.Active;
            if (world && world.TrialActive) return;
            var player = gm.player;
            Vector3 aim = Query.Flat(player.AimDirection);
            if (aim.sqrMagnitude < .01f) aim = Query.Flat(player.transform.forward);
            aim = aim.sqrMagnitude < .01f ? Vector3.forward : aim.normalized;
            Vector3 at = player.Position + aim * spawnDistance;
            if (world)
            {
                at = world.ClampPoint(at, 1f);
                for (int i = 1; i <= 16 && !world.IsWalkable(at, 1f, true); i++)
                    at = world.ClampPoint(player.Position + Quaternion.Euler(0f, 22.5f * i, 0f) * aim * spawnDistance, 1f);
            }
            PutLabCrate(at, false);
        }

        void PutLabCrate(Vector3 at, bool real)
        {
            RemoveLabCrate(false);
            var root = new GameObject(real ? "LabRealCrate" : "LabMimicCrate").transform;
            root.SetParent(transform, false);
            root.position = Query.Flat(at);
            root.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var art = MimicArt;
            if (art && Art.Enabled && art.weaponCratePrefab)
            {
                var model = Instantiate(art.weaponCratePrefab, root);
                V2Campaign.StripColliders(model);
                V2Campaign.FitFootprint(model.transform, 1.6f);
            }
            else Whitebox.Build("crate", root).GetComponent<WhiteboxLook>().ShowParts("lock", false);
            labCrate = root;
            labCrateReal = real;
        }

        void RemoveLabCrate(bool opened)
        {
            if (!labCrate) return;
            if (opened) Fx.Burst(labCrate.position + Vector3.up * .8f, Vector3.up, new Color(1f, .82f, .4f), 12, 6f, 360f, .3f);
            Destroy(labCrate.gameObject);
            labCrate = null;
        }

        void ForgetLabMimic()
        {
            mimicStanding = false;
            mimicBody = null;
            mimicFlashUntil = 0f;
            RemoveLabCrate(false);
        }

        void LabFlash(string text, float seconds)
        {
            if (!mimicFlash) return;
            mimicFlash.text = text;
            mimicFlashUntil = Time.unscaledTime + seconds;
        }

        /// <summary>Every frame: the mimic's monster while it stands, then the real crate where it fell; E beside a crate opens it.</summary>
        void TickLabMimic()
        {
            if (mimicFlash) mimicFlash.enabled = gm && gm.IsCombatActive && Time.unscaledTime < mimicFlashUntil;
            if (!gm || !gm.player || !gm.waves || !gm.IsCombatActive) return;
            if (mimicStanding)
            {
                if (mimicBody && mimicBody.IsAlive && mimicBody.SpawnVersion == mimicVersion) { mimicLastSeen = mimicBody.Position; return; }
                mimicStanding = false;
                mimicBody = null;
                PutLabCrate(mimicLastSeen, true);
                Fx.Burst(labCrate.position + Vector3.up * .8f, Vector3.up, new Color(1f, .82f, .4f), 14, 6f, 360f, .3f);
                LabFlash(ArenaText.Pair("真正的武器箱出现了", "The real weapon crate appears"), 2.5f);
                return;
            }
            if (!labCrate || !ArenaKeys.Pressed(GameAction.Interact)) return;
            var player = gm.player;
            if (Query.Flat(labCrate.position - player.Position).sqrMagnitude > MimicReach * MimicReach) return;
            if (labCrateReal)
            {
                RemoveLabCrate(true);
                LabFlash(ArenaText.Pair("真正的箱子：游戏里这时会打开选武器的面板", "The real crate: in the game this opens the weapon panel"), 2.5f);
                return;
            }
            var rules = MimicRules;
            Vector3 at = labCrate.position;
            var body = gm.waves.SpawnLab(rules.crateMimicKind, at, false, ElementKind.None);
            if (!body) return;
            body.SuppressRewards = !rewards;
            RemoveLabCrate(false);
            mimicStanding = true;
            mimicBody = last = body;
            mimicVersion = body.SpawnVersion;
            mimicLastSeen = body.Position;
            V2Campaign.MimicBite(player, body, at, rules);
            LabFlash(ArenaText.Pair("是宝箱怪！打倒它，真正的武器箱才会出现", "A mimic! Defeat it to find the real crate"), 3f);
        }
    }
}
