using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The curtain in front of one Curtain Bottle (<see cref="Curtain"/>). Never decides anything: whether the bottle is
    /// covered is the model's (<see cref="Board.IsCovered"/>); this shows it.
    ///
    /// Covered: the curtain shows its first frame in front of the bottle, and the bottle and its balls are not drawn at
    /// all (their renderers are forced off), so nothing can show through or around the curtain whatever its shape.
    /// Opening (<see cref="PlayOpen"/>): the bottle and balls are drawn again behind the still-closed first frame (which
    /// covers the bottle completely), the frames play in order so the curtain gathers upward and uncovers them, then the
    /// last frame alone rises while fading out, and the curtain is hidden. The bottle then renders as any bottle.
    ///
    /// Attached to its bottle's view (parented to it, so it follows every move and board rescale); the frames' pivot is
    /// the bottle's bottom-center on the curtain canvas, so the curtain only needs a uniform scale (bottle width).
    ///
    /// Hierarchy (CurtainBottle prefab, built by Tools ▸ Ball Sort ▸ Rebuild Curtain Bottle):
    ///   CurtainBottle - this; at the bottle's visible bottom-center, scaled from the bottle's width
    ///   └─ Curtain    - SpriteRenderer showing the frames; moves up and fades at the end of the opening
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CurtainBottleView : MonoBehaviour
    {
        [SerializeField] private CurtainSettings settings;
        [SerializeField] private SpriteRenderer curtain;

        private readonly List<Renderer> hidden = new List<Renderer>();
        private Sprite[] frames;
        private Func<Ball, BallView> ballViews;
        private Sequence opening;

        public Curtain Model { get; private set; }
        public BottleView Host { get; private set; }
        public SpriteRenderer Curtain => curtain;
        public CurtainSettings Settings => settings;

        /// <summary>The curtain shows closed (first frame, bottle hidden); false once its opening has begun.</summary>
        public bool ShowsClosed { get; private set; }

        public bool IsOpening => opening != null && opening.IsActive();

        /// <summary>The bottle and its balls are not drawn (behind a closed curtain).</summary>
        public bool HidesBottle => hidden.Count > 0;

        /// <summary>Index of the frame shown now.</summary>
        public int FrameIndex { get; private set; }

        public IReadOnlyList<Sprite> Frames => frames;

        /// <summary>Fires each time a new frame is shown (index), for the opening's checks.</summary>
        public event Action<int> FrameShown;

        private void OnDestroy()
        {
            KillOpening();
            if (Host != null) Host.Configured -= Fit;
        }

        /// <summary>
        /// Puts this curtain in front of <paramref name="host"/> (the curtain's bottle) and shows the model. Balls are
        /// resolved with <paramref name="ballViewLookup"/> (the board's).
        /// </summary>
        public void Bind(Curtain model, BottleView host, Func<Ball, BallView> ballViewLookup)
        {
            Model = model ?? throw new ArgumentNullException(nameof(model));
            Host = host ? host : throw new ArgumentNullException(nameof(host));
            ballViews = ballViewLookup ?? throw new ArgumentNullException(nameof(ballViewLookup));
            if (settings == null || curtain == null || !settings.TryGetFrames(model.TargetColorId, out frames))
            {
                Debug.LogError($"{name}: no curtain artwork for color '{model.TargetColorId}'. Run Tools ▸ Ball Sort ▸ Rebuild Curtain Bottle.", this);
                frames = curtain != null && curtain.sprite != null ? new[] { curtain.sprite } : new Sprite[0];
            }

            transform.SetParent(host.transform, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            if (settings != null) curtain.sortingOrder = settings.SortingOrder;
            Fit(host);
            host.Configured += Fit;
            SnapToModel();
        }

        // One uniform scale: the bottle's width on the curtain canvas becomes the bottle's width.
        private void Fit(BottleView host)
        {
            float canvasWidth = settings != null ? settings.BottleWidthPixels / settings.PixelsPerUnit : 1f;
            float scale = host.Width / canvasWidth;
            transform.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>Shows the model at once (level load, restart, resync): closed and hiding the bottle, or gone.</summary>
        public void SnapToModel()
        {
            KillOpening();
            ShowFrame(0);
            curtain.transform.localPosition = Vector3.zero;
            SetAlpha(1f);
            bool covered = !Model.IsOpen;
            ShowsClosed = covered;
            curtain.gameObject.SetActive(covered);
            HideBottle(covered);
        }

        /// <summary>
        /// Opens the curtain: the bottle appears behind the closed first frame, the frames play in order, then the last
        /// frame rises while fading out and the curtain is hidden. <paramref name="done"/> fires once it is gone; never
        /// after a resync (<see cref="SnapToModel"/>).
        /// </summary>
        public void PlayOpen(Action done)
        {
            KillOpening();
            ShowsClosed = false;
            HideBottle(false); // behind the first frame, which still covers it completely
            if (settings == null || frames.Length == 0)
            {
                curtain.gameObject.SetActive(false);
                done?.Invoke();
                return;
            }

            curtain.gameObject.SetActive(true);
            ShowFrame(0);
            curtain.transform.localPosition = Vector3.zero;
            SetAlpha(1f);

            Sequence seq = DOTween.Sequence();
            for (int i = 1; i < frames.Length; i++)
            {
                int frame = i;
                seq.AppendInterval(settings.FrameDuration);
                seq.AppendCallback(() => ShowFrame(frame));
            }
            // Only the last frame moves and fades: it rises from where the sequence left it, fading as it goes.
            seq.AppendInterval(settings.FrameDuration + settings.RiseDelay);
            float rise = settings.RiseDistance * settings.BottleWidthPixels / settings.PixelsPerUnit; // bottle widths, curtain-local
            float riseStart = seq.Duration(false);
            seq.Append(curtain.transform.DOLocalMoveY(rise, settings.RiseDuration).SetEase(settings.RiseEase));
            seq.Insert(riseStart, DOTween.To(() => curtain.color.a, SetAlpha, 0f, settings.FadeDuration).SetEase(settings.FadeEase));
            opening = seq.SetLink(gameObject).OnComplete(() =>
            {
                opening = null;
                curtain.gameObject.SetActive(false);
                done?.Invoke();
            });
        }

        private void ShowFrame(int index)
        {
            if (frames == null || frames.Length == 0) return;
            FrameIndex = Mathf.Clamp(index, 0, frames.Length - 1);
            curtain.sprite = frames[FrameIndex];
            FrameShown?.Invoke(FrameIndex);
        }

        private void SetAlpha(float alpha)
        {
            Color c = curtain.color;
            c.a = alpha;
            curtain.color = c;
        }

        // Covered: the bottle's own renderers (glass, cap, light) and its balls' are forced off; never the curtain's.
        // forceRenderingOff leaves every other visibility switch (Mystery Ball, Magazine, completion) untouched.
        private void HideBottle(bool hide)
        {
            foreach (Renderer r in hidden)
                if (r != null) r.forceRenderingOff = false;
            hidden.Clear();
            if (!hide || Host == null) return;

            foreach (Renderer r in Host.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.transform.IsChildOf(transform)) hidden.Add(r);
            }
            Bottle bottle = Model.Bottle;
            for (int i = 0; i < bottle.Count; i++)
            {
                BallView ball = ballViews(bottle.GetBall(i));
                if (ball != null) hidden.AddRange(ball.GetComponentsInChildren<Renderer>(true));
            }
            foreach (Renderer r in hidden) r.forceRenderingOff = true;
        }

        private void KillOpening()
        {
            if (opening == null) return;
            opening.Kill();
            opening = null;
        }
    }
}
