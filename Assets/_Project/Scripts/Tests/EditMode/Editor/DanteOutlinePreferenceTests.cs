using NUnit.Framework;
using UnityEngine;

public sealed class DanteOutlinePreferenceTests
{
    private const string Key = "TechGuy.Settings.DanteOutline";

    [Test]
    public void DanteOutlineIsOffByDefaultAndSurvivesSaveAndReload()
    {
        bool had = PlayerPrefs.HasKey(Key);
        int previous = PlayerPrefs.GetInt(Key, 0);
        try
        {
            PlayerPrefs.DeleteKey(Key); GamePreferences.ReloadDanteOutline();
            Assert.That(GamePreferences.DanteOutline, Is.False);
            Assert.That(GamePreferences.Defaults().DanteOutline, Is.False);
            foreach (bool value in new[] { true, false })
            {
                GamePreferences.SaveDanteOutline(value);
                Assert.That(GamePreferences.DanteOutline, Is.EqualTo(value));
                GamePreferences.ReloadDanteOutline();
                Assert.That(GamePreferences.Read().DanteOutline, Is.EqualTo(value));
            }
        }
        finally
        {
            if (had) PlayerPrefs.SetInt(Key, previous); else PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save(); GamePreferences.ReloadDanteOutline();
        }
    }
}
