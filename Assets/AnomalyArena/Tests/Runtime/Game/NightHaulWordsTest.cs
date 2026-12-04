using System;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using UnityEngine;

namespace AnomalyArena
{
    /// <summary>The night note's sentence about what a death would cost (V2Campaign.HaulAtRiskWords) names only what the player carries, in
    /// both languages: no "0 alloy, 0 alien energy and 1 dark matter".</summary>
    [TestFixture]
    public class NightHaulWordsTest
    {
        const string Scene = "Assets/AnomalyArena/Scenes/ArenaV2.unity";

        [Test, LoadScene(Scene), Category("Integration"), Timeout(60000)]
        public async Task TheHaulAtRisk_NamesOnlyWhatIsCarried_InBothLanguages()
        {
            await Awaitable.NextFrameAsync();
            await Until(() => GameManager.Instance && ArenaText.Ready, 12f, "scene and localization");
            bool startedChinese = ArenaText.IsChinese;
            var locale = new GameObject("test locale").AddComponent<ArenaLocaleButton>();
            try
            {
                foreach (var code in new[] { "zh-Hans", "en" })
                {
                    locale.localeCode = code;
                    locale.SelectLocale();
                    bool chinese = code.StartsWith("zh");
                    await Until(() => ArenaText.Ready && ArenaText.IsChinese == chinese, 12f, "locale " + code);
                    Assert.That(V2Campaign.HaulAtRiskWords(0, 0, 0), Is.Empty, "nothing carried, nothing said");
                    Assert.That(V2Campaign.HaulAtRiskWords(0, 0, 1), Is.EqualTo(chinese ? "现在倒下，会丢掉身上的暗物质 1，回到基地就能存下。"
                        : "If you fall now, you lose the 1 dark matter you carry; reach the base to keep it. "), "one currency carried");
                    Assert.That(V2Campaign.HaulAtRiskWords(3, 0, 2), Is.EqualTo(chinese ? "现在倒下，会丢掉身上的合金 3、暗物质 2，回到基地就能存下。"
                        : "If you fall now, you lose the 3 alloy and 2 dark matter you carry; reach the base to keep them. "), "two currencies carried");
                    Assert.That(V2Campaign.HaulAtRiskWords(3, 2, 1), Is.EqualTo(chinese ? "现在倒下，会丢掉身上的合金 3、异星能量 2、暗物质 1，回到基地就能存下。"
                        : "If you fall now, you lose the 3 alloy, 2 alien energy and 1 dark matter you carry; reach the base to keep them. "), "all three carried");
                    Assert.That(V2Campaign.HaulAtRiskWords(0, 4, 0), Does.Not.Contain(" 0").And.Not.Contain("0 "), "no currency named with nothing carried");
                }
            }
            finally
            {
                locale.localeCode = startedChinese ? "zh-Hans" : "en";
                locale.SelectLocale();
                UnityEngine.Object.Destroy(locale.gameObject);
            }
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
