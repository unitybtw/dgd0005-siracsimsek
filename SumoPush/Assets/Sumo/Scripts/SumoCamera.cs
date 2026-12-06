using UnityEngine;

/// <summary>
/// Presentation-only camera. It keeps the composed arena shot but adds a small drift toward
/// the fighters, shake on impacts and a field-of-view punch. It never touches gameplay.
/// </summary>
public class SumoCamera : MonoBehaviour
{
    public static bool ShakeEnabled = true;

    private static SumoCamera _instance;

    private Camera _camera;
    private Vector3 _basePosition;
    private float _baseFov;
    private float _shake;
    private float _punch;

    private void Awake()
    {
        _instance = this;
        _camera = GetComponent<Camera>();
        _basePosition = transform.position;
        _baseFov = _camera != null ? _camera.fieldOfView : 55f;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void LateUpdate()
    {
        Vector3 focus = Vector3.zero;
        int count = 0;
        SumoGame game = SumoGame.Instance;
        if (game != null)
        {
            if (game.Blue != null) { focus += game.Blue.transform.position; count++; }
            if (game.Orange != null) { focus += game.Orange.transform.position; count++; }
        }
        if (count > 0) focus /= count;
        focus.y = 0f;

        Vector3 target = _basePosition + new Vector3(focus.x * 0.12f, 0f, focus.z * 0.12f);
        transform.position = Vector3.Lerp(transform.position, target, 4f * Time.deltaTime);

        _shake = Mathf.MoveTowards(_shake, 0f, Time.deltaTime * 3f);
        if (_shake > 0f)
            transform.position += Random.insideUnitSphere * (_shake * 0.18f);

        _punch = Mathf.MoveTowards(_punch, 0f, Time.deltaTime * 24f);
        if (_camera != null) _camera.fieldOfView = _baseFov - _punch * 8f;
    }

    public static void Shake(float amount)
    {
        if (_instance == null || !ShakeEnabled) return;
        amount = Mathf.Clamp(amount, 0f, 1f);
        _instance._shake = Mathf.Max(_instance._shake, amount);
        _instance._punch = Mathf.Max(_instance._punch, amount);
    }
}
