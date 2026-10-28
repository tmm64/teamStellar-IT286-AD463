using UnityEngine;

/**
 * Interface for objects that can be interacted with.
 * Any object with an Interact method can be targeted by player_Interact.
 */
public interface IInteractable
{
    void Interact();
}
