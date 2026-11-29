
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class ShopScreen : MonoBehaviour
    {
        [SerializeField] private ShopSettings settings;

        [Header("Layout")]
        [Min(0f)]
        [SerializeField] private float listTop = 400f;

        [Min(0f)]
        [SerializeField] private float listBottom = 360f;

        [Header("Cards (canvas units, 1080 × 1920 reference)")]
        [Tooltip("Visible height of a coin pack card. The row art's transparent margins are compensated (ShopSettings ▸ Row Visible Rect), so this is the card you see.")]
        [Min(60f)]
        [SerializeField] private float coinRowHeight = 210f;

        [Tooltip("Visible height of the booster offer cards.")]
        [Min(120f)]
        [SerializeField] private float boosterCardHeight = 380f;

        [Tooltip("Visible gap between consecutive cards (the list's spacing).")]
        [Min(0f)]
        [SerializeField] private float rowSpacing = 14f;

        [Tooltip("Gap between the booster offer cards side by side.")]
        [Min(0f)]
        [SerializeField] private float boosterCardSpacing = 16f;

        [Tooltip("Height of a section heading (Coin Packs, Boosters).")]
        [Min(40f)]
        [SerializeField] private float sectionHeight = 96f;

        [Tooltip("Inner padding of the scrolling list.")]
        [Min(0f)]
        [SerializeField] private float listPadding = 6f;

        private Font font;
        private Text toast;

        private readonly List<Button> buyButtons =
            new List<Button>();

        public IReadOnlyList<Button> BuyButtons => buyButtons;

        public string LastRequestedProduct { get; private set; }

        public string ToastText =>
            toast != null && toast.gameObject.activeSelf
                ? toast.text
                : null;

        private void Start()
        {
            if (settings == null)
            {
                Debug.LogError(
                    $"{name}: no ShopSettings assigned.",
                    this
                );
                return;
            }

            font = settings.Font;
            Build();
        }

        private void Build()
        {
            RectTransform root = (RectTransform)transform;

            MenuScreenKit.Title(
                root,
                font,
                settings.Title,
                -230f
            );

            RectTransform area = UiKit.Stretch(
                UiKit.Rect("List", root),
                30f,
                listBottom,
                30f,
                listTop
            );

            RectTransform list =
                MenuScreenKit.ScrollList(area, rowSpacing, listPadding);

            MenuScreenKit.Section(
                list,
                font,
                settings.CoinPacksTitle,
                sectionHeight
            );

            foreach (ShopSettings.CoinPack pack in settings.CoinPacks)
            {
                CoinRow(list, pack);
            }

            MenuScreenKit.Section(
                list,
                font,
                settings.BoostersTitle,
                sectionHeight
            );

            BoosterCards(list);

            
        }

        // Creates a regular UI Image without 9-slicing.
        private static Image CreateBackground(
            string objectName,
            Transform parent,
            Sprite sprite)
        {
            Image image = UiKit.Image(
                objectName,
                parent,
                sprite
            );

            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = false;

            UiKit.Stretch(image.rectTransform);

            return image;
        }

        private void CoinRow(
            Transform list,
            ShopSettings.CoinPack pack)
        {
            RectTransform row = MenuScreenKit.Row(
                list,
                "CoinPack " + pack.coins,
                coinRowHeight
            );

            MenuScreenKit.CardBackground(
                row,
                settings.RowSprite,
                settings.RowVisibleRect
            );

            Image icon = UiKit.Image(
                "Icon",
                row,
                pack.icon != null
                    ? pack.icon
                    : settings.CoinStack
            );

            UiKit.Place(
                icon.rectTransform,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(26f, 0f),
                new Vector2(160f, 160f)
            );

            Text amount = UiKit.Outline(
                UiKit.Text(
                    "Amount",
                    row,
                    font,
                    UiKit.FormatNumber(pack.coins),
                    70,
                    Color.white,
                    TextAnchor.MiddleLeft
                ),
                MenuScreenKit.Ink,
                5f
            );

            UiKit.Place(
                amount.rectTransform,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(200f, 0f),
                new Vector2(380f, 120f)
            );

            PriceButton(
                row,
                pack.price,
                pack.productId,
                new Vector2(-26f, 0f),
                new Vector2(380f, 140f),
                new Vector2(1f, 0.5f)
            );
        }

        private void BoosterCards(Transform list)
        {
            RectTransform row = MenuScreenKit.Row(
                list,
                "BoosterOffers",
                boosterCardHeight
            );

            HorizontalLayoutGroup layout =
                row.gameObject.AddComponent<HorizontalLayoutGroup>();

            layout.spacing = boosterCardSpacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            foreach (
                ShopSettings.BoosterOffer offer
                in settings.BoosterOffers)
            {
                RectTransform card = UiKit.Rect(
                    offer.title,
                    row
                );

                MenuScreenKit.CardBackground(
                    card,
                    settings.RowSprite,
                    settings.RowVisibleRect
                );

                Image icon = UiKit.Image(
                    "Icon",
                    card,
                    settings.BoosterIcon(offer.booster)
                );

                UiKit.Place(
                    icon.rectTransform,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -22f),
                    new Vector2(160f, 160f)
                );

                Text title = UiKit.Text(
                    "Title",
                    card,
                    font,
                    offer.title,
                    46,
                    MenuScreenKit.Ink
                );

                UiKit.Place(
                    title.rectTransform,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -188f),
                    new Vector2(320f, 64f)
                );

                PriceButton(
                    card,
                    offer.price,
                    offer.productId,
                    new Vector2(0f, 22f),
                    new Vector2(270f, 100f),
                    new Vector2(0.5f, 0f)
                );
            }
        }

        private void BundleRow(
            Transform list,
            ShopSettings.Bundle bundle)
        {
            RectTransform row = MenuScreenKit.Row(
                list,
                bundle.title,
                230f
            );

            CreateBackground(
                "Background",
                row,
                settings.RowSprite
            );

            float x = 26f;

            if (bundle.coins > 0)
            {
                Image coins = UiKit.Image(
                    "Coins",
                    row,
                    settings.CoinStack
                );

                UiKit.Place(
                    coins.rectTransform,
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(x, 0f),
                    new Vector2(130f, 130f)
                );

                x += 130f;

                Text plus = UiKit.Text(
                    "Plus",
                    row,
                    font,
                    "+",
                    60,
                    MenuScreenKit.Ink
                );

                UiKit.Place(
                    plus.rectTransform,
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(x, 0f),
                    new Vector2(50f, 80f)
                );

                x += 50f;
            }

            foreach (BoosterKind kind in bundle.boosters)
            {
                Image icon = UiKit.Image(
                    kind.ToString(),
                    row,
                    settings.BoosterIcon(kind)
                );

                UiKit.Place(
                    icon.rectTransform,
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(x, 0f),
                    new Vector2(110f, 110f)
                );

                x += 116f;
            }

            Text title = UiKit.Text(
                "Title",
                row,
                font,
                bundle.title,
                44,
                MenuScreenKit.Ink,
                TextAnchor.MiddleLeft
            );

            UiKit.Place(
                title.rectTransform,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(Mathf.Max(x + 10f, 420f), -20f),
                new Vector2(560f, 70f)
            );

            Image badge = UiKit.Image(
                "Discount",
                row,
                settings.DiscountBadge
            );

            UiKit.Place(
                badge.rectTransform,
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-470f, 18f),
                new Vector2(120f, 114f)
            );

            UiKit.Stretch(
                UiKit.Text(
                    "Text",
                    badge.transform,
                    font,
                    bundle.discount,
                    30,
                    MenuScreenKit.Ink
                ).rectTransform
            );

            Text oldPrice = UiKit.Text(
                "OldPrice",
                row,
                font,
                bundle.oldPrice,
                38,
                new Color(0.45f, 0.25f, 0.4f)
            );

            UiKit.Place(
                oldPrice.rectTransform,
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-320f, 40f),
                new Vector2(170f, 70f)
            );

            Image strike = UiKit.Image(
                "Strike",
                oldPrice.transform,
                null,
                new Color(0.85f, 0.15f, 0.2f)
            );

            strike.preserveAspect = false;

            UiKit.Place(
                strike.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(150f, 5f)
            );

            strike.rectTransform.localRotation =
                Quaternion.Euler(0f, 0f, 8f);

            PriceButton(
                row,
                bundle.price,
                bundle.productId,
                new Vector2(-26f, 22f),
                new Vector2(290f, 110f),
                new Vector2(1f, 0f)
            );
        }

        private void PriceButton(
            Transform parent,
            string price,
            string productId,
            Vector2 position,
            Vector2 size,
            Vector2 anchor)
        {
            Image image = UiKit.Image(
                "Buy",
                parent,
                settings.PriceButton
            );

            image.type = Image.Type.Simple;
            image.preserveAspect = false;

            UiKit.Place(
                image.rectTransform,
                anchor,
                anchor,
                position,
                size
            );

            Button button = UiKit.Button(
                image,
                () => Buy(productId)
            );

            buyButtons.Add(button);

            Text label = UiKit.Outline(
                UiKit.Text(
                    "Price",
                    image.transform,
                    font,
                    price,
                    Mathf.RoundToInt(size.y * 0.42f),
                    Color.white
                ),
                new Color(0.08f, 0.3f, 0.08f, 1f),
                4f
            );

            UiKit.Stretch(
                label.rectTransform,
                10f,
                4f,
                10f,
                4f
            );
        }

        // Dummy purchase: no payment and no rewards.
        public void Buy(string productId)
        {
            LastRequestedProduct = productId;

            toast = MenuScreenKit.Toast(
                transform,
                font,
                settings.ComingSoonText,
                toast
            );
        }
    }
}
