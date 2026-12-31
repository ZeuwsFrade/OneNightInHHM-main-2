using UnityEngine;
using UnityEngine.SceneManagement;


[RequireComponent(typeof(FirstPersonController))]
public sealed class PlazaCapture : MonoBehaviour
{
    private bool caught;

    private void OnCollisionEnter(Collision collision) => Capture(collision);
    private void OnCollisionStay(Collision collision) => Capture(collision);

    private void Capture(Collision collision)
    {
        if (caught || !collision.gameObject.TryGetComponent<ChuckAI>(out var ai) || ai.IsStunned) return;
        caught = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene("DeathMenu");
    }

}
