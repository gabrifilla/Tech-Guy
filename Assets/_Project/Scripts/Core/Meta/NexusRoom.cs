using UnityEngine;

/// <summary>
/// Etapa 5N (14/11/2026): one room of the Nexus. Its floor rectangle (centred on the transform, x/z) is what the camera
/// frames while the player is inside it, and its title is shown once per visit when the player walks in.
/// </summary>
public sealed class NexusRoom : MonoBehaviour
{
    [SerializeField] private string _title = "";
    [SerializeField] private string _subtitle = "";
    [SerializeField] private Vector2 _size = new Vector2(10f, 10f);
    [SerializeField] private Color _accent = Color.white;

    public string Title => _title;
    public string Subtitle => _subtitle;
    public Vector2 Size => _size;
    public Color Accent => _accent;

    public void Configure(string title, string subtitle, Vector2 size, Color accent)
    { _title = title; _subtitle = subtitle; _size = size; _accent = accent; }

    public bool Contains(Vector3 point, float margin = 0f)
    {
        Vector3 local = point - transform.position;
        return Mathf.Abs(local.x) <= _size.x * .5f + margin && Mathf.Abs(local.z) <= _size.y * .5f + margin;
    }

    /// <summary>The point the camera should look at: the player clamped so the view stays inside the room.</summary>
    public Vector3 Frame(Vector3 player, Vector2 halfView)
    {
        Vector3 c = transform.position;
        float x = _size.x * .5f > halfView.x ? Mathf.Clamp(player.x, c.x - _size.x * .5f + halfView.x, c.x + _size.x * .5f - halfView.x) : c.x;
        float z = _size.y * .5f > halfView.y ? Mathf.Clamp(player.z, c.z - _size.y * .5f + halfView.y, c.z + _size.y * .5f - halfView.y) : c.z;
        return new Vector3(x, player.y, z);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = _accent;
        Gizmos.DrawWireCube(transform.position, new Vector3(_size.x, .1f, _size.y));
    }
}
