using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ico's scales as the life bar: each one holds a tenth of the maximum and drains from the top. The scales a hit takes life
/// from shake in place, and one that runs out breaks in two.
/// </summary>
public sealed class LifeScalesView : MonoBehaviour
{
    private const float ShakeSeconds = .35f, ShakePixels = 5f, BreakSeconds = .45f;

    [SerializeField] private Image[] _bases, _fills, _frames;
    [SerializeField] private Sprite _full, _empty, _open;

    // NonSerialized: a recompile would otherwise bring the arrays back empty instead of null.
    [System.NonSerialized] private Vector2[] _baseRest, _fillRest, _frameRest;
    [System.NonSerialized] private float[] _shakeAge, _breakAge;
    [System.NonSerialized] private Image[] _halves; // Two for each scale, made the first time it breaks.
    [System.NonSerialized] private Vector2[] _halfRest;

    public void Bind(Image[] bases, Image[] fills, Image[] frames, Sprite full, Sprite empty, Sprite open)
    { _bases = bases; _fills = fills; _frames = frames; _full = full; _empty = empty; _open = open; }

    public void Show(float ratio)
    {
        float filled = Mathf.Clamp01(ratio) * _bases.Length;
        for (int i = 0; i < _bases.Length; i++)
        {
            float amount = Mathf.Clamp01(filled - i);
            // Alive with almost nothing left still shows a line of red.
            if (i == 0 && ratio > 0f) amount = Mathf.Max(amount, .08f);
            bool partial = amount > 0f && amount < .999f;
            _bases[i].sprite = partial ? _open : amount > 0f ? _full : _empty;
            _fills[i].enabled = _frames[i].enabled = partial;
            if (partial) _fills[i].fillAmount = amount;
        }
    }

    /// <summary>Damage only; healing, a new maximum and life spent on purpose just call <see cref="Show"/>.</summary>
    public void Hurt(float before, float after)
    {
        if (!gameObject.activeInHierarchy) return;
        Prepare();
        int count = _bases.Length;
        for (int i = 0; i < count; i++)
        {
            float had = Mathf.Clamp01(before * count - i), has = Mathf.Clamp01(after * count - i);
            if (had - has <= .0001f) continue;
            // Damage every few frames lets the shake finish instead of holding the scale at its first frame.
            if (_shakeAge[i] >= ShakeSeconds * .5f) _shakeAge[i] = 0f;
            if (has <= 0f) Break(i);
        }
        enabled = true;
    }

    /// <summary>Everything back in its place at once.</summary>
    public void Settle()
    {
        if (_shakeAge == null) return;
        for (int i = 0; i < _shakeAge.Length; i++)
        {
            _shakeAge[i] = _breakAge[i] = float.MaxValue; Move(i, Vector2.zero);
            for (int half = i * 2; half < i * 2 + 2; half++) if (_halves[half]) _halves[half].enabled = false;
        }
    }

    private void OnDisable() => Settle();

    private void Prepare()
    {
        if (_shakeAge != null) return;
        int count = _bases.Length;
        _baseRest = new Vector2[count]; _fillRest = new Vector2[count]; _frameRest = new Vector2[count];
        _shakeAge = new float[count]; _breakAge = new float[count]; _halves = new Image[count * 2]; _halfRest = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            _baseRest[i] = _bases[i].rectTransform.anchoredPosition; _fillRest[i] = _fills[i].rectTransform.anchoredPosition;
            _frameRest[i] = _frames[i].rectTransform.anchoredPosition; _shakeAge[i] = _breakAge[i] = float.MaxValue;
        }
    }

    // Game time: pause and hit-stop hold it together with the rest of the hit.
    private void Update()
    {
        if (_shakeAge == null) { enabled = false; return; }
        bool live = false; float delta = Time.deltaTime;
        for (int i = 0; i < _shakeAge.Length; i++)
        {
            if (_shakeAge[i] < ShakeSeconds)
            {
                float age = _shakeAge[i] += delta, left = 1f - Mathf.Clamp01(age / ShakeSeconds);
                Move(i, new Vector2(Mathf.Cos(age * 75f), Mathf.Sin(age * 58f) * .6f) * (ShakePixels * left * left)); live = true;
            }
            if (_breakAge[i] < BreakSeconds) { _breakAge[i] += delta; Fly(i); live = true; }
        }
        if (!live) enabled = false;
    }

    private void Move(int i, Vector2 offset)
    {
        if (_bases[i]) _bases[i].rectTransform.anchoredPosition = _baseRest[i] + offset;
        if (_fills[i]) _fills[i].rectTransform.anchoredPosition = _fillRest[i] + offset;
        if (_frames[i]) _frames[i].rectTransform.anchoredPosition = _frameRest[i] + offset;
    }

    private void Break(int i)
    {
        for (int half = 0; half < 2; half++)
        {
            int slot = i * 2 + half;
            if (!_halves[slot])
            {
                var scale = _bases[i].rectTransform; var piece = new GameObject("Broken half", typeof(RectTransform)).AddComponent<Image>();
                var rect = piece.rectTransform; rect.SetParent(scale.parent, false); rect.SetAsLastSibling();
                rect.anchorMin = scale.anchorMin; rect.anchorMax = scale.anchorMax; rect.sizeDelta = scale.sizeDelta; rect.pivot = new Vector2(.5f, .5f);
                _halfRest[i] = _baseRest[i] + Vector2.Scale(new Vector2(.5f, .5f) - scale.pivot, scale.rect.size);
                piece.sprite = _full; piece.preserveAspect = _bases[i].preserveAspect; piece.raycastTarget = false;
                piece.type = Image.Type.Filled; piece.fillMethod = Image.FillMethod.Horizontal; piece.fillAmount = .5f;
                piece.fillOrigin = (int)(half == 0 ? Image.OriginHorizontal.Left : Image.OriginHorizontal.Right);
                _halves[slot] = piece;
            }
            _halves[slot].enabled = true;
        }
        _breakAge[i] = 0f; Fly(i);
    }

    private void Fly(int i)
    {
        float age = _breakAge[i], t = Mathf.Clamp01(age / BreakSeconds);
        for (int half = 0; half < 2; half++)
        {
            var piece = _halves[i * 2 + half]; float side = half == 0 ? -1f : 1f; var rect = piece.rectTransform;
            rect.anchoredPosition = _halfRest[i] + new Vector2(side * (3f + 60f * age), 70f * age - 420f * age * age);
            rect.localRotation = Quaternion.Euler(0f, 0f, -side * 55f * t); rect.localScale = Vector3.one * Mathf.Lerp(1.2f, .85f, t);
            piece.color = new Color(1f, 1f, 1f, 1f - t * t); piece.enabled = t < 1f;
        }
    }
}
