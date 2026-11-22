using UnityEngine;

// Plays a flipbook (a list of textures) once each time Play() is called, then hides itself.
// Put this on a Quad (or any mesh with a Renderer) that sits at the end of the barrel.
public class MuzzleFlash : MonoBehaviour
{
    [Header("Animation")]
    [Tooltip("The muzzle flash frames, in order.")]
    [SerializeField] private Texture2D[] frames;
    [Tooltip("Frames per second. Higher = shorter flash.")]
    [SerializeField] private float fps = 40f;

    [Header("Look")]
    [Tooltip("Spin the flash to a random angle each shot so it doesn't look repetitive.")]
    [SerializeField] private bool randomRoll = true;
    [Tooltip("Keep the quad facing the camera while it plays (recommended for a flat quad).")]
    [SerializeField] private bool faceCamera = true;
    [Tooltip("Optional: a Light (child of the muzzle) that flashes along with the animation.")]
    [SerializeField] private Light flashLight;

    private Renderer rend;
    private Material mat;
    private int textureId;
    private float startTime;
    private float roll;
    private bool playing;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        mat = rend.material; // a private copy, so the original material asset isn't modified

        // URP/HDRP materials use _BaseMap, the built-in pipeline uses _MainTex
        textureId = Shader.PropertyToID(mat.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex");

        Stop();
    }

    public void Play()
    {
        if (frames == null || frames.Length == 0) return;

        startTime = Time.time;
        roll = randomRoll ? Random.Range(0f, 360f) : 0f;
        playing = true;

        rend.enabled = true;
        if (flashLight != null) flashLight.enabled = true;

        ShowFrame(0);
        UpdateRotation();
    }

    void Update()
    {
        if (!playing) return;

        int frame = (int)((Time.time - startTime) * fps);
        if (frame >= frames.Length)
        {
            Stop();
            return;
        }
        ShowFrame(frame);
    }

    void LateUpdate()
    {
        if (playing) UpdateRotation(); // after the camera/gun have moved this frame
    }

    private void ShowFrame(int index)
    {
        mat.SetTexture(textureId, frames[index]);
    }

    private void UpdateRotation()
    {
        if (faceCamera && Camera.main != null)
            transform.rotation = Camera.main.transform.rotation * Quaternion.Euler(0f, 0f, roll);
    }

    private void Stop()
    {
        playing = false;
        if (rend != null) rend.enabled = false;
        if (flashLight != null) flashLight.enabled = false;
    }

    void OnDestroy()
    {
        if (mat != null) Destroy(mat);
    }
}