using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;   // needed for Imag

public class DialogueTracker : MonoBehaviour
{


    public Collider devil1bounds;

    public Collider devil2bounds;

    public Collider devil4bounds;

    public Collider angel1bounds;

    public Collider angel2bounds;
    public Collider CakeBounds;

    public Collider SweetRollBounds;

    public Collider TrollBounds;

    public Collider Split;

    public Collider MinotaurBounds;


    static bool one = false;

    static bool two = false;

    static bool three = false;

    static bool four = false;

    static bool five = false;

    static bool six = false;

    static bool seven = false;

    static bool eight = false;

    static bool nine = false;

    static bool ten = false;

    static bool eleven = false;


    public AudioClip PickupNoise;

    private AudioSource audioSource;

    public AudioSource ambiance;

    public AudioSource mazeMusic;
    public AudioClip Announcer;
    private Rigidbody rb;

    [SerializeField] private DialogueBox devil1;

    [SerializeField] private DialogueBox devil2;

    [SerializeField] private DialogueBox devil3;

    [SerializeField] private DialogueBox angel1;

    [SerializeField] private DialogueBox angel2;

    [SerializeField] private DialogueBox angel3;

    [SerializeField] private DialogueBox Cake;

    [SerializeField] private DialogueBox SweetRoll;
    public GameObject cake;

    [SerializeField] private DialogueBox Troll;

    [SerializeField] private DialogueBox Minotaur;

    [SerializeField] private DialogueBox devil4;

    private static int count;

    public Image badge;

    public TextMeshProUGUI countText;



    void Start()
    {
        rb = GetComponent<Rigidbody>();

        audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();


        // Initialize count to zero.
        count = 0;
        // Update the count display.
        SetCountText();
    }

    // Update is called once per frame
    void Update()
    {
        if (devil1bounds.bounds.Contains(rb.position) && !one)
        {
            devil1.Play();

            one = true;

        }
        if (devil2bounds.bounds.Contains(rb.position) && !four)
        {
            devil2.Play();

            four = true;

        }
        if (angel1bounds.bounds.Contains(rb.position) && !two)
        {
            angel1.Play();

            two = true;

        }
        if (angel2bounds.bounds.Contains(rb.position) && !three)
        {
            angel2.Play();

            three = true;

        }
        if (CakeBounds.bounds.Contains(rb.position) && !five)
        {
            Cake.Play();

            five = true;
            cake.SetActive(false);

        }
        if (SweetRollBounds.bounds.Contains(rb.position) && !six)
        {
            SweetRoll.Play();
            
            six = true;

        }
        if (TrollBounds.bounds.Contains(rb.position) && !seven)
        {
            Troll.Play();
            seven = true;

        }
        if (Split.bounds.Contains(rb.position) && !eight)
        {
            devil3.Play();
            angel3.Play();
            eight = true;
            //play maze music
            mazeMusic.Play();
            //stop ambiance
            ambiance.Stop();

        }
        if (MinotaurBounds.bounds.Contains(rb.position) && !nine)
        {
            Minotaur.Play();
            nine = true;

        }
        if (devil4bounds.bounds.Contains(rb.position) && !ten)
        {
            devil4.Play();
            ten = true;
            
        }
    }

    void SetCountText()
    {
        // Update the count text with the current count.
        countText.text = "Count: " + count.ToString();
        if (count >= 10)
        {
            SceneManager.LoadScene("Nature");
        }
    }
    public void dislpayBadge()
    {
        badge.gameObject.SetActive(true);
    }
    public void playNoise()
    {
        audioSource.PlayOneShot(Announcer);
    }
    public void PlayParameter(AudioClip import)
    {
        audioSource.PlayOneShot(import);
    }

    void OnTriggerEnter(Collider other)
    {

        // Check if the object the player collided with has the "PickUp" tag.
        if (other.gameObject.CompareTag("PickUp"))
        {
            audioSource.PlayOneShot(PickupNoise);
            // Deactivate the collided object (making it disappear).
            other.gameObject.SetActive(false);

            // Increment the count of "PickUp" objects collected.
            count = count + 1;

            // Update the count display.
            SetCountText();
        }
    }
    public Animator animator;
    public bool disableCollider = true;
    public float removeAfterSeconds = 0f;   // 0 = leave the body there

    public void Die()
    {
        animator.SetTrigger("Die");

        Collider c = GetComponent<Collider>();
        if (disableCollider && c != null) c.enabled = false;

        if (removeAfterSeconds > 0f) Destroy(gameObject, removeAfterSeconds);
    }
    public void Attack()
    {

        if (removeAfterSeconds > 0f) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
