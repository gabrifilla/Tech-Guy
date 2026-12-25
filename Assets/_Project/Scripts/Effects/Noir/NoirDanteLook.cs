using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps Dante the only colour of a noir room: a light that nothing else receives (the noir shaders ignore lights), a brighter
/// pigment and a thicker lilac contour. Only property blocks, so his materials stay as they are in every other scene, and
/// all of it is undone when the last noir room goes away.
/// </summary>
[DisallowMultipleComponent]
public sealed class NoirDanteLook : MonoBehaviour
{
    private const float Pigment = 1.55f, ContourWidth = .042f, LightIntensity = 6f;
    private static readonly Color Contour = new Color(.78f, .52f, 1f);
    private static readonly int BaseId = Shader.PropertyToID("_BaseColor"), LineId = Shader.PropertyToID("_OutlineColor"),
        WidthId = Shader.PropertyToID("_OutlineWidth"), BackId = Shader.PropertyToID("_OutlineBack");

    private readonly List<Renderer> _body = new List<Renderer>();
    private MaterialPropertyBlock _block;
    private Light _light;

    public static void On(PlayerActor player)
    {
        if (!player) return;
        if (!player.TryGetComponent(out NoirDanteLook look)) look = player.gameObject.AddComponent<NoirDanteLook>();
        look.enabled = true;
    }

    private void OnEnable()
    {
        _block ??= new MaterialPropertyBlock();
        foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            // Only the current look of Dante draws his contour behind the body.
            var material = renderer.sharedMaterial; if (!material || !material.HasProperty(BackId) || material.GetFloat(BackId) <= 0f) continue;
            renderer.GetPropertyBlock(_block);
            _block.SetColor(BaseId, material.GetColor(BaseId) * Pigment); _block.SetColor(LineId, Contour); _block.SetFloat(WidthId, ContourWidth);
            renderer.SetPropertyBlock(_block); _body.Add(renderer);
        }
        if (!_light)
        {
            _light = new GameObject("Luz do Dante no noir").AddComponent<Light>(); _light.transform.SetParent(transform, false);
            _light.type = LightType.Point; _light.color = new Color(1f, .95f, 1f); _light.range = 5f; _light.intensity = LightIntensity; _light.shadows = LightShadows.None;
        }
        _light.enabled = true;
    }

    // From the side of the camera, which always looks along +z, whatever way he is turned.
    private void LateUpdate()
    {
        if (!NoirPalette.Active) { enabled = false; return; }
        _light.transform.position = transform.position + new Vector3(-.7f, 2.5f, -1.8f);
    }

    private void OnDisable()
    {
        foreach (var renderer in _body) if (renderer) renderer.SetPropertyBlock(null); // whoever animates one writes it again every frame
        _body.Clear(); if (_light) _light.enabled = false;
    }
}
