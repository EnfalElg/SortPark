using System;

namespace BallSort
{
    public enum BoosterKind
    {
        Undo,
        Shuffle,
        ExtraBottle
    }

    public enum BoosterUseResult
    {
        /// <summary>Activated, one booster taken from the inventory.</summary>
        UsedFromInventory,

        /// <summary>Inventory empty: activated and paid for with coins.</summary>
        Purchased,

        /// <summary>Inventory empty and not enough coins: nothing activated, nothing charged.</summary>
        NotEnoughCoins,

        /// <summary>The booster couldn't act right now (e.g. nothing to undo): nothing charged.</summary>
        NotActivated
    }

    /// <summary>Tunable economy numbers (from EconomySettings in the game).</summary>
    public enum RefillLivesResult
    {
        Refilled,
        NotEnoughCoins,
        AlreadyFull
    }

    public sealed class EconomyRules
    {
        public int StartCoins = 1000;
        public int StartLives = 5;
        public int MaxLives = 5;
        public int LifeRefillSeconds = 30 * 60;
        public int StartBoosters = 3;
        public int BoosterPrice = 300;
        public int ContinuePrice = 900;
        public int RefillLivesPrice = 900;
        public DifficultyTable Difficulty = DifficultyTable.Default;
    }

    /// <summary>
    /// The player's persistent economy: coins, lives (with real-time regeneration, offline included), booster
    /// inventory and first-clear level rewards. Every value lives in exactly one save key under
    /// <see cref="KeyPrefix"/>; this class is a stateless view over the store, so any number of instances (scenes,
    /// UI) always agree. A new profile is granted its starting resources exactly once (an "initialized" flag), never
    /// overwriting values that already exist. Balances never go negative.
    /// </summary>
    public sealed class PlayerEconomy
    {
        public const string KeyPrefix = "BallSort.Economy.";
        public const string InitializedKey = KeyPrefix + "Initialized";
        public const string CoinsKey = KeyPrefix + "Coins";
        public const string LivesKey = KeyPrefix + "Lives";
        public const string RefillStartKey = KeyPrefix + "LifeRefillStart";
        public const string RewardedLevelKey = KeyPrefix + "HighestRewardedLevel";

        // Timestamps are stored relative to 2020-01-01 UTC so they fit the store's 32-bit ints for decades.
        private const long Epoch = 1577836800;
        private const int NoTimestamp = -1;

        private readonly IKeyValueStore store;
        private readonly EconomyRules rules;
        private readonly IEconomyClock clock;

        /// <summary>Raised after any change of coins, lives or boosters (from any instance).</summary>
        public static event Action Changed;

        public PlayerEconomy(IKeyValueStore store, EconomyRules rules, IEconomyClock clock)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            EnsureInitialized();
        }

        public EconomyRules Rules => rules;

        public static string BoosterKey(BoosterKind kind) => KeyPrefix + "Booster." + kind;

        // ------------------------------------------------------------ profile

        /// <summary>Grants the starting resources once per profile; existing values are kept.</summary>
        private void EnsureInitialized()
        {
            if (store.GetInt(InitializedKey, 0) == 1) return;
            if (!store.HasKey(CoinsKey)) store.SetInt(CoinsKey, rules.StartCoins);
            if (!store.HasKey(LivesKey)) store.SetInt(LivesKey, Math.Min(rules.StartLives, rules.MaxLives));
            foreach (BoosterKind kind in (BoosterKind[])Enum.GetValues(typeof(BoosterKind)))
                if (!store.HasKey(BoosterKey(kind))) store.SetInt(BoosterKey(kind), rules.StartBoosters);
            store.SetInt(InitializedKey, 1);
            store.Save();
        }

        /// <summary>Developer reset: deletes every economy key and grants a new profile's resources again.</summary>
        public void ResetToNewProfile()
        {
            store.DeleteKey(InitializedKey);
            store.DeleteKey(CoinsKey);
            store.DeleteKey(LivesKey);
            store.DeleteKey(RefillStartKey);
            store.DeleteKey(RewardedLevelKey);
            foreach (BoosterKind kind in (BoosterKind[])Enum.GetValues(typeof(BoosterKind)))
                store.DeleteKey(BoosterKey(kind));
            EnsureInitialized();
            Changed?.Invoke();
        }

        // ------------------------------------------------------------ coins

        public int Coins => Math.Max(0, store.GetInt(CoinsKey, 0));

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            store.SetInt(CoinsKey, (int)Math.Min(int.MaxValue, (long)Coins + amount));
            Commit();
        }

        public bool TrySpendCoins(int amount)
        {
            if (amount < 0) return false;
            int coins = Coins;
            if (coins < amount) return false;
            store.SetInt(CoinsKey, coins - amount);
            Commit();
            return true;
        }

        /// <summary>
        /// First-clear reward for <paramref name="level"/> (by its difficulty). Paid once per level: a level at or below the
        /// highest rewarded level pays nothing, so repeated win callbacks, replays or restarts can't pay twice.
        /// </summary>
        public int GrantLevelReward(int level)
        {
            if (level <= store.GetInt(RewardedLevelKey, 0)) return 0;
            int reward = rules.Difficulty.RewardFor(level);
            store.SetInt(RewardedLevelKey, level);
            store.SetInt(CoinsKey, (int)Math.Min(int.MaxValue, (long)Coins + reward));
            Commit();
            return reward;
        }

        // ------------------------------------------------------------ lives

        public int MaxLives => rules.MaxLives;

        /// <summary>Current lives, after applying the regeneration earned so far (offline time included).</summary>
        public int Lives
        {
            get
            {
                Regenerate();
                return RawLives;
            }
        }

        public bool HasFullLives => Lives >= rules.MaxLives;

        /// <summary>Seconds until the next life is restored; 0 when lives are full.</summary>
        public int SecondsUntilNextLife
        {
            get
            {
                Regenerate();
                if (RawLives >= rules.MaxLives) return 0;
                long start = RefillStart;
                if (start == NoTimestamp) return rules.LifeRefillSeconds;
                long elapsed = Math.Max(0, Now - start);
                return (int)Math.Max(0, rules.LifeRefillSeconds - elapsed);
            }
        }

        /// <summary>
        /// A level was lost: one life is used (never below zero). If lives were full the refill countdown starts now;
        /// if a life was already regenerating, its progress is kept.
        /// </summary>
        public bool LoseLife()
        {
            Regenerate();
            int lives = RawLives;
            if (lives <= 0) return false;
            store.SetInt(LivesKey, lives - 1);
            if (RefillStart == NoTimestamp) SetRefillStart(Now);
            Commit();
            return true;
        }

        /// <summary>Coins for refilling every life at once (Refill Lives panel).</summary>
        public int RefillLivesPrice => rules.RefillLivesPrice;

        /// <summary>
        /// Refill Lives purchase, all or nothing: only when lives are not full and the price can be paid, the coins are
        /// spent and lives are set to the maximum (the regeneration countdown stops, as at full lives) in one save.
        /// Otherwise nothing changes.
        /// </summary>
        public RefillLivesResult TryRefillLives()
        {
            Regenerate();
            if (RawLives >= rules.MaxLives) return RefillLivesResult.AlreadyFull;
            int coins = Coins;
            int price = Math.Max(0, rules.RefillLivesPrice);
            if (coins < price) return RefillLivesResult.NotEnoughCoins;
            store.SetInt(CoinsKey, coins - price);
            store.SetInt(LivesKey, rules.MaxLives);
            store.DeleteKey(RefillStartKey);
            Commit();
            return RefillLivesResult.Refilled;
        }

        /// <summary>Developer / future refill offers: sets lives (clamped to 0..max) and the countdown accordingly.</summary>
        public void SetLives(int lives)
        {
            lives = Math.Max(0, Math.Min(rules.MaxLives, lives));
            store.SetInt(LivesKey, lives);
            if (lives >= rules.MaxLives) store.DeleteKey(RefillStartKey);
            else if (RefillStart == NoTimestamp) SetRefillStart(Now);
            Commit();
        }

        private void Regenerate()
        {
            int lives = RawLives;
            long start = RefillStart;
            if (lives >= rules.MaxLives)
            {
                if (start != NoTimestamp)
                {
                    store.DeleteKey(RefillStartKey);
                    store.Save();
                }
                return;
            }

            long now = Now;
            if (start == NoTimestamp || now < start) // missing timestamp or the clock went backwards: count from now
            {
                SetRefillStart(now);
                store.Save();
                return;
            }

            long gained = (now - start) / Math.Max(1, rules.LifeRefillSeconds);
            if (gained <= 0) return;
            lives = (int)Math.Min(rules.MaxLives, lives + gained);
            store.SetInt(LivesKey, lives);
            if (lives >= rules.MaxLives) store.DeleteKey(RefillStartKey);
            else SetRefillStart(start + gained * rules.LifeRefillSeconds); // keep the partial progress toward the next one
            Commit();
        }

        private int RawLives => Math.Max(0, Math.Min(rules.MaxLives, store.GetInt(LivesKey, rules.MaxLives)));

        private long RefillStart
        {
            get
            {
                int stored = store.GetInt(RefillStartKey, NoTimestamp);
                return stored == NoTimestamp ? NoTimestamp : stored + Epoch;
            }
        }

        private void SetRefillStart(long seconds) => store.SetInt(RefillStartKey, (int)(seconds - Epoch));

        private long Now => clock.NowSeconds;

        // ------------------------------------------------------------ boosters

        public int BoosterPrice => rules.BoosterPrice;

        /// <summary>Coins for continuing a lost level with one extra bottle (Out of Moves).</summary>
        public int ContinuePrice => rules.ContinuePrice;

        public int BoosterCount(BoosterKind kind) => Math.Max(0, store.GetInt(BoosterKey(kind), 0));

        public void AddBooster(BoosterKind kind, int amount = 1)
        {
            if (amount <= 0) return;
            store.SetInt(BoosterKey(kind), BoosterCount(kind) + amount);
            Commit();
        }

        public bool TryConsumeBooster(BoosterKind kind)
        {
            int count = BoosterCount(kind);
            if (count <= 0) return false;
            store.SetInt(BoosterKey(kind), count - 1);
            Commit();
            return true;
        }

        /// <summary>Whether a use is possible: one in the inventory, or enough coins to buy one.</summary>
        public bool CanUseBooster(BoosterKind kind) => BoosterCount(kind) > 0 || Coins >= rules.BoosterPrice;

        /// <summary>
        /// Uses a booster atomically: checks it can be paid (inventory, else coins), then runs <paramref name="activate"/>,
        /// and charges only if it reports success. A failed activation or insufficient coins charges nothing.
        /// </summary>
        public BoosterUseResult TryUseBooster(BoosterKind kind, Func<bool> activate)
        {
            if (activate == null) throw new ArgumentNullException(nameof(activate));
            bool fromInventory = BoosterCount(kind) > 0;
            if (!fromInventory && Coins < rules.BoosterPrice) return BoosterUseResult.NotEnoughCoins;
            if (!activate()) return BoosterUseResult.NotActivated;
            return PayForUse(kind);
        }

        /// <summary>
        /// Pays for a use that has just happened (boosters whose effect completes later, like Shuffle's chosen bottle):
        /// one from the inventory, else the coin price. Returns how it was paid.
        /// </summary>
        public BoosterUseResult PayForUse(BoosterKind kind)
        {
            if (TryConsumeBooster(kind)) return BoosterUseResult.UsedFromInventory;
            return TrySpendCoins(rules.BoosterPrice) ? BoosterUseResult.Purchased : BoosterUseResult.NotEnoughCoins;
        }

        private void Commit()
        {
            store.Save();
            Changed?.Invoke();
        }
    }
}
