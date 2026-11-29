
using UnityEngine;
using System.Collections;

[RequireComponent(typeof(Animator))]
public class NPCIdleController : MonoBehaviour
{
    [Header("Animator")]
    [SerializeField] private Animator animator;

    [Header("Available Idle States")]
    [SerializeField]
    private string[] idleStates =
    {
        "Cold_Idle_01",
        "Cold_Idle_02",
        "Cold_Idle_03",
        "Cold_Idle_04",
        "Idle_Stance_01",
        "Idle_Stance_02",
        "Looking_Around_Idle_01",
        "Looking_Around_Idle_02",
        "Coughing_Idle"
    };

    [Header("Timing")]
    [SerializeField] private float minWait = 2f;
    [SerializeField] private float maxWait = 6f;

    [Header("Transitions")]
    [SerializeField] private float blendDuration = 0.3f;

    private int lastAnimation = -1;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
    }

    private void Start()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            Debug.LogError("NPC needs an Animator with a Controller!", this);
            enabled = false;
            return;
        }

        if (idleStates == null || idleStates.Length == 0)
        {
            Debug.LogError("No idle states assigned!", this);
            enabled = false;
            return;
        }

        StartCoroutine(IdleAnimationLoop());
    }

    private IEnumerator IdleAnimationLoop()
    {
        while (true)
        {
            int index = GetRandomAnimation();

            string stateName = idleStates[index];
            string fullPath = "Base Layer." + stateName;

            int stateHash = Animator.StringToHash(fullPath);

            // Check that the state exists.
            if (!animator.HasState(0, stateHash))
            {
                Debug.LogWarning(
                    "Animation state not found: " + fullPath,
                    this
                );

                lastAnimation = index;
                yield return new WaitForSeconds(1f);
                continue;
            }

            // Blend into the selected animation.
            animator.CrossFadeInFixedTime(
                fullPath,
                blendDuration,
                0
            );

            lastAnimation = index;

            // Wait until the selected animation becomes active.
            yield return new WaitUntil(() =>
                !animator.IsInTransition(0) &&
                animator.GetCurrentAnimatorStateInfo(0).fullPathHash == stateHash
            );

            // Let the animation complete at least one cycle.
            yield return new WaitUntil(() =>
                animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f
            );

            // Random pause before the next animation.
            float waitTime = Random.Range(minWait, maxWait);

            yield return new WaitForSeconds(waitTime);
        }
    }

    private int GetRandomAnimation()
    {
        if (idleStates.Length <= 1)
            return 0;

        int index;

        do
        {
            index = Random.Range(0, idleStates.Length);
        }
        while (index == lastAnimation);

        return index;
    }
}
