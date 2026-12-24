using System;
using UnityEngine;

/// <summary>
/// Body of the Desconhecido: he starts as a blank mannequin and each rapport gift rebuilds part of him. Provisional model
/// (24/12/2026), to be remade once the visual style of the game is settled. The prefab in Resources holds the three stages
/// made so far; the last layer stays on the third until its own stage exists.
/// </summary>
public sealed class UnknownFigure : MonoBehaviour
{
    public const string ResourcePath = "Characters/Desconhecido";

    [Serializable] public sealed class Piece { public Renderer Renderer; public Material[] Materials; }
    [Serializable] public sealed class Stage { public Piece[] Pieces; }

    [SerializeField, Tooltip("Peças visíveis em cada estágio, da camada 0 em diante.")] private Stage[] _stages = Array.Empty<Stage>();

    private int _layers = -1;

    /// <summary>Layers currently built (0..<see cref="Rapport.UnknownMaxLayers"/>).</summary>
    public int Layers => _layers;
    /// <summary>Body pieces currently shown (test seam: never shrinks from one layer to the next).</summary>
    public int SolidParts { get; private set; }

    public static UnknownFigure Create(Transform parent, Vector3 localPosition, int layers)
    {
        var prefab = Resources.Load<UnknownFigure>(ResourcePath);
        if (!prefab) Debug.LogError("Missing Resources/" + ResourcePath + ": the Desconhecido has no body.");
        var figure = prefab ? Instantiate(prefab, parent, false) : new GameObject().AddComponent<UnknownFigure>();
        figure.name = "Desconhecido";
        figure.transform.SetParent(parent, false);
        figure.transform.localPosition = localPosition;
        figure.Rebuild(layers);
        return figure;
    }

    /// <summary>Shows the body for <paramref name="layers"/> revealed layers. No-op when unchanged.</summary>
    public void Rebuild(int layers)
    {
        layers = Mathf.Clamp(layers, 0, Rapport.UnknownMaxLayers);
        if (layers == _layers) return;
        _layers = layers;
        SolidParts = 0;
        if (_stages.Length == 0) return;
        foreach (var stage in _stages) foreach (var piece in stage.Pieces) piece.Renderer.gameObject.SetActive(false);
        foreach (var piece in _stages[Mathf.Min(layers, _stages.Length - 1)].Pieces)
        {
            piece.Renderer.sharedMaterials = piece.Materials;
            piece.Renderer.gameObject.SetActive(true);
            SolidParts++;
        }
    }
}
