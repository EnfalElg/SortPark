using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>A green check or red X over a bottle, in screen pixels.</summary>
    public readonly struct HintMark
    {
        public Vector2 Screen { get; }
        public bool Legal { get; }
        public float SizePixels { get; }

        public HintMark(Vector2 screen, bool legal, float sizePixels)
        {
            Screen = screen;
            Legal = legal;
            SizePixels = sizePixels;
        }
    }

    /// <summary>What the overlay shows during basic guidance (one snapshot; the director rebuilds it on every change).</summary>
    public sealed class GuidanceFrame
    {
        public readonly List<SpotlightHole> Holes = new List<SpotlightHole>();
        public readonly List<HintMark> Marks = new List<HintMark>();
        public string Message;
        public Vector2? Pointer;

        /// <summary>Swallow taps outside the holes (strict guided steps). False = taps behave normally (hints).</summary>
        public bool Blocking;
    }

    /// <summary>
    /// Tutorial presentation on its own overlay canvas above the HUD: the spotlight dim (<see cref="SpotlightDimmer"/>),
    /// the rule message, the tap pointer, the check / X marks and the blocker introduction card. Pure presentation: it
    /// never reads or changes gameplay state; <see cref="TutorialDirector"/> tells it what to show.
    ///
    /// Built in code from <see cref="TutorialSettings"/> (texts, art, colours, sizes, timings), positioned from the
    /// runtime screen positions of the real bottles, and sized for any portrait aspect (1080 × 1920 reference, safe area
    /// respected). When hidden it is inactive, so it can never block input.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TutorialOverlayView : MonoBehaviour
    {
        private const float ReferenceWidth = 1080f;
        private const float ReferenceHeight = 1920f;
        private const int SortingOrder = 30; // above GameUI (10)
        private const int SparkleCount = 6;

        private TutorialSettings settings;
        private Font font;
        private Canvas canvas;
        private CanvasScaler scaler;
        private CanvasGroup group;
        private SpotlightDimmer dimmer;
        private float scale = 1f;

        private Text message;
        private RectTransform pointer;
        private RectTransform pointerArt;
        private Image ripple;
        private RectTransform marksRoot;
        private readonly List<RectTransform> legalMarks = new List<RectTransform>();
        private readonly List<RectTransform> illegalMarks = new List<RectTransform>();

        private CanvasGroup introGroup;
        private RectTransform illustration;
        private Image illustrationBackdrop;
        private Image illustrationGlow;
        private RectTransform illustrationLayers;
        private Text title;
        private Text subtitle;
        private RectTransform panel;
        private Text description;
        private Text continueLabel;
        private readonly List<Image> sparkles = new List<Image>();
        private DismissCatcher catcher;

        private Tween groupTween;
        private Tween messageTween;
        private Sequence pointerLoop;
        private Sequence introSequence;
        private readonly List<Tween> loops = new List<Tween>();
        private string shownMessage;
        private Action pendingDismiss;
        private float introShownAt;

        public bool IsShowingGuidance { get; private set; }
        public bool IsShowingIntro { get; private set; }

        /// <summary>Whether any part of the overlay can currently swallow a tap.</summary>
        public bool BlocksInput => isActiveAndEnabled && (dimmer.BlocksEverything || dimmer.BlocksOutsideHoles || catcher.isActiveAndEnabled);

        public SpotlightDimmer Dimmer => dimmer;
        public string MessageText => message.gameObject.activeSelf ? message.text : null;
        public string TitleText => title.text;
        public string DescriptionText => description.text;
        public bool PointerVisible => pointer.gameObject.activeSelf;
        public int LegalMarkCount => CountActive(legalMarks);
        public int IllegalMarkCount => CountActive(illegalMarks);

        // ------------------------------------------------------------ creation

        public static TutorialOverlayView Create(TutorialSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            var go = new GameObject("TutorialOverlay", typeof(RectTransform));
            var view = go.AddComponent<TutorialOverlayView>();
            view.Build(settings);
            go.SetActive(false);
            return view;
        }

        private void Build(TutorialSettings source)
        {
            settings = source;
            font = settings.Font != null ? settings.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; // factor set from the screen in RefreshScale
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();

            var dim = NewRect("Dimmer", transform);
            Stretch(dim);
            var raw = dim.gameObject.AddComponent<RawImage>();
            raw.color = Color.white;
            dimmer = dim.gameObject.AddComponent<SpotlightDimmer>();
            dimmer.Configure(settings.DimmerDownscale);
            dimmer.SetBlocking(false, false);

            RectTransform sparkleRoot = NewRect("Sparkles", transform);
            Center(sparkleRoot);
            for (int i = 0; i < SparkleCount; i++)
            {
                Image s = NewImage($"Sparkle{i}", sparkleRoot, settings.SparkleSprite != null ? settings.SparkleSprite : settings.CircleSprite,
                                   new Color(1f, 0.92f, 1f, 0.95f));
                s.gameObject.SetActive(false);
                sparkles.Add(s);
            }

            marksRoot = NewRect("Marks", transform);
            Center(marksRoot);

            BuildPointer();

            message = NewText("Message", transform, settings.MessageSize, settings.MessageColor, FontStyle.Bold);
            AddShadow(message.gameObject, new Color(0f, 0f, 0f, 0.65f), new Vector2(0f, -4f));
            message.gameObject.SetActive(false);

            BuildIntro();
        }

        private void BuildPointer()
        {
            pointer = NewRect("Pointer", transform);
            Center(pointer);
            if (settings.PointerSprite != null)
            {
                Image hand = NewImage("Hand", pointer, settings.PointerSprite, Color.white);
                hand.preserveAspect = true;
                pointerArt = hand.rectTransform;
                pointerArt.sizeDelta = new Vector2(190f, 190f);
                // Fingertip near the sprite's top-left: the pointer's position is where the finger presses.
                pointerArt.pivot = new Vector2(0.3f, 0.92f);
            }
            else
            {
                // No hand art in the project: a pulsing tap marker (ripple + dot) from the built-in circle.
                pointerArt = NewRect("TapMarker", pointer);
                Center(pointerArt);
                ripple = NewImage("Ripple", pointerArt, settings.CircleSprite, new Color(1f, 1f, 1f, 0.5f));
                ripple.rectTransform.sizeDelta = new Vector2(150f, 150f);
                Image ring = NewImage("Ring", pointerArt, settings.CircleSprite, new Color(1f, 1f, 1f, 0.9f));
                ring.rectTransform.sizeDelta = new Vector2(78f, 78f);
                Image core = NewImage("Core", pointerArt, settings.CircleSprite, new Color(0.45f, 0.2f, 0.9f, 0.95f));
                core.rectTransform.sizeDelta = new Vector2(46f, 46f);
            }
            pointer.gameObject.SetActive(false);
        }

        private void BuildIntro()
        {
            RectTransform introRoot = NewRect("Intro", transform);
            Stretch(introRoot);
            introGroup = introRoot.gameObject.AddComponent<CanvasGroup>();
            introGroup.blocksRaycasts = false;
            introGroup.interactable = false;

            title = NewText("Title", introRoot, settings.TitleSize, settings.TitleColor, FontStyle.Bold);
            AddOutline(title.gameObject, settings.TitleOutline, new Vector2(6f, -6f));
            AddShadow(title.gameObject, new Color(0.18f, 0.05f, 0.4f, 0.9f), new Vector2(0f, -10f));

            subtitle = NewText("Subtitle", introRoot, settings.SubtitleSize, Color.white, FontStyle.Bold);
            AddOutline(subtitle.gameObject, settings.TitleOutline, new Vector2(3f, -3f));

            panel = NewRect("Panel", introRoot);
            Center(panel);
            Image panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.raycastTarget = false;
            Sprite sliced = SlicedPanel(settings.PanelSprite, settings.PanelBorder);
            if (sliced != null)
            {
                panelImage.sprite = sliced;
                panelImage.type = Image.Type.Sliced;
                panelImage.pixelsPerUnitMultiplier = 2.2f; // thinner rim on the 1080-wide canvas
            }
            else
            {
                panelImage.sprite = settings.RoundedSprite;
                panelImage.type = Image.Type.Sliced;
                panelImage.color = new Color(1f, 0.95f, 0.88f);
            }

            description = NewText("Description", panel, settings.DescriptionSize, settings.DescriptionColor, FontStyle.Bold);
            description.supportRichText = true;
            Stretch(description.rectTransform);
            description.rectTransform.offsetMin = new Vector2(70f, 40f);
            description.rectTransform.offsetMax = new Vector2(-70f, -40f);

            continueLabel = NewText("Continue", introRoot, settings.ContinueSize, new Color(1f, 1f, 1f, 0.85f), FontStyle.Normal);

            // Centred illustration of the mechanic (independent of the gameplay objects): glow + layered sprites.
            illustration = NewRect("Illustration", introRoot);
            Center(illustration);
            // Soft dark disc behind the art (per introduction): the dimmed board never shows through glass or around it.
            illustrationBackdrop = NewImage("Backdrop", illustration, settings.GlowSprite != null ? settings.GlowSprite : settings.CircleSprite, Color.clear);
            illustrationGlow = NewImage("Glow", illustration, settings.GlowSprite != null ? settings.GlowSprite : settings.CircleSprite, settings.GlowColor);
            illustrationLayers = NewRect("Layers", illustration);
            Center(illustrationLayers);
            illustration.SetSiblingIndex(0);
            illustration.gameObject.SetActive(false);

            RectTransform catcherRect = NewRect("DismissArea", transform);
            Stretch(catcherRect);
            Image catcherImage = catcherRect.gameObject.AddComponent<Image>();
            catcherImage.color = new Color(0f, 0f, 0f, 0f);
            catcher = catcherRect.gameObject.AddComponent<DismissCatcher>();
            catcher.Clicked += () => Dismiss(false);
            catcherRect.gameObject.SetActive(false);

            introRoot.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------ guidance

        public void ShowGuidance(GuidanceFrame frame)
        {
            if (frame == null) throw new ArgumentNullException(nameof(frame));
            bool wasVisible = IsShowingGuidance && gameObject.activeSelf;
            Activate();
            if (IsShowingIntro) EndIntro();
            IsShowingGuidance = true;

            dimmer.SetBlocking(frame.Blocking, false);
            dimmer.SetHoles(frame.Holes, settings.GuidanceDim, settings.Feather * Screen.height, Color.clear, 0f);
            SetMessage(frame.Message, frame.Holes);
            SetPointer(frame.Pointer);
            SetMarks(frame.Marks);

            if (!wasVisible) FadeGroup(1f);
        }

        public void HideGuidance()
        {
            if (!IsShowingGuidance) return;
            IsShowingGuidance = false;
            dimmer.SetBlocking(false, false);
            SetPointer(null);
            SetMarks(null);
            if (!IsShowingIntro) FadeOutAndDeactivate();
        }

        private void SetMessage(string text, IReadOnlyList<SpotlightHole> holes)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                message.gameObject.SetActive(false);
                shownMessage = null;
                return;
            }

            Vector2 size = CanvasSize;
            RectTransform rect = message.rectTransform;
            rect.sizeDelta = new Vector2(Mathf.Min(960f, size.x * 0.9f), 10f);
            message.text = text;
            float height = message.preferredHeight;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);

            float bottomLimit = -size.y * 0.5f + size.y * 0.16f;  // clear of the booster bar
            float topLimit = size.y * 0.5f - size.y * 0.12f;      // clear of the top bar
            float y;
            if (holes != null && holes.Count > 0)
            {
                GetHoleBounds(holes, out float minY, out float maxY);
                float below = minY - 80f - height * 0.5f;
                float above = maxY + 80f + height * 0.5f;
                if (below - height * 0.5f >= bottomLimit) y = below;
                else if (above + height * 0.5f <= topLimit) y = above;
                else y = bottomLimit + height * 0.5f;
            }
            else
            {
                y = -size.y * 0.2f;
            }

            bool changed = shownMessage != text || !message.gameObject.activeSelf;
            message.gameObject.SetActive(true);
            shownMessage = text;
            messageTween?.Kill();
            if (changed)
            {
                rect.anchoredPosition = new Vector2(0f, y - 24f);
                SetAlpha(message, 0f);
                messageTween = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                    .Join(DOTween.To(() => rect.anchoredPosition, p => rect.anchoredPosition = p, new Vector2(0f, y), settings.FadeDuration + 0.05f).SetEase(Ease.OutCubic))
                    .Join(DOTween.To(() => message.color.a, a => SetAlpha(message, a), settings.MessageColor.a, settings.FadeDuration));
            }
            else
            {
                rect.anchoredPosition = new Vector2(0f, y);
            }
        }

        private void SetPointer(Vector2? screen)
        {
            if (screen == null)
            {
                pointerLoop?.Kill();
                pointerLoop = null;
                pointer.gameObject.SetActive(false);
                return;
            }

            Vector2 position = ScreenToCanvas(screen.Value);
            bool wasActive = pointer.gameObject.activeSelf;
            pointer.anchoredPosition = position;
            pointer.gameObject.SetActive(true);
            if (wasActive && pointerLoop != null && pointerLoop.IsActive()) return;

            pointerLoop?.Kill();
            pointerArt.localScale = Vector3.one;
            if (settings.PointerSprite != null)
            {
                pointerArt.anchoredPosition = new Vector2(40f, -40f);
                pointerLoop = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                    .Append(DOTween.To(() => pointerArt.anchoredPosition, p => pointerArt.anchoredPosition = p, Vector2.zero, 0.35f).SetEase(Ease.OutCubic))
                    .Join(pointerArt.DOScale(0.9f, 0.35f).SetEase(Ease.OutCubic))
                    .AppendInterval(0.15f)
                    .Append(DOTween.To(() => pointerArt.anchoredPosition, p => pointerArt.anchoredPosition = p, new Vector2(40f, -40f), 0.4f).SetEase(Ease.InOutSine))
                    .Join(pointerArt.DOScale(1f, 0.4f))
                    .AppendInterval(0.2f)
                    .SetLoops(-1);
            }
            else
            {
                ripple.rectTransform.localScale = Vector3.one * 0.5f;
                SetAlpha(ripple, 0.6f);
                pointerLoop = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                    .Append(ripple.rectTransform.DOScale(1.35f, 0.9f).SetEase(Ease.OutCubic))
                    .Join(DOTween.To(() => ripple.color.a, a => SetAlpha(ripple, a), 0f, 0.9f))
                    .Insert(0f, pointerArt.DOScale(0.86f, 0.18f).SetEase(Ease.OutQuad))
                    .Insert(0.18f, pointerArt.DOScale(1f, 0.3f).SetEase(Ease.OutBack))
                    .AppendInterval(0.25f)
                    .OnStepComplete(() =>
                    {
                        ripple.rectTransform.localScale = Vector3.one * 0.5f;
                        SetAlpha(ripple, 0.6f);
                    })
                    .SetLoops(-1);
            }
        }

        private void SetMarks(IReadOnlyList<HintMark> marks)
        {
            int legal = 0, illegal = 0;
            if (marks != null)
            {
                foreach (HintMark mark in marks)
                {
                    List<RectTransform> pool = mark.Legal ? legalMarks : illegalMarks;
                    int index = mark.Legal ? legal++ : illegal++;
                    while (pool.Count <= index) pool.Add(mark.Legal ? BuildLegalMark() : BuildIllegalMark());

                    RectTransform rect = pool[index];
                    rect.anchoredPosition = ScreenToCanvas(mark.Screen);
                    float targetScale = mark.SizePixels / scale / 100f;
                    if (!rect.gameObject.activeSelf)
                    {
                        rect.gameObject.SetActive(true);
                        rect.localScale = Vector3.zero;
                        rect.DOKill();
                        rect.DOScale(targetScale, settings.PopDuration * 0.7f).SetEase(Ease.OutBack).SetDelay(index * 0.04f)
                            .SetUpdate(true).SetLink(rect.gameObject);
                    }
                    else if (!DOTween.IsTweening(rect))
                    {
                        rect.localScale = Vector3.one * targetScale;
                    }
                }
            }
            HideFrom(legalMarks, legal);
            HideFrom(illegalMarks, illegal);
        }

        private static void HideFrom(List<RectTransform> pool, int start)
        {
            for (int i = start; i < pool.Count; i++)
            {
                pool[i].DOKill();
                pool[i].gameObject.SetActive(false);
            }
        }

        // 100 × 100 units at scale 1; scaled to the requested size.
        private RectTransform BuildLegalMark()
        {
            RectTransform root = NewRect("Check", marksRoot);
            Center(root);
            root.sizeDelta = new Vector2(100f, 100f);
            if (settings.ValidSprite != null)
            {
                Image art = NewImage("Art", root, settings.ValidSprite, Color.white);
                art.preserveAspect = true;
                art.rectTransform.sizeDelta = new Vector2(100f, 100f);
            }
            else
            {
                Image disc = NewImage("Disc", root, settings.CircleSprite, settings.ValidColor);
                disc.rectTransform.sizeDelta = new Vector2(100f, 100f);
                AddShadow(disc.gameObject, new Color(0f, 0.25f, 0f, 0.6f), new Vector2(0f, -5f));
                // Check from two rounded strokes: A → B → C.
                AddStroke(root, new Vector2(-24f, 2f), new Vector2(-7f, -16f), 15f);
                AddStroke(root, new Vector2(-7f, -16f), new Vector2(25f, 19f), 15f);
            }
            root.gameObject.SetActive(false);
            return root;
        }

        private RectTransform BuildIllegalMark()
        {
            RectTransform root = NewRect("Cross", marksRoot);
            Center(root);
            root.sizeDelta = new Vector2(100f, 100f);
            if (settings.InvalidSprite != null)
            {
                Image art = NewImage("Art", root, settings.InvalidSprite, Color.white);
                art.preserveAspect = true;
                art.rectTransform.sizeDelta = new Vector2(100f, 100f);
            }
            else
            {
                Image disc = NewImage("Disc", root, settings.CircleSprite, new Color(0.9f, 0.2f, 0.22f));
                disc.rectTransform.sizeDelta = new Vector2(100f, 100f);
                AddStroke(root, new Vector2(-20f, -20f), new Vector2(20f, 20f), 15f);
                AddStroke(root, new Vector2(-20f, 20f), new Vector2(20f, -20f), 15f);
            }
            root.gameObject.SetActive(false);
            return root;
        }

        private void AddStroke(RectTransform parent, Vector2 from, Vector2 to, float thickness)
        {
            Image stroke = NewImage("Stroke", parent, settings.RoundedSprite, Color.white);
            stroke.type = Image.Type.Sliced;
            Vector2 delta = to - from;
            RectTransform rect = stroke.rectTransform;
            rect.anchoredPosition = (from + to) * 0.5f;
            rect.sizeDelta = new Vector2(delta.magnitude + thickness, thickness);
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        // ------------------------------------------------------------ blocker introduction

        /// <summary>
        /// Shows an introduction over the real blocker (spotlight <paramref name="holes"/>, screen pixels). Blocks every
        /// tap until the player dismisses it; <paramref name="onDismissed"/> runs once, on that tap.
        /// </summary>
        public void ShowIntro(string titleText, string subtitleText, string descriptionText, IReadOnlyList<SpotlightHole> holes, Action onDismissed)
        {
            Activate();
            KillIntroTweens();
            IsShowingGuidance = false;
            IsShowingIntro = true;
            pendingDismiss = onDismissed;
            introShownAt = Time.unscaledTime;
            SetPointer(null);
            SetMarks(null);
            message.gameObject.SetActive(false);
            shownMessage = null;

            dimmer.SetBlocking(false, true);
            var targets = new List<SpotlightHole>(holes ?? Array.Empty<SpotlightHole>());
            float feather = settings.Feather * Screen.height;
            float glowWidth = settings.IntroGlowWidth * Screen.height;
            dimmer.SetHoles(Scaled(targets, 0.6f), settings.IntroDim, feather, settings.IntroGlow, glowWidth);

            title.text = titleText;
            subtitle.text = subtitleText;
            subtitle.gameObject.SetActive(!string.IsNullOrWhiteSpace(subtitleText));
            description.text = descriptionText;
            continueLabel.text = settings.ContinueText;
            illustration.gameObject.SetActive(false);
            LayoutIntro(targets);

            introGroup.gameObject.SetActive(true);
            introGroup.alpha = 1f;
            catcher.gameObject.SetActive(true);
            catcher.transform.SetAsLastSibling();

            // Choreography: dim in, spotlight pops open, title pops, subtitle and card slide in, then the continue hint.
            group.alpha = 0f;
            float fade = settings.FadeDuration, pop = settings.PopDuration;
            RectTransform titleRect = title.rectTransform, subtitleRect = subtitle.rectTransform;
            Vector2 subtitleTo = subtitleRect.anchoredPosition, panelTo = panel.anchoredPosition;
            titleRect.localScale = Vector3.one * 0.4f;
            SetAlpha(title, 0f);
            SetAlpha(subtitle, 0f);
            SetAlpha(continueLabel, 0f);
            subtitleRect.anchoredPosition = subtitleTo + new Vector2(0f, -30f);
            panel.anchoredPosition = panelTo + new Vector2(0f, -90f);
            panel.localScale = Vector3.one * 0.92f;
            if (!panel.TryGetComponent(out CanvasGroup panelGroup)) panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
            panelGroup.alpha = 0f;
            panelGroup.blocksRaycasts = false;

            float popAmount = 0.6f;
            introSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(DOTween.To(() => group.alpha, a => group.alpha = a, 1f, fade))
                .Insert(fade * 0.4f, DOTween.To(() => popAmount, v =>
                {
                    popAmount = v;
                    dimmer.SetHoles(Scaled(targets, v), settings.IntroDim, feather, settings.IntroGlow, glowWidth);
                }, 1f, pop).SetEase(Ease.OutBack))
                .Insert(fade * 0.6f, titleRect.DOScale(1f, pop).SetEase(Ease.OutBack, 1.8f))
                .Insert(fade * 0.6f, DOTween.To(() => title.color.a, a => SetAlpha(title, a), settings.TitleColor.a, fade))
                .Insert(fade + 0.08f, DOTween.To(() => subtitleRect.anchoredPosition, p => subtitleRect.anchoredPosition = p, subtitleTo, fade + 0.1f).SetEase(Ease.OutCubic))
                .Insert(fade + 0.08f, DOTween.To(() => subtitle.color.a, a => SetAlpha(subtitle, a), 1f, fade))
                .Insert(fade + 0.16f, DOTween.To(() => panel.anchoredPosition, p => panel.anchoredPosition = p, panelTo, pop).SetEase(Ease.OutBack, 1.2f))
                .Insert(fade + 0.16f, panel.DOScale(1f, pop).SetEase(Ease.OutBack))
                .Insert(fade + 0.16f, DOTween.To(() => panelGroup.alpha, a => panelGroup.alpha = a, 1f, fade))
                .Insert(Mathf.Max(settings.MinIntroDisplay, fade + pop), DOTween.To(() => continueLabel.color.a, a => SetAlpha(continueLabel, a), 0.85f, fade))
                .OnComplete(StartIntroLoops);

            StartSparkles(targets);
        }

        /// <summary>
        /// The player tapped to continue. Ignored until the minimum display time has passed, unless <paramref name="force"/>
        /// (tests and tools).
        /// </summary>
        public void Dismiss(bool force)
        {
            if (!IsShowingIntro) return;
            if (!force && Time.unscaledTime - introShownAt < settings.MinIntroDisplay) return;

            Action callback = pendingDismiss;
            pendingDismiss = null;
            EndIntro();
            if (!IsShowingGuidance) FadeOutAndDeactivate();
            callback?.Invoke();
        }

        private void EndIntro()
        {
            IsShowingIntro = false;
            pendingDismiss = null;
            catcher.gameObject.SetActive(false);
            dimmer.SetBlocking(false, false);
            KillIntroTweens();
            foreach (Image s in sparkles) s.gameObject.SetActive(false);
            illustration.gameObject.SetActive(false);
            introGroup.gameObject.SetActive(false);
        }

        private void StartIntroLoops()
        {
            if (!IsShowingIntro) return;
            loops.Add(title.rectTransform.DOScale(1.04f, 0.9f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject));
            loops.Add(DOTween.To(() => continueLabel.color.a, a => SetAlpha(continueLabel, a), 0.35f, 0.8f)
                .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject));
        }

        /// <summary>The introduction's illustration is showing (centred presentation).</summary>
        public bool IsShowingIllustration => IsShowingIntro && illustration.gameObject.activeSelf;

        /// <summary>Number of sprites in the current illustration (tests).</summary>
        public int IllustrationLayerCount => illustrationLayers.childCount;

        /// <summary>The sprites of the current illustration, back to front (tests).</summary>
        public List<Sprite> IllustrationSprites()
        {
            var result = new List<Sprite>();
            foreach (Transform child in illustrationLayers)
                if (child.TryGetComponent(out Image image)) result.Add(image.sprite);
            return result;
        }

        /// <summary>Canvas rect of each illustration layer's visible art (tests).</summary>
        public List<Rect> IllustrationVisibleRects { get; } = new List<Rect>();

        /// <summary>
        /// Introduction with a large centred illustration (reference layout): the whole game dims, title and "New item
        /// unlocked!" at the top, the illustration in the middle with a soft glow and sparkles, the explanation in the panel
        /// below. Blocks every tap until dismissed; <paramref name="onDismissed"/> runs once, on that tap.
        /// </summary>
        public void ShowIntroCard(string titleText, string subtitleText, string descriptionText,
                                  IReadOnlyList<TutorialSettings.VisualLayer> layers, Action onDismissed, float backdrop = 0f)
        {
            Activate();
            KillIntroTweens();
            IsShowingGuidance = false;
            IsShowingIntro = true;
            pendingDismiss = onDismissed;
            introShownAt = Time.unscaledTime;
            SetPointer(null);
            SetMarks(null);
            message.gameObject.SetActive(false);
            shownMessage = null;

            dimmer.SetBlocking(false, true);
            dimmer.SetHoles(Array.Empty<SpotlightHole>(), settings.IntroDim, 0f, Color.clear, 0f);

            title.text = titleText;
            subtitle.text = subtitleText;
            subtitle.gameObject.SetActive(!string.IsNullOrWhiteSpace(subtitleText));
            description.text = descriptionText;
            continueLabel.text = settings.ContinueText;

            // Fixed vertical rhythm of the reference, inside the safe area.
            Vector2 size = CanvasSize;
            float safeTop = ScreenToCanvas(new Vector2(0f, Screen.safeArea.yMax)).y;
            float box = Mathf.Min(size.x * 0.6f, size.y * 0.3f);
            float titleY = Mathf.Min(size.y * 0.27f, safeTop - settings.TitleSize);
            float width = Mathf.Min(980f, size.x * 0.92f);
            title.rectTransform.sizeDelta = new Vector2(width, settings.TitleSize * 1.4f);
            title.rectTransform.anchoredPosition = new Vector2(0f, titleY);
            subtitle.rectTransform.sizeDelta = new Vector2(width, settings.SubtitleSize * 1.5f);
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, titleY - settings.TitleSize * 0.95f);
            illustration.anchoredPosition = new Vector2(0f, -size.y * 0.01f);
            illustration.sizeDelta = new Vector2(box, box);
            illustrationGlow.rectTransform.sizeDelta = new Vector2(box * 1.45f, box * 1.45f);
            float backdropSize = box * settings.BackdropSize;
            illustrationBackdrop.rectTransform.sizeDelta = new Vector2(backdropSize, backdropSize);
            illustrationBackdrop.gameObject.SetActive(backdrop > 0f);

            float panelW = Mathf.Min(920f, size.x * 0.86f);
            float textW = panelW - 140f;
            var textSettings = description.GetGenerationSettings(new Vector2(textW, 0f));
            float descH = description.cachedTextGeneratorForLayout.GetPreferredHeight(description.text, textSettings) / description.pixelsPerUnit;
            float panelH = Mathf.Max(230f, descH + 90f);
            panel.sizeDelta = new Vector2(panelW, panelH);
            panel.anchoredPosition = new Vector2(0f, -size.y * 0.31f);
            continueLabel.rectTransform.sizeDelta = new Vector2(width, settings.ContinueSize * 1.6f);
            continueLabel.rectTransform.anchoredPosition = new Vector2(0f, panel.anchoredPosition.y - panelH * 0.5f - 50f);

            for (int i = illustrationLayers.childCount - 1; i >= 0; i--) Destroy(illustrationLayers.GetChild(i).gameObject);
            illustrationLayers.DetachChildren();
            IllustrationVisibleRects.Clear();
            if (layers != null)
            {
                foreach (TutorialSettings.VisualLayer layer in layers)
                {
                    if (layer == null || layer.sprite == null) continue;
                    Image image = NewImage(layer.sprite.name, illustrationLayers, layer.sprite, layer.tint);
                    image.preserveAspect = true;
                    // Center and height describe the visible part of the sprite (transparent padding excluded): the
                    // whole sprite is drawn, sized and shifted so that part lands where the layer says.
                    Rect visible = layer.VisibleRect;
                    float visibleH = box * layer.height;
                    float h = visibleH / visible.height;
                    float aspect = layer.sprite.rect.width / Mathf.Max(1f, layer.sprite.rect.height);
                    var artSize = new Vector2(h * aspect, h);
                    Vector2 target = new Vector2((layer.center.x - 0.5f) * box, (layer.center.y - 0.5f) * box);
                    Vector2 visibleCenter = new Vector2((visible.center.x - 0.5f) * artSize.x, (visible.center.y - 0.5f) * artSize.y);
                    image.rectTransform.sizeDelta = artSize;
                    image.rectTransform.anchoredPosition = target - visibleCenter;
                    var visibleSize = new Vector2(artSize.x * visible.width, artSize.y * visible.height);
                    IllustrationVisibleRects.Add(new Rect(target - visibleSize * 0.5f, visibleSize));
                }
            }
            illustration.gameObject.SetActive(true);

            introGroup.gameObject.SetActive(true);
            introGroup.alpha = 1f;
            catcher.gameObject.SetActive(true);
            catcher.transform.SetAsLastSibling();

            group.alpha = 0f;
            float fade = settings.FadeDuration, pop = settings.PopDuration;
            RectTransform titleRect = title.rectTransform, subtitleRect = subtitle.rectTransform;
            Vector2 subtitleTo = subtitleRect.anchoredPosition, panelTo = panel.anchoredPosition;
            titleRect.localScale = Vector3.one * 0.4f;
            SetAlpha(title, 0f);
            SetAlpha(subtitle, 0f);
            SetAlpha(continueLabel, 0f);
            subtitleRect.anchoredPosition = subtitleTo + new Vector2(0f, -30f);
            panel.anchoredPosition = panelTo + new Vector2(0f, -90f);
            panel.localScale = Vector3.one * 0.92f;
            if (!panel.TryGetComponent(out CanvasGroup panelGroup)) panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
            panelGroup.alpha = 0f;
            panelGroup.blocksRaycasts = false;
            illustration.localScale = Vector3.one * 0.3f;
            Color glowTo = settings.GlowColor;
            SetAlpha(illustrationGlow, 0f);
            Color backdropTo = settings.BackdropColor;
            backdropTo.a *= Mathf.Clamp01(backdrop);
            illustrationBackdrop.color = new Color(backdropTo.r, backdropTo.g, backdropTo.b, 0f);

            introSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(DOTween.To(() => group.alpha, a => group.alpha = a, 1f, fade))
                .Insert(fade * 0.5f, illustration.DOScale(1f, pop * 1.2f).SetEase(Ease.OutBack, 1.6f))
                .Insert(fade * 0.5f, DOTween.To(() => illustrationGlow.color.a, a => SetAlpha(illustrationGlow, a), glowTo.a, pop))
                .Insert(fade * 0.3f, DOTween.To(() => illustrationBackdrop.color.a, a => SetAlpha(illustrationBackdrop, a), backdropTo.a, fade))
                .Insert(fade * 0.6f, titleRect.DOScale(1f, pop).SetEase(Ease.OutBack, 1.8f))
                .Insert(fade * 0.6f, DOTween.To(() => title.color.a, a => SetAlpha(title, a), settings.TitleColor.a, fade))
                .Insert(fade + 0.08f, DOTween.To(() => subtitleRect.anchoredPosition, p => subtitleRect.anchoredPosition = p, subtitleTo, fade + 0.1f).SetEase(Ease.OutCubic))
                .Insert(fade + 0.08f, DOTween.To(() => subtitle.color.a, a => SetAlpha(subtitle, a), 1f, fade))
                .Insert(fade + 0.16f, DOTween.To(() => panel.anchoredPosition, p => panel.anchoredPosition = p, panelTo, pop).SetEase(Ease.OutBack, 1.2f))
                .Insert(fade + 0.16f, panel.DOScale(1f, pop).SetEase(Ease.OutBack))
                .Insert(fade + 0.16f, DOTween.To(() => panelGroup.alpha, a => panelGroup.alpha = a, 1f, fade))
                .Insert(Mathf.Max(settings.MinIntroDisplay, fade + pop), DOTween.To(() => continueLabel.color.a, a => SetAlpha(continueLabel, a), 0.85f, fade))
                .OnComplete(() =>
                {
                    StartIntroLoops();
                    if (!IsShowingIntro) return;
                    float baseY = illustration.anchoredPosition.y;
                    loops.Add(DOTween.To(() => illustration.anchoredPosition.y, y => illustration.anchoredPosition = new Vector2(0f, y), baseY + 14f, 1.4f)
                        .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject));
                    loops.Add(illustrationGlow.rectTransform.DOScale(1.08f, 1.1f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject));
                });

            StartSparklesAround(illustration.anchoredPosition, new Vector2(box, box) * 0.62f);
        }

        private void StartSparkles(IReadOnlyList<SpotlightHole> holes)
        {
            if (holes.Count == 0) return;
            GetHoleBoundsCanvas(holes, out Vector2 min, out Vector2 max);
            StartSparklesAround((min + max) * 0.5f, (max - min) * 0.5f + new Vector2(50f, 50f));
        }

        private void StartSparklesAround(Vector2 center, Vector2 radius)
        {
            for (int i = 0; i < sparkles.Count; i++)
            {
                Image s = sparkles[i];
                RectTransform rect = s.rectTransform;
                float angle = (i / (float)sparkles.Count) * Mathf.PI * 2f + 0.4f;
                rect.anchoredPosition = center + new Vector2(Mathf.Cos(angle) * radius.x, Mathf.Sin(angle) * radius.y);
                float size = 46f + (i % 3) * 14f;
                rect.sizeDelta = new Vector2(size, size);
                rect.localScale = Vector3.zero;
                rect.localRotation = Quaternion.identity;
                s.gameObject.SetActive(true);
                float delay = settings.FadeDuration + i * 0.13f;
                loops.Add(DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                    .AppendInterval(delay)
                    .Append(rect.DOScale(1f, 0.35f).SetEase(Ease.OutBack))
                    .Join(rect.DOLocalRotate(new Vector3(0f, 0f, 90f), 0.7f, RotateMode.FastBeyond360).SetEase(Ease.Linear))
                    .Append(rect.DOScale(0f, 0.35f).SetEase(Ease.InQuad))
                    .AppendInterval(0.35f)
                    .SetLoops(-1));
            }
        }

        // Title block above / card below the highlighted blocker when there is room, otherwise both on the free side.
        private void LayoutIntro(IReadOnlyList<SpotlightHole> holes)
        {
            Vector2 size = CanvasSize;
            Rect safe = Screen.safeArea;
            float safeTop = ScreenToCanvas(new Vector2(0f, safe.yMax)).y;
            float safeBottom = ScreenToCanvas(new Vector2(0f, safe.yMin)).y;
            float topLimit = safeTop - size.y * 0.05f;
            float bottomLimit = safeBottom + size.y * 0.05f;

            float width = Mathf.Min(980f, size.x * 0.92f);
            title.rectTransform.sizeDelta = new Vector2(width, 10f);
            float titleH = title.preferredHeight;
            title.rectTransform.sizeDelta = new Vector2(width, titleH);
            subtitle.rectTransform.sizeDelta = new Vector2(width, 10f);
            float subtitleH = subtitle.gameObject.activeSelf ? subtitle.preferredHeight : 0f;
            subtitle.rectTransform.sizeDelta = new Vector2(width, subtitleH);
            float titleBlock = titleH + (subtitleH > 0f ? subtitleH + 16f : 0f);

            float panelW = Mathf.Min(920f, size.x * 0.86f);
            panel.sizeDelta = new Vector2(panelW, 10f);
            description.rectTransform.offsetMin = new Vector2(70f, 40f);
            description.rectTransform.offsetMax = new Vector2(-70f, -40f);
            float textW = panelW - 140f;
            var textSettings = description.GetGenerationSettings(new Vector2(textW, 0f));
            float descH = description.cachedTextGeneratorForLayout.GetPreferredHeight(description.text, textSettings) / description.pixelsPerUnit;
            float panelH = Mathf.Max(230f, descH + 90f);
            panel.sizeDelta = new Vector2(panelW, panelH);
            continueLabel.rectTransform.sizeDelta = new Vector2(width, settings.ContinueSize * 1.6f);
            float cardBlock = panelH + 24f + continueLabel.rectTransform.sizeDelta.y;

            float unionTop = 0f, unionBottom = 0f;
            bool hasTarget = holes.Count > 0;
            if (hasTarget) GetHoleBounds(holes, out unionBottom, out unionTop);
            const float gap = 46f;
            float above = hasTarget ? topLimit - (unionTop + gap) : 0f;
            float below = hasTarget ? (unionBottom - gap) - bottomLimit : 0f;

            float titleCenter, cardTop;
            if (hasTarget && above >= titleBlock && below >= cardBlock)
            {
                titleCenter = Mathf.Min(topLimit - titleBlock * 0.5f, unionTop + gap + Mathf.Max(titleBlock * 0.5f, above * 0.5f));
                cardTop = Mathf.Max(bottomLimit + cardBlock, unionBottom - gap - Mathf.Max(0f, (below - cardBlock) * 0.35f));
            }
            else if (hasTarget && below >= titleBlock + cardBlock + gap)
            {
                titleCenter = unionBottom - gap - titleBlock * 0.5f;
                cardTop = titleCenter - titleBlock * 0.5f - gap;
            }
            else if (hasTarget && above >= titleBlock + cardBlock + gap)
            {
                cardTop = unionTop + gap + cardBlock;
                titleCenter = cardTop + gap + titleBlock * 0.5f;
            }
            else
            {
                titleCenter = topLimit - titleBlock * 0.5f;
                cardTop = bottomLimit + cardBlock;
            }

            title.rectTransform.anchoredPosition = new Vector2(0f, titleCenter + titleBlock * 0.5f - titleH * 0.5f);
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, titleCenter - titleBlock * 0.5f + subtitleH * 0.5f);
            panel.anchoredPosition = new Vector2(0f, cardTop - panelH * 0.5f);
            continueLabel.rectTransform.anchoredPosition = new Vector2(0f, cardTop - panelH - 24f - continueLabel.rectTransform.sizeDelta.y * 0.5f);
        }

        // ------------------------------------------------------------ visibility

        /// <summary>Hides everything at once (level end, restart of the flow, scene change). Leaves nothing blocking.</summary>
        public void HideAll()
        {
            IsShowingGuidance = false;
            if (IsShowingIntro) EndIntro();
            pendingDismiss = null;
            dimmer.SetBlocking(false, false);
            SetPointer(null);
            SetMarks(null);
            messageTween?.Kill();
            groupTween?.Kill();
            message.gameObject.SetActive(false);
            shownMessage = null;
            gameObject.SetActive(false);
        }

        private void Activate()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            RefreshScale();
        }

        private void FadeGroup(float to)
        {
            groupTween?.Kill();
            group.alpha = to > 0f ? 0f : group.alpha;
            groupTween = DOTween.To(() => group.alpha, a => group.alpha = a, to, settings.FadeDuration).SetUpdate(true).SetLink(gameObject);
        }

        private void FadeOutAndDeactivate()
        {
            groupTween?.Kill();
            message.gameObject.SetActive(false);
            shownMessage = null;
            groupTween = DOTween.To(() => group.alpha, a => group.alpha = a, 0f, settings.FadeDuration * 0.8f)
                .SetUpdate(true).SetLink(gameObject)
                .OnComplete(() =>
                {
                    if (!IsShowingGuidance && !IsShowingIntro) gameObject.SetActive(false);
                });
        }

        private void KillIntroTweens()
        {
            introSequence?.Kill();
            introSequence = null;
            foreach (Tween t in loops) t?.Kill();
            loops.Clear();
            if (title != null) title.rectTransform.localScale = Vector3.one;
            if (illustration != null) illustration.localScale = Vector3.one;
        }

        private void OnDestroy()
        {
            groupTween?.Kill();
            messageTween?.Kill();
            pointerLoop?.Kill();
            KillIntroTweens();
        }

        // ------------------------------------------------------------ coordinates

        // Same factor a 1080 × 1920 Scale With Screen Size scaler (match 0.5) would use, computed directly so positions
        // are right on the first frame.
        private void RefreshScale()
        {
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            float logW = Mathf.Log(w / ReferenceWidth, 2f), logH = Mathf.Log(h / ReferenceHeight, 2f);
            scale = Mathf.Pow(2f, Mathf.Lerp(logW, logH, 0.5f));
            scaler.scaleFactor = scale;
            canvas.scaleFactor = scale;
        }

        private Vector2 CanvasSize => new Vector2(Screen.width, Screen.height) / scale;

        /// <summary>Screen pixels (origin bottom-left) to canvas units around the centre.</summary>
        public Vector2 ScreenToCanvas(Vector2 screen) => (screen - new Vector2(Screen.width, Screen.height) * 0.5f) / scale;

        private void GetHoleBounds(IReadOnlyList<SpotlightHole> holes, out float minY, out float maxY)
        {
            GetHoleBoundsCanvas(holes, out Vector2 min, out Vector2 max);
            minY = min.y;
            maxY = max.y;
        }

        private void GetHoleBoundsCanvas(IReadOnlyList<SpotlightHole> holes, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            foreach (SpotlightHole h in holes)
            {
                min = Vector2.Min(min, ScreenToCanvas(new Vector2(h.MinX, h.MinY)));
                max = Vector2.Max(max, ScreenToCanvas(new Vector2(h.MaxX, h.MaxY)));
            }
        }

        private static List<SpotlightHole> Scaled(List<SpotlightHole> holes, float factor)
        {
            var result = new List<SpotlightHole>(holes.Count);
            foreach (SpotlightHole h in holes) result.Add(h.Scaled(Mathf.Max(0.01f, factor)));
            return result;
        }

        // ------------------------------------------------------------ UI helpers

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Center(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            RectTransform rect = NewRect(name, parent);
            Center(rect);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text NewText(string name, Transform parent, int size, Color color, FontStyle style)
        {
            RectTransform rect = NewRect(name, parent);
            Center(rect);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.supportRichText = true;
            return text;
        }

        private static void AddOutline(GameObject go, Color color, Vector2 distance)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = distance;
        }

        private static void AddShadow(GameObject go, Color color, Vector2 distance)
        {
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = distance;
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color c = graphic.color;
            c.a = alpha;
            graphic.color = c;
        }

        private static int CountActive(List<RectTransform> pool)
        {
            int n = 0;
            foreach (RectTransform r in pool) if (r.gameObject.activeSelf) n++;
            return n;
        }

        // The project's panel art has no slice border in its import settings; slice it here instead of changing the asset.
        private static Sprite SlicedPanel(Sprite source, float border)
        {
            if (source == null) return null;
            Rect rect = source.rect;
            float b = Mathf.Min(border, rect.width * 0.45f, rect.height * 0.45f);
            Sprite sliced = Sprite.Create(source.texture, rect, new Vector2(0.5f, 0.5f), source.pixelsPerUnit, 0,
                                          SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sliced.name = source.name + " (sliced)";
            return sliced;
        }

        /// <summary>Full-screen tap catcher of an introduction.</summary>
        private sealed class DismissCatcher : MonoBehaviour, IPointerClickHandler
        {
            public event Action Clicked;
            public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
        }
    }
}
