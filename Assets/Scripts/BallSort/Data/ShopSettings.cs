using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Shop content and art. Offers are display data only: there is no payment integration yet, so every price is a
    /// placeholder and tapping a buy button never grants anything (it shows <see cref="ComingSoonText"/>). Each offer
    /// carries a product id for a future store integration.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopSettings", menuName = "Ball Sort/Shop Settings")]
    public sealed class ShopSettings : ScriptableObject
    {
        [Serializable]
        public sealed class CoinPack
        {
            public string productId;
            public int coins;
            [Tooltip("Placeholder price label (no payment integration yet).")]
            public string price;
            public Sprite icon;
        }

        [Serializable]
        public sealed class BoosterOffer
        {
            public string productId;
            public BoosterKind booster;
            public string title;
            public string price;
        }

        [Serializable]
        public sealed class Bundle
        {
            public string productId;
            public string title;
            public int coins;
            public List<BoosterKind> boosters = new List<BoosterKind>();
            public string discount;
            public string oldPrice;
            public string price;
        }

        [Header("Offers (placeholders)")]
        [SerializeField] private List<CoinPack> coinPacks = new List<CoinPack>
        {
            new CoinPack { productId = "coins_1000", coins = 1000, price = "₺99,99" },
            new CoinPack { productId = "coins_5000", coins = 5000, price = "₺399,99" },
            new CoinPack { productId = "coins_10000", coins = 10000, price = "₺699,99" },
            new CoinPack { productId = "coins_25000", coins = 25000, price = "₺1.499,99" },
            new CoinPack { productId = "coins_50000", coins = 50000, price = "₺2.999,99" },
            new CoinPack { productId = "coins_100000", coins = 100000, price = "₺4.999,99" }
        };
        [SerializeField] private List<BoosterOffer> boosterOffers = new List<BoosterOffer>
        {
            new BoosterOffer { productId = "booster_undo", booster = BoosterKind.Undo, title = "Undo", price = "₺29,99" },
            new BoosterOffer { productId = "booster_shuffle", booster = BoosterKind.Shuffle, title = "Shuffle", price = "₺39,99" },
            new BoosterOffer { productId = "booster_extra", booster = BoosterKind.ExtraBottle, title = "Extra Tube", price = "₺49,99" }
        };
        [SerializeField] private List<Bundle> bundles = new List<Bundle>
        {
            new Bundle { productId = "bundle_coins_undo", title = "1,000 Coins + 1 Undo", coins = 1000,
                         boosters = new List<BoosterKind> { BoosterKind.Undo }, discount = "20%\nOFF", oldPrice = "₺129,98", price = "₺103,99" },
            new Bundle { productId = "bundle_boosters", title = "3 Booster Pack", coins = 0,
                         boosters = new List<BoosterKind> { BoosterKind.Undo, BoosterKind.Shuffle, BoosterKind.ExtraBottle },
                         discount = "25%\nOFF", oldPrice = "₺119,97", price = "₺89,99" }
        };

        [Header("Texts")]
        [SerializeField] private string title = "Shop";
        [SerializeField] private string coinPacksTitle = "Coin Packs";
        [SerializeField] private string boostersTitle = "Boosters & Bundles";
        [SerializeField] private string comingSoonText = "Coming Soon!";

        [Header("Art (Assets/Sprites/ShopAndLeaderBoard and the HUD booster art)")]
        [SerializeField] private Sprite rowSprite;
        [Tooltip("Part of the row art that is visible (0..1, origin bottom-left). The sprite's transparent margins are " +
                 "pushed outside the row, so the visible card fills the row height exactly and the list spacing is the real " +
                 "visible gap. Measured from the PNG's alpha; (0, 0, 1, 1) = no compensation.")]
        [SerializeField] private Rect rowVisibleRect = new Rect(0.0056f, 0.26f, 0.9828f, 0.51f);
        [SerializeField] private Sprite priceButton;
        [SerializeField] private Sprite discountBadge;
        [SerializeField] private Sprite coinStack;
        [SerializeField] private Sprite undoIcon;
        [SerializeField] private Sprite shuffleIcon;
        [SerializeField] private Sprite extraBottleIcon;
        [SerializeField] private Font font;

        public IReadOnlyList<CoinPack> CoinPacks => coinPacks;
        public IReadOnlyList<BoosterOffer> BoosterOffers => boosterOffers;
        public IReadOnlyList<Bundle> Bundles => bundles;
        public string Title => title;
        public string CoinPacksTitle => coinPacksTitle;
        public string BoostersTitle => boostersTitle;
        public string ComingSoonText => comingSoonText;
        public Sprite RowSprite => rowSprite;
        public Rect RowVisibleRect => rowVisibleRect;
        public Sprite PriceButton => priceButton;
        public Sprite DiscountBadge => discountBadge;
        public Sprite CoinStack => coinStack;
        public Font Font => font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public Sprite BoosterIcon(BoosterKind kind) => kind == BoosterKind.Undo ? undoIcon : kind == BoosterKind.Shuffle ? shuffleIcon : extraBottleIcon;

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetArt(Sprite row, Sprite price, Sprite badge, Sprite stack, Sprite bag, Sprite undo, Sprite shuffle, Sprite extra)
        {
            rowSprite = row;
            priceButton = price;
            discountBadge = badge;
            coinStack = stack;
            undoIcon = undo;
            shuffleIcon = shuffle;
            extraBottleIcon = extra;
            foreach (CoinPack pack in coinPacks)
                if (pack.icon == null) pack.icon = stack; // the full-screen reference shows the coin stack on every pack
        }
#endif
    }
}
