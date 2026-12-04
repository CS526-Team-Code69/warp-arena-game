using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AnomalyArena
{
    /// <summary>
    /// The collection: the weapons, skills and monsters the player has met, kept from one run to the next (ArenaCodexProgress). A
    /// button in the pause screen's row opens it over the whole screen; Back or Esc closes it. The whole game's title shows the
    /// same lists in a window of its own (V5Title), through the helpers here, and this page wears that window's look: the title's
    /// plates (flat ones with a thin edge in whitebox), its inks and an Esc keycap on Back. An entry not met yet shows only "???".
    /// Retired weapons (WeaponRoster.IsRetired) are never offered, so they are left out.
    /// V2Hud adds it on every page but the Alpha's (BuildEdition), whose title offers only Start Game and the tutorial.
    /// The enemy lab opens its weapons page as a weapon picker (OpenWeaponPicker): every weapon shows as met, with its picture, its name
    /// and a button for each anomaly that equips it; its list also scrolls by a press and drag anywhere on it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArenaCodex : MonoBehaviour
    {
        /// <summary>The name of its button on the title and in the pause screen's row (V2Hud.PauseButtons).</summary>
        public const string ButtonName = "Codex";

        enum Page { Weapons, Skills, Monsters }

        static ArenaCodex shown;
        static int closedFrame = -1;

        // The page's colours (the title's collection window, V5Title): the night behind it, the list's well, an entry not met yet (its
        // plate darker, its name faint), and the role line of a monster.
        static readonly Color Night = V5TitleKit.Rgb(8, 11, 19), Well = V5TitleKit.Rgb(12, 16, 27, .92f), Unmet = new(.62f, .64f, .7f, 1f),
            UnknownInk = V5TitleKit.Rgb(233, 223, 201, .75f), UnknownIcon = V5TitleKit.Rgb(22, 26, 36);
        const string RoleInk = "#79AEE0";

        // Space kept clear round the page, in canvas units; the Back plate in the header and its keycap.
        const float Margin = 50f, BackW = 176f, BackH = 58f;

        V2Hud hud;
        GameObject root, overlay;
        RectTransform list, viewportRect;
        Canvas rootCanvas;
        ListScroll scroll;
        float listWheel;
        // The picker's drag: a press on the list, whether it has moved past the drag threshold (then it picks nothing), the pointer's
        // height at the press and last frame, and the list's speed for the glide after the release.
        bool dragging, dragMoved;
        float dragStartY, dragLastY, dragSpeed;
        const float PickerWheel = 40f;
        Text title, count;
        Image header;
        Font font;
        bool chinese;
        Page page;
        readonly Dictionary<Page, (V5Plate plate, Text label)> tabs = new();
        // Every label whose words do not depend on the page, with its words, so a change of language writes them again.
        readonly List<(Text label, Func<string> words)> fixedLabels = new();
        // The enemy lab's weapon picker (OpenWeaponPicker): what a click on an anomaly does and which anomalies are held now; null otherwise.
        Action<WeaponForm, int> pick;
        Func<WeaponForm, int, bool> held;

        public bool IsOpen => root && root.activeSelf;

        /// <summary>Open as the enemy lab's weapon picker.</summary>
        public bool PickingWeapon => IsOpen && pick != null;

        /// <summary>The collection is open, or was closed this frame: the Esc that closed it must not also resume a paused run or
        /// leave the title's map pick (as ArenaSettingsPanel.HoldsInput).</summary>
        public static bool HoldsInput => shown && shown.IsOpen || Time.frameCount == closedFrame;

        public void Initialize(V2Hud owner)
        {
            hud = owner;
            font = ArenaText.Font ? ArenaText.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            chinese = ArenaText.IsChinese;
            AddMenuButtons();
            BuildOverlay();
        }

        void Update()
        {
            // The language changed (the title's Language option): the fixed labels take its words and its font, and an open page is
            // written again.
            var current = ArenaText.Font;
            if (current && (current != font || ArenaText.IsChinese != chinese))
            {
                font = current;
                chinese = ArenaText.IsChinese;
                Relabel();
                if (IsOpen) Show(page);
            }
            if (PickingWeapon) DragList();
            if (IsOpen && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close();
        }

        void AddMenuButtons()
        {
            if (hud.screens == null) return;
            foreach (var screen in hud.screens)
            {
                if (!screen || screen.state is not (ArenaUiState.Title or ArenaUiState.Paused)) continue;
                var content = screen.transform.Find("Content");
                if (!content || content.Find(ButtonName)) continue;
                bool onTitle = screen.state == ArenaUiState.Title;
                // The whole game's title has the collection in its menu (V5Title).
                if (onTitle && content.Find(V5Title.RootName)) continue;
                // A copy of a button of the same screen, so it looks like its neighbours; its own click and words replace the copied ones.
                if (content.Find(onTitle ? "StartRun" : "RestartRun") is not RectTransform source) continue;
                var copy = Instantiate(source.gameObject, content);
                copy.name = ButtonName;
                foreach (var relay in copy.GetComponents<ArenaUiButton>()) Destroy(relay);
                foreach (var localizer in copy.GetComponentsInChildren<UnityEngine.Localization.Components.LocalizeStringEvent>(true)) Destroy(localizer);
                var button = copy.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(Open);
                var savedLabel = copy.GetComponentInChildren<Text>(true);
                if (savedLabel) savedLabel.gameObject.SetActive(false);
                var label = Label("CodexLabel", copy.transform, savedLabel ? savedLabel.fontSize : 20, TextAnchor.MiddleCenter);
                Stretch(label.rectTransform);
                if (savedLabel) label.color = savedLabel.color;
                label.raycastTarget = false;
                label.transform.SetAsLastSibling();
                // The pause screen's row is in capitals; the title's secondary buttons (Settings, Language) are not.
                Fixed(label, onTitle ? () => ArenaText.Pair("图鉴", "Collection") : () => ArenaText.Pair("图鉴", "COLLECTION"));
                if (onTitle)
                {
                    var rect = (RectTransform)copy.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
                    rect.anchoredPosition = new Vector2(-30f, 30f);
                    rect.sizeDelta = new Vector2(240f, 64f);
                }
            }
        }

        void BuildOverlay()
        {
            // A canvas of its own over the title, the HUD and the edge notices (under the settings panel, 29000, and the tutorial's
            // pages, 30000), scaled as the settings panel's.
            root = new GameObject("CodexCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 28000;
            rootCanvas = canvas;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440f, 810f);
            scaler.matchWidthOrHeight = .5f;

            overlay = Node("CodexOverlay", root.transform, typeof(Image));
            Stretch((RectTransform)overlay.transform);
            overlay.GetComponent<Image>().color = Night;

            // The header: a plate with the window's small orange caption (on the Chinese page), its title and the count found; Back at
            // its right end.
            var headerNode = Node("Header", overlay.transform, typeof(Image));
            header = headerNode.GetComponent<Image>();
            var headerRect = (RectTransform)headerNode.transform;
            headerRect.anchorMin = new Vector2(0f, 1f); headerRect.anchorMax = new Vector2(1f, 1f); headerRect.pivot = new Vector2(.5f, 1f);
            headerRect.offsetMin = new Vector2(Margin, -36f - 90f); headerRect.offsetMax = new Vector2(-Margin, -36f);
            var cap = Label("Cap", headerNode.transform, 12, TextAnchor.MiddleLeft);
            cap.color = V5TitleKit.OrangeHi;
            Place(cap.rectTransform, 28, 14, 420, 16);
            Fixed(cap, () => ArenaText.Pair(V5TitleKit.Spaced("COLLECTION"), ""));
            title = Label("Title", headerNode.transform, 30, TextAnchor.MiddleLeft);
            Place(title.rectTransform, 28, 30, 640, 48);
            V5TitleKit.Painted(title);
            count = Label("Count", headerNode.transform, 18, TextAnchor.MiddleRight);
            count.color = V5TitleKit.Ink2;
            PlaceFromRight(count.rectTransform, 16f + BackW + 24f, 8, 330, 74);
            AddBack(headerNode.transform);

            tabs[Page.Weapons] = AddTab("Weapons", () => ArenaText.Pair("武器", "Weapons"), 0, () => Show(Page.Weapons));
            tabs[Page.Skills] = AddTab("Skills", () => ArenaText.Pair("技能", "Skills"), 1, () => Show(Page.Skills));
            tabs[Page.Monsters] = AddTab("Monsters", () => ArenaText.Pair("怪物", "Monsters"), 2, () => Show(Page.Monsters));

            var viewport = Node("Viewport", overlay.transform, typeof(Image), typeof(Mask), typeof(ListScroll));
            viewportRect = (RectTransform)viewport.transform;
            viewportRect.anchorMin = Vector2.zero; viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = new Vector2(Margin, 36f); viewportRect.offsetMax = new Vector2(-Margin, -220f);
            viewport.GetComponent<Image>().color = Well;
            viewport.GetComponent<Mask>().showMaskGraphic = true;
            var content = Node("Entries", viewport.transform, typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            list = (RectTransform)content.transform;
            list.anchorMin = new Vector2(0, 1); list.anchorMax = new Vector2(1, 1); list.pivot = new Vector2(.5f, 1);
            list.anchoredPosition = Vector2.zero; list.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 18, 18); layout.spacing = 12; layout.childForceExpandHeight = false; layout.childControlHeight = true;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = viewport.GetComponent<ListScroll>();
            scroll.viewport = (RectTransform)viewport.transform; scroll.content = list; scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
            listWheel = scroll.scrollSensitivity;
            root.SetActive(false);
        }

        /// <summary>The list's ScrollRect. In the lab's picker the list's drag is DragList's, so the event system's drag does nothing
        /// here (it still keeps a drag from clicking a button); the wheel and the glide after a release stay the ScrollRect's.</summary>
        sealed class ListScroll : ScrollRect
        {
            public bool byHand;
            public override void OnInitializePotentialDrag(PointerEventData eventData) { if (!byHand) base.OnInitializePotentialDrag(eventData); }
            public override void OnBeginDrag(PointerEventData eventData) { if (!byHand) base.OnBeginDrag(eventData); }
            public override void OnDrag(PointerEventData eventData) { if (!byHand) base.OnDrag(eventData); }
            public override void OnEndDrag(PointerEventData eventData) { if (!byHand) base.OnEndDrag(eventData); }
        }

        /// <summary>The picker's list follows a press and drag anywhere on it (on a button too) and glides on after the release
        /// (ScrollRect's inertia), so every weapon can be reached at any window size. A press that turned into a drag picks nothing.</summary>
        void DragList()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null || !scroll) return;
            Vector2 pointer = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                dragging = RectTransformUtility.RectangleContainsScreenPoint(viewportRect, pointer, null);
                dragMoved = false;
                dragStartY = dragLastY = pointer.y;
                dragSpeed = 0f;
                if (dragging) scroll.StopMovement();
                return;
            }
            if (!dragging) return;
            if (!mouse.leftButton.isPressed)
            {
                dragging = false;
                if (dragMoved) scroll.velocity = new Vector2(0f, dragSpeed);
                return;
            }
            float step = (pointer.y - dragLastY) / Mathf.Max(.01f, rootCanvas ? rootCanvas.scaleFactor : 1f);
            dragLastY = pointer.y;
            if (!dragMoved && Mathf.Abs(pointer.y - dragStartY) < (EventSystem.current ? EventSystem.current.pixelDragThreshold : 10)) return;
            dragMoved = true;
            var at = list.anchoredPosition;
            at.y = Mathf.Clamp(at.y + step, 0f, Mathf.Max(0f, list.rect.height - viewportRect.rect.height));
            list.anchoredPosition = at;
            float dt = Mathf.Max(.0001f, Time.unscaledDeltaTime);
            dragSpeed = Mathf.Lerp(dragSpeed, step / dt, Mathf.Clamp01(dt * 10f));
        }

        void OnDestroy()
        {
            if (root) Destroy(root);
        }

        public void Open()
        {
            pick = null;
            held = null;
            Present();
        }

        /// <summary>The enemy lab's weapon picker (EnemyLab): the weapons page with every weapon listed as met and both of its anomalies
        /// written out, each anomaly with a button that closes the page and hands it to choose (inHand marks the ones held now). The tabs
        /// are hidden, and nothing is written to the collection.</summary>
        public void OpenWeaponPicker(Action<WeaponForm, int> choose, Func<WeaponForm, int, bool> inHand)
        {
            pick = choose;
            held = inHand;
            page = Page.Weapons;
            Present();
        }

        void Present()
        {
            if (!root) return;
            shown = this;
            root.SetActive(true);
            // The picker scrolls by hand (DragList) and with a wheel step the other lists of the game use; the collection keeps its own.
            scroll.byHand = pick != null;
            scroll.scrollSensitivity = pick != null ? PickerWheel : listWheel;
            dragging = dragMoved = false;
            // The art can only be switched on the title, so the page takes the look of the art on show when it opens.
            DressPlate(header, Art.Enabled, 16f, true);
            Canvas.ForceUpdateCanvases(); // the list's width is known before its entries are written
            Show(page);
            V2Audio.Instance?.PlayUI(ArenaUiSound.Confirm);
        }

        public void Close() => Hide(ArenaUiSound.Cancel);

        void Hide(ArenaUiSound sound)
        {
            if (!IsOpen) return;
            root.SetActive(false);
            closedFrame = Time.frameCount;
            pick = null;
            held = null;
            V2Audio.Instance?.PlayUI(sound);
        }

        void Show(Page selected)
        {
            page = selected;
            for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
            foreach (var (tab, (plate, label)) in tabs)
            {
                if (!plate) continue;
                plate.gameObject.SetActive(pick == null); // the picker shows the weapons alone
                plate.Chosen = tab == page;
                label.color = tab == page ? V5TitleKit.Chosen : V5TitleKit.Ink2;
            }
            title.text = pick != null ? ArenaText.Pair("武器实验室 · 选择武器", "Weapon lab · choose a weapon") : ArenaText.Pair("图鉴", "Collection");
            int found = 0, total = 0;
            switch (page)
            {
                case Page.Weapons:
                    foreach (var form in ListedWeapons())
                    {
                        // The lab's picker counts every weapon as met.
                        bool met = pick != null || ArenaCodexProgress.WeaponDiscovered(form);
                        total++; if (met) found++;
                        // The picker's entry is its picture, its name and its anomalies' buttons; the lab's panel explains the weapon picked.
                        var row = AddEntry(met, ArenaTerms.WeaponForm(form), pick == null && met ? WeaponDetail(form) : "",
                            Art.Enabled ? SpriteAt(hud.art ? hud.art.weaponSprites : null, (int)form) : WhiteboxIcons.Weapon((int)form));
                        if (pick != null) AddPicks(row, form);
                    }
                    break;
                case Page.Skills:
                    foreach (var (id, data) in ListedSkills())
                    {
                        bool met = ArenaCodexProgress.SkillDiscovered(id);
                        total++; if (met) found++;
                        AddEntry(met, ArenaTerms.Skill(id), met && data ? data.Description(1) : "",
                            Art.Enabled ? WhiteboxIcons.SkillOr(SpriteAt(hud.art ? hud.art.skillIcons : null, (int)id), (int)id) : WhiteboxIcons.Skill((int)id));
                    }
                    break;
                default:
                    foreach (var kind in ListedMonsters())
                    {
                        bool met = ArenaCodexProgress.EnemyDiscovered(kind);
                        total++; if (met) found++;
                        AddEntry(met, ArenaText.Text("enemy." + kind), met ? $"<color={RoleInk}>{Role(kind)}</color>\n{MonsterNote(kind)}" : "",
                            Art.Enabled ? EnemySprite(hud.art, kind) : null, !Art.Enabled ? MonsterColour(kind) : (Color?)null);
                    }
                    break;
            }
            count.text = pick != null ? ArenaText.Pair("点一种异常形态即可装备", "Click an anomaly to equip it")
                : ArenaText.Pair($"已发现 <color=#ECE7DC>{found}</color> / <color=#ECE7DC>{total}</color>",
                    $"Found <color=#ECE7DC>{found}</color> / <color=#ECE7DC>{total}</color>");
            list.anchoredPosition = Vector2.zero;
        }

        /// <summary>The weapons the collection lists: every form but the retired ones, which are never offered.</summary>
        public static IEnumerable<WeaponForm> ListedWeapons()
        {
            foreach (WeaponForm form in Enum.GetValues(typeof(WeaponForm)))
                if (!WeaponRoster.IsRetired(form)) yield return form;
        }

        /// <summary>How a weapon met so far fights: the pistol's one way; for an anomaly weapon, each of its two anomalies that has
        /// turned up (RunWeapons.Reveal keeps them), by name, with its trait on the line under it.</summary>
        static string WeaponDetail(WeaponForm form)
        {
            if (!RunWeapon.IsAnomalousForm(form)) return WeaponGuide.How(form, 0);
            var lines = new List<string>();
            var revealed = RevealedAnomalies(form, out int missing);
            foreach (var (name, how, trait) in revealed)
            {
                lines.Add($"<b>{name}</b>{ArenaText.Pair("：", ": ")}{how}");
                if (trait.Length > 0) lines.Add(TraitLine(trait));
            }
            if (missing > 0) lines.Add(MissingAnomalies(missing));
            return string.Join("\n", lines);
        }

        /// <summary>The picker's buttons on a weapon's row, under its name: one for each anomaly (the Pistol's one attack), orange while
        /// it is held. A click closes the picker and equips it.</summary>
        void AddPicks(GameObject row, WeaponForm form)
        {
            int count = RunWeapon.IsAnomalousForm(form) ? 2 : 1;
            for (int variant = 0; variant < count; variant++)
            {
                int chosen = variant;
                var plate = V5Plate.Make(row.transform, $"Pick.{form}.{variant}", V5Plate.Look.Plate, 9f, () => Pick(form, chosen));
                plate.Place(128f + variant * 158f, 60f, 150f, 42f);
                bool inHand = held != null && held(form, variant);
                plate.Chosen = inHand;
                var label = Label("PickLabel", plate.transform, 16, TextAnchor.MiddleCenter);
                Stretch(label.rectTransform);
                label.rectTransform.offsetMin = new Vector2(6f, 0f);
                label.rectTransform.offsetMax = new Vector2(-6f, 0f);
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.fontStyle = FontStyle.Bold;
                label.text = ArenaTerms.WeaponAnomaly(form, variant);
                label.color = inHand ? V5TitleKit.Chosen : V5TitleKit.Ink;
            }
        }

        void Pick(WeaponForm form, int variant)
        {
            if (dragMoved) return; // the press scrolled the list
            var choose = pick;
            Hide(ArenaUiSound.Confirm);
            choose?.Invoke(form, variant);
        }

        /// <summary>The anomalies of a weapon that have turned up (RunWeapons.Reveal keeps them), each by name with how it fights and its
        /// trait (as the weapon card names it), and how many of its two have not.</summary>
        public static List<(string name, string how, string trait)> RevealedAnomalies(WeaponForm form, out int missing)
        {
            var revealed = new List<(string, string, string)>();
            missing = 0;
            for (int variant = 0; variant < 2; variant++)
                if (ArenaCodexProgress.AnomalyRevealed(form, variant))
                    revealed.Add((ArenaTerms.WeaponAnomaly(form, variant), WeaponGuide.How(form, variant), WeaponGuide.Backfire(form, variant)));
                else missing++;
            return revealed;
        }

        /// <summary>The weapon card's inks for its two headings (GameManagerV2.ShowWeaponIntro): how a weapon attacks, and its trait.</summary>
        public const string AttackInk = "#FFD36E", TraitInk = "#FF8A73";

        /// <summary>How a weapon attacks under the weapon card's heading for it, as the collection and the character screen write it.</summary>
        public static string AttackLine(string how) => Headed(ArenaText.Pair("攻击方式", "Attack"), AttackInk, how);

        /// <summary>A weapon's trait under the weapon card's heading for it, as the collection and the character screen write it.</summary>
        public static string TraitLine(string trait) => Headed(ArenaText.Pair("特性", "Trait"), TraitInk, trait);

        static string Headed(string heading, string ink, string words) => $"<color={ink}>{heading}</color>{ArenaText.Pair("：", ": ")}{words}";

        /// <summary>The line for a weapon's anomalies that have not turned up (one or both); empty for none.</summary>
        public static string MissingAnomalies(int missing) => missing switch
        {
            1 => ArenaText.Pair("它还有一种异常形态没有出现过。", "One of its anomalies has not turned up yet."),
            >= 2 => ArenaText.Pair("它的两种异常形态都还没有出现过。", "Neither of its anomalies has turned up yet."),
            _ => "",
        };

        /// <summary>The skills the collection lists: those in this game's catalogue (every skill when no catalogue is at hand), with their data.</summary>
        public static IEnumerable<(SkillId id, SkillDefinition data)> ListedSkills()
        {
            var gm = GameManager.Instance;
            var catalog = gm && gm.skills ? gm.skills.Catalog : null;
            foreach (SkillId id in Enum.GetValues(typeof(SkillId)))
            {
                var data = catalog ? catalog.Find(id) : null;
                if (catalog && !data) continue; // not in this game's catalogue
                yield return (id, data);
            }
        }

        /// <summary>The monsters the collection lists: those in this game's roster (every kind when no roster is at hand).</summary>
        public static IEnumerable<EnemyKind> ListedMonsters()
        {
            var gm = GameManager.Instance;
            var roster = gm && gm.waves ? gm.waves.roster : null;
            foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
                if (roster == null || InRoster(roster, kind)) yield return kind;
        }

        /// <summary>A monster's role, in the collection's words.</summary>
        public static string Role(EnemyKind kind) =>
            EnemyRoles.IsBoss(kind) ? ArenaText.Pair("首领", "Boss")
            : EnemyRoles.IsSupport(kind) ? ArenaText.Pair("辅助", "Support")
            : EnemyRoles.IsSpecial(kind) ? ArenaText.Pair("特殊", "Special")
            : EnemyRoles.IsMelee(kind) ? ArenaText.Pair("近战", "Melee")
            : ArenaText.Pair("远程", "Ranged");

        /// <summary>What a monster does, in a sentence or two.</summary>
        public static string MonsterNote(EnemyKind kind) => kind switch
        {
            EnemyKind.Grunt => ArenaText.Pair("最常见的怪，走到跟前出拳。单只不难对付，成群围上来时要留好退路。",
                "The most common monster. It walks up and punches. One is easy; a crowd can box you in, so keep a way out."),
            EnemyKind.Brute => ArenaText.Pair("块头大、走得慢，比小怪打得疼，也更耐打。",
                "Big and slow. It hits harder than a Grunt and takes longer to bring down."),
            EnemyKind.Skitter => ArenaText.Pair("跑得最快的小个子，伤害不高，却总是第一个贴上来。",
                "Small and quick. It does little damage, but it is always the first to reach you."),
            EnemyKind.Splitter => ArenaText.Pair("被打死时会裂成两只小的，小的也会接着追你。",
                "When it dies it splits into two smaller ones, and they keep coming."),
            EnemyKind.Spitter => ArenaText.Pair("隔着一段距离吐毒刺，每被打中一次，中毒就多一层。",
                "It spits poison darts from a distance. Every hit adds another layer of poison."),
            EnemyKind.Warden => ArenaText.Pair("自己从不出手，专给身边的怪加护盾。先把它打掉，其他怪会好打得多。",
                "It never attacks; it shields the monsters around it. Take it down first and the rest get much easier."),
            EnemyKind.Chanter => ArenaText.Pair("站在后面吟唱，让身边的怪打得更狠。",
                "It stays back and chants, making the monsters around it hit harder."),
            EnemyKind.Rammer => ArenaText.Pair("蓄力时地上会标出一条直线，随后它沿这条线猛冲过来。被撞到会被推开并晕住片刻，看到它蓄力就往旁边躲。",
                "As it winds up, a line appears on the ground, and then it charges along it. A hit pushes you back and stuns you for a moment, so step aside when you see it wind up."),
            EnemyKind.Bloater => ArenaText.Pair("靠近你或者被打死时都会爆炸，炸完还会留下一片辐射区，站在里面会持续掉血。",
                "It explodes when it gets close or when it dies, and leaves a patch of radiation that hurts while you stand in it."),
            EnemyKind.Spire => ArenaText.Pair("扎在原地不动。从它脚下扩散的光波一旦碰到你，片刻后它就会朝你射出激光。趁光波还没追上你就离开地上的圆圈，或者躲到墙后。",
                "It never moves. If the light wave spreading from it reaches you, it fires a laser at you a moment later. Leave its circle before the wave gets to you, or hide behind a wall."),
            EnemyKind.Stomper => ArenaText.Pair("朝你的方向重重跺地。前方扇形范围里不管是你还是别的怪，都会被打中并远远掀飞。",
                "It stamps hard in your direction. Anything in the cone in front of it is hit and thrown far back, you and other monsters alike."),
            EnemyKind.Shade => ArenaText.Pair("隐身摸到你身边，出手时才现形，一击打中就能要你的命。",
                "It creeps up unseen and shows itself only as it strikes. If the blow lands, it kills you outright."),
            EnemyKind.Hollow => ArenaText.Pair("虚空试炼尽头的首领。",
                "The boss waiting at the end of the Void Trial."),
            EnemyKind.Tyrant => ArenaText.Pair("挡在回家路上的最后一个首领。",
                "The last boss, standing between you and the way home."),
            _ => ""
        };

        static bool InRoster(EnemyDefinition[] roster, EnemyKind kind)
        {
            foreach (var candidate in roster) if (candidate && candidate.kind == kind) return true;
            return false;
        }

        GameObject AddEntry(bool found, string entryName, string detail, Sprite sprite, Color? blockColour = null)
        {
            var row = Node("Entry", list, typeof(Image), typeof(LayoutElement));
            // A plate of the title's, darker for an entry not met yet.
            DressPlate(row.GetComponent<Image>(), Art.Enabled, 12f, found);
            var icon = Node("Icon", row.transform, typeof(Image)).GetComponent<Image>();
            Place(icon.rectTransform, 18, 14, 88, 88); icon.preserveAspect = true; icon.sprite = sprite;
            icon.color = found && blockColour.HasValue ? blockColour.Value : found && sprite ? Color.white : UnknownIcon;
            var name = Label("Name", row.transform, 22, TextAnchor.UpperLeft); Place(name.rectTransform, 128, 17, 310, 40);
            name.fontStyle = FontStyle.Bold;
            // Not met yet: nothing about it shows.
            name.text = found ? entryName : "???";
            name.color = found ? V5TitleKit.Ink : UnknownInk;
            // The words run to the list's right edge, whatever the screen's width.
            float detailWidth = Mathf.Max(240f, (viewportRect ? viewportRect.rect.width : 1340f) - 36f - 450f - 24f);
            var body = Label("Detail", row.transform, 18, TextAnchor.UpperLeft); Place(body.rectTransform, 450, 18, detailWidth, 82);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.text = found ? detail : "";
            body.color = V5TitleKit.Ink2;
            // A longer entry (two anomalies, a long skill) grows to fit its words.
            row.GetComponent<LayoutElement>().preferredHeight = Mathf.Max(116f, body.preferredHeight + 36f);
            return row;
        }

        /// <summary>A monster's picture in the art set, if it has one.</summary>
        public static Sprite EnemySprite(V2ArtSet art, EnemyKind kind)
        {
            if (!art || art.enemyImages == null) return null;
            foreach (var entry in art.enemyImages)
                if (string.Equals(entry.id, kind.ToString(), StringComparison.OrdinalIgnoreCase)) return entry.sprite;
            return null;
        }

        /// <summary>A monster's colour in whitebox: its whitebox look's.</summary>
        public static Color MonsterColour(EnemyKind kind) => Whitebox.Colour(WhiteboxCharacter.LookIdFor(kind));

        static Sprite SpriteAt(Sprite[] sprites, int index) => sprites != null && index >= 0 && index < sprites.Length ? sprites[index] : null;

        void Fixed(Text label, Func<string> words)
        {
            fixedLabels.Add((label, words));
            label.text = words();
        }

        void Relabel()
        {
            foreach (var (label, words) in fixedLabels)
                if (label) { label.font = font; label.text = words(); }
            if (title) title.font = font;
            if (count) count.font = font;
        }

        Text Label(string name, Transform parent, int size, TextAnchor anchor)
        {
            var label = Node(name, parent, typeof(Text)).GetComponent<Text>();
            label.font = font; label.fontSize = size; label.alignment = anchor; label.color = Color.white;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>A page tab: a plate of the title's (V5Plate, which follows the art itself), its words in the middle; the chosen tab
        /// takes the plate's orange rim (Show).</summary>
        (V5Plate plate, Text label) AddTab(string name, Func<string> words, int index, Action action)
        {
            var plate = V5Plate.Make(overlay.transform, name, V5Plate.Look.Plate, 9f, action);
            plate.Place(Margin + index * 246f, 146f, 230f, 58f);
            plate.HoverPitch = 1.06f - index * .03f;
            var label = Label(name + "Label", plate.transform, 20, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.color = V5TitleKit.Ink2;
            Stretch(label.rectTransform);
            Fixed(label, words);
            return (plate, label);
        }

        /// <summary>Back at the header's right end: a plate with its word and the Esc keycap that also closes the page (V5HudKey).</summary>
        void AddBack(Transform parent)
        {
            var place = Node("CloseArea", parent, typeof(RectTransform)).GetComponent<RectTransform>();
            PlaceFromRight(place, 16f, (90f - BackH) * .5f, BackW, BackH);
            var plate = V5Plate.Make(place, "Close", V5Plate.Look.Plate, 9f, Close);
            plate.Place(0f, 0f, BackW, BackH);
            var key = V5HudKit.Key(plate.transform, "EscKey", "Esc", false, V5HudKit.HudCss).Rect;
            key.anchorMin = key.anchorMax = key.pivot = new Vector2(1f, .5f);
            key.anchoredPosition = new Vector2(-14f, 0f);
            var label = Label("CloseLabel", plate.transform, 20, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.color = V5TitleKit.OrangeHi;
            Stretch(label.rectTransform);
            label.rectTransform.offsetMax = new Vector2(-60f, 0f);
            Fixed(label, () => ArenaText.Pair("返回", "Back"));
        }

        /// <summary>An image as one of the title's plates: the drawn plate with the art on (darker when dim), in whitebox a flat fill with
        /// the thin edge (WhiteboxSkin).</summary>
        static void DressPlate(Image image, bool art, float cut, bool lit)
        {
            if (!image) return;
            V5TitleKit.Dress(image, art ? V5TitleKit.Piece("plate") : null,
                art ? lit ? Color.white : Unmet : lit ? WhiteboxSkin.CardFill : WhiteboxSkin.PlateFill, V5TitleKit.PlateDensity(cut));
            var edge = image.GetComponent<Outline>();
            if (!art && !edge)
            {
                edge = image.gameObject.AddComponent<Outline>();
                edge.useGraphicAlpha = false;
                edge.effectColor = WhiteboxSkin.Edge;
                edge.effectDistance = new Vector2(WhiteboxSkin.EdgeWidth, -WhiteboxSkin.EdgeWidth);
            }
            if (edge) edge.enabled = !art;
        }

        static GameObject Node(string name, Transform parent, params Type[] components)
        {
            var go = new GameObject(name, components); go.transform.SetParent(parent, false); return go;
        }

        static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }

        static void PlaceFromRight(RectTransform rect, float right, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 1); rect.anchoredPosition = new Vector2(-right, -top); rect.sizeDelta = new Vector2(width, height);
        }

        static void Place(RectTransform rect, float left, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(left, -top); rect.sizeDelta = new Vector2(width, height);
        }
    }
}
