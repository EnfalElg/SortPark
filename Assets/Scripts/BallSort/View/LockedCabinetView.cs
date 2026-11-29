using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// One Locked Cabinet in front of its hidden bottles: the housing, the door, the lock, and the opening played when
    /// its key arrives. Visual only: the model unlocked the cabinet when the key was consumed.
    ///
    /// Sizing: the housing and the door are 9-sliced copies of the artwork at one uniform scale (the opening fits a
    /// capacity-4 bottle exactly, see <see cref="CabinetLayout"/>); only their plain middle widens for 2-5 bottles, so
    /// the posts, corners, top bar ornament and feet never stretch. The lock keeps its proportions and stays centered.
    ///
    /// Opening (<see cref="PlayUnlock"/>):
    ///   1. lock impact: a pulse, a small shake and a flash; then the lock breaks into its supplied pieces;
    ///   2. the door dips a touch and rises into the housing, clipped by a mask at the top of the opening, so it
    ///      slides out of sight rather than fading (<c>onOpened</c>: the bottles are visible);
    ///   3. the housing breaks into its supplied fragments, door chunks burst out of the top, everything falls and
    ///      fades (<c>onFinished</c>).
    ///
    /// Hierarchy (LockedCabinet prefab, built by Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet). The root is the cabinet's
    /// bottom-center, with a SortingGroup in front of the bottles:
    ///   Door      - sliced, visible only inside DoorMask
    ///   DoorMask  - SpriteMask over the opening; its custom range covers only the door
    ///   Housing   - sliced frame, in front of the door
    ///   Lock      - the variant's lock
    ///   Flash     - soft glow at the lock (impact)
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LockedCabinetView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer housing;
        [SerializeField] private SpriteRenderer door;
        [SerializeField] private SpriteMask doorMask;
        [SerializeField] private SpriteRenderer lockRenderer;
        [SerializeField] private SpriteRenderer flash;

        private static Sprite glowSprite;

        private CabinetLayoutSettings layout;
        private LockedCabinetArt art;
        private LockedCabinetArt.Variant variant;
        private CabinetPlacement placement;
        private float boardScale = 1f;
        private float bottleWidth;
        private Vector3 doorRest;
        private Vector3 lockRest;
        private float doorRise;
        private Sequence sequence;

        public Cabinet Cabinet { get; private set; }

        /// <summary>The cabinet is shown closed (lock and door in place).</summary>
        public bool ShowsLocked { get; private set; }

        public bool IsPlaying => sequence != null;

        public SpriteRenderer Door => door;
        public SpriteRenderer Housing => housing;
        public SpriteRenderer LockRenderer => lockRenderer;
        public SpriteMask DoorMask => doorMask;

        /// <summary>World position of the keyhole (where the key flies to).</summary>
        public Vector3 LockPosition => lockRenderer != null ? lockRenderer.transform.position : transform.position;

        /// <summary>World height of the intact lock.</summary>
        public float LockHeight => lockRenderer != null && lockRenderer.sprite != null ? lockRenderer.bounds.size.y : 0f;

        /// <summary>Local y of the door at rest and after it has fully retracted.</summary>
        public float DoorRestY => doorRest.y;
        public float DoorOpenY => doorRest.y + doorRise;

        /// <summary>World y of the top of the opening (the mask's upper edge, where the door disappears).</summary>
        public float OpeningTopY => doorMask != null ? doorMask.bounds.max.y : transform.position.y;

        /// <summary>World width and height of the cabinet.</summary>
        public Vector2 Size => new Vector2(placement.Width, placement.Height) * boardScale;

        private void OnDisable() => KillSequence();

        public void Setup(Cabinet cabinet, CabinetLayoutSettings layout, LockedCabinetArt art)
        {
            Cabinet = cabinet ?? throw new ArgumentNullException(nameof(cabinet));
            this.layout = layout ? layout : throw new ArgumentNullException(nameof(layout));
            this.art = art ? art : throw new ArgumentNullException(nameof(art));
            if (!art.TryGetVariant(cabinet.LockVariant, out variant))
                Debug.LogError($"{name}: no artwork for lock variant '{cabinet.LockVariant}'. Run Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet.", this);
            if (lockRenderer != null && variant != null) lockRenderer.sprite = variant.lockSprite;
            if (flash != null && flash.sprite == null) flash.sprite = GetGlowSprite();
        }

        /// <summary>
        /// Sizes every part for <paramref name="placement"/> (scale 1) at <paramref name="metrics"/>' board scale.
        /// The root is the cabinet's bottom-center; keeps the current open / closed state.
        /// </summary>
        public void Fit(CabinetPlacement placement, BoardMetrics metrics)
        {
            this.placement = placement;
            boardScale = metrics.Scale;
            bottleWidth = metrics.BottleWidth;
            if (housing == null || housing.sprite == null || door == null || door.sprite == null || doorMask == null)
            {
                Debug.LogError($"{name}: LockedCabinetView needs Housing and Door sprites and DoorMask. Run Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet.", this);
                return;
            }

            CabinetArtGeometry geometry = layout.Art;
            float unitsPerPixel = placement.ArtScale * boardScale;          // world units per artwork pixel
            float widthPixels = placement.Width / placement.ArtScale;       // housing width in artwork pixels

            // Housing: uniform scale, only the sliced middle widens.
            float housingPpu = SourcePixelsPerUnit(geometry);
            SizeSliced(housing, widthPixels / housingPpu, geometry.Height / housingPpu, unitsPerPixel * housingPpu);
            housing.transform.localPosition = new Vector3(0f, geometry.Height * 0.5f * unitsPerPixel, 0f);

            // Door: inset in the housing as in the artwork.
            Vector4 insets = layout.DoorInsets; // left, right, top, bottom
            float doorPpu = housingPpu; // same import settings as the housing
            float doorWidthPixels = widthPixels - insets.x - insets.y;
            float doorHeightPixels = geometry.Height - insets.z - insets.w;
            SizeSliced(door, doorWidthPixels / doorPpu, doorHeightPixels / doorPpu, unitsPerPixel * doorPpu);
            doorRest = new Vector3((insets.x - insets.y) * 0.5f * unitsPerPixel, (insets.w + doorHeightPixels * 0.5f) * unitsPerPixel, 0f);

            // Mask: the opening, from the bottom up to the top bar. The door disappears at its upper edge.
            float openingHeight = geometry.OpeningHeight * unitsPerPixel;
            Vector3 maskSize = doorMask.sprite != null ? doorMask.sprite.bounds.size : Vector3.one;
            doorMask.transform.localScale = new Vector3(placement.OpeningWidth * boardScale / maskSize.x, openingHeight / maskSize.y, 1f);
            doorMask.transform.localPosition = new Vector3(0f, openingHeight * 0.5f, 0f);
            // Fully retracted: the door's bottom edge has passed the top of the opening.
            doorRise = openingHeight - insets.w * unitsPerPixel + 0.01f * boardScale;

            // Lock: same size for every cabinet width, centered on the door.
            if (lockRenderer != null && lockRenderer.sprite != null)
            {
                float lockScale = layout.LockWidth * bottleWidth / lockRenderer.sprite.bounds.size.x;
                lockRenderer.transform.localScale = new Vector3(lockScale, lockScale, 1f);
                lockRest = new Vector3(0f, layout.LockHeight * placement.Height * boardScale, 0f) - lockRenderer.sprite.bounds.center * lockScale;
                lockRenderer.transform.localPosition = lockRest;
                lockRenderer.transform.localRotation = Quaternion.identity;
            }
            if (flash != null && flash.sprite != null && lockRenderer != null)
                flash.transform.localPosition = lockRenderer.transform.localPosition + lockRenderer.sprite.bounds.center * lockRenderer.transform.localScale.x;

            if (ShowsLocked) ShowLockedImmediate();
        }

        /// <summary>Closed, locked and intact (level start, restart). Stops an opening without callbacks.</summary>
        public void ShowLockedImmediate()
        {
            KillSequence();
            ShowsLocked = true;
            gameObject.SetActive(true);
            SetVisible(housing, true);
            SetVisible(door, true);
            SetVisible(lockRenderer, true);
            SetAlpha(housing, 1f);
            if (flash != null) flash.enabled = false;
            door.transform.localPosition = doorRest;
            door.transform.localRotation = Quaternion.identity;
            if (lockRenderer != null)
            {
                lockRenderer.transform.localPosition = lockRest;
                lockRenderer.transform.localRotation = Quaternion.identity;
                float lockScale = layout != null && lockRenderer.sprite != null ? layout.LockWidth * bottleWidth / lockRenderer.sprite.bounds.size.x : 1f;
                lockRenderer.transform.localScale = new Vector3(lockScale, lockScale, 1f);
            }
        }

        /// <summary>Gone (already opened in this attempt): nothing is drawn. Stops an opening without callbacks.</summary>
        public void ShowOpenedImmediate()
        {
            KillSequence();
            ShowsLocked = false;
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Plays the opening from the key's impact. <paramref name="onOpened"/> runs once the door has retracted (the
        /// bottles show); <paramref name="onFinished"/> once the last fragment has faded. Pieces fly on
        /// <paramref name="fragments"/> (it outlives this view's own animation).
        /// </summary>
        public void PlayUnlock(LockBreakSettings lockBreak, CabinetDoorSettings doorSettings, CabinetFragmentSettings fragmentSettings,
                               FragmentBurst fragments, Material pieceMaterial, Action onOpened, Action onFinished)
        {
            KillSequence();
            ShowsLocked = false;
            AudioManager.Play(SoundEffect.CabinetUnlock); // the key's impact unlocks it
            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            Transform lockTransform = lockRenderer.transform;
            Vector3 lockScale = lockTransform.localScale;

            // 1. Impact: pulse, shake and flash at the keyhole.
            seq.Insert(0f, lockTransform.DOScale(lockScale * lockBreak.PulseScale, lockBreak.PulseDuration * 0.45f).SetEase(lockBreak.PulseEase));
            seq.Insert(lockBreak.PulseDuration * 0.45f, lockTransform.DOScale(lockScale, lockBreak.PulseDuration * 0.55f).SetEase(Ease.OutBack));
            if (lockBreak.ShakeAngle > 0f)
                seq.Insert(0f, lockTransform.DOShakeRotation(lockBreak.PulseDuration + lockBreak.BreakDelay, new Vector3(0f, 0f, lockBreak.ShakeAngle), lockBreak.ShakeVibrato, 0f));
            if (flash != null)
            {
                float flashSize = lockBreak.FlashSize * layout.LockWidth * bottleWidth / Mathf.Max(flash.sprite.bounds.size.x, 0.0001f);
                seq.InsertCallback(0f, () =>
                {
                    flash.enabled = true;
                    flash.transform.localScale = Vector3.one * flashSize * 0.55f;
                    Color c = lockBreak.FlashColor;
                    c.a = 0f;
                    flash.color = c;
                });
                seq.Insert(0f, flash.transform.DOScale(Vector3.one * flashSize, lockBreak.FlashDuration).SetEase(Ease.OutQuad));
                seq.Insert(0f, DOTween.To(() => flash.color.a, a => SetAlpha(flash, a), lockBreak.FlashOpacity, lockBreak.FlashDuration * 0.25f).SetEase(Ease.OutQuad));
                seq.Insert(lockBreak.FlashDuration * 0.25f, DOTween.To(() => flash.color.a, a => SetAlpha(flash, a), 0f, lockBreak.FlashDuration * 0.75f).SetEase(Ease.InQuad));
                seq.InsertCallback(lockBreak.FlashDuration, () => flash.enabled = false);
            }

            // 2. The lock breaks into its pieces.
            float breakAt = lockBreak.PulseDuration + lockBreak.BreakDelay;
            seq.InsertCallback(breakAt, () =>
            {
                SetVisible(lockRenderer, false);
                if (fragments == null) return;
                // The colored plate halves (the first pieces) in front of the purple rim halves.
                List<FragmentBurst.Piece> pieces = LockPieces();
                int plate = Mathf.Min(2, pieces.Count);
                int order = PieceSortingOrder(fragmentSettings) + 1;
                fragments.Play(pieces.GetRange(plate, pieces.Count - plate), LockPosition, lockBreak.Pieces, boardScale, order, pieceMaterial);
                fragments.Play(pieces.GetRange(0, plate), LockPosition, lockBreak.Pieces, boardScale, order + 1, pieceMaterial);
            });

            // 3. The door dips, then slides up into the housing (clipped by the mask).
            Transform doorTransform = door.transform;
            float doorHeight = door.bounds.size.y;
            float doorStart = breakAt + doorSettings.StartDelay;
            seq.Insert(doorStart, doorTransform.DOLocalMoveY(doorRest.y - doorSettings.AnticipationDrop * doorHeight, doorSettings.AnticipationDuration)
                                               .SetEase(doorSettings.AnticipationEase));
            float riseStart = doorStart + doorSettings.AnticipationDuration;
            seq.Insert(riseStart, doorTransform.DOLocalMoveY(doorRest.y + doorRise, doorSettings.RiseDuration).SetEase(doorSettings.RiseEase));
            float opened = riseStart + doorSettings.RiseDuration;
            seq.InsertCallback(opened, () =>
            {
                SetVisible(door, false);
                onOpened?.Invoke();
            });

            // 4. The housing breaks apart.
            float breakHousingAt = opened + doorSettings.HoldBeforeBreak;
            seq.InsertCallback(breakHousingAt, () =>
            {
                if (fragments != null)
                {
                    fragments.Play(HousingPieces(fragmentSettings), transform.position + Vector3.up * (placement.Height * boardScale * 0.55f),
                                   fragmentSettings.Fragments, boardScale, fragmentSettings.SortingOrder, pieceMaterial);
                }
            });
            seq.Insert(breakHousingAt, DOTween.To(() => housing.color.a, a => SetAlpha(housing, a), 0f, fragmentSettings.FlashDuration).SetEase(Ease.InQuad));
            seq.InsertCallback(breakHousingAt + fragmentSettings.FlashDuration, () => SetVisible(housing, false));
            seq.AppendInterval(fragmentSettings.Fragments.Duration);
            seq.OnComplete(() =>
            {
                sequence = null;
                gameObject.SetActive(false);
                onFinished?.Invoke();
            });
            sequence = seq;
        }

        private static int PieceSortingOrder(CabinetFragmentSettings settings) => settings != null ? settings.SortingOrder : 8;

        // The variant's broken lock: each piece where it sits on the intact lock, at the lock's own artwork scale.
        private List<FragmentBurst.Piece> LockPieces()
        {
            var pieces = new List<FragmentBurst.Piece>();
            if (variant?.pieces == null || lockRenderer == null || lockRenderer.sprite == null) return pieces;

            float scale = lockRenderer.transform.lossyScale.x;
            float lockWidth = lockRenderer.bounds.size.x;
            foreach (LockedCabinetArt.LockPiece piece in variant.pieces)
            {
                if (piece?.sprite == null) continue;
                Vector3 position = LockPosition + lockRenderer.sprite.bounds.center * scale + (Vector3)(piece.offset * lockWidth);
                pieces.Add(new FragmentBurst.Piece(piece.sprite, position, scale, 0f, Color.white));
            }
            return pieces;
        }

        // The housing's supplied fragments where they belong on this cabinet's frame, plus chunks of the retracted
        // door bursting out of the top, all at the housing's artwork scale.
        private List<FragmentBurst.Piece> HousingPieces(CabinetFragmentSettings settings)
        {
            var pieces = new List<FragmentBurst.Piece>();
            if (art == null) return pieces;

            float unitsPerPixel = placement.ArtScale * boardScale;
            float pieceScale = unitsPerPixel * SourcePixelsPerUnit(layout.Art); // fragments share the housing's import scale
            float halfWidth = placement.Width * boardScale * 0.5f;
            float openingHalf = placement.OpeningWidth * boardScale * 0.5f;
            Vector3 origin = transform.position;

            foreach (LockedCabinetArt.CabinetFragment fragment in art.HousingFragments)
            {
                if (fragment?.sprite == null) continue;
                float y = fragment.position.y * unitsPerPixel;
                switch (fragment.anchor)
                {
                    case LockedCabinetArt.FragmentAnchor.LeftEdge:
                        pieces.Add(new FragmentBurst.Piece(fragment.sprite, origin + new Vector3(-halfWidth + fragment.position.x * unitsPerPixel, y, 0f), pieceScale, 0f, Color.white));
                        break;
                    case LockedCabinetArt.FragmentAnchor.RightEdge:
                        pieces.Add(new FragmentBurst.Piece(fragment.sprite, origin + new Vector3(halfWidth - fragment.position.x * unitsPerPixel, y, 0f), pieceScale, 0f, Color.white));
                        break;
                    default:
                        float spacing = Mathf.Max(fragment.spacing * unitsPerPixel, 0.01f);
                        int count = Mathf.Max(1, Mathf.RoundToInt(openingHalf * 2f / spacing));
                        for (int i = 0; i < count; i++)
                        {
                            float x = -openingHalf + (i + 0.5f) * (openingHalf * 2f / count);
                            pieces.Add(new FragmentBurst.Piece(fragment.sprite, origin + new Vector3(x, y, 0f), pieceScale, 0f, Color.white));
                        }
                        break;
                }
            }

            Sprite[] chunks = art.DoorChunks;
            int chunkCount = chunks != null && chunks.Length > 0 && settings != null ? settings.DoorChunksPerBottle * placement.BottleCount : 0;
            var random = new System.Random(Cabinet != null ? Cabinet.Id.GetHashCode() : 17);
            float height = placement.Height * boardScale;
            for (int i = 0; i < chunkCount; i++)
            {
                float x = -openingHalf + ((i + 0.5f) / chunkCount + ((float)random.NextDouble() - 0.5f) * 0.3f / chunkCount) * openingHalf * 2f;
                float y = height * (0.74f + 0.16f * (float)random.NextDouble());
                float angle = ((float)random.NextDouble() - 0.5f) * 40f;
                pieces.Add(new FragmentBurst.Piece(chunks[i % chunks.Length], origin + new Vector3(x, y, 0f), pieceScale * 0.85f, angle, Color.white));
            }
            return pieces;
        }

        // Artwork pixels per sprite unit, from the housing's known pixel height. Not Sprite.pixelsPerUnit: for a
        // texture downscaled on import that reports the reduced resolution, while bounds stay in source pixels.
        private float SourcePixelsPerUnit(CabinetArtGeometry geometry) =>
            housing != null && housing.sprite != null ? geometry.Height / housing.sprite.bounds.size.y : 100f;

        private static void SizeSliced(SpriteRenderer renderer, float width, float height, float uniformScale)
        {
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = new Vector2(width, height);
            renderer.transform.localScale = new Vector3(uniformScale, uniformScale, 1f);
            renderer.transform.localRotation = Quaternion.identity;
        }

        private static void SetVisible(SpriteRenderer renderer, bool visible)
        {
            if (renderer != null) renderer.enabled = visible;
        }

        private static void SetAlpha(SpriteRenderer renderer, float alpha)
        {
            if (renderer == null) return;
            Color color = renderer.color;
            color.a = alpha;
            renderer.color = color;
        }

        private void KillSequence()
        {
            sequence?.Kill();
            sequence = null;
        }

        // Soft white disc, generated once and shared (same approach as the other glows).
        private static Sprite GetGlowSprite()
        {
            if (glowSprite != null) return glowSprite;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "CabinetLockFlash",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float r2 = dx * dx + dy * dy;
                    float alpha = r2 >= 1f ? 0f : Mathf.Exp(-3.6f * r2) * (1f - r2);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            glowSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            glowSprite.name = "CabinetLockFlash";
            glowSprite.hideFlags = HideFlags.DontSave;
            return glowSprite;
        }
    }
}
