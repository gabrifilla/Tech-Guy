using UnityEngine;

/// <summary>Puts the gray-box Desconhecido on his piece of the dock. The figure builds itself at run time; no save is read.</summary>
public sealed class NexusDockUnknown : MonoBehaviour
{
    [SerializeField, Range(0, 3), Tooltip("Camadas reconstruídas. No jogo virão do rapport.")] private int _layers;

    private void Awake()
    {
        // Scene reload is off in this project: never leave a second body behind.
        var old = GetComponentInChildren<UnknownFigure>(true);
        if (old) Destroy(old.gameObject);
        UnknownFigure.Create(transform, Vector3.zero, _layers);
    }
}
