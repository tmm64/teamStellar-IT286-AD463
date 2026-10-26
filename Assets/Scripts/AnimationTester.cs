using UnityEngine;
using UnityEngine.InputSystem;

public class AnimationTester : MonoBehaviour
{
    public Animator animator;

    void Update()
    {
        if (Keyboard.current != null && animator != null && Keyboard.current.xKey.wasPressedThisFrame)
        {
            animator.SetTrigger("PlayAnimation");
        }
    }
}