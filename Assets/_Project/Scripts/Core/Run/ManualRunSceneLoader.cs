using System;
using System.Collections;
using UnityEngine;

public interface IManualRunSceneLoader
{
    bool CanLoad(string scene);
    IEnumerator Load(string scene, Action<bool> completed);
}

public sealed class ManualRunSceneLoader : IManualRunSceneLoader
{
    public bool CanLoad(string scene) => Application.CanStreamedLevelBeLoaded(scene);
    public IEnumerator Load(string scene, Action<bool> completed)
    {
        bool? loaded = null;
        SceneTransition.Load(scene, result => loaded = result);
        // Never retry while a previous operation can still complete.
        while (loaded == null) yield return null;
        completed(loaded.Value);
    }
}

public enum ManualReturnState { Idle, Loading, Failed, Completed }
