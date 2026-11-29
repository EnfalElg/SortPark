using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Shows Key Balls a move consumed: the burst, the key's flight and its cabinet opening. Lets the gameplay layer
    /// wait for the cabinets to open (input stays locked meanwhile) without knowing how they are drawn.
    /// </summary>
    public interface IKeyActivationPresenter
    {
        /// <summary>
        /// Plays <paramref name="activations"/> (already applied to the model). <paramref name="onOpened"/> runs once
        /// every cabinet's door has retracted (its bottles are visible); fragments may still be falling. It is dropped
        /// if a resync resets the presentation first.
        /// </summary>
        void Play(IReadOnlyList<KeyActivation> activations, Action onOpened);
    }
}
