using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AnomalyArena.EditorTools
{
    /// <summary>
    /// 2026-10-21 document alignment: wires the generated sound takes into the saved V3WorldAudio bank of every arena scene,
    /// and assigns the new VFX sprites, the energy orb texture and the Crit stat icon.
    /// Everything goes through the native authoring API; nothing is created at runtime. Safe to run again.
    /// </summary>
    public static class InstallV5AudioAndArt
    {
        static readonly string[] ScenePaths =
        {
            "Assets/AnomalyArena/Scenes/ArenaV2.unity"
        };
        const string AudioFolder = "Assets/AnomalyArena/Audio/V5/DocAlign/";
        const string VfxFolder = "Assets/AnomalyArena/Art/V4/VFX/Textures/";
        const string IconFolder = "Assets/AnomalyArena/Art/V2/Textures/";
        const string ArtSetPath = "Assets/AnomalyArena/Art/V2/V2ArtSet.asset";

        // Cue → generated take (see work/art-plans/v5-doc-align-sfx-plan.json and the receipt next to the files).
        static readonly (ArenaWorldCue cue, string file, float gain, float interval, int concurrent)[] Takes =
        {
            (ArenaWorldCue.NpcChant, "npc-chant", .5f, .4f, 2), (ArenaWorldCue.NpcLaserLock, "npc-laser-lock", .55f, .2f, 2),
            (ArenaWorldCue.NpcLaserFire, "npc-laser-fire", .6f, .15f, 2), (ArenaWorldCue.NpcRadiation, "npc-radiation", .45f, .5f, 2),
            (ArenaWorldCue.PlayerStunned, "player-stunned", .7f, .3f, 1), (ArenaWorldCue.WeaponJam, "weapon-jam", .65f, .2f, 1),
            (ArenaWorldCue.WeaponRepair, "weapon-repair", .6f, .2f, 1), (ArenaWorldCue.WeaponFocusCharge, "weapon-focus-charge", .5f, .3f, 1),
            (ArenaWorldCue.WeaponFocusRelease, "weapon-focus-release", .65f, .1f, 1), (ArenaWorldCue.WeaponKnifeReturn, "weapon-knife-return", .55f, .15f, 2),
            (ArenaWorldCue.SkillVoidWalk, "skill-void-walk", .7f, .5f, 1), (ArenaWorldCue.SkillMirrorEcho, "skill-mirror-echo", .6f, .3f, 1),
            (ArenaWorldCue.PickupEnergy, "pickup-energy", .55f, .08f, 3), (ArenaWorldCue.TimeHeld, "time-held", .75f, .5f, 1)
        };

        [MenuItem("Anomaly Arena/V5/Install Audio Bank")]
        public static void InstallAudio()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
            var log = new StringBuilder("V5 audio bank:\n");
            var clips = new Dictionary<ArenaWorldCue, AudioClip>();
            foreach (var take in Takes)
            {
                // The 2026-10-30 sound rework re-cut the takes that started silent as .wav, under the same GUIDs.
                string path = AudioFolder + take.file + ".wav";
                if (!File.Exists(path)) path = AudioFolder + take.file + ".mp3";
                if (AssetImporter.GetAtPath(path) is AudioImporter importer)
                {
                    // Short effects decode like the V3 bank: mono, PCM, loaded in full.
                    var settings = importer.defaultSampleSettings;
                    settings.loadType = AudioClipLoadType.DecompressOnLoad; settings.compressionFormat = AudioCompressionFormat.PCM;
                    bool changed = !importer.forceToMono || importer.defaultSampleSettings.loadType != settings.loadType || importer.defaultSampleSettings.compressionFormat != settings.compressionFormat;
                    importer.forceToMono = true; importer.defaultSampleSettings = settings;
                    if (changed) importer.SaveAndReimport();
                }
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip) clips[take.cue] = clip; else log.Append($"  missing take: {path}\n");
            }
            string open = EditorSceneManager.GetActiveScene().path;
            foreach (var path in ScenePaths)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var bank = UnityEngine.Object.FindFirstObjectByType<V3WorldAudio>(FindObjectsInactive.Include);
                if (!bank) { log.Append($"  {path}: no V3WorldAudio\n"); continue; }
                var sounds = new List<V3WorldAudio.Sound>(bank.bank ?? Array.Empty<V3WorldAudio.Sound>());
                int added = 0, updated = 0;
                foreach (var take in Takes)
                {
                    if (!clips.TryGetValue(take.cue, out var clip)) continue;
                    var existing = sounds.Find(s => s != null && s.cue == take.cue);
                    if (existing == null) { sounds.Add(new V3WorldAudio.Sound { cue = take.cue, clip = clip, gain = take.gain, minimumInterval = take.interval, maxConcurrent = take.concurrent }); added++; }
                    else if (existing.clip != clip) { existing.clip = clip; updated++; }
                }
                bank.bank = sounds.ToArray();
                EditorUtility.SetDirty(bank);
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                log.Append($"  {path}: +{added} cues, {updated} replaced, bank {sounds.Count}\n");
            }
            Reopen(open);
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        [MenuItem("Anomaly Arena/V5/Install Art Hooks")]
        public static void InstallArt()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
            var log = new StringBuilder("V5 art hooks:\n");
            var radiation = AssetDatabase.LoadAssetAtPath<Texture>(VfxFolder + "radiation-ground.png");
            var chant = AssetDatabase.LoadAssetAtPath<Texture>(VfxFolder + "chant-aura.png");
            var orb = AssetDatabase.LoadAssetAtPath<Texture2D>(VfxFolder + "orb-energy.png");
            var crit = LoadSprite(IconFolder + "stat-crit.png");
            var artSet = AssetDatabase.LoadAssetAtPath<V2ArtSet>(ArtSetPath);
            if (artSet)
            {
                int slot = (int)StatId.CritChance;
                if (artSet.statIcons == null || artSet.statIcons.Length <= slot) Array.Resize(ref artSet.statIcons, slot + 1);
                artSet.statIcons[slot] = crit;
                EditorUtility.SetDirty(artSet);
                log.Append($"  art set: statIcons[{slot}] = {(crit ? crit.name : "missing")}\n");
            }
            string open = EditorSceneManager.GetActiveScene().path;
            foreach (var path in ScenePaths)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int vfxCount = 0;
                foreach (var vfx in UnityEngine.Object.FindObjectsByType<V4CombatVfx>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { vfx.radiationGround = radiation; vfx.chantAura = chant; EditorUtility.SetDirty(vfx); vfxCount++; }
                var orbs = UnityEngine.Object.FindFirstObjectByType<OrbPool>(FindObjectsInactive.Include);
                if (orbs) { orbs.energyTexture = orb; EditorUtility.SetDirty(orbs); }
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                log.Append($"  {path}: {vfxCount} VFX pools, orb texture {(orbs ? "set" : "no pool")}\n");
            }
            Reopen(open);
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        static Sprite LoadSprite(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
            { importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single; importer.alphaIsTransparency = true; importer.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void Reopen(string open)
        {
            if (!string.IsNullOrEmpty(open) && Array.IndexOf(ScenePaths, open) < 0) EditorSceneManager.OpenScene(open, OpenSceneMode.Single);
            else if (!string.IsNullOrEmpty(open)) EditorSceneManager.OpenScene(open, OpenSceneMode.Single);
        }
    }
}
