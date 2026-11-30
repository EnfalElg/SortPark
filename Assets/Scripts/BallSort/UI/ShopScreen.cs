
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

            toast = MenuScreenKit.Toast(
                transform,
                font,
                settings.ComingSoonText,
                toast
            );
        }
    }
}
