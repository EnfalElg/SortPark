namespace BallSort
{
    /// <summary>
    /// A bottle shape whose balls land on something that reacts to the touch (a Pressure Button's spring platform). The
    /// transfer animator tells it the moment a landing ball first touches its slot (<see cref="OnBallContact"/>) and
    /// plays that ball's impact and bounce relative to the slot's live position, so the surface may move the slot (sink
    /// the platform) while the ball is still bouncing on it. Lives on the bottle view's root next to its
    /// <see cref="IBottleShape"/>; ordinary bottles don't have one and land exactly as before.
    /// </summary>
    public interface ILandingSurface
    {
        /// <summary>
        /// <paramref name="ball"/> has just touched its slot (the end of its flight or fall); its bounce follows.
        /// <paramref name="follow"/> puts the ball where its landing has it now (the live slot plus its bounce): call it
        /// right after moving the slot, so the ball never lags behind the surface. It does nothing once the landing ends.
        /// </summary>
        void OnBallContact(BallView ball, System.Action follow);
    }
}
