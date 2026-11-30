using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Several <see cref="IMoveFollowUp"/>s (e.g. Pressure Buttons and Curtain Bottles) as the one the
    /// <see cref="TransferController"/> takes: each hears every change, and the follow-up of a landing is done once
    /// all of theirs are.
    /// </summary>
    public sealed class MoveFollowUps : IMoveFollowUp
    {
        private readonly List<IMoveFollowUp> parts = new List<IMoveFollowUp>();

        public MoveFollowUps(params IMoveFollowUp[] followUps)
        {
            foreach (IMoveFollowUp followUp in followUps)
                if (followUp != null) parts.Add(followUp);
        }

        public bool IsEmpty => parts.Count == 0;

        public void OnModelChanged(MoveFootprint involved)
        {
            foreach (IMoveFollowUp part in parts) part.OnModelChanged(involved);
        }

        public bool TryPlayAfterLanding(MoveFootprint involved, Action done)
        {
            int pending = 1; // released after every part has started, so a part finishing at once can't end it early
            void Signal()
            {
                if (--pending == 0) done?.Invoke();
            }
            bool playing = false;
            foreach (IMoveFollowUp part in parts)
            {
                pending++;
                if (part.TryPlayAfterLanding(involved, Signal)) playing = true;
                else pending--;
            }
            if (!playing) return false;
            Signal();
            return true;
        }
    }
}
