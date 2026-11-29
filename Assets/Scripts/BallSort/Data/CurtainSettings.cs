using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Look and feel of Curtain Bottles: one opening sequence per curtain color (the frames in Assets/Sprites/PERDELER,
    /// assigned by Tools ▸ Ball Sort ▸ Rebuild Curtain Bottle), where the bottle stands on the shared artwork canvas, and
    /// the opening timing (read at runtime).
    ///
    /// Every frame of every color is a full-canvas sprite whose pivot is the bottle's bottom-center on that canvas, so
    /// the frames line up by themselves. Distances are in bottle widths, so they follow the board scale.
    /// </summary>
    [CreateAssetMenu(fileName = "CurtainSettings", menuName = "Ball Sort/Curtain Settings")]
    public sealed class CurtainSettings : ScriptableObject
    {
        [Serializable]
        public sealed class ColorSequence
        {
            [Tooltip("Ball color id the curtain opens on (and is drawn in), e.g. \"red\".")]
            public string colorId;
            [Tooltip("Opening frames in play order: the first one is the closed curtain, the last the fully gathered one.")]
            public Sprite[] frames;
        }

        [Header("Artwork (rebuild the prefab after editing)")]
        [Tooltip("One opening sequence per curtain color.")]
        [SerializeField] private List<ColorSequence> sequences = new List<ColorSequence>();
        [Tooltip("Width of the hidden bottle on the curtain canvas, in canvas pixels; the curtain is scaled so this equals a bottle's width.")]
        [Min(1f)] [SerializeField] private float bottleWidthPixels = 700f;
        [Tooltip("The closed curtain's visible width and height above the bottle's bottom, in canvas pixels (measured by the builder; layout).")]
        [SerializeField] private Vector2 closedSizePixels = new Vector2(1050f, 2244f);
        [Tooltip("Canvas pixels per unit of the imported frames.")]
        [Min(1f)] [SerializeField] private float pixelsPerUnit = 100f;

        [Header("Sorting")]
        [Tooltip("In front of the bottle's glass (1), lid (2) and balls (0).")]
        [SerializeField] private int sortingOrder = 6;

        [Header("Opening sequence")]
        [Tooltip("How long each frame shows before the next one.")]
        [Min(0.01f)] [SerializeField] private float frameDuration = 0.055f;
        [Tooltip("Pause on the last frame before it rises.")]
        [Min(0f)] [SerializeField] private float riseDelay = 0.04f;

        [Header("Final rise and fade (last frame only)")]
        [Tooltip("How far the gathered curtain rises, in bottle widths.")]
        [Min(0f)] [SerializeField] private float riseDistance = 1.1f;
        [Min(0.01f)] [SerializeField] private float riseDuration = 0.42f;
        [SerializeField] private Ease riseEase = Ease.InCubic;
        [Tooltip("Alpha 1 to 0 while rising, starting with the rise (at most the rise's duration).")]
        [Min(0.01f)] [SerializeField] private float fadeDuration = 0.36f;
        [SerializeField] private Ease fadeEase = Ease.InQuad;

        public IReadOnlyList<ColorSequence> Sequences => sequences;
        public float BottleWidthPixels => bottleWidthPixels;
        public Vector2 ClosedSizePixels => closedSizePixels;
        public float PixelsPerUnit => pixelsPerUnit;
        public int SortingOrder => sortingOrder;
        public float FrameDuration => frameDuration;
        public float RiseDelay => riseDelay;
        public float RiseDistance => riseDistance;
        public float RiseDuration => riseDuration;
        public Ease RiseEase => riseEase;
        public float FadeDuration => Mathf.Min(fadeDuration, riseDuration);
        public Ease FadeEase => fadeEase;

        /// <summary>Frames, closed first, of the curtain of <paramref name="colorId"/>; false if there is no artwork for it.</summary>
        public bool TryGetFrames(string colorId, out Sprite[] frames)
        {
            foreach (ColorSequence sequence in sequences)
            {
                if (sequence != null && sequence.colorId == colorId && sequence.frames != null && sequence.frames.Length > 0)
                {
                    frames = sequence.frames;
                    return true;
                }
            }
            frames = null;
            return false;
        }

        /// <summary>A Curtain Bottle's whole footprint at <paramref name="unit"/> (board scale 1): the closed curtain.</summary>
        public CurtainFootprint Footprint(BoardMetrics unit)
        {
            float scale = unit.BottleWidth / bottleWidthPixels;
            return new CurtainFootprint(closedSizePixels.x * scale, closedSizePixels.y * scale);
        }

        /// <summary>Total opening time: every frame shown for its duration, the pause, then the rise.</summary>
        public float OpeningDuration(int frameCount) => Mathf.Max(1, frameCount) * frameDuration + riseDelay + riseDuration;

#if UNITY_EDITOR
        /// <summary>Editor (builder) only: assigns the artwork and its measured layout.</summary>
        public void SetArtwork(List<ColorSequence> colorSequences, float bottleWidth, Vector2 closedSize, float ppu)
        {
            sequences = colorSequences;
            bottleWidthPixels = bottleWidth;
            closedSizePixels = closedSize;
            pixelsPerUnit = ppu;
        }
#endif
    }
}
