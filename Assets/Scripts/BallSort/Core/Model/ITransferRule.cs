namespace BallSort
{
    public enum TransferResult
    {
        Allowed,
        SameBottle,
        SourceEmpty,
        SourceCompleted,
        DestinationCompleted,
        DestinationFull,
        ColorMismatch,
        SourceHidden,

        /// <summary>The destination is a Color Reader and the incoming color isn't its required color.</summary>
        ColorReaderMismatch,

        /// <summary>The source is a Color Reader: balls that entered one can't be moved out (only Undo restores them).</summary>
        SourceIsColorReader,

        /// <summary>The source or the destination is hidden in a Locked Cabinet that is still locked.</summary>
        BottleLocked,

        /// <summary>The destination is a Magazine Bottle: it only ever releases balls, it never accepts any.</summary>
        DestinationIsMagazine,

        /// <summary>The source or the destination is a bottle controlled by a Pressure Button that holds no ball.</summary>
        ButtonNotPressed,

        /// <summary>The source or the destination is a Curtain Bottle whose curtain is still closed.</summary>
        BottleCovered
    }

    /// <summary>
    /// Decides whether balls may be selected in a bottle and moved from one bottle to another.
    /// Extension point for future restrictions (locked bottles, frozen balls, ...).
    /// </summary>
    public interface ITransferRule
    {
        /// <summary>Whether the player may pick up balls from <paramref name="source"/>.</summary>
        bool CanSelect(Bottle source);

        TransferResult Evaluate(Bottle source, Bottle destination);
    }
}
