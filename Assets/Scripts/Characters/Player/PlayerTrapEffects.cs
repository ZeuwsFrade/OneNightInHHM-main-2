using System.Collections;
using UnityEngine;

public class PlayerTrapEffects : MonoBehaviour
{
    [SerializeField] private FirstPersonController playerController;

    private Coroutine currentEffect;

    void Awake()
    {
        if (playerController == null) playerController = GetComponent<FirstPersonController>();
    }

    public void ApplySlowEffect(float slowFactor, float duration, bool affectSpeed, bool affectJump)
    {
        if (playerController == null) return;
        ClearSlowEffect();

        if (duration <= 0f) return;
        float multiplier = Mathf.Clamp01(slowFactor);
        playerController.MovementMultiplier = affectSpeed ? multiplier : 1f;
        playerController.JumpMultiplier = affectJump ? multiplier : 1f;
        currentEffect = StartCoroutine(ExpireSlowEffect(duration));
    }

    private IEnumerator ExpireSlowEffect(float duration)
    {
        yield return new WaitForSeconds(duration);
        currentEffect = null;
        ClearSlowEffect();
    }

    void OnDisable()
    {
        ClearSlowEffect();
    }

    private void ClearSlowEffect()
    {
        if (currentEffect != null)
        {
            StopCoroutine(currentEffect);
            currentEffect = null;
        }

        if (playerController == null) return;
        playerController.MovementMultiplier = 1f;
        playerController.JumpMultiplier = 1f;
    }
}
