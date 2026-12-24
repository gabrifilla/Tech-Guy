using NUnit.Framework;
using UnityEngine;

public sealed class ScreenShakePreferenceTests
{
    private const string Key = "TechGuy.Settings.ScreenShake";

    [Test]
    public void ScreenShakeIsOffByDefaultAndSurvivesSaveAndReload()
    {
        bool had = PlayerPrefs.HasKey(Key);
        int previous = PlayerPrefs.GetInt(Key, 0);
        try
        {
            PlayerPrefs.DeleteKey(Key); GamePreferences.ReloadScreenShake();
            Assert.That(GamePreferences.ScreenShake, Is.False);
            Assert.That(GamePreferences.Defaults().ScreenShake, Is.False);
            foreach (bool value in new[] { true, false })
            {
                GamePreferences.SaveScreenShake(value);
                Assert.That(GamePreferences.ScreenShake, Is.EqualTo(value));
                GamePreferences.ReloadScreenShake();
                Assert.That(GamePreferences.Read().ScreenShake, Is.EqualTo(value));
            }
        }
        finally
        {
            if (had) PlayerPrefs.SetInt(Key, previous); else PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save(); GamePreferences.ReloadScreenShake();
        }
    }
}
