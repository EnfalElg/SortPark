using System;

namespace BallSort
{
    /// <summary>
    /// Pressure Button + button-controlled bottle: a short capacity-1 button bottle whose spring platform is pressed by
    /// any ball on it, and the long bottle it controls. The controlled bottle is playable only while the button holds a
    /// ball: with the button empty nothing may be poured into it, taken out of it or selected in it
    /// (<see cref="PressureButtonRule"/>), so it is never an available move either.
    ///
    /// Pressed means "holds a ball" in the model, nothing else: selecting or lifting the button's ball, cancelling or a
    /// rejected move never release it; only a committed move out (or an Undo / Restart that empties it) does, and a
    /// committed move in (or an Undo that puts the ball back) presses it. Snapshots already restore the button's
    /// contents, so Undo and Restart need no extra state.
    ///
    /// The button bottle never completes (<see cref="Bottle.IsPressureButton"/>), so it must be empty to win. A completed
    /// controlled bottle stays completed and locked by the normal completion rule, pressed or not.
    /// </summary>
    public sealed class PressureButton
    {
        /// <summary>The button holds exactly one ball.</summary>
        public const int ButtonCapacity = 1;

        /// <summary>The controlled bottle's capacity: its long tube is fixed artwork drawn for exactly four balls.</summary>
        public const int ControlledCapacity = 4;

        public string Id { get; }
        public Bottle Button { get; }
        public Bottle Controlled { get; }

        public PressureButton(string id, Bottle button, Bottle controlled)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Pressure button id is required.", nameof(id));
            Button = button ?? throw new ArgumentNullException(nameof(button));
            Controlled = controlled ?? throw new ArgumentNullException(nameof(controlled));
            if (!button.IsPressureButton) throw new ArgumentException($"Bottle '{button.Id}' is not a Pressure Button bottle.", nameof(button));
            if (button == controlled) throw new ArgumentException("A button can't control itself.", nameof(controlled));
            Id = id;
        }

        /// <summary>A ball rests on the button.</summary>
        public bool IsPressed => !Button.IsEmpty;

        /// <summary>Whether <paramref name="bottle"/> is this button's controlled bottle and the button is not pressed.</summary>
        public bool Blocks(Bottle bottle) => bottle == Controlled && !IsPressed;

        public override string ToString() => $"PressureButton({Id}: {Button.Id} -> {Controlled.Id}, {(IsPressed ? "pressed" : "released")})";
    }
}
