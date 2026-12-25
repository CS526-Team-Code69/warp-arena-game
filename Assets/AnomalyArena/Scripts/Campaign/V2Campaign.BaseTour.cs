using UnityEngine;

namespace AnomalyArena
{
    /// <summary>
    /// When the guided tour of the base runs (V2CampaignUi.BaseTour.cs): once a run, on the arrival at the end of Day 0. It waits for the
    /// arrival's lines rules.tutorialLineWait at most, and they go on over it. Meanwhile the page takes no click
    /// (V2CampaignUi.HoldBaseForTour), so nothing is bought before the tour's first step points at the skills.
    /// Only on the fifth pass's pages (V5HudKit.On).
    /// </summary>
    public sealed partial class V2Campaign
    {
        // The tour has begun in this run (or could not): it never comes again.
        bool baseTourBegun;
        // When the arrival's visit first ticked (Time.unscaledTime; below 0 before).
        float baseTourSince = -1f;

        /// <summary>A new run (StartRun): the tour may come again.</summary>
        void ResetBaseTour() { baseTourBegun = false; baseTourSince = -1f; }

        /// <summary>Each frame of a base visit (Update).</summary>
        void TickBaseTour()
        {
            if (baseTourBegun || !ui || !BaseAfterTutorial || !V5HudKit.On) return;
            if (baseTourSince < 0f) baseTourSince = Time.unscaledTime;
            if (SpeechBusy && Time.unscaledTime < baseTourSince + rules.tutorialLineWait)
            {
                if (!ui.BaseTourRunning) ui.HoldBaseForTour();
                return;
            }
            baseTourBegun = true;
            ui.StartBaseTour();
        }
    }
}
