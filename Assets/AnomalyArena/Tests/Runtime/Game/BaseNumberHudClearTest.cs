using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>The base's damage numbers stay off the HUD's plates (V2Campaign.Base.cs BaseNumberOnHud, HudPlates): a hit at a point of
    /// the world that the screen shows under a plate (the goal plate at the top left) shows no number; a hit in the open shows one.</summary>
    [TestFixture]
    public class BaseNumberHudClearTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";

        [Test, LoadScene(Scene), Category("Integration"), Timeout(90000)]
        public async Task ABaseNumberUnderAHudPlate_IsLeftOut_AndOneInTheOpenShows()
        {
            var (game, campaign) = await StartStory();
            campaign.DebugBeginAfternoon(1);
            Assume.That((campaign.Day, campaign.Stage), Is.EqualTo((1, CampaignStage.Dusk)), "day 1's afternoon");
            game.player.ProtectFor(600f);
            await Seconds(1f);
            var cam = game.cam;
            Assume.That(cam, Is.Not.Null, "the game camera");

            // A plate at the top left of the screen (the vitals or the goal plate), and the ground point the screen shows at its middle.
            var plate = HudPlates.DebugPlates.Where(r => r.center.x < Screen.width * .35f && r.center.y > Screen.height * .5f)
                .OrderByDescending(r => r.width * r.height).FirstOrDefault();
            Assume.That(plate.width, Is.GreaterThan(0f), "a HUD plate at the top left");
            Vector3 under = Ground(cam, plate.center + Vector2.down * (plate.height * .25f));
            Vector3 open = Ground(cam, new Vector2(Screen.width * .5f, Screen.height * .4f));

            int shown = campaign.DebugBaseNumbersShown, hidden = campaign.DebugBaseNumbersHidden;
            campaign.DamageBase(0, 1f, under);
            await Seconds(.6f);
            Assert.That((campaign.DebugBaseNumbersShown, campaign.DebugBaseNumbersHidden), Is.EqualTo((shown, hidden + 1)),
                $"a hit at {under}, which the screen shows under the plate {plate}, shows no number");

            campaign.DamageBase(1, 1f, open);
            await Seconds(.6f);
            Assert.That((campaign.DebugBaseNumbersShown, campaign.DebugBaseNumbersHidden), Is.EqualTo((shown + 1, hidden + 1)),
                $"a hit at {open}, in the open middle of the screen, shows its number");
        }

        /// <summary>The point of the ground (y = 0) that the screen shows at this pixel.</summary>
        static Vector3 Ground(Camera cam, Vector2 pixel)
        {
            var ray = cam.ScreenPointToRay(pixel);
            float t = Mathf.Abs(ray.direction.y) > 1e-4f ? -ray.origin.y / ray.direction.y : 0f;
            return Query.Flat(ray.origin + ray.direction * t);
        }

        static async Task<(GameManager, V2Campaign)> StartStory()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && GameManager.Instance.didStart && ArenaText.Ready && WorldMap.Active, 20f, "scene, localization and map initialize");
            var game = GameManager.Instance;
            Assume.That(game.TryGetComponent(out V2Campaign campaign) && campaign.isActiveAndEnabled && campaign.rules, Is.True, "the scene has the V2 campaign");
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!game.CampaignRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"StartCampaign timed out in {game.RunPhase}");
                game.ExecuteUiCommand(ArenaUiCommand.StartCampaign, -1);
                await Awaitable.NextFrameAsync();
            }
            await Until(() => campaign.Stage == CampaignStage.Tutorial && game.State == GameState.Playing, 30f, "Day 0's walk begins");
            return (game, campaign);
        }

        static async Task Seconds(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) await Awaitable.NextFrameAsync();
        }

        static async Task Until(Func<bool> completed, float timeout, string operation)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (!completed())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Timed out waiting for: " + operation);
                await Awaitable.NextFrameAsync();
            }
        }
    }
}
