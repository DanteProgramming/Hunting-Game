using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.InputSystem;

[RequireComponent(typeof(AudioSource))]
public class DialogueBox : MonoBehaviour
{
    [System.Serializable]
    public class Line
    {
        [TextArea] public string text;
        [Tooltip("Seconds per letter for this line (smaller = faster). Leave at 0 to use the box's Char Delay.")]
        public float charDelay = 0f;
        public Sprite portrait;   // optional: leave empty for no portrait
        public AudioClip voice;   // optional: leave empty to use the default voice

        [Header("Yes / No choice")]
        [Tooltip("Tick to show Yes / No when this line finishes typing.")]
        public bool askYesNo = false;
        public UnityEvent onYes;   // runs when the player picks Yes
        public UnityEvent onNo;    // runs when the player picks No
    }

    [Header("Drag these in")]
    [SerializeField] private TMP_Text textBox;      // a "Text - TextMeshPro" object
    [SerializeField] private Image portraitImage;   // optional

    [Header("Dialogue")]
    [SerializeField] private Line[] lines;

    [Header("Settings")]
    [Tooltip("Default seconds per letter. Any line with its own Char Delay above 0 uses that instead.")]
    [SerializeField] private float charDelay = 0.04f;
    [SerializeField] private AudioClip defaultVoice;
    [SerializeField] private Key confirmKey = Key.E;   // skips typing / goes to the next line

    [Header("Text effects")]
    [SerializeField] private float shakeAmount = 1.5f;
    [SerializeField] private float waveAmount = 3f;
    [SerializeField] private float waveSpeed = 8f;
    [SerializeField] private float rainbowSpeed = 0.5f;

    [Header("Yes / No choice (optional)")]
    [SerializeField] private GameObject choiceRoot;   // parent object holding the Yes and No texts
    [SerializeField] private TMP_Text yesText;
    [SerializeField] private TMP_Text noText;
    [SerializeField] private Color selectedColor = Color.yellow;
    [SerializeField] private Color normalColor = Color.white;

    [Header("Skipping")]
    [Tooltip("Tick to stop the player skipping this dialogue. Each line then moves on by itself after the hold time.")]
    [SerializeField] private bool unskippable = false;
    [Tooltip("For unskippable dialogues: seconds a line stays on screen after it finishes typing.")]
    [SerializeField] private float unskippableHoldTime = 2f;

    [Header("Player")]
    [SerializeField] private bool freezePlayer = false;   // tick to stop the player moving while this dialogue is on screen

    [Header("Optional")]
    public UnityEvent onFinished;

    private AudioSource audioSource;
    private bool running;
    private bool skipRequested;

    // ---- per-line data filled in by ParseMarkup ----
    private class CharFx { public bool shake, wave, rainbow; }
    private readonly List<CharFx> fx = new List<CharFx>();          // effects for each visible character
    private readonly List<float> delays = new List<float>();        // typing delay for each visible character
    private readonly Dictionary<int, float> pauses = new Dictionary<int, float>();  // pause before a character
    private string plain = "";   // the visible characters only
    private string clean = "";   // text handed to TextMeshPro (rich-text tags kept, {effect} tags removed)
    private bool hasFx;

    // Shared by every DialogueBox: only one plays at a time, the rest wait in line
    private static DialogueBox active;
    private static readonly Queue<DialogueBox> waiting = new Queue<DialogueBox>();

    // True while any dialogue is on screen (handy for freezing the player)
    public static bool IsAnyPlaying { get { return active != null; } }

    // The most recent Yes / No answer given on this box (true = Yes)
    public bool LastAnswerYes { get; private set; }

    // True while the dialogue that is currently on screen has "Freeze Player" ticked
    public static bool PlayerFrozen { get { return active != null && active.freezePlayer; } }

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        if (choiceRoot != null) choiceRoot.SetActive(false);
    }

    private void OnDisable()
    {
        running = false;
        if (active == this) active = null;
    }

    private void Update()
    {
        if (running && hasFx) AnimateText();
    }

    // Call this to start the dialogue. If another one is playing, this one waits its turn.
    public void Play()
    {
        if (running || waiting.Contains(this)) return;

        if (active != null)
        {
            waiting.Enqueue(this);
            return;
        }

        Begin();
    }

    private void Begin()
    {
        active = this;
        gameObject.SetActive(true);
        StartCoroutine(Run());
    }

    private static void StartNext()
    {
        while (waiting.Count > 0)
        {
            DialogueBox next = waiting.Dequeue();
            if (next != null)   // skip any that were destroyed (e.g. scene reload)
            {
                next.Begin();
                return;
            }
        }
    }

    private bool ConfirmPressed()
    {
        return Keyboard.current != null && Keyboard.current[confirmKey].wasPressedThisFrame;
    }

    // Waits t seconds, but stops early (and sets skipRequested) if the confirm key is pressed
    private IEnumerator WaitOrSkip(float t)
    {
        while (t > 0)
        {
            if (!unskippable && ConfirmPressed()) { skipRequested = true; yield break; }
            t -= Time.deltaTime;
            yield return null;
        }
    }

    // Turns "Hi {shake}there{/shake}{pause=0.5}!" into plain text + per-character effects.
    // Tags: {shake} {wave} {rainbow} {pause=0.5} {speed=0.1} and their {/...} closers.
    // TextMeshPro tags such as <color=red> are passed straight through.
    private void ParseMarkup(string raw, float baseDelay)
    {
        fx.Clear(); delays.Clear(); pauses.Clear();
        StringBuilder sbClean = new StringBuilder();
        StringBuilder sbPlain = new StringBuilder();
        bool shake = false, wave = false, rainbow = false;
        float speed = baseDelay;

        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];

            if (c == '{')
            {
                int end = raw.IndexOf('}', i);
                if (end > i)
                {
                    string tag = raw.Substring(i + 1, end - i - 1).Trim().ToLowerInvariant();
                    i = end;

                    if (tag == "shake") shake = true;
                    else if (tag == "/shake") shake = false;
                    else if (tag == "wave") wave = true;
                    else if (tag == "/wave") wave = false;
                    else if (tag == "rainbow") rainbow = true;
                    else if (tag == "/rainbow") rainbow = false;
                    else if (tag == "/speed") speed = baseDelay;
                    else if (tag.StartsWith("speed="))
                    {
                        float v;
                        if (float.TryParse(tag.Substring(6), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                            speed = v;
                    }
                    else if (tag.StartsWith("pause="))
                    {
                        float p;
                        if (float.TryParse(tag.Substring(6), NumberStyles.Float, CultureInfo.InvariantCulture, out p))
                        {
                            int at = sbPlain.Length;
                            float old;
                            pauses[at] = pauses.TryGetValue(at, out old) ? old + p : p;
                        }
                    }
                    continue;
                }
            }

            if (c == '<')
            {
                int end = raw.IndexOf('>', i);
                if (end > i)
                {
                    sbClean.Append(raw, i, end - i + 1);   // keep TextMeshPro tags, don't count them as letters
                    i = end;
                    continue;
                }
            }

            sbClean.Append(c);
            sbPlain.Append(c);
            fx.Add(new CharFx { shake = shake, wave = wave, rainbow = rainbow });
            delays.Add(speed);
        }

        clean = sbClean.ToString();
        plain = sbPlain.ToString();

        hasFx = false;
        foreach (CharFx f in fx)
            if (f.shake || f.wave || f.rainbow) { hasFx = true; break; }
    }

    // Moves / recolours the letters every frame for shake, wave and rainbow
    private void AnimateText()
    {
        textBox.ForceMeshUpdate();
        TMP_TextInfo info = textBox.textInfo;
        int count = Mathf.Min(info.characterCount, fx.Count);
        int revealed = textBox.maxVisibleCharacters;

        for (int i = 0; i < count && i < revealed; i++)
        {
            CharFx f = fx[i];
            if (!(f.shake || f.wave || f.rainbow)) continue;

            TMP_CharacterInfo ch = info.characterInfo[i];
            if (!ch.isVisible) continue;

            int mi = ch.materialReferenceIndex;
            int vi = ch.vertexIndex;
            Vector3[] verts = info.meshInfo[mi].vertices;
            Color32[] cols = info.meshInfo[mi].colors32;

            if (f.shake || f.wave)
            {
                Vector3 offset = Vector3.zero;
                if (f.shake)
                    offset += new Vector3(Random.Range(-shakeAmount, shakeAmount),
                                          Random.Range(-shakeAmount, shakeAmount), 0f);
                if (f.wave)
                    offset += new Vector3(0f, Mathf.Sin(Time.time * waveSpeed + i * 0.6f) * waveAmount, 0f);

                for (int j = 0; j < 4; j++) verts[vi + j] += offset;
            }

            if (f.rainbow)
            {
                Color32 col = Color.HSVToRGB(Mathf.Repeat(Time.time * rainbowSpeed + i * 0.08f, 1f), 0.8f, 1f);
                for (int j = 0; j < 4; j++) cols[vi + j] = col;
            }
        }

        for (int m = 0; m < info.meshInfo.Length; m++)
        {
            info.meshInfo[m].mesh.vertices = info.meshInfo[m].vertices;
            info.meshInfo[m].mesh.colors32 = info.meshInfo[m].colors32;
            textBox.UpdateGeometry(info.meshInfo[m].mesh, m);
        }
    }

    // Shows which answer is selected: ">Yes" in the highlight colour, " No" in the normal colour
    private void ShowChoice(bool yes)
    {
        if (yesText != null)
        {
            yesText.text = yes ? ">Yes" : " Yes";
            yesText.color = yes ? selectedColor : normalColor;
        }
        if (noText != null)
        {
            noText.text = yes ? " No" : ">No";
            noText.color = yes ? normalColor : selectedColor;
        }
    }

    // Left / Right arrows move between Yes and No, the confirm key picks one
    private IEnumerator AskYesNo(Line line)
    {
        bool yes = true;
        choiceRoot.SetActive(true);
        ShowChoice(yes);
        yield return null;   // ignore the press that finished the typing

        while (!ConfirmPressed())
        {
            if (Keyboard.current != null)
            {
                if (Keyboard.current.leftArrowKey.wasPressedThisFrame && !yes) { yes = true; ShowChoice(yes); }
                if (Keyboard.current.rightArrowKey.wasPressedThisFrame && yes) { yes = false; ShowChoice(yes); }
            }
            yield return null;
        }

        choiceRoot.SetActive(false);
        LastAnswerYes = yes;
        if (yes) line.onYes?.Invoke();
        else line.onNo?.Invoke();
    }

    private IEnumerator Run()
    {
        running = true;
        yield return null; // ignore the press that started the dialogue

        foreach (Line line in lines)
        {
            if (choiceRoot != null) choiceRoot.SetActive(false);

            if (portraitImage != null)
            {
                portraitImage.gameObject.SetActive(line.portrait != null);
                portraitImage.sprite = line.portrait;
                portraitImage.preserveAspect = true;
            }

            AudioClip voice = line.voice != null ? line.voice : defaultVoice;

            // The whole line is laid out up front and only revealed letter by letter,
            // so a word that won't fit is already on the next line before it appears.
            float lineDelay = line.charDelay > 0f ? line.charDelay : charDelay;
            ParseMarkup(line.text, lineDelay);
            textBox.text = clean;
            textBox.maxVisibleCharacters = 0;
            textBox.ForceMeshUpdate();

            int total = Mathf.Min(plain.Length, textBox.textInfo.characterCount);
            skipRequested = false;

            // Type out the line
            for (int i = 0; i < total; i++)
            {
                float pause;
                if (pauses.TryGetValue(i, out pause))
                {
                    yield return StartCoroutine(WaitOrSkip(pause));
                    if (skipRequested) break;
                }

                textBox.maxVisibleCharacters = i + 1;
                char c = plain[i];

                if (voice != null && !char.IsWhiteSpace(c))
                {
                    audioSource.Stop();   // cut off the previous blip so they don't pile up
                    audioSource.PlayOneShot(voice);
                }

                // Longer pause after punctuation (not after the very last letter)
                float wait = delays[i];
                if (",.!?".IndexOf(c) >= 0 && i < total - 1) wait *= 6f;

                yield return StartCoroutine(WaitOrSkip(wait));
                if (skipRequested) break;
            }

            // Pressing the button while typing shows the whole line at once
            textBox.maxVisibleCharacters = 99999;

            audioSource.Stop();   // silence the voice once the line is done

            yield return null;
            if (line.askYesNo && choiceRoot != null)
                yield return StartCoroutine(AskYesNo(line));             // Yes / No instead of a normal wait
            else if (unskippable)
                yield return new WaitForSeconds(unskippableHoldTime);   // can't press to continue, so it moves on by itself
            else
                yield return new WaitUntil(ConfirmPressed);              // wait for a press to go to the next line
            yield return null;
        }

        running = false;
        active = null;
        onFinished?.Invoke();
        StartNext();              // hand over to the next waiting dialogue, if any
        gameObject.SetActive(false);
    }
}