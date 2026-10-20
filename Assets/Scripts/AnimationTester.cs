using UnityEngine;
using UnityEngine.InputSystem;

public class AnimationTest : MonoBehaviour
{
    public Animator animator;

    void Update()
    {
        if (Keyboard.current.xKey.wasPressedThisFrame)
        {
            animator.SetTrigger("PlayAnimation");
        }
    }
}