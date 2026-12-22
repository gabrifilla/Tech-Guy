using System.Collections;
using UnityEngine;

/// <summary>On arrival, the follow camera starts on the room's landmark and glides back to the player. Controls stay live.</summary>
public sealed class RoomRevealCamera : MonoBehaviour
{
    [SerializeField] private TechGuy.Cameras.TG_TopDown_Camera _camera;
    [SerializeField] private Transform _player;
    [SerializeField] private Vector3 _landmark;
    [SerializeField, Min(0f)] private float _holdSeconds = .9f;
    [SerializeField, Min(.1f)] private float _glideSeconds = 1.3f;

    public void Configure(TechGuy.Cameras.TG_TopDown_Camera follow, Transform player, Vector3 landmark)
    { _camera = follow; _player = player; _landmark = landmark; }

    private IEnumerator Start()
    {
        var focus = new GameObject("Reveal focus").transform; focus.SetParent(transform, false); focus.position = _landmark;
        _camera.m_Target = focus;
        yield return new WaitForSeconds(_holdSeconds);
        for (float t = 0; t < 1f; t += Time.deltaTime / _glideSeconds)
        { focus.position = Vector3.Lerp(_landmark, _player.position, Mathf.SmoothStep(0, 1, t)); yield return null; }
        _camera.m_Target = _player;
        Destroy(focus.gameObject);
    }

    private void OnDisable() { if (_camera && _player) _camera.m_Target = _player; }
}
