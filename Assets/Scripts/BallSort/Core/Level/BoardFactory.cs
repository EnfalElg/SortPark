using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>Builds the logical <see cref="Board"/> from validated <see cref="LevelData"/>.</summary>
    public static class BoardFactory
    {
        /// <summary>
        /// The level must already have passed <see cref="LevelValidator"/>.
        /// Ball ids are assigned deterministically: 1..N in file order (bottle order, then bottom to top; cabinet
        /// bottles after the level's bottles, cabinet by cabinet; a Magazine Bottle's visible ball, then its reserve in
        /// release order; Pressure Buttons last, pair by pair: the button's ball, then the controlled bottle's balls).
        /// Curtain Bottles are ordinary bottles with a <see cref="Curtain"/> (closed, then opened at once if the level's
        /// start already satisfies it, by the session).
        /// </summary>
        public static Board Create(LevelData level)
        {
            if (level?.bottles == null) throw new ArgumentException("Level has no bottles.", nameof(level));

            var bottles = new List<Bottle>(level.bottles.Length);
            var cabinets = new List<Cabinet>();
            var curtains = new List<Curtain>();
            int nextBallId = 1;

            foreach (BottleData data in level.bottles)
            {
                Bottle bottle = CreateBottle(data, ref nextBallId);
                bottles.Add(bottle);
                if (data.type == BottleTypes.Curtain) curtains.Add(new Curtain(bottle, data.curtainColor));
            }

            if (level.cabinets != null)
            {
                foreach (CabinetData data in level.cabinets)
                {
                    var ids = new List<string>(data.bottles.Length);
                    foreach (BottleData bottle in data.bottles)
                    {
                        bottles.Add(CreateBottle(bottle, ref nextBallId));
                        ids.Add(bottle.id);
                    }
                    cabinets.Add(new Cabinet(data.id, data.lockVariant, ids));
                }
            }

            var buttons = new List<PressureButton>();
            if (level.pressureButtons != null)
            {
                foreach (PressureButtonData data in level.pressureButtons)
                {
                    Bottle button = Bottle.CreatePressureButton(data.button.id);
                    if (data.button.balls != null)
                        foreach (BallData ball in data.button.balls) button.Push(new Ball(nextBallId++, ball.color));
                    Bottle controlled = CreateBottle(data.controlledBottle, ref nextBallId);
                    bottles.Add(button);
                    bottles.Add(controlled);
                    buttons.Add(new PressureButton(data.id, button, controlled));
                }
            }

            return new Board(bottles, cabinets, buttons, curtains);
        }

        private static Bottle CreateBottle(BottleData data, ref int nextBallId)
        {
            if (data.type == BottleTypes.Magazine) return CreateMagazine(data, ref nextBallId);

            var bottle = new Bottle(data.id, data.capacity);
            if (data.balls == null) return bottle;

            foreach (BallData ball in data.balls)
            {
                bottle.Push(ball.type == BallTypes.Key
                    ? Ball.CreateKey(nextBallId++, ball.keyVariant, ball.targetCabinetId)
                    : new Ball(nextBallId++, ball.color, ball.mystery));
            }
            return bottle;
        }

        private static Bottle CreateMagazine(BottleData data, ref int nextBallId)
        {
            var visible = new Ball(nextBallId++, data.visibleBall);
            int reserveCount = data.reserveBalls?.Length ?? 0;
            var reserve = new Ball[reserveCount];
            for (int i = 0; i < reserveCount; i++)
                reserve[i] = new Ball(nextBallId++, data.reserveBalls[i]);
            return Bottle.CreateMagazine(data.id, visible, reserve);
        }

        /// <summary>The Color Readers declared in the (validated) level, in file order. Empty for levels without any.</summary>
        public static List<ColorReader> CreateColorReaders(LevelData level)
        {
            if (level?.bottles == null) throw new ArgumentException("Level has no bottles.", nameof(level));

            var readers = new List<ColorReader>();
            foreach (BottleData data in level.bottles)
            {
                if (data.type == BottleTypes.ColorReader)
                    readers.Add(new ColorReader(data.id, data.requiredColor));
            }
            return readers;
        }

        /// <summary>The level's transfer rule: the classic rule, restricted by the level's Color Readers.</summary>
        public static ColorReaderRule CreateTransferRule(LevelData level) =>
            new ColorReaderRule(new ClassicTransferRule(), CreateColorReaders(level));

        /// <summary>
        /// The rule a session plays <paramref name="board"/> with: <see cref="CreateTransferRule(LevelData)"/>, plus the
        /// Locked Cabinet, Pressure Button and Curtain Bottle restrictions read live from the board.
        /// </summary>
        public static ITransferRule CreateTransferRule(LevelData level, Board board) =>
            new CurtainRule(new PressureButtonRule(new CabinetLockRule(CreateTransferRule(level), board), board), board);
    }
}
