using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Assembly-wide (no namespace): every PlayMode test that runs a real ProgressionDirector writes the meta-progress
/// profile into a throwaway folder, never into Application.persistentDataPath or Docs/. It also keeps the legacy
/// weapon unlock flags readable for the existing bow/spear fixtures.
/// Keep this the ONLY SetUpFixture in the global namespace: with two, the runner executed just one of them and the tests
/// wrote to the developer's real save (21/12/2026). Other assembly-wide defaults are called from here.
/// </summary>
[SetUpFixture]
public sealed class MetaProgressTestIsolation
{
    public static string Directory { get; private set; }

    [OneTimeSetUp]
    public void Redirect()
    {
        Directory = Path.Combine(Path.GetTempPath(), "TechGuyTests", "MetaProgress-" + System.Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(Directory);
        MetaProgressStore.DirectoryOverride = Directory;
        // Existing bow/spear fixtures select weapons through the legacy unlock flags (Fase 1b locks them in the game).
        WeaponLoadout.LegacyUnlockFlagsForTests = true;
        ManaSystemTestDefaults.EnableManaForTests();
    }

    [OneTimeTearDown]
    public void Restore()
    {
        MetaProgressStore.DirectoryOverride = null;
        WeaponLoadout.LegacyUnlockFlagsForTests = false;
        ManaSystemTestDefaults.RestoreGameDefault();
        try { System.IO.Directory.Delete(Directory, true); } catch (System.Exception) { }
    }
}

namespace TechGuy.Tests
{
    /// <summary>Fase 1a: the extraction portal opens only after the victory banner.</summary>
    public static class RunVictoryTestSupport
    {
        /// <param name="nextUniverse">False: the published run ends at this boss, for the tests of the first universe alone.</param>
        public static IEnumerator WaitForPortal(ProgressionDirector director, float timeout = 8f, bool nextUniverse = false)
        {
            if (!nextUniverse) typeof(ProgressionDirector).GetField("_noirTuning", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(director, null);
            float end = Time.realtimeSinceStartup + timeout;
            while (director && !director.ManualExtractionPortal)
            {
                Assert.Less(Time.realtimeSinceStartup, end, "The victory portal did not open after the banner.");
                yield return null;
            }
        }
    }
}
