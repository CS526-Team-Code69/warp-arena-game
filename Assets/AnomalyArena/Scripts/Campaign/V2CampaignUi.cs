using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AnomalyArena
{
    /// <summary>
    /// The V2 campaign's own screen layer, built at run time like the tutorial pages (no scene change): currencies, the base bar and the
    /// objective over the HUD; subtitles; the black title card, the memory CG and the white-out; and the base panel (V2CampaignUi.BasePage.cs:
    /// on the fifth pass the workshop and the rocket page, V5BasePage.cs; on the English Alpha the old page, one tab per room).
    /// </summary>
    public sealed partial class V2CampaignUi : MonoBehaviour
    {
        V2Campaign campaign;
        GameManager gm;
        Font font;
        Canvas canvas;
        RectTransform root, hud, baseScreen, titleCard, cgScreen, baseBar;
        Image cgVignette;
        Text currencyText, baseText, objectiveText, flashText, subtitleSpeaker, subtitleLine, titleText, titleSub, cgSkip, markerText;
        Image baseHpFill, baseShieldFill, whiteOut, markerIcon, flashBack;
        // The subtitle has no plate behind it since 2026-11-10: its two texts stand on this rect, the speaker over the line.
        RectTransform subtitleRoot;
        // Since 2026-11-06 the guide is stronger (a bigger marker with a pulse, an arrow at the screen's edge when the goal is off screen)
        // and the top-left goal sits on a dark backing with the way and the distance.
        Image markerPulse, objectiveBack; RectTransform markerArrow; string objectiveBody;
        // Since 2026-11-06: a side-quest line under the goal in the goal's style, and a yes / no question that holds the run still.
        Image sideQuestBack; Text sideQuestText; string sideQuestBody;
        RectTransform confirmScreen; Text confirmTitle, confirmBody, confirmHint, confirmYesLabel, confirmNoLabel;
        Action confirmYes, confirmNo; float confirmOpenedAt; bool confirmHoldsRun; ArenaUiState confirmReturnPhase;
        // The fifth pass's Esc keycap on the answer Esc gives (LayOutConfirmKeys).
        V5HudKey confirmNoKey;
        // The gap between a confirm answer's words and its keycap, and the room kept clear at the button's sides (canvas units).
        const float ConfirmKeyGap = 10f, ConfirmButtonPad = 14f;
        readonly Image[] sidePips = new Image[4];
        Image[] currencyIcons;
        Text[] currencyLabels;
        RawImage cgPicture;
        float flashUntil, subtitleUntil, titleUntil, titleLength, whiteOutClock, whiteOutLength, refreshAt;
        Vector3? marker;
        // cg: the shot on screen (CgShot), its picture or its stage's live picture, how long it plays and how long its table writes it.
        float cgClock, cgLength, cgSeconds, cgBlackAt;
        Texture cgTexture;
        bool cgLive, cgFadeOut;
        CutsceneCut cgCut;
        CutsceneFraming cgFraming;
        // The present or a memory, for the shot on screen and for the one before it: a dissolve eases from that one's grade to this one's.
        CutsceneTime cgTime, cgHeldTime;
        // Under a dissolve: the last picture of the shot before, held still (a staged shot's is copied, as its stage films the next one).
        RawImage cgHeld;
        RenderTexture cgHeldCopy;
        // Over the pictures: the warm grey veil that pales a memory.
        Image cgVeil;
        // Over everything: the black the play view fades in from when a cutscene hands play back (EndCg) and as the Day 0 card lifts,
        // and its clock.
        Image playFade;
        float playFadeClock, playFadeLength;
        // A fade never moves on by more than this in one frame, so a long frame as play resumes does not swallow it.
        const float PlayFadeMaxStep = .05f;
        public bool CgSkipped { get; private set; }
        // Seconds of a fade from or to black and of a dissolve; the darkness of a memory's edges and of the present's; how strongly the
        // veil pales a memory, its colour, and the warm tint of a memory's picture under it.
        const float CgFade = .5f, CgDissolve = .5f, CgMemoryEdges = .82f, CgPresentEdges = .6f, CgMemoryVeil = .16f;
        static readonly Color CgVeilColour = new(.56f, .51f, .45f), CgMemoryTint = new(1f, .93f, .82f);

        static readonly Color Panel = new(.04f, .07f, .12f, .94f), PanelEdge = new(.3f, .55f, .85f, .55f), Soft = new(.86f, .9f, .96f), Faint = new(.62f, .72f, .85f);
        static readonly Color Accent = new(.45f, .85f, 1f), Warn = new(1f, .45f, .3f), Good = new(.5f, 1f, .6f), SystemColour = new(.5f, .9f, 1f), PlayerColour = new(1f, .86f, .55f);
        static readonly Color SideQuestColour = new(.78f, .55f, 1f);
        // The goal's backing: its top edge, the height it keeps for one or two lines, and the gap to the side-quest line under it.
        // Narrow and small-lettered so the battle stays in view: a little over a quarter of the screen's width.
        const float ObjectiveTop = -202f, ObjectiveMinHeight = 60f, SideQuestGap = 6f, SideQuestMinHeight = 38f, ObjectiveLeft = 14f, ObjectiveWidth = 460f;
        const int ObjectiveSize = 19, SideQuestSize = 17;
        // The currency row at the top right and the base bar at the top centre, kept short for the same reason.
        const float CurrencyWidth = 384f, CurrencyHeight = 40f, CurrencyStep = 124f, BaseBarWidth = 420f, BaseBarHeight = 44f;
        const int BaseTextLargest = 13, BaseTextSmallest = 10;
        // 2026-11-10 (v2-P52, three overlaps with the HUD's own texts): the goal panels step down under the HUD's banner while it shows,
        // this far below it and at this speed (canvas units a second); the base bar sits at least this far below the HUD's batch line
        // ("N alive · M pending"), and never higher than its old place.
        const float BannerGap = 8f, GoalStepSpeed = 1600f, BaseBarTop = 112f, BaseBarGap = 4f;
        // The subtitle (2026-11-10: larger, no plate): its width, its bottom edge over the slots and the mining bar, its bottom edge in
        // the strip the base panel keeps free, the two sizes and the gap between the line and the speaker over it.
        const float SubtitleWidth = 1240f, SubtitleBottom = 250f, BaseSubtitleBottom = 104f, SubtitleSpeakerGap = 8f;

        /// <summary>The fifth pass's base page is open: a 16:9 frame in the middle of the canvas, shrunk to fit a narrower or shorter screen.</summary>
        bool OverBasePage => V5HudKit.On && b5Page && b5Page.gameObject.activeInHierarchy;
        /// <summary>The subtitle's foot over an open base panel. On the fifth pass's page the subtitle stands in the middle of the strip
        /// between the page's columns and its ways out, whatever its height, and shrinks with the page. The old panel fills the canvas.</summary>
        float BaseSubtitleOver() => !OverBasePage ? BaseSubtitleBottom
            : root.rect.height * .5f - b5Page.localScale.y * (Sp((B5Floor + B5FootTop) * .5f - B5Height * .5f) + subtitleRoot.rect.height * .5f);
        const int SubtitleLineSize = 32, SubtitleSpeakerSize = 22;
        // How far the goal panels stand below their place now (0 without a banner over them).
        float goalDrop;

        public static V2CampaignUi Create(V2Campaign campaign)
        {
            var go = new GameObject("V2CampaignUi", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var ui = go.AddComponent<V2CampaignUi>();
            ui.campaign = campaign;
            ui.gm = GameManager.Instance;
            ui.Build();
            return ui;
        }

        void Build()
        {
            canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            int hudOrder = gm && gm.hud && gm.hud.v2Hud && gm.hud.v2Hud.localizedCanvas ? gm.hud.v2Hud.localizedCanvas.sortingOrder : 0;
            canvas.sortingOrder = hudOrder + 5;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = .5f;
            root = (RectTransform)transform;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            hud = MakeRect("Hud", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // Currencies, top right.
            var currency = Box("Currencies", hud, new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(CurrencyWidth, CurrencyHeight), new Vector2(1f, 1f), Panel);
            currencyIcons = new Image[3];
            currencyLabels = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                currencyIcons[i] = Icon(currency, new Vector2(0f, .5f), new Vector2(10f + i * CurrencyStep, 0f), 30f);
                currencyLabels[i] = Label("Amount" + i, currency, "", 17, Soft, TextAnchor.MiddleLeft);
                Anchor(currencyLabels[i].rectTransform, new Vector2(0f, .5f), new Vector2(44f + i * CurrencyStep, 0f), new Vector2(78f, 32f), new Vector2(0f, .5f));
            }
            currencyText = Label("Text", currency, "", 15, Soft, TextAnchor.MiddleCenter);
            Stretch(currencyText.rectTransform, 8f, 4f, 8f, 4f);
            // Base bar, top centre under the wave label.
            var bar = baseBar = Box("BaseBar", hud, new Vector2(.5f, 1f), new Vector2(0f, -BaseBarTop), new Vector2(BaseBarWidth, BaseBarHeight), new Vector2(.5f, 1f), Panel);
            baseText = Label("Text", bar, "", BaseTextLargest, Soft, TextAnchor.UpperCenter);
            Stretch(baseText.rectTransform, 8f, 2f, 8f, 20f);
            var track = Box("Track", bar, new Vector2(.5f, 0f), new Vector2(0f, 8f), new Vector2(BaseBarWidth - 60f, 9f), new Vector2(.5f, 0f), new Color(.1f, .12f, .16f, 1f));
            baseHpFill = Fill(track, new Color(.95f, .6f, .25f));
            baseShieldFill = Fill(track, new Color(.45f, .85f, 1f, .85f));
            for (int i = 0; i < 4; i++)
            {
                sidePips[i] = Box("Side" + i, bar, new Vector2(.5f, 0f), new Vector2(0f, 0f), new Vector2(10f, 10f), new Vector2(.5f, .5f), Color.white).GetComponent<Image>();
            }
            // Side pips sit like a compass at the bar's left: north on top, south at the bottom.
            float pipX = 12f - BaseBarWidth * .5f;
            Place(sidePips[0].rectTransform, new Vector2(pipX, 32f)); Place(sidePips[2].rectTransform, new Vector2(pipX, 10f));
            Place(sidePips[3].rectTransform, new Vector2(pipX - 11f, 21f)); Place(sidePips[1].rectTransform, new Vector2(pipX + 11f, 21f));
            // Objective, left.
            objectiveBack = Box("ObjectiveBack", hud, new Vector2(0f, 1f), new Vector2(ObjectiveLeft, ObjectiveTop), new Vector2(ObjectiveWidth, ObjectiveMinHeight), new Vector2(0f, 1f), new Color(0f, .02f, .06f, .78f)).GetComponent<Image>();
            EdgeBar(objectiveBack.rectTransform, Accent);
            objectiveBack.gameObject.SetActive(false);
            objectiveText = Label("Objective", hud, "", ObjectiveSize, Color.white, TextAnchor.UpperLeft);
            Anchor(objectiveText.rectTransform, new Vector2(0f, 1f), new Vector2(ObjectiveLeft + 16f, ObjectiveTop - 8f), new Vector2(ObjectiveWidth - 24f, 52f), new Vector2(0f, 1f));
            Shadow(objectiveText);
            // Side quest, under the goal in the same style (since 2026-11-06: the black hole's side quest).
            sideQuestBack = Box("SideQuestBack", hud, new Vector2(0f, 1f), new Vector2(ObjectiveLeft, ObjectiveTop - ObjectiveMinHeight - SideQuestGap), new Vector2(ObjectiveWidth, SideQuestMinHeight), new Vector2(0f, 1f), new Color(0f, .02f, .06f, .78f)).GetComponent<Image>();
            EdgeBar(sideQuestBack.rectTransform, SideQuestColour);
            sideQuestText = Label("SideQuest", sideQuestBack.rectTransform, "", SideQuestSize, Color.white, TextAnchor.MiddleLeft);
            sideQuestText.fontStyle = FontStyle.Bold;
            Stretch(sideQuestText.rectTransform, 16f, 6f, 8f, 6f);
            Shadow(sideQuestText);
            sideQuestBack.gameObject.SetActive(false);
            // No prompt line at the bottom centre since 2026-11-10: the prompt stands in the goal panel (V2CampaignUi.Feedback.cs),
            // which also builds the mining bar, the lamp counter and the texts of what was just gained.
            BuildFeedback();
            // Objective marker (screen point of the objective, clamped to the edges).
            markerPulse = Box("MarkerPulse", hud, new Vector2(0f, 0f), Vector2.zero, new Vector2(36f, 36f), new Vector2(.5f, .5f), Accent).GetComponent<Image>();
            markerPulse.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            markerIcon = Box("Marker", hud, new Vector2(0f, 0f), Vector2.zero, new Vector2(36f, 36f), new Vector2(.5f, .5f), Accent).GetComponent<Image>();
            markerIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Box("MarkerCore", markerIcon.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(14f, 14f), new Vector2(.5f, .5f), Color.white);
            // The edge arrow: a chevron whose tip points along +x, turned toward the goal.
            markerArrow = MakeRect("MarkerArrow", hud, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(40f, 40f));
            for (int i = 0; i < 2; i++)
                Box("ArrowBar" + i, markerArrow, new Vector2(.5f, .5f), new Vector2(14f, 0f), new Vector2(30f, 9f), new Vector2(1f, .5f), Accent).localRotation = Quaternion.Euler(0f, 0f, i == 0 ? -40f : 40f);
            markerArrow.gameObject.SetActive(false);
            markerText = Label("MarkerText", hud, "", 20, Color.white, TextAnchor.MiddleCenter);
            markerText.fontStyle = FontStyle.Bold;
            // Placed in the same frame as the marker (from the bottom-left corner), so its distance sits under the marker.
            markerText.rectTransform.anchorMin = markerText.rectTransform.anchorMax = Vector2.zero;
            markerText.rectTransform.sizeDelta = new Vector2(160f, 28f);
            Shadow(markerText);

            // Subtitle, bottom centre above the slots and the mining bar: large, no plate behind it, the speaker over the line.
            subtitleRoot = MakeRect("Subtitle", root, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0f, SubtitleBottom), new Vector2(SubtitleWidth, 10f));
            subtitleRoot.pivot = new Vector2(.5f, 0f);
            subtitleLine = Label("Line", subtitleRoot, "", SubtitleLineSize, Color.white, TextAnchor.LowerCenter);
            subtitleLine.lineSpacing = 1.12f;
            Anchor(subtitleLine.rectTransform, new Vector2(.5f, 0f), Vector2.zero, new Vector2(SubtitleWidth, 48f), new Vector2(.5f, 0f));
            Edge(subtitleLine);
            subtitleSpeaker = Label("Speaker", subtitleRoot, "", SubtitleSpeakerSize, SystemColour, TextAnchor.LowerCenter);
            subtitleSpeaker.fontStyle = FontStyle.Bold;
            Anchor(subtitleSpeaker.rectTransform, new Vector2(.5f, 0f), new Vector2(0f, 56f), new Vector2(SubtitleWidth, 32f), new Vector2(.5f, 0f));
            Edge(subtitleSpeaker);
            subtitleRoot.gameObject.SetActive(false);
            // Flash, centre, on a dark plate.
            flashBack = Box("Flash", root, new Vector2(.5f, .5f), new Vector2(0f, 150f), new Vector2(1100f, 64f), new Vector2(.5f, .5f), new Color(0f, 0f, 0f, .7f)).GetComponent<Image>();
            flashText = Label("Text", flashBack.rectTransform, "", 22, Color.white, TextAnchor.MiddleCenter);
            Stretch(flashText.rectTransform, 18f, 4f, 18f, 4f);
            Shadow(flashText);
            flashBack.gameObject.SetActive(false);

            BuildBasePanel();
            // The flash shows over the base panel: the purchases there say what they gave (the title card, the CG and the white-out,
            // made after this, still cover it).
            flashBack.transform.SetAsLastSibling();

            // Title card and CG cover everything.
            titleCard = Box("TitleCard", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Color.black);
            StretchFull(titleCard);
            titleText = Label("Title", titleCard, "", 64, Color.white, TextAnchor.MiddleCenter);
            Stretch(titleText.rectTransform, 0f, 380f, 0f, 380f);
            titleSub = Label("Sub", titleCard, "", 22, Faint, TextAnchor.MiddleCenter);
            Stretch(titleSub.rectTransform, 0f, 470f, 0f, 300f);
            titleCard.gameObject.SetActive(false);

            cgScreen = Box("Cg", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Color.black);
            StretchFull(cgScreen);
            // The pictures fill the screen's width at their 16:9 shape; the held one lies under the one on screen for a dissolve. A memory
            // fades warm and pale under the veil, with dark edges; the present keeps its colours, with lighter edges.
            cgHeld = CgLayer<RawImage>("Held");
            cgPicture = CgLayer<RawImage>("Picture");
            cgVeil = CgLayer<Image>("Veil");
            cgVeil.color = Color.clear;
            cgVignette = new GameObject("Vignette", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            cgVignette.rectTransform.SetParent(cgScreen, false);
            Stretch(cgVignette.rectTransform, 0f, 0f, 0f, 0f);
            cgVignette.sprite = V2Hud.EdgeVignette();
            cgVignette.color = new Color(0f, 0f, 0f, .92f);
            cgVignette.raycastTarget = false;
            cgSkip = Label("Skip", cgScreen, "", 26, Accent, TextAnchor.LowerRight); // the HUD's accent, not the faint grey, so it is seen at once
            Stretch(cgSkip.rectTransform, 0f, 0f, 24f, 16f);
            cgScreen.GetComponent<Image>().raycastTarget = true; // the whole CG screen takes the skip click
            var skip = cgScreen.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(() => CgSkipped = true);
            cgScreen.gameObject.SetActive(false);
            // Subtitles stay above the CG.
            subtitleRoot.SetAsLastSibling();

            whiteOut = Box("WhiteOut", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0f)).GetComponent<Image>();
            StretchFull(whiteOut.rectTransform);
            whiteOut.raycastTarget = false;
            BuildConfirm();
            if (V5HudKit.On) BuildStoryHud(); // the story layer of the fifth pass (V5StoryHud.cs and the other V5Story files)
            // Last, over the HUD as well: the play view and its HUD come back together out of the black a cutscene ended on.
            playFade = Box("PlayFadeIn", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f)).GetComponent<Image>();
            StretchFull(playFade.rectTransform);
            playFade.raycastTarget = false;
            HideAll();
        }

        /// <summary>A layer of the CG screen as wide as the screen at the pictures' 16:9 shape, centred up and down.</summary>
        T CgLayer<T>(string name) where T : Graphic
        {
            var layer = new GameObject(name, typeof(RectTransform), typeof(T)).GetComponent<T>();
            var rect = layer.rectTransform;
            rect.SetParent(cgScreen, false);
            rect.anchorMin = new Vector2(0f, .5f);
            rect.anchorMax = new Vector2(1f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, 900f);
            var fit = layer.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
            fit.aspectRatio = 16f / 9f;
            layer.raycastTarget = false;
            return layer;
        }

        /// <summary>The yes / no question: a dimmed screen that takes every click, so none reaches the game or the panels under it, and a
        /// panel in the middle with a title, the question and its two answers, each written as the action it takes.</summary>
        void BuildConfirm()
        {
            confirmScreen = Box("Confirm", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0f, .01f, .03f, .7f));
            StretchFull(confirmScreen);
            confirmScreen.GetComponent<Image>().raycastTarget = true;
            var panel = Box("Panel", confirmScreen, new Vector2(.5f, .5f), new Vector2(0f, 20f), new Vector2(720f, 340f), new Vector2(.5f, .5f), Panel);
            Outline(panel.gameObject);
            confirmTitle = Label("Title", panel, "", 30, Accent, TextAnchor.UpperCenter);
            confirmTitle.fontStyle = FontStyle.Bold;
            Stretch(confirmTitle.rectTransform, 32f, 26f, 32f, 270f);
            confirmBody = Label("Body", panel, "", 20, Soft, TextAnchor.UpperCenter);
            Stretch(confirmBody.rectTransform, 44f, 86f, 44f, 116f);
            var yes = MakeButton(panel, "", new Vector2(-140f, -96f), new Vector2(240f, 58f), () => CloseConfirm(true), true);
            var no = MakeButton(panel, "", new Vector2(140f, -96f), new Vector2(240f, 58f), () => CloseConfirm(false), false);
            confirmYesLabel = yes.GetComponentInChildren<Text>();
            confirmNoLabel = no.GetComponentInChildren<Text>();
            confirmHint = Label("Keys", panel, "", 15, Faint, TextAnchor.LowerCenter);
            Stretch(confirmHint.rectTransform, 20f, 300f, 20f, 12f);
            confirmScreen.gameObject.SetActive(false);
        }

        /// <summary>A thin accent bar down the left edge of a backing, as tall as the backing.</summary>
        void EdgeBar(RectTransform backing, Color colour)
        {
            var bar = Box("Bar", backing, new Vector2(0f, .5f), Vector2.zero, new Vector2(6f, 0f), new Vector2(0f, .5f), colour);
            bar.anchorMin = new Vector2(0f, 0f); bar.anchorMax = new Vector2(0f, 1f);
            bar.sizeDelta = new Vector2(6f, 0f); bar.anchoredPosition = Vector2.zero;
        }

        // ───── Public calls ─────

        public void HideAll()
        {
            if (hud) hud.gameObject.SetActive(false);
            if (baseScreen) baseScreen.gameObject.SetActive(false);
            if (titleCard) titleCard.gameObject.SetActive(false);
            if (cgScreen) cgScreen.gameObject.SetActive(false);
            playFadeLength = 0f;
            if (playFade) playFade.color = Color.clear;
            if (subtitleRoot) subtitleRoot.gameObject.SetActive(false);
            subtitleUntil = 0f; // Update shows a subtitle again while its time lasts
            if (flashBack) flashBack.gameObject.SetActive(false);
            flashUntil = 0f;
            // The run is over or not begun: an open question goes away unanswered and the side quest is cleared.
            if (confirmScreen) confirmScreen.gameObject.SetActive(false);
            EndBaseTour(); // the base tour's dim and the backing that takes its clicks never outlive the run
            confirmYes = confirmNo = null; confirmHoldsRun = false;
            sideQuestBody = null;
            if (sideQuestBack) sideQuestBack.gameObject.SetActive(false);
            if (V5HudKit.On) HideStoryHud();
        }

        public void ShowTitleCard(string title, string sub, float seconds)
        {
            ApplyFont();
            titleText.text = title; titleSub.text = sub;
            titleUntil = Time.unscaledTime + seconds; titleLength = seconds;
            titleCard.gameObject.SetActive(true);
        }

        public void Subtitle(string speaker, string line, bool system, float seconds)
        {
            ApplyFont();
            subtitleSpeaker.text = speaker; subtitleSpeaker.color = system ? SystemColour : PlayerColour;
            subtitleLine.text = line;
            // The line's box is as tall as its text (one line or several), and the speaker stands over it.
            float height = Mathf.Max(SubtitleLineSize * 1.3f, subtitleLine.preferredHeight);
            subtitleLine.rectTransform.sizeDelta = new Vector2(SubtitleWidth, height);
            subtitleSpeaker.rectTransform.anchoredPosition = new Vector2(0f, height + SubtitleSpeakerGap);
            subtitleUntil = Time.unscaledTime + seconds;
            subtitleRoot.gameObject.SetActive(true);
            if (V5HudKit.On) StorySubtitle(line, system, seconds);
        }

        public void ClearSubtitle() { subtitleUntil = 0f; if (subtitleRoot) subtitleRoot.gameObject.SetActive(false); }

        public void Flash(string text, float seconds = 2.4f)
        {
            ApplyFont();
            flashText.text = text;
            PlaceFlash();
            flashUntil = Time.unscaledTime + seconds;
            flashBack.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        const float FlashRise = 150f, FlashHeight = 64f, FlashGap = 12f, FlashMargin = 14f, FlashBrush = 14f;
        // Over the base's page: the room kept clear on either side of the flash in the page's foot, and the least room it takes.
        const float FlashFootGap = 16f, FlashFootMin = 320f;

        /// <summary>The flash's plate fits its line (a long one wraps inside 1100) and stands in the middle of the screen. A plate wide
        /// enough to reach the goal panels at the top left while they stand at its height would lie over the goal's lines, as a night
        /// death's long line did: it stands to their right instead, no wider than the screen leaves there, and grows for the second line
        /// its text then takes. One that would only brush the panels' lower edge stays in the middle.</summary>
        void PlaceFlash()
        {
            var plate = flashBack.rectTransform;
            float width = Mathf.Clamp(flashText.preferredWidth + 48f, 320f, 1100f), x = 0f;
            // Over the base's page the middle of the screen is the page's own columns (the weapon Mk's button, the first cards): the
            // line stands in the free room along the page's foot instead, between the keys and the ways out, and wraps inside it.
            if (B5FootRoom(out float footLeft, out float footRight, out float footMiddle) && footRight - footLeft - 2f * FlashFootGap >= FlashFootMin)
            {
                width = Mathf.Min(width, footRight - footLeft - 2f * FlashFootGap);
                plate.sizeDelta = new Vector2(width, FlashHeight);
                plate.sizeDelta = new Vector2(width, Mathf.Max(FlashHeight, flashText.preferredHeight + 12f));
                plate.anchoredPosition = new Vector2((footLeft + footRight) * .5f, footMiddle);
                return;
            }
            float panels = hud.gameObject.activeInHierarchy ? PanelsHeight() : 0f;
            if (panels > 0f)
            {
                // Canvas units from the bottom-left, as in PlaceGoalPanels.
                float half = root.rect.width * .5f, plateTop = root.rect.height * .5f + FlashRise + FlashHeight * .5f;
                float panelsTop = root.rect.height + GoalTop - goalDrop, right = GoalLeft + GoalWidth + FlashGap;
                bool level = plateTop - FlashHeight < panelsTop && plateTop > panelsTop - panels + FlashBrush;
                if (level && half - width * .5f < right)
                {
                    width = Mathf.Min(width, Mathf.Max(320f, root.rect.width - right - FlashMargin));
                    x = right + width * .5f - half;
                }
            }
            plate.sizeDelta = new Vector2(width, FlashHeight);
            plate.sizeDelta = new Vector2(width, Mathf.Max(FlashHeight, flashText.preferredHeight + 12f));
            plate.anchoredPosition = new Vector2(x, FlashRise);
        }
        public void ClearFlash() => flashUntil = 0f;

        /// <summary>A side-quest line under the goal, in the goal's style with a violet bar and "Side quest:" before it (null or empty hides
        /// it). Since 2026-11-06: the black hole's side quest.</summary>
        public void SetSideQuest(string text)
        {
            if (string.IsNullOrEmpty(text)) text = null;
            if (text == sideQuestBody) return; // called every frame with the same line, nothing to lay out again
            ApplyFont();
            sideQuestBody = text;
            PlaceSideQuest();
        }

        /// <summary>The side-quest line right under the goal's backing (in the goal's place while there is no goal), as tall as its text.</summary>
        void PlaceSideQuest()
        {
            if (!sideQuestBack) return;
            if (V5HudKit.On) { LayOutStoryGoal(); return; } // the strip stands inside the fifth pass's goal plate (V5StoryGoal.cs)
            bool any = !string.IsNullOrEmpty(sideQuestBody);
            sideQuestBack.gameObject.SetActive(any);
            if (!any) return;
            sideQuestText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(SideQuestColour)}>{ArenaText.Pair("支线：", "SIDE QUEST: ")}</color>{sideQuestBody}";
            var rect = sideQuestBack.rectTransform;
            rect.sizeDelta = new Vector2(ObjectiveWidth, Mathf.Max(SideQuestMinHeight, sideQuestText.preferredHeight + 12f));
            rect.anchoredPosition = new Vector2(ObjectiveLeft, SideQuestTop - goalDrop);
        }

        /// <summary>The side-quest line's top edge at its own place: right under the goal's backing, or in the goal's place without a goal.</summary>
        float SideQuestTop => objectiveBack.gameObject.activeSelf ? ObjectiveTop - objectiveBack.rectTransform.sizeDelta.y - SideQuestGap : ObjectiveTop;

        /// <summary>
        /// The goal and the side-quest line under it step down out of the way of the HUD's banner (V2Hud.bannerLabel: a day's or the
        /// afternoon's two lines at the top centre, about 2 s), which is wide enough to reach the top-left goal and lay over it (v2-P52);
        /// once the banner is gone they come back up. Placed every frame the campaign's HUD shows.
        /// </summary>
        void PlaceGoalPanels(float scale)
        {
            float wanted = 0f;
            float panels = PanelsHeight();
            if (panels > 0f && BannerRect(scale) is Rect banner)
            {
                // The panels at their own place, in the banner's frame (canvas units from the bottom-left).
                float top = root.rect.height + GoalTop, bottom = top - panels;
                if (banner.xMin < GoalLeft + GoalWidth && banner.xMax > GoalLeft && banner.yMin < top && banner.yMax > bottom)
                    wanted = top - banner.yMin + BannerGap;
            }
            if (Mathf.Approximately(goalDrop, wanted)) return;
            goalDrop = Mathf.MoveTowards(goalDrop, wanted, GoalStepSpeed * Time.unscaledDeltaTime);
            objectiveBack.rectTransform.anchoredPosition = new Vector2(GoalLeft, GoalTop - goalDrop);
            objectiveText.rectTransform.anchoredPosition = new Vector2(ObjectiveLeft + 16f, ObjectiveTop - 8f - goalDrop);
            // The fifth pass carries the side quest's strip inside the goal plate: it moves with the plate.
            if (!V5HudKit.On && sideQuestBack.gameObject.activeSelf) sideQuestBack.rectTransform.anchoredPosition = new Vector2(ObjectiveLeft, SideQuestTop - goalDrop);
        }

        /// <summary>How far down from ObjectiveTop the goal panels shown reach (0 while neither shows).</summary>
        float PanelsHeight()
        {
            if (V5HudKit.On) return objectiveBack.gameObject.activeSelf ? objectiveBack.rectTransform.sizeDelta.y : 0f; // the strip is inside the plate
            float reach = 0f;
            if (objectiveBack.gameObject.activeSelf) reach = objectiveBack.rectTransform.sizeDelta.y;
            if (sideQuestBack.gameObject.activeSelf) reach = Mathf.Max(reach, ObjectiveTop - SideQuestTop + sideQuestBack.rectTransform.sizeDelta.y);
            return reach;
        }

        /// <summary>The HUD banner's text on screen, in this canvas's units from the bottom-left (scale: canvas units per screen pixel);
        /// null while it shows nothing. The width is the text's own where it is narrower than its box, placed by the box's alignment; the
        /// height is the text's where it overflows its box.</summary>
        Rect? BannerRect(float scale)
        {
            var label = gm && gm.hud && gm.hud.v2Hud ? gm.hud.v2Hud.bannerLabel : null;
            if (!label || !label.isActiveAndEnabled || string.IsNullOrEmpty(label.text)) return null;
            var rect = label.rectTransform;
            rect.GetWorldCorners(panelCorners);
            float toCanvas = rect.lossyScale.x * scale; // the label's units to this canvas's
            Rect box = Rect.MinMaxRect(panelCorners[0].x * scale, panelCorners[0].y * scale, panelCorners[2].x * scale, panelCorners[2].y * scale);
            float width = Mathf.Min(box.width, label.preferredWidth * toCanvas), height = Mathf.Max(box.height, label.preferredHeight * toCanvas);
            int column = (int)label.alignment % 3, row = (int)label.alignment / 3; // TextAnchor: Upper, Middle, Lower rows of Left, Center, Right
            float xMin = column == 0 ? box.xMin : column == 1 ? box.center.x - width * .5f : box.xMax - width;
            float yMax = row == 0 ? box.yMax : row == 1 ? box.center.y + height * .5f : box.yMin + height;
            return new Rect(xMin, yMax - height, width, height);
        }

        /// <summary>The base bar sits under the HUD's wave lines at the top centre, its top just below V2Hud's batch line ("N alive · M
        /// pending"), which it used to cover by half (v2-P52). The line's box is read at every refresh, so the bar follows the HUD's layout.</summary>
        void PlaceBaseBar()
        {
            float top = BaseBarTop;
            var batch = gm && gm.hud && gm.hud.v2Hud ? gm.hud.v2Hud.batchLabel : null;
            if (batch)
            {
                float scale = root.lossyScale.y > 0f ? 1f / root.lossyScale.y : 1f;
                batch.rectTransform.GetWorldCorners(panelCorners);
                top = Mathf.Max(top, root.rect.height - panelCorners[0].y * scale + BaseBarGap); // its bottom edge, from the screen's top
            }
            var at = baseBar.anchoredPosition;
            if (!Mathf.Approximately(at.y, -top)) baseBar.anchoredPosition = new Vector2(at.x, -top);
        }

        /// <summary>A yes / no question over the run: a title, the question and two answers written as the actions they take, yesWord and
        /// noWord; without them the answers are going in and staying out for now, the words of the one question the story asks (whether to
        /// go through the void portal). A click on the first answers yes; Esc, which the second answer shows as its keycap, or a click on
        /// it answers no. Enter does nothing here: only the weapon card reads Space and Enter (SourceKeysTest). While it shows the run holds
        /// still (the GameManager's Story phase: no clock, no combat, no pause key) and no click or key reaches the game; once answered the
        /// run's phase comes back first, then onYes or onNo runs. A second question replaces an open one, which counts as no.</summary>
        public void Confirm(string title, string body, Action onYes, Action onNo = null, string yesWord = null, string noWord = null)
        {
            ApplyFont();
            if (ConfirmOpen) CloseConfirm(false);
            confirmTitle.text = title ?? "";
            confirmBody.text = body ?? "";
            confirmYesLabel.text = yesWord ?? ArenaText.Pair("进去", "Go in");
            confirmNoLabel.text = noWord ?? ArenaText.Pair("先不进", "Not now");
            confirmHint.text = "";
            LayOutConfirmKeys();
            confirmYes = onYes; confirmNo = onNo;
            confirmOpenedAt = Time.unscaledTime;
            // Only a running world is held (a question over the base panel or a frozen screen leaves that phase as it is).
            confirmHoldsRun = gm && gm.State == GameState.Playing && (gm.CanPlayerMove || gm.BuildTimeFlows);
            if (confirmHoldsRun) { confirmReturnPhase = gm.RunPhase; gm.CampaignSetPhase(ArenaUiState.Story); }
            confirmScreen.gameObject.SetActive(true);
            confirmScreen.SetAsLastSibling();
        }

        /// <summary>A yes / no question is showing (the campaign reads no key meanwhile).</summary>
        public bool ConfirmOpen => confirmScreen && confirmScreen.gameObject.activeSelf;

        /// <summary>On the fifth pass the answer Esc gives carries an Esc keycap, its words and the key centred together on the button. The
        /// other answer shows no key, since Enter is not read here.</summary>
        void LayOutConfirmKeys()
        {
            if (!V5HudKit.On || !confirmNoLabel || !(confirmNoLabel.transform.parent is RectTransform button)) return;
            if (!confirmNoKey) confirmNoKey = V5HudKit.Key(button, "Key", "Esc", false, V5HudKit.StoryCss);
            float keyWidth = confirmNoKey.Rect.sizeDelta.x;
            float room = Mathf.Max(0f, button.rect.width - 2f * ConfirmButtonPad - keyWidth - ConfirmKeyGap);
            float words = Mathf.Min(V5StoryKit.WidthOf(confirmNoLabel, confirmNoLabel.text), room);
            float left = -(words + ConfirmKeyGap + keyWidth) * .5f;
            var label = confirmNoLabel.rectTransform;
            label.anchorMin = label.anchorMax = label.pivot = new Vector2(.5f, .5f);
            label.anchoredPosition = new Vector2(left + words * .5f, 0f);
            label.sizeDelta = new Vector2(words + 2f, button.rect.height);
            var key = confirmNoKey.Rect;
            key.anchorMin = key.anchorMax = key.pivot = new Vector2(.5f, .5f);
            key.anchoredPosition = new Vector2(left + words + ConfirmKeyGap + keyWidth * .5f, 0f);
        }

        void CloseConfirm(bool yes)
        {
            if (!ConfirmOpen) return;
            confirmScreen.gameObject.SetActive(false);
            var answer = yes ? confirmYes : confirmNo;
            confirmYes = confirmNo = null;
            if (confirmHoldsRun)
            {
                confirmHoldsRun = false;
                // The run's phase comes back unless something else took over meanwhile (the run ended).
                if (gm && gm.State == GameState.Playing && gm.RunPhase == ArenaUiState.Story) gm.CampaignSetPhase(confirmReturnPhase);
            }
            V2Audio.Instance?.PlayUI(yes ? ArenaUiSound.Confirm : ArenaUiSound.Cancel);
            answer?.Invoke();
        }

        /// <summary>For automated checks: answers the open question as a click on either answer would.</summary>
        public void DebugAnswerConfirm(bool yes) => CloseConfirm(yes);

        void TickConfirm()
        {
            var keys = Keyboard.current;
            // The key or click that asked the question does not answer it.
            if (keys == null || Time.unscaledTime - confirmOpenedAt < .2f) return;
            if (keys.escapeKey.wasPressedThisFrame) CloseConfirm(false);
        }

        public void SetObjective(string text, Vector3? point) { objectiveBody = text; marker = point; WriteObjective(null); }

        /// <summary>The goal's second line: which way on screen and how far (while a marker shows). The panel's text is put together in
        /// ComposeGoal (V2CampaignUi.Feedback.cs).</summary>
        void WriteObjective(string way)
        {
            objectiveWay = way;
            ComposeGoal();
        }

        /// <summary>A screen direction in words (WASD follows the screen): right, up-right, up and so on.</summary>
        static string ScreenWay(Vector2 d)
        {
            int sector = (int)(Mathf.Repeat(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 22.5f, 360f) / 45f);
            return sector switch
            {
                0 => ArenaText.Pair("右方", "right"), 1 => ArenaText.Pair("右上方", "up-right"), 2 => ArenaText.Pair("上方", "up"), 3 => ArenaText.Pair("左上方", "up-left"),
                4 => ArenaText.Pair("左方", "left"), 5 => ArenaText.Pair("左下方", "down-left"), 6 => ArenaText.Pair("下方", "down"), _ => ArenaText.Pair("右下方", "down-right")
            };
        }

        public void WhiteOut(float seconds) { whiteOutClock = 0f; whiteOutLength = Mathf.Max(.1f, seconds); }

        public void SkipCg() => CgSkipped = true;
        /// <summary>The black title card (Day 0's) is on screen.</summary>
        public bool TitleCardShown => titleCard && titleCard.gameObject.activeSelf;
        /// <summary>How dark the black over the play view is now (1 as a cutscene hands play back, 0 once it has faded in).</summary>
        public float PlayFadeAlpha => playFade ? playFade.color.a : 0f;
        public bool BaseOpen => baseScreen && baseScreen.gameObject.activeSelf;
        /// <summary>Opens the CG screen for a cutscene, black until its first shot.</summary>
        public void BeginCg()
        {
            CgSkipped = false;
            cgScreen.gameObject.SetActive(true);
            cgTexture = null;
            cgLive = cgFadeOut = false;
            cgCut = CutsceneCut.Black;
            cgTime = cgHeldTime = CutsceneTime.Present;
            cgClock = cgLength = 0f;
            cgBlackAt = -1f;
            cgPicture.texture = cgHeld.texture = null;
            cgPicture.color = Color.black;
            cgHeld.enabled = false;
            cgVeil.color = Color.clear;
            cgVignette.color = new Color(0f, 0f, 0f, CgPresentEdges);
            cgSkip.text = ArenaText.Pair("点击或按 Esc 跳过", "Click or press Esc to skip");
        }

        /// <summary>Closes the CG screen. fadeIn: play goes on (the memory, the failed ignition), so the play view fades in from black
        /// over CgFade, as a shot that begins from black does; the ending closes on its white-out and the result page.</summary>
        public void EndCg(bool fadeIn = false)
        {
            cgScreen.gameObject.SetActive(false);
            if (fadeIn) BeginPlayFade();
            cgLive = false;
            cgTexture = null;
            cgPicture.texture = null; // a cutscene's live picture is let go after this
            cgHeld.texture = null;
            ReleaseHeldCopy();
        }

        /// <summary>The play view fades in from black over CgFade: after a cutscene that hands play back, and as the Day 0 card lifts.</summary>
        void BeginPlayFade()
        {
            if (!playFade) return;
            playFadeClock = 0f;
            playFadeLength = CgFade;
            playFade.color = Color.black;
        }

        /// <summary>One shot of a cutscene: its picture, framed as the shot asks (CutsceneShot.framing), or, live, the picture its stage's
        /// camera films (V2Cutscene), shown whole since the camera does the moving. It begins as the shot's cut says, is graded as the
        /// present or a memory, plays for length seconds (at least its table's), and with fadeOut fades to black over its last moments.</summary>
        public void CgShot(Texture picture, bool live, CutsceneShot shot, float length, bool fadeOut)
        {
            cgTexture = picture;
            cgLive = live;
            cgCut = shot.cut;
            cgTime = shot.time;
            cgFraming = shot.framing;
            cgSeconds = Mathf.Max(.1f, shot.seconds);
            cgLength = Mathf.Max(.1f, length);
            cgFadeOut = fadeOut;
            cgClock = 0f;
            cgBlackAt = -1f;
            cgPicture.texture = picture;
            cgPicture.uvRect = live ? new Rect(0f, 0f, 1f, 1f) : cgFraming.At(0f, cgSeconds).Uv;
            if (cgCut != CutsceneCut.Dissolve) cgHeld.texture = null;
            ShowCgFrame();
        }

        /// <summary>Holds the picture on screen now under the next shot, which dissolves in over it: a picture as it is framed and graded
        /// now, a staged shot's live picture as a copy (its stage goes on to film the next shot into the same picture).</summary>
        public void CgHoldPicture()
        {
            cgHeldTime = cgTime;
            Texture held = cgTexture;
            if (cgLive && cgTexture is RenderTexture live)
            {
                if (!cgHeldCopy || cgHeldCopy.width != live.width || cgHeldCopy.height != live.height)
                {
                    ReleaseHeldCopy();
                    cgHeldCopy = new RenderTexture(live.width, live.height, 0) { name = "Cutscene held picture" };
                }

                Graphics.Blit(live, cgHeldCopy);
                held = cgHeldCopy;
            }

            cgHeld.texture = held;
            cgHeld.uvRect = cgPicture.uvRect;
            var shown = cgPicture.color;
            cgHeld.color = new Color(shown.r, shown.g, shown.b, 1f);
        }

        /// <summary>The picture cuts to black and stays black until the next shot.</summary>
        public void CgBlack() => cgBlackAt = cgClock;

        void ReleaseHeldCopy()
        {
            if (!cgHeldCopy) return;
            cgHeldCopy.Release();
            Destroy(cgHeldCopy);
            cgHeldCopy = null;
        }

        void OnDestroy()
        {
            ReleaseHeldCopy();
            if (campaign) campaign.BaseScreenRequested -= OnBaseScreenRequested;
        }

        /// <summary>The title's Start opens the V2 campaign. Since 2026-11-06 there is no button for the classic 15-wave run (it stays
        /// in the project, not on the title); the tests still start it with ArenaUiCommand.Start.</summary>
        public void RouteTitleStart()
        {
            var v2 = gm && gm.hud ? gm.hud.v2Hud : null;
            if (!v2 || v2.screens == null) return;
            foreach (var screen in v2.screens)
            {
                if (!screen || screen.state != ArenaUiState.Title) continue;
                var start = screen.transform.Find("Content/StartRun");
                if (!start || !start.TryGetComponent<ArenaUiButton>(out var button)) return;
                button.command = ArenaUiCommand.StartCampaign;
                return;
            }
        }

        // ───── Frame ─────

        void Update()
        {
            ApplyFont();
            TickGoalFlash();
            TickBaseTour(); // the base page's tour (V2CampaignUi.BaseTour.cs): it ends with the page and holds the page's keys while it runs
            // An open question takes Esc for itself: Esc then neither leaves the base nor skips a CG.
            if (ConfirmOpen) TickConfirm();
            else if (StudyOpen) TickStudy(); // the study window (V2CampaignUi.Study.cs) takes the keys, Esc included, while it is open
            else if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (cgScreen.gameObject.activeSelf) CgSkipped = true;
                else if (baseScreen.gameObject.activeSelf && !BaseTourRunning && campaign.Stage == CampaignStage.Base && !campaign.BaseAtDawn && campaign.NightTimeLeft(out _)) campaign.LeaveBase();
            }
            campaign.ShowShipView(ShipViewWanted); // the ship's live picture draws only while the rocket page (the old page's ship tab) shows
            float now = Time.unscaledTime;
            if (titleCard.gameObject.activeSelf)
            {
                float left = titleUntil - now;
                float a = Mathf.Clamp01(Mathf.Min(1f - left / titleLength + .6f, left / .8f));
                titleText.color = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                titleSub.color = new Color(Faint.r, Faint.g, Faint.b, Mathf.Clamp01(a));
                if (left <= 0f)
                {
                    titleCard.gameObject.SetActive(false);
                    BeginPlayFade(); // the walk from the crash site comes out of the card's black
                }
            }
            // A weapon card (a weapon just bought at the base, GameManager.CampaignShowWeaponCard) fills the middle of the screen: a line
            // said meanwhile waits under it instead of covering the card's lower half (v2-P52), and shows again once the card is closed
            // if its time is not up. The pause screen and the character screen opened from it do the same: their row of buttons stands
            // where the line would (the voice itself goes on, as it ignores the pause).
            // The night's first words show in the night banner instead of a subtitle (V5StoryLines.cs).
            bool subtitleShown = now <= subtitleUntil && !(gm && gm.RunPhase is ArenaUiState.WeaponIntro or ArenaUiState.Paused) && !storySubtitleInBanner;
            if (subtitleRoot.gameObject.activeSelf != subtitleShown) subtitleRoot.gameObject.SetActive(subtitleShown);
            // Over the base panel the subtitle stands in the strip the panel keeps free for it, above its ways out.
            bool overBase = baseScreen.gameObject.activeSelf;
            if (subtitleShown && V5HudKit.On && overBase != storySubOverBase) LayOutStorySubtitle(overBase);
            subtitleRoot.localScale = OverBasePage ? b5Page.localScale : Vector3.one;
            subtitleRoot.anchoredPosition = new Vector2(0f, overBase ? BaseSubtitleOver() : SubtitlePlayBottom);
            flashBack.gameObject.SetActive(now < flashUntil && !string.IsNullOrEmpty(flashText.text));
            if (flashBack.gameObject.activeSelf) PlaceFlash(); // the goal panels may grow or step down while the line shows
            if (whiteOutLength > 0f)
            {
                whiteOutClock += Time.unscaledDeltaTime;
                float t = whiteOutClock / whiteOutLength;
                whiteOut.color = new Color(1f, 1f, 1f, t < 1f ? t : Mathf.Clamp01(2f - t));
                if (t >= 2f) whiteOutLength = 0f;
            }
            if (playFadeLength > 0f)
            {
                playFadeClock += Mathf.Min(Time.unscaledDeltaTime, PlayFadeMaxStep);
                float dark = Mathf.Clamp01(1f - playFadeClock / playFadeLength);
                playFade.color = new Color(0f, 0f, 0f, dark);
                if (dark <= 0f) playFadeLength = 0f;
            }
            if (cgScreen.gameObject.activeSelf) TickCg();
        }

        void TickCg()
        {
            cgClock += Time.unscaledDeltaTime;
            ShowCgFrame();
        }

        /// <summary>The CG screen at cgClock: the picture's framing, its fade from or to black (fading darkens it toward the black screen),
        /// its dissolve over the held picture, and the grade of the present or a memory, eased over a dissolve from the shot before.</summary>
        void ShowCgFrame()
        {
            float fade = 1f;
            if (cgBlackAt >= 0f) fade = 0f;
            else
            {
                if (cgCut == CutsceneCut.Black) fade = Mathf.Min(fade, cgClock / CgFade);
                if (cgFadeOut) fade = Mathf.Min(fade, (cgLength - cgClock) / CgFade);
                fade = Mathf.Clamp01(fade);
            }

            float mix = cgCut == CutsceneCut.Dissolve && cgHeld.texture ? Mathf.Clamp01(cgClock / CgDissolve) : 1f;
            cgHeld.enabled = mix < 1f;
            if (!cgLive && cgTexture) cgPicture.uvRect = cgFraming.At(cgClock, cgSeconds).Uv;
            var tint = cgTime == CutsceneTime.Memory ? CgMemoryTint : Color.white;
            cgPicture.color = cgTexture ? new Color(tint.r * fade, tint.g * fade, tint.b * fade, mix) : Color.black;
            float veil = Mathf.Lerp(CgVeil(cgHeldTime), CgVeil(cgTime), mix), edges = Mathf.Lerp(CgEdges(cgHeldTime), CgEdges(cgTime), mix);
            cgVeil.color = new Color(CgVeilColour.r * fade, CgVeilColour.g * fade, CgVeilColour.b * fade, veil);
            cgVignette.color = new Color(0f, 0f, 0f, edges);
        }

        static float CgVeil(CutsceneTime time) => time == CutsceneTime.Memory ? CgMemoryVeil : 0f;

        static float CgEdges(CutsceneTime time) => time == CutsceneTime.Memory ? CgMemoryEdges : CgPresentEdges;

        /// <summary>The campaign calls this each frame: what the HUD shows follows the stage.</summary>
        public void Refresh()
        {
            if (!campaign || !gm) return;
            var stage = campaign.Stage;
            bool paused = gm.RunPhase == ArenaUiState.Paused;
            bool showHud = !paused && stage is CampaignStage.Tutorial or CampaignStage.Day or CampaignStage.Lull or CampaignStage.Dusk or CampaignStage.Night or CampaignStage.FinalBoss or CampaignStage.Core
                && gm.RunPhase is not (ArenaUiState.LevelUp or ArenaUiState.WeaponIntro or ArenaUiState.Result or ArenaUiState.Draft) // Draft: the greater void reward after the hidden boss
                && !CrateOpen; // a crate's panel covers the middle of the screen: the goal would show beside it
            hud.gameObject.SetActive(showHud);
            if (Time.unscaledTime >= refreshAt) { refreshAt = Time.unscaledTime + .1f; RefreshTexts(); }
            if (showHud)
            {
                PlaceGoalPanels(root.lossyScale.x > 0f ? 1f / root.lossyScale.x : 1f);
                PlaceMarker();
                ComposeGoal(); // the prompt of this frame, and a note whose time is up
            }
            TickFeedback(showHud);
            if (V5HudKit.On) TickStoryHud();
            if (baseScreen.gameObject.activeSelf && Time.unscaledTime >= panelRefreshAt) { panelRefreshAt = Time.unscaledTime + .25f; RefreshBasePanel(false); }
        }
        float panelRefreshAt;

        void RefreshTexts()
        {
            var c = campaign;
            // The three currencies' icons: the art's, or the whitebox's shapes with the art off (V2CampaignUi.Whitebox.cs).
            bool icons = true;
            for (int i = 0; i < currencyIcons.Length; i++)
            {
                var sprite = CurrencySprite(i);
                icons &= (bool)sprite;
                if (sprite && currencyIcons[i].sprite != sprite) currencyIcons[i].sprite = sprite;
            }
            foreach (var icon in currencyIcons) icon.enabled = icons && !V5HudKit.On; // the fifth pass draws medals (V5StoryWallet.cs)
            currencyLabels[0].text = $"{c.Energy}"; currencyLabels[1].text = $"{c.Alloy}"; currencyLabels[2].text = $"{c.Dark}";
            foreach (var label in currencyLabels) label.enabled = icons || V5HudKit.On;
            currencyText.text = icons || V5HudKit.On ? "" : ArenaText.Pair($"异星能量 {c.Energy}　合金 {c.Alloy}　暗物质 {c.Dark}", $"Alien energy {c.Energy}   Alloy {c.Alloy}   Dark matter {c.Dark}");
            // One line in the short bar: the largest size at which the whole line fits, never wrapped into a second line.
            ArenaTextFit.Show(baseText, ArenaText.Pair($"基地 {Mathf.CeilToInt(c.BaseHp)}/{Mathf.CeilToInt(c.BaseMaxHp)}", $"BASE {Mathf.CeilToInt(c.BaseHp)}/{Mathf.CeilToInt(c.BaseMaxHp)}")
                + (c.ShieldLevel > 0 ? ArenaText.Pair($" · 护盾 {Mathf.CeilToInt(c.BaseShield)}", $" · SHIELD {Mathf.CeilToInt(c.BaseShield)}") : "")
                + ArenaText.Pair($" · 飞船 引擎{(c.EngineFixed ? "✓" : "×")} 装甲{(c.ArmorFixed ? "✓" : "×")} 燃料{c.Fuel}/{c.FuelUnits}", $" · SHIP E{(c.EngineFixed ? "✓" : "×")} A{(c.ArmorFixed ? "✓" : "×")} F{c.Fuel}/{c.FuelUnits}"),
                BaseTextLargest, BaseTextSmallest);
            SetFill(baseHpFill, c.BaseHp / Mathf.Max(1f, c.BaseMaxHp));
            SetFill(baseShieldFill, c.BaseShield / Mathf.Max(1f, c.BaseMaxHp));
            for (int side = 0; side < 4; side++)
            {
                var room = c.Room(V2Campaign.SideRoom[side]);
                sidePips[side].color = room.damaged ? Warn : room.level <= 0 ? new Color(.3f, .3f, .32f) : V2Campaign.RoomColour(V2Campaign.SideRoom[side]);
            }
            promptBody = c.PromptText ?? "";
            RefreshNote();
            RefreshLampCounter();
            // The fifth pass shows the base in the day plate (V5StoryDay.cs): the old bar stays hidden, its texts up to date.
            baseBar.gameObject.SetActive(!V5HudKit.On && c.Stage is not (CampaignStage.FinalBoss or CampaignStage.Core or CampaignStage.Tutorial));
            if (V5HudKit.On) RefreshStoryTexts();
            else PlaceBaseBar();
        }

        void PlaceMarker()
        {
            bool inTrial = WorldMap.Active && WorldMap.Active.TrialActive;
            bool show = marker.HasValue && gm.cam && gm.player && !inTrial;
            markerIcon.gameObject.SetActive(show); markerText.gameObject.SetActive(show); markerPulse.gameObject.SetActive(show);
            if (!show) { markerArrow.gameObject.SetActive(false); if (inTrial && marker.HasValue) WriteObjective(null); return; }
            Vector3 world = marker.Value + Vector3.up * 1.5f;
            Vector3 sp = gm.cam.WorldToScreenPoint(world);
            var rect = root.rect;
            float scale = root.lossyScale.x > 0f ? 1f / root.lossyScale.x : 1f;
            Vector2 p = new(sp.x * scale, sp.y * scale);
            // A perspective camera mirrors a goal behind it; the orthographic 2.5D view does not (V2WorldLabels.FacingScreenPoint).
            // Mirrored there, a far goal on the camera's side was marked on the opposite edge.
            if (sp.z < 0f && !gm.cam.orthographic) p = new Vector2(rect.width - p.x, rect.height - p.y);
            // Kept clear of the weapon and skill bar at the bottom and the day and base bars at the top (since 2026-11-10 the base bar sits
            // lower, under the HUD's batch line: the marker stays a little below wherever it is).
            float highest = rect.height * .8f;
            if (baseBar.gameObject.activeInHierarchy) highest = Mathf.Min(highest, rect.height + baseBar.anchoredPosition.y - baseBar.sizeDelta.y - 24f);
            if (V5HudKit.On) highest = StoryMarkerCeiling(highest, rect.height);
            Vector2 clamped = new(Mathf.Clamp(p.x, 60f, rect.width - 60f), Mathf.Clamp(p.y, rect.height * .19f, Mathf.Max(rect.height * .19f, highest)));
            // The goal panels fill the top-left corner: a marker that would sit on them (a goal off screen up and to the left, or one
            // under them) moves down below them, so it covers neither their text nor its own distance; its arrow still points at the goal.
            if (PanelsCorner(scale) is Vector2 corner && clamped.x < corner.x + 30f && clamped.y > corner.y - 50f) clamped.y = corner.y - 50f;
            // Off screen: the arrow sits at the edge pointing out toward the goal, the marker just inside it.
            bool offScreen = (clamped - p).sqrMagnitude > 1f;
            Vector3 playerPoint = gm.cam.WorldToScreenPoint(gm.player.Position);
            Vector2 from = new(playerPoint.x * scale, playerPoint.y * scale);
            Vector2 dir = (p - from).sqrMagnitude > 1f ? (p - from).normalized : Vector2.up;
            Vector2 icon = clamped;
            markerArrow.gameObject.SetActive(offScreen);
            if (offScreen)
            {
                Vector2 edge = (p - new Vector2(rect.width * .5f, rect.height * .5f)).normalized;
                markerArrow.anchoredPosition = clamped;
                markerArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(edge.y, edge.x) * Mathf.Rad2Deg);
                icon = clamped - edge * 46f;
            }
            if (!offScreen) icon = AboveNodeName(icon, scale);
            markerIcon.rectTransform.anchoredPosition = icon;
            markerPulse.rectTransform.anchoredPosition = icon;
            markerText.rectTransform.anchoredPosition = icon + new Vector2(0f, -38f);
            float distance = Query.Flat(marker.Value - gm.player.Position).magnitude;
            markerText.text = $"{distance:0} m";
            float wave = Mathf.Sin(Time.unscaledTime * 6f), ring = Mathf.Repeat(Time.unscaledTime * 1.1f, 1f);
            markerIcon.color = new Color(MarkerColour.r, MarkerColour.g, MarkerColour.b, .85f + .15f * wave);
            markerIcon.rectTransform.localScale = Vector3.one * (1f + .12f * wave);
            markerPulse.rectTransform.localScale = Vector3.one * (1f + 1.8f * ring);
            markerPulse.color = new Color(MarkerColour.r, MarkerColour.g, MarkerColour.b, .7f * (1f - ring));
            WriteObjective(distance < campaign.MarkerReach(marker.Value) ? ArenaText.Pair("就在这里", "right here")
                : ArenaText.Pair($"{ScreenWay(dir)} · {distance:0} 米", $"{distance:0} m · {ScreenWay(dir)}"));
        }

        static readonly Vector3[] panelCorners = new Vector3[4];

        /// <summary>How far the goal panels shown in the top-left corner (the goal, and the side quest under it) reach, in the marker's frame
        /// (canvas units from the screen's bottom-left): x is their right edge, y their bottom edge; none while neither shows.</summary>
        Vector2? PanelsCorner(float scale)
        {
            Vector2? reach = null;
            Reach(objectiveBack, ref reach, scale);
            Reach(sideQuestBack, ref reach, scale);
            return reach;
        }

        static void Reach(Image panel, ref Vector2? reach, float scale)
        {
            if (!panel || !panel.gameObject.activeInHierarchy) return;
            panel.rectTransform.GetWorldCorners(panelCorners);
            var r = new Vector2(panelCorners[2].x * scale, panelCorners[0].y * scale);
            reach = reach is Vector2 v ? new Vector2(Mathf.Max(v.x, r.x), Mathf.Min(v.y, r.y)) : r;
        }

        // ───── Small builders ─────

        void ApplyFont()
        {
            var f = ArenaText.Font;
            if (!f || f == font) return;
            font = f;
            foreach (var t in GetComponentsInChildren<Text>(true)) t.font = font;
            // The fifth pass's goal plate takes its height from its lines, which are taller in the game's font than in the built-in one it
            // may have been laid out with: it is laid out again in the game's font.
            if (V5HudKit.On && storyBuilt) LayOutStoryGoal();
        }

        RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin; rect.anchorMax = anchorMax;
            rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }

        RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot, Color colour)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot;
            rect.anchoredPosition = position; rect.sizeDelta = size;
            var image = rect.GetComponent<Image>();
            image.color = colour; image.raycastTarget = false;
            return rect;
        }

        Image Icon(RectTransform parent, Vector2 anchor, Vector2 position, float size)
        {
            var image = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = anchor;
            image.rectTransform.pivot = new Vector2(0f, .5f);
            image.rectTransform.anchoredPosition = position; image.rectTransform.sizeDelta = new Vector2(size, size);
            image.preserveAspect = true; image.raycastTarget = false;
            return image;
        }

        Image Fill(RectTransform track, Color colour)
        {
            var image = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(track, false);
            image.rectTransform.anchorMin = new Vector2(0f, 0f); image.rectTransform.anchorMax = new Vector2(1f, 1f);
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            image.color = colour; image.raycastTarget = false;
            image.type = Image.Type.Filled; image.fillMethod = Image.FillMethod.Horizontal;
            image.sprite = WhiteSprite();
            return image;
        }

        static Sprite white;
        static Sprite WhiteSprite()
        {
            if (white) return white;
            var texture = Texture2D.whiteTexture;
            white = Sprite.Create(texture, new UnityEngine.Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
            return white;
        }

        static void SetFill(Image fill, float value) { if (fill) fill.fillAmount = Mathf.Clamp01(value); }

        Text Label(string name, Transform parent, string text, int size, Color colour, TextAnchor anchor)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(parent, false);
            label.font = font; label.fontSize = size; label.color = colour; label.alignment = anchor; label.text = text;
            label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Overflow;
            label.supportRichText = true; label.raycastTarget = false;
            return label;
        }

        static void Shadow(Text label)
        {
            var shadow = label.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, .85f); shadow.effectDistance = new Vector2(1.5f, -1.5f);
        }

        /// <summary>A text that stands on the game world with no plate behind it: a dark outline and a soft drop shadow keep it readable
        /// on light ground (the whitebox's floor) as on dark.</summary>
        static void Edge(Text label)
        {
            var outline = label.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, .92f); outline.effectDistance = new Vector2(2f, -2f);
            var shadow = label.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, .7f); shadow.effectDistance = new Vector2(0f, -4f);
        }

        static void Outline(GameObject go)
        {
            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = PanelEdge; outline.effectDistance = new Vector2(2f, -2f);
        }

        Button MakeButton(RectTransform parent, string text, Vector2 position, Vector2 size, Action onClick, bool primary)
        {
            var rect = Box("Button", parent, new Vector2(.5f, .5f), position, size, new Vector2(.5f, .5f), primary ? new Color(.12f, .32f, .5f, 1f) : new Color(.1f, .15f, .22f, 1f));
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            Outline(rect.gameObject);
            var button = rect.gameObject.AddComponent<Button>();
            var colours = button.colors;
            colours.highlightedColor = new Color(1.25f, 1.25f, 1.3f); colours.pressedColor = new Color(.8f, .8f, .85f); colours.disabledColor = new Color(.55f, .55f, .6f, .7f);
            button.colors = colours;
            button.onClick.AddListener(() => onClick());
            var label = Label("Label", rect, text, 17, Color.white, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform, 10f, 4f, 10f, 4f);
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 11; label.resizeTextMaxSize = 18;
            return button;
        }

        static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot; rect.anchoredPosition = position; rect.sizeDelta = size;
        }

        static void Place(RectTransform rect, Vector2 position) => rect.anchoredPosition = position;

        static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom); rect.offsetMax = new Vector2(-right, -top);
        }

        static void StretchFull(RectTransform rect) => Stretch(rect, 0f, 0f, 0f, 0f);
    }
}
