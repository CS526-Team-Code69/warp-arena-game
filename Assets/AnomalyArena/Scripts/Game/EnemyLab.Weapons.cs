using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AnomalyArena
{
    /// <summary>
    /// The enemy lab's weapon lab: any weapon of the game in the player's hands at once, to feel it and tune it while firing. F4 opens the
    /// collection's weapons page as a picker (ArenaCodex.OpenWeaponPicker): every weapon with its picture, its name and a button for each
    /// anomaly, which equips it through RunWeapons.LabEquip (a hand weapon in the hand in use, an auto weapon in an auto slot) and closes
    /// the page. The panel on the left has three pages. About: the weapon's Mk, Tame, Twist and infusion, and what it does (its attack,
    /// how it works, its trait). Numbers: minus and plus buttons for its roster row (damage, cooldown, range; the WeaponRoster asset,
    /// kept after Play stops) and its speeds and similar fields on the player's RunWeapons (the scene's, reset when Play stops). Feel: the
    /// hit feel profile it uses (GameManager, Feedback; the scene's). Every change applies at once; Reset puts back the values the weapon
    /// had when it was picked, and Save writes them, with the value each had when Play began, to work/weapon-lab and the Console. In the
    /// editor F3 and the About page's buttons select that data in the Inspector. The mouse buttons do not reach the weapon while the picker
    /// is open, nor for a press that starts on a lab panel (PlayerController.InputGate).
    /// </summary>
    public sealed partial class EnemyLab
    {
        /// <summary>What SelectWeaponData selects: the roster asset (damage, cooldown, range), the GameManager (Feedback: the hit feel
        /// profiles) or the player (RunWeapons: speeds and the anomalies' own numbers under Upgrades).</summary>
        public enum WeaponData { Numbers, Feel, Traits }

        enum LabPage { About, Numbers, Feel }

        /// <summary>One number of the lab's weapon the panel steps: its name, where it lives (for the saved list), whether it is kept
        /// after Play stops (the roster asset's) or not (a scene object's), how to read and write it, its step and floor, and its value
        /// when the weapon was picked.</summary>
        sealed class Knob
        {
            public Func<string> name;
            public string where;
            public bool kept;
            public Func<float> get;
            public Action<float> set;
            public float step, floor, picked;
        }

        [Header("Weapon lab")]
        [Tooltip("Mk of the weapon the lab tunes (1 to the roster's top Mk); the Pistol stays at Mk 1.")]
        public int weaponMk = 1;
        [Tooltip("The lab's hand anomaly weapon takes its Tame upgrade.")] public bool weaponTame;
        [Tooltip("The lab's hand anomaly weapon takes its Twist upgrade.")] public bool weaponTwist;
        [Tooltip("Infusion element of the lab's weapon (None: no infusion); the four elemental weapons keep their own.")]
        public ElementKind weaponElement;

        static readonly Color ChosenInk = new(1f, .85f, .35f);
        const string KeptInk = "#8FE388", SceneInk = "#9AA3B5", ChangedInk = "#FFD36E";

        RunWeapon labWeapon, knobWeapon;
        ArenaCodex codex;
        RectTransform labPanel, weaponPanel, numberRows, feelRows;
        readonly RectTransform[] pages = new RectTransform[3];
        readonly Text[] tabLabels = new Text[3];
        LabPage page;
        readonly List<Knob> knobs = new();
        readonly List<Text> knobLabels = new();
        // Each number's value the first time the lab saw it in this Play, so the saved list says what to write back.
        readonly Dictionary<string, float> firstSeen = new();
        string savedNote = "";
        // The settings last put on a weapon, so a change made by a button or in the Inspector is put on the weapon once.
        (RunWeapon weapon, int mk, bool tame, bool twist, ElementKind element) applied;
        // The gate the lab puts in front of the weapon, the gate it replaced, and whether this press began on a lab panel.
        Func<PlayerAct, bool> fireGate, gateBefore;
        int gateFrame = -1;
        bool pressOnPanel;

        GameManager Game => gm ? gm : GameManager.Instance;
        static bool InTrial => WorldMap.Active && WorldMap.Active.TrialActive;
        int MaxMk => Game && Game.runWeapons && Game.runWeapons.roster ? Game.runWeapons.roster.MaxMk : 1;

        /// <summary>The weapon the panel acts on: the one the lab equipped while it is still held, else the one in hand.</summary>
        public RunWeapon Tuned
        {
            get
            {
                var weapons = Game ? Game.runWeapons : null;
                if (!weapons) return null;
                return labWeapon != null && weapons.Holds(labWeapon) ? labWeapon : weapons.Active;
            }
        }

        void OnEnable() => InstallFireGate();

        /// <summary>The picker's click (and the tests' way in): a weapon of this form and anomaly from RunWeapons.LabEquip, with the
        /// panel's Mk, Tame, Twist and infusion, and the DPS count started again. Null outside combat and in the void trial.</summary>
        public RunWeapon Equip(WeaponForm form, int variant)
        {
            var game = Game;
            if (!game || !game.runWeapons || !game.IsCombatActive) return null;
            var w = game.runWeapons.LabEquip(form, variant);
            if (w == null) return null;
            labWeapon = w;
            ApplyWeaponSettings(w);
            PlayerOutput.Reset();
            return w;
        }

        /// <summary>F4: opens the weapon picker, or closes it. It opens only in combat and never in the void trial, whose weapons are the
        /// battlefield's held aside.</summary>
        public void TogglePicker()
        {
            var picker = Codex();
            if (!picker) return;
            if (picker.PickingWeapon) { picker.Close(); return; }
            var game = Game;
            if (picker.IsOpen || !game || !game.IsCombatActive || InTrial) return;
            picker.OpenWeaponPicker((form, variant) => Equip(form, variant), Held);
        }

        /// <summary>The scene's collection (V2Hud adds it), or one of the lab's own where the HUD has none.</summary>
        ArenaCodex Codex()
        {
            if (codex) return codex;
            codex = FindFirstObjectByType<ArenaCodex>(FindObjectsInactive.Include);
            if (!codex && hud)
            {
                codex = gameObject.AddComponent<ArenaCodex>();
                codex.Initialize(hud);
            }
            return codex;
        }

        bool Held(WeaponForm form, int variant)
        {
            var weapons = Game ? Game.runWeapons : null;
            if (!weapons) return false;
            foreach (var w in weapons.Hand) if (w != null && w.form == form && w.variant == variant) return true;
            foreach (var w in weapons.Auto) if (w != null && w.form == form && w.variant == variant) return true;
            return false;
        }

        /// <summary>Empties both auto slots, so a hand weapon's DPS is measured alone.</summary>
        public void ClearAutoSlots()
        {
            var weapons = Game ? Game.runWeapons : null;
            if (!weapons || InTrial) return;
            weapons.ClearWaveEffects();
            for (int i = 0; i < weapons.Auto.Length; i++) weapons.Auto[i] = null;
            PlayerOutput.Reset();
        }

        void StepMk(int delta) => weaponMk = Mathf.Clamp(weaponMk + delta, 1, MaxMk);

        void NextElement()
        {
            var all = (ElementKind[])Enum.GetValues(typeof(ElementKind));
            weaponElement = all[(Array.IndexOf(all, weaponElement) + 1) % all.Length];
        }

        /// <summary>Puts the panel's settings on a weapon: its Mk (within the roster's), Tame and Twist on a hand anomaly weapon only (the
        /// game offers them to no other), and the infusion unless the weapon has an element of its own. The Pistol takes none of them.</summary>
        void ApplyWeaponSettings(RunWeapon w)
        {
            var weapons = Game ? Game.runWeapons : null;
            weaponMk = Mathf.Clamp(weaponMk, 1, MaxMk);
            if (w != null && weapons && w.IsAnomalous)
            {
                w.mk = weaponMk;
                SetAxis(w, UpgradeAxis.Tame, weaponTame && !w.IsAuto);
                SetAxis(w, UpgradeAxis.Twist, weaponTwist && !w.IsAuto);
                if (!w.builtInElement)
                {
                    if (weaponElement != ElementKind.None) weapons.Infuse(w, weaponElement);
                    else
                    {
                        w.axes &= ~UpgradeAxis.Infusion;
                        w.element = ElementKind.None;
                    }
                }
            }
            applied = (w, weaponMk, weaponTame, weaponTwist, weaponElement);
        }

        static void SetAxis(RunWeapon w, UpgradeAxis axis, bool on) => w.axes = on ? w.axes | axis : w.axes & ~axis;

        /// <summary>Every frame (EnemyLab.Update): the gate sees each press, even on a frame the weapon is not asked; the settings are kept
        /// on the weapon; another weapon gets its own number and feel rows.</summary>
        void TickWeaponLab()
        {
            TrackPress();
            KeepWeaponSettings();
            var w = Tuned;
            if (w != knobWeapon) BuildKnobs(w);
            for (int i = 0; i < tabLabels.Length; i++) if (tabLabels[i]) tabLabels[i].color = i == (int)page ? ChosenInk : Color.white;
        }

        /// <summary>A setting changed (a button or the Inspector), or another weapon taken in hand, puts the settings on the weapon once
        /// and starts the DPS count again.</summary>
        void KeepWeaponSettings()
        {
            var w = Tuned;
            if (w == null || (w, weaponMk, weaponTame, weaponTwist, weaponElement).Equals(applied)) return;
            ApplyWeaponSettings(w);
            PlayerOutput.Reset();
        }

        // ───── The gate in front of the weapon ─────

        void InstallFireGate()
        {
            if (fireGate != null) return;
            gateBefore = PlayerController.InputGate;
            fireGate = act => (act is not (PlayerAct.Fire or PlayerAct.Switch) || !HoldFire()) && (gateBefore == null || gateBefore(act));
            PlayerController.InputGate = fireGate;
        }

        void ReleaseFireGate()
        {
            if (fireGate != null && PlayerController.InputGate == fireGate) PlayerController.InputGate = gateBefore;
            fireGate = gateBefore = null;
        }

        /// <summary>The mouse buttons are kept from the weapon: the picker is open (asked at the moment the weapon asks, so a picker opened
        /// earlier in the same frame counts), or this press began on a lab panel or on the picker (until it is let go).</summary>
        bool HoldFire()
        {
            TrackPress();
            return codex && codex.PickingWeapon || pressOnPanel;
        }

        /// <summary>Once a frame: a press that starts on a lab panel or on the open picker belongs to them until it is let go; a press that
        /// started in the field is not cut short by passing over a panel.</summary>
        void TrackPress()
        {
            if (gateFrame == Time.frameCount) return;
            gateFrame = Time.frameCount;
            var mouse = Mouse.current;
            if (mouse == null) { pressOnPanel = false; return; }
            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                pressOnPanel = codex && codex.PickingWeapon || PointerOnPanel(mouse.position.ReadValue());
            else if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed) pressOnPanel = false;
        }

        bool PointerOnPanel(Vector2 at) => panelCanvas && panelCanvas.enabled
            && (labPanel && RectTransformUtility.RectangleContainsScreenPoint(labPanel, at, null)
                || weaponPanel && RectTransformUtility.RectangleContainsScreenPoint(weaponPanel, at, null));

        /// <summary>F3 and the About page's buttons, in the editor only: selects and pings in the Inspector what holds the weapon's
        /// numbers: the roster asset, whose changes stay after Play stops, or the scene's GameManager or player, whose changes end with Play.</summary>
        public void SelectWeaponData(WeaponData which)
        {
#if UNITY_EDITOR
            var weapons = Game ? Game.runWeapons : null;
            if (!weapons) return;
            UnityEngine.Object target = which switch
            {
                WeaponData.Numbers => weapons.roster,
                WeaponData.Feel => Game.gameObject,
                _ => weapons.gameObject,
            };
            if (!target) return;
            UnityEditor.Selection.activeObject = target;
            UnityEditor.EditorGUIUtility.PingObject(target);
#endif
        }

        // ───── The numbers the panel steps ─────

        /// <summary>The rows of the weapon now in hand: its roster row (damage, cooldown, range, in the column of its anomaly), its speeds
        /// and similar fields on RunWeapons, and the fields of the hit feel profile it uses. Each remembers its value now, so Reset puts it
        /// back.</summary>
        void BuildKnobs(RunWeapon w)
        {
            knobWeapon = w;
            knobs.Clear();
            liveLabels.RemoveAll(entry => knobLabels.Contains(entry.label));
            knobLabels.Clear();
            foreach (var rows in new[] { numberRows, feelRows })
                if (rows) for (int i = rows.childCount - 1; i >= 0; i--) Destroy(rows.GetChild(i).gameObject);
            savedNote = "";
            var game = Game;
            var weapons = game ? game.runWeapons : null;
            if (w == null || !weapons || !numberRows || !feelRows) return;

            var roster = weapons.roster;
            var data = roster ? roster.Get(w.form) : null;
            if (data != null)
            {
                bool a = w.variant == 0;
                int index = roster.definitions != null ? Array.IndexOf(roster.definitions, data) : -1;
                string row = $"{roster.name}.asset · " + (index >= 0 ? $"definitions[{index}] ({w.form})" : "pistol") + ".", column = a ? "A" : "B";
                AddKnob(numberRows, () => ArenaText.Pair("伤害", "Damage"), row + "damage" + column, true,
                    () => a ? data.damageA : data.damageB, v => { if (a) data.damageA = v; else data.damageB = v; }, 0f);
                AddKnob(numberRows, () => ArenaText.Pair("冷却（两次攻击的间隔，秒）", "Cooldown (seconds between attacks)"), row + "cooldown" + column, true,
                    () => a ? data.cooldownA : data.cooldownB, v => { if (a) data.cooldownA = v; else data.cooldownB = v; }, .01f);
                AddKnob(numberRows, () => ArenaText.Pair("射程（格）", "Range (cells)"), row + "range" + column, true,
                    () => a ? data.rangeA : data.rangeB, v => { if (a) data.rangeA = v; else data.rangeB = v; }, 0f);
            }

            var u = weapons.upgrades;
            void Field(string chinese, string english, string field, Func<float> get, Action<float> set, float floor = 0f, float step = 0f) =>
                AddKnob(numberRows, () => ArenaText.Pair(chinese, english), $"{weapons.gameObject.name} · RunWeapons · {field}", false, get, set, floor, step);
            switch (w.form, w.variant)
            {
                case (WeaponForm.Pistol, _):
                    Field("子弹速度（格/秒）", "Round speed (cells/s)", "pistolRoundSpeed", () => weapons.pistolRoundSpeed, v => weapons.pistolRoundSpeed = v, 1f);
                    break;
                case (WeaponForm.Knife, 0):
                    Field("飞刃飞出速度", "Blade out speed", "knifeOutboundSpeed", () => weapons.knifeOutboundSpeed, v => weapons.knifeOutboundSpeed = v, .01f);
                    Field("飞刃飞回速度", "Blade return speed", "knifeReturnSpeed", () => weapons.knifeReturnSpeed, v => weapons.knifeReturnSpeed = v, .01f);
                    break;
                case (WeaponForm.Knife, _):
                    Field("出钩速度", "Hook out speed", "hookExtendSpeed", () => weapons.hookExtendSpeed, v => weapons.hookExtendSpeed = v, .01f);
                    Field("拉回速度", "Pull speed", "hookPullSpeed", () => weapons.hookPullSpeed, v => weapons.hookPullSpeed = v, .01f);
                    Field("收钩速度", "Retract speed", "hookRetractSpeed", () => weapons.hookRetractSpeed, v => weapons.hookRetractSpeed = v, .01f);
                    Field("再次出钩的间隔（秒）", "Seconds before the next hook", "hookCooldown", () => weapons.hookCooldown, v => weapons.hookCooldown = v, 0f, .05f);
                    break;
                case (WeaponForm.Flamethrower, 0):
                    Field("火焰画面的起点（离你中心几格）", "Drawn flame start (cells from your centre)", "upgrades.streamDrawOffset", () => u.streamDrawOffset, v => u.streamDrawOffset = v, 0f, .1f);
                    break;
                case (WeaponForm.CryoCannon, 1):
                    Field("暴雪画面的起点（离你中心几格）", "Drawn snow start (cells from your centre)", "upgrades.blizzardDrawOffset", () => u.blizzardDrawOffset, v => u.blizzardDrawOffset = v, 0f, .1f);
                    break;
                case (WeaponForm.Flamethrower, _):
                case (WeaponForm.SporeLauncher, 0):
                    Field("抛射速度（和毒云共用）", "Lob speed (shared by both lobs)", "LobSpeed", () => weapons.LobSpeed, v => weapons.LobSpeed = v, .01f);
                    Field("抛物线高度（和毒云共用）", "Lob arc height (shared by both lobs)", "LobArcHeight", () => weapons.LobArcHeight, v => weapons.LobArcHeight = v, 0f, .25f);
                    break;
                case (WeaponForm.ScatterCannon, 1):
                    Field("连射弹速", "Burst bolt speed", "upgrades.focusPelletSpeed", () => u.focusPelletSpeed, v => u.focusPelletSpeed = v, 1f);
                    break;
                case (WeaponForm.SentryDrone, 0):
                    Field("射手子弹速度", "Gunner round speed", "upgrades.gunnerBulletSpeed", () => u.gunnerBulletSpeed, v => u.gunnerBulletSpeed = v, 1f);
                    break;
                case (WeaponForm.OrbitBlades, _):
                    Field("旋转速度（度/秒）", "Spin speed (degrees/s)", "orbitAngularSpeed", () => weapons.orbitAngularSpeed, v => weapons.orbitAngularSpeed = v, 1f, 10f);
                    Field("同一目标再被砍的间隔（秒）", "Seconds before the same body is cut again", "orbitHitInterval", () => weapons.orbitHitInterval, v => weapons.orbitHitInterval = v, .01f, .05f);
                    break;
            }

            var feel = WeaponFeel.Of(w);
            var p = game.feedback.For(feel);
            void Feel(string chinese, string english, string field, Func<float> get, Action<float> set, float step, float floor = 0f) =>
                AddKnob(feelRows, () => ArenaText.Pair(chinese, english), $"{game.gameObject.name} · GameManager · feedback.{FeelField(feel)}.{field}", false, get, set, floor, step);
            Feel("开火时模型后坐（负数是向前冲）", "Fire recoil of the model (negative lunges)", "fireRecoil", () => p.fireRecoil, v => p.fireRecoil = v, .02f, float.NegativeInfinity);
            Feel("开火时镜头后推", "Camera push on firing", "fireKick", () => p.fireKick, v => p.fireKick = v, .02f);
            Feel("枪口火光长度", "Muzzle flash length", "muzzleFlash", () => p.muzzleFlash, v => p.muzzleFlash = v, .1f);
            Feel("命中定格（秒）", "Hit hold (s)", "victimHold", () => p.victimHold, v => p.victimHold = v, .01f);
            Feel("重击和暴击定格（秒）", "Heavy or critical hit hold (s)", "victimHeavyHold", () => p.victimHeavyHold, v => p.victimHeavyHold = v, .01f);
            Feel("被打中的模型抖动", "Jolt of the model hit", "victimJolt", () => p.victimJolt, v => p.victimJolt = v, .02f);
            Feel("你自己的动作定格（秒）", "Your own animation hold (s)", "attackerHold", () => p.attackerHold, v => p.attackerHold = v, .01f);
            Feel("命中时镜头推", "Camera push on a hit", "hitKick", () => p.hitKick, v => p.hitKick = v, .02f);
            Feel("重击时镜头推", "Camera push on a heavy hit", "heavyHitKick", () => p.heavyHitKick, v => p.heavyHitKick = v, .02f);
            Feel("命中碎片倍数", "Hit splash multiplier", "splash", () => p.splash, v => p.splash = v, .1f);
        }

        void AddKnob(RectTransform rows, Func<string> name, string where, bool kept, Func<float> get, Action<float> set, float floor, float step = 0f)
        {
            var knob = new Knob { name = name, where = where, kept = kept, get = get, set = set, floor = floor };
            knob.picked = get();
            knob.step = step > 0f ? step : NiceStep(knob.picked);
            if (!firstSeen.ContainsKey(where)) firstSeen[where] = knob.picked;
            knobs.Add(knob);
            var row = Row(rows);
            var label = MakeLabel(row, "", 13);
            label.alignment = TextAnchor.MiddleLeft;
            var fill = label.gameObject.AddComponent<LayoutElement>();
            fill.flexibleWidth = 1f;
            fill.preferredWidth = 1f;
            knobLabels.Add(Live(label, () => KnobLine(knob)));
            RowButton(row, () => Step(knob, -1), "-", 34f);
            RowButton(row, () => Step(knob, 1), "+", 34f);
        }

        /// <summary>A tenth of the value, rounded to 1, 2 or 5 of its decade (0.1 for nothing).</summary>
        static float NiceStep(float value)
        {
            float tenth = Mathf.Abs(value) * .1f;
            if (tenth < 1e-4f) return .1f;
            float decade = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(tenth))), m = tenth / decade;
            return decade * (m < 1.5f ? 1f : m < 3.5f ? 2f : m < 7.5f ? 5f : 10f);
        }

        /// <summary>A step of the minus or plus button; Shift makes it ten steps, Ctrl a tenth of one.</summary>
        void Step(Knob knob, int sign)
        {
            var kb = Keyboard.current;
            float scale = kb != null && kb.shiftKey.isPressed ? 10f : kb != null && kb.ctrlKey.isPressed ? .1f : 1f;
            SetKnob(knob, (float)Math.Round(knob.get() + sign * knob.step * scale, 4));
        }

        void SetKnob(Knob knob, float value)
        {
            knob.set(Mathf.Max(knob.floor, value));
            PlayerOutput.Reset();
#if UNITY_EDITOR
            // The roster is an asset: marked changed, it is written to disk with the project (File > Save Project).
            if (knob.kept && Game && Game.runWeapons && Game.runWeapons.roster) UnityEditor.EditorUtility.SetDirty(Game.runWeapons.roster);
#endif
        }

        /// <summary>Every number back to its value when the weapon was picked.</summary>
        public void ResetWeaponValues()
        {
            foreach (var knob in knobs) SetKnob(knob, knob.picked);
        }

        /// <summary>The weapon's numbers, each with its value when this Play began and now, to the Console and (in the editor) to a file of
        /// its own under work/weapon-lab; returns the file's path, or null.</summary>
        public string SaveWeaponValues()
        {
            var w = knobWeapon;
            if (w == null || knobs.Count == 0) return null;
            var text = new StringBuilder();
            string name = w.IsAnomalous ? w.FormName + " · " + ArenaTerms.WeaponAnomaly(w.form, w.variant) : w.FormName;
            text.AppendLine($"Weapon lab · {DateTime.Now:yyyy-MM-dd HH:mm:ss} · {name} ({w.form}, variant {w.variant}, {w.MkLabel})");
            text.AppendLine(ArenaText.Pair("每行：资产或物体 · 字段：这次播放开始时的值 -> 现在的值", "Each line: asset or object · field: value when this Play began -> value now"));
            foreach (bool kept in new[] { true, false })
            {
                text.AppendLine();
                text.AppendLine(kept ? ArenaText.Pair("停止播放后保留（WeaponRoster 资产；保存项目 File › Save Project 后写进磁盘）：",
                        "Kept after Play stops (the WeaponRoster asset; File > Save Project writes it to disk):")
                    : ArenaText.Pair("停止播放后恢复原值（场景里的物体；要留下就照着改到 Inspector 里）：", "Reset when Play stops (scene objects; to keep them, set them in the Inspector):"));
                foreach (var knob in knobs)
                {
                    if (knob.kept != kept) continue;
                    float now = knob.get(), before = firstSeen.TryGetValue(knob.where, out float first) ? first : knob.picked;
                    text.AppendLine($"  {knob.where}: {Num(before)} -> {Num(now)}" + (Mathf.Abs(now - before) > 1e-5f ? "" : ArenaText.Pair("（未改）", " (unchanged)")));
                }
            }
            string report = text.ToString();
            Debug.Log(report);
            string path = null;
#if UNITY_EDITOR
            try
            {
                string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", "work", "weapon-lab");
                Directory.CreateDirectory(folder);
                path = Path.Combine(folder, $"{w.form}-{w.variant}-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
                File.WriteAllText(path, report, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Weapon lab: the file could not be written: " + e.Message);
                path = null;
            }
#endif
            savedNote = path != null ? ArenaText.Pair($"已写入 {path}，也写到了 Console。", $"Written to {path} and the Console.")
                : ArenaText.Pair("已写到 Console。", "Written to the Console.");
            return path;
        }

        static string Num(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);

        string KnobLine(Knob knob)
        {
            float now = knob.get();
            string tag = knob.kept ? $"<color={KeptInk}>{ArenaText.Pair("资产", "asset")}</color>" : $"<color={SceneInk}>{ArenaText.Pair("场景", "scene")}</color>";
            string was = Mathf.Abs(now - knob.picked) > 1e-5f ? $" <color={ChangedInk}>({ArenaText.Pair("原", "was")} {Num(knob.picked)})</color>" : "";
            return $"{tag} {knob.name()} <b>{Num(now)}</b>{was}";
        }

        /// <summary>The profile's field name under GameManager's Feedback.</summary>
        static string FeelField(HitFeel feel) => feel switch
        {
            HitFeel.Melee => "melee",
            HitFeel.HeavyShot => "heavyShot",
            HitFeel.LightShot => "lightShot",
            HitFeel.Strike => "strike",
            _ => "area",
        };

        // ───── The panel ─────

        /// <summary>The weapon lab's panel, on the left below the HUD's vitals, on the lab's canvas (shown in combat only).</summary>
        void BuildWeaponPanel()
        {
            if (!panelCanvas) return;
            var panel = Column(panelCanvas.transform, "WeaponPanel");
            panel.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, .62f);
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            panel.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(10, 10, 8, 8);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(12f, -190f); // below the HUD's vitals
            panel.sizeDelta = new Vector2(420f, 0f);
            weaponPanel = panel;
            Live(MakeLabel(panel, "", 20, FontStyle.Bold), () => ArenaText.Pair("武器实验室", "WEAPON LAB"));
            Live(MakeLabel(panel, "", 13), () => ArenaText.Pair(
                "F4 选武器（图鉴的武器页，点形态按钮就装上）；F3 在 Inspector 里选中数值资产（只在编辑器里）。-/+ 按住 Shift 一次走 10 步，按住 Ctrl 走 0.1 步。选武器时和在面板上按鼠标时武器不开火。",
                "F4 chooses a weapon (the collection's weapons page: click a form's button to equip it); F3 selects its numbers asset in the Inspector (editor only). Shift with - or + steps ten times, Ctrl a tenth. The weapon does not fire while choosing or for a press on a panel."));
            Live(MakeButton(panel, "", TogglePicker), () => InTrial ? ArenaText.Pair("虚空试炼里不能换武器", "No weapon change in the void trial")
                : ArenaText.Pair("选择武器（F4）", "Choose a weapon (F4)"));
            Live(MakeLabel(panel, "", 15, FontStyle.Bold), WeaponLine);
            var keep = Row(panel);
            RowButton(keep, ResetWeaponValues, () => ArenaText.Pair("恢复成选中时的数值", "Back to the values when picked"));
            RowButton(keep, () => SaveWeaponValues(), () => ArenaText.Pair("把数值写入文件", "Write the values to a file"));
            Live(MakeLabel(panel, "", 12), () => savedNote);
            var tabs = Row(panel);
            tabLabels[0] = RowButton(tabs, () => ShowPage(LabPage.About), () => ArenaText.Pair("说明", "About"));
            tabLabels[1] = RowButton(tabs, () => ShowPage(LabPage.Numbers), () => ArenaText.Pair("数值", "Numbers"));
            tabLabels[2] = RowButton(tabs, () => ShowPage(LabPage.Feel), () => ArenaText.Pair("手感", "Feel"));

            var about = pages[0] = Column(panel, "About");
            var mk = Row(about);
            RowButton(mk, () => StepMk(-1), () => ArenaText.Pair($"Mk -（现在 Mk {weaponMk}）", $"Mk - (now Mk {weaponMk})"));
            RowButton(mk, () => StepMk(1), () => ArenaText.Pair($"Mk +（最高 Mk {MaxMk}）", $"Mk + (top Mk {MaxMk})"));
            var upgrades = Row(about);
            RowButton(upgrades, () => weaponTame = !weaponTame, () => (weaponTame ? "■ " : "□ ") + ArenaTerms.Upgrade(UpgradeAxis.Tame));
            RowButton(upgrades, () => weaponTwist = !weaponTwist, () => (weaponTwist ? "■ " : "□ ") + ArenaTerms.Upgrade(UpgradeAxis.Twist));
            Live(MakeButton(about, "", NextElement), ElementLine);
            Live(MakeButton(about, "", ClearAutoSlots), () => ArenaText.Pair("清空自动武器栏", "Empty the auto slots"));
#if UNITY_EDITOR
            Live(MakeLabel(about, "", 12), () => ArenaText.Pair("在 Inspector 里选中：", "Select in the Inspector:"));
            var select = Row(about);
            RowButton(select, () => SelectWeaponData(WeaponData.Numbers), () => ArenaText.Pair("数值资产（F3）", "Numbers (F3)"));
            RowButton(select, () => SelectWeaponData(WeaponData.Feel), () => ArenaText.Pair("手感", "Feel"));
            RowButton(select, () => SelectWeaponData(WeaponData.Traits), () => ArenaText.Pair("特性数值", "Traits"));
#endif
            Live(MakeLabel(about, "", 13), Explanation);

            var numbers = pages[1] = Column(panel, "Numbers");
            Live(MakeLabel(numbers, "", 12), () => ArenaText.Pair(
                $"<color={KeptInk}>资产</color>：WeaponRoster 资产里的值，停止播放后保留（保存项目后写进磁盘）。<color={SceneInk}>场景</color>：场景里玩家 RunWeapons 和 GameManager 的值，停止播放后恢复原值，用「把数值写入文件」记下来。",
                $"<color={KeptInk}>asset</color>: a value of the WeaponRoster asset, kept after Play stops (saving the project writes it to disk). <color={SceneInk}>scene</color>: a value of the player's RunWeapons or the GameManager in the scene, reset when Play stops; keep it with \"Write the values to a file\"."));
            numberRows = Column(numbers, "Rows");
            Live(MakeLabel(numbers, "", 13), NumbersText);

            var feel = pages[2] = Column(panel, "Feel");
            Live(MakeLabel(feel, "", 13), FeelText);
            feelRows = Column(feel, "Rows");
            ShowPage(LabPage.About);
        }

        void ShowPage(LabPage shown)
        {
            page = shown;
            for (int i = 0; i < pages.Length; i++) if (pages[i]) pages[i].gameObject.SetActive(i == (int)shown);
        }

        /// <summary>A column of the panel: children stacked, each as tall as it asks.</summary>
        static RectTransform Column(Transform parent, string name)
        {
            var column = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            column.SetParent(parent, false);
            var layout = column.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 3f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            return column;
        }

        /// <summary>A row of the panel: children side by side, centred on the row's height.</summary>
        static RectTransform Row(Transform parent)
        {
            var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            row.SetParent(parent, false);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 3f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            return row;
        }

        /// <summary>A button in a row: sharing the row's width with the others, or as wide as width when one is given.</summary>
        Text RowButton(RectTransform row, UnityEngine.Events.UnityAction action, Func<string> words, float width = 0f)
        {
            var label = MakeButton(row, "", action);
            var element = label.transform.parent.GetComponent<LayoutElement>();
            element.flexibleWidth = width > 0f ? 0f : 1f;
            element.preferredWidth = width > 0f ? width : 1f;
            label.alignment = TextAnchor.MiddleCenter;
            return Live(label, words);
        }

        Text RowButton(RectTransform row, UnityEngine.Events.UnityAction action, string words, float width)
        {
            var label = RowButton(row, action, () => words, width);
            var rect = label.rectTransform;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return label;
        }

        string WeaponLine()
        {
            var w = Tuned;
            if (w == null) return ArenaText.Pair("手上没有武器", "No weapon in hand");
            string name = w.IsAnomalous ? w.FormName + " · " + ArenaTerms.WeaponAnomaly(w.form, w.variant) : w.FormName;
            string more = (w.Has(UpgradeAxis.Tame) ? " · " + ArenaTerms.Upgrade(UpgradeAxis.Tame) : "") + (w.Has(UpgradeAxis.Twist) ? " · " + ArenaTerms.Upgrade(UpgradeAxis.Twist) : "")
                + (w.element != ElementKind.None ? " · " + ArenaTerms.Element(w.element) : "");
            return $"{name} · {w.MkLabel}{more} · " + (w.IsAuto ? ArenaText.Pair("自动武器", "auto weapon") : ArenaText.Pair("手持武器", "hand weapon"));
        }

        string ElementLine()
        {
            var w = Tuned;
            if (w != null && w.builtInElement)
                return ArenaText.Pair($"元素：自带{ArenaTerms.Element(w.element)}，不能附魔", $"Element: its own {ArenaTerms.Element(w.element)}, no infusion");
            return ArenaText.Pair("附魔元素：", "Infusion: ") + ArenaTerms.Element(weaponElement) + ArenaText.Pair("（点击换下一种）", " (click for the next)");
        }

        /// <summary>The About page's words: the weapon's attack style, how it works and its trait (WeaponGuide), and what its Tame and Twist
        /// do (RunWeapons.UpgradeDescription), the ones it has marked.</summary>
        string Explanation()
        {
            var game = Game;
            var weapons = game ? game.runWeapons : null;
            var w = Tuned;
            if (!weapons || w == null) return "";
            var text = new StringBuilder();
            string style = WeaponGuide.Style(w.form, w.variant);
            text.AppendLine($"<b>{(w.IsAnomalous ? ArenaTerms.WeaponAnomaly(w.form, w.variant) : w.FormName)}</b>" + (style.Length > 0 ? $"  <color=#79AEE0>{style}</color>" : ""));
            string how = WeaponGuide.How(w.form, w.variant);
            if (how.Length > 0) text.AppendLine(ArenaCodex.AttackLine(how));
            string trait = w.IsAnomalous ? WeaponGuide.Backfire(w.form, w.variant) : "";
            if (trait.Length > 0) text.AppendLine(ArenaCodex.TraitLine(trait));
            if (!w.IsAnomalous || w.IsAuto)
                text.AppendLine(ArenaText.Pair("手枪和自动武器没有驯化和变招；手枪也没有型号和附魔。", "The Pistol and the auto weapons take no Tame or Twist; the Pistol takes no Mk or infusion either."));
            else
                foreach (var axis in new[] { UpgradeAxis.Tame, UpgradeAxis.Twist })
                    text.AppendLine((w.Has(axis) ? "■ " : "□ ") + ArenaTerms.Upgrade(axis) + ArenaText.Pair("：", ": ") + weapons.UpgradeDescription(w, axis));
            return text.ToString().TrimEnd();
        }

        /// <summary>The Numbers page's words under the rows: what the weapon deals with its Mk and bonuses against what the lab measures,
        /// and where a speed the page has no row for lives.</summary>
        string NumbersText()
        {
            var game = Game;
            var weapons = game ? game.runWeapons : null;
            var w = Tuned;
            if (!weapons || w == null || !weapons.roster) return "";
            float hit = weapons.HitDamage(w), cycle = weapons.CycleSeconds(w), card = weapons.TheoreticalDps(w), measured = PlayerOutput.Dps(DpsWindow);
            string text = ArenaText.Pair($"算上型号和加成：每次 {hit:0.##} 点，每 {cycle:0.##} 秒一次，卡面每秒 {card:0.#}；实测最近 {DpsWindow:0} 秒每秒 {measured:0.#}。改数值后实测重新计算。",
                $"With the Mk and bonuses: {hit:0.##} a hit, one every {cycle:0.##} s, {card:0.#} a second on the card; measured {measured:0.#} a second over the last {DpsWindow:0} s. A change starts the count again.");
            bool speedRow = false;
            foreach (var knob in knobs) speedRow |= !knob.kept && knob.where.Contains("RunWeapons");
            if (!speedRow) text += ArenaText.Pair("\n这把武器没有能在这里调的速度；有飞行物的，弹速写在代码 RunWeapons.Fire 里。", "\nThis weapon has no speed to tune here; where it fires a projectile, its speed is written in the code (RunWeapons.Fire).");
            return text;
        }

        /// <summary>The Feel page's words over the rows: where the profile lives and which weapons share it.</summary>
        string FeelText()
        {
            var game = Game;
            var w = Tuned;
            if (!game || w == null) return "";
            var feel = WeaponFeel.Of(w);
            var sharing = new List<string>();
            foreach (var form in ArenaCodex.ListedWeapons())
                for (int variant = 0; variant < (RunWeapon.IsAnomalousForm(form) ? 2 : 1); variant++)
                    if (WeaponFeel.Of(form, variant) == feel)
                        sharing.Add(RunWeapon.IsAnomalousForm(form) ? ArenaTerms.WeaponForm(form) + "·" + ArenaTerms.WeaponAnomaly(form, variant) : ArenaTerms.WeaponForm(form));
            return ArenaText.Pair($"<color={SceneInk}>场景</color>：GameManager › Feedback › {FeelField(feel)}，停止播放后恢复原值。这组手感由这些武器共用：{string.Join("、", sharing)}。哪种武器用哪一组写在 WeaponFeel.cs 里。",
                $"<color={SceneInk}>scene</color>: GameManager › Feedback › {FeelField(feel)}, reset when Play stops. These weapons share it: {string.Join(", ", sharing)}. Which weapon uses which is set in WeaponFeel.cs.");
        }
    }
}
