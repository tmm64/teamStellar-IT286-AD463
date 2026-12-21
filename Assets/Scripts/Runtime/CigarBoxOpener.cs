/*
 * ====================================================================================================
 * CigarBoxOpener.cs  (on the cigar box in the Past scene)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Opens the cigar box in two steps, driven by flags, by turning each part to set Rotation values (the same numbers
 *  as the part's Rotation in the Inspector, around the part's own pivot):
 *   - LID (polySurface5): starts at Lid Closed Rotation (Z 90) and turns to Lid Open Rotation (Z 0) when Lid Open Flag
 *     is set (the first cigar box lock: cigar-box-unlocked1).
 *   - HIDDEN COMPARTMENT (pCube2): stays at Compartment Closed Rotation (X 0) until Compartment Open Flag is set (the
 *     second lock: cigar-box-unlocked2), then turns to Compartment Open Rotation (X -45).
 *  The cigar box model has no real animation in it, so the movement is done here. When the scene loads (or a save is
 *  continued) the box shows the right state straight away.
 *
 * HOW TO SET IT UP
 *  Tools > Models > Set Up Past Cigar Box Opening adds this to the Past scene's lobby cigar box and fills it in.
 *  To adjust, change the Rotation fields (they're the part's Rotation as shown in the Inspector) or Open Seconds.
 *
 * HOW TO ADD ONTO IT
 *  - Another moving part: copy the compartment fields and add it in OnEnable() and OnFlagsChanged().
 * ====================================================================================================
 */

using System.Collections;
using UnityEngine;

public class CigarBoxOpener : MonoBehaviour
{
    [Header("Lid")]
    [Tooltip("The lid part of the model (polySurface5).")]
    public Transform lid;
    [Tooltip("The lid opens when this flag is set (the first cigar box lock).")]
    public string lidOpenFlag = "cigar-box-unlocked1";
    [Tooltip("The lid's Rotation (as in the Inspector) while closed.")]
    public Vector3 lidClosedRotation = new Vector3(0f, 0f, 90f);
    [Tooltip("The lid's Rotation (as in the Inspector) once open.")]
    public Vector3 lidOpenRotation = Vector3.zero;

    [Header("Hidden Compartment")]
    [Tooltip("The hidden compartment's cover (pCube2).")]
    public Transform compartment;
    [Tooltip("The compartment opens when this flag is set (the second cigar box lock).")]
    public string compartmentOpenFlag = "cigar-box-unlocked2";
    [Tooltip("The cover's Rotation (as in the Inspector) while closed.")]
    public Vector3 compartmentClosedRotation = Vector3.zero;
    [Tooltip("The cover's Rotation (as in the Inspector) once open.")]
    public Vector3 compartmentOpenRotation = new Vector3(-45f, 0f, 0f);

    [Header("Movement")]
    [Min(0.05f)] public float openSeconds = 1f;

    private bool lidOpen, compOpen;
    private FlagTracker tracker;

    private void OnEnable()
    {
        tracker = FlagTracker.Current;
        tracker.Changed += OnFlagsChanged;
        lidOpen = Has(lidOpenFlag);
        compOpen = Has(compartmentOpenFlag);
        Set(lid, lidOpen ? lidOpenRotation : lidClosedRotation);
        Set(compartment, compOpen ? compartmentOpenRotation : compartmentClosedRotation);
    }

    private void OnDisable()
    {
        if (tracker != null) tracker.Changed -= OnFlagsChanged;
    }

    private bool Has(string flag) => !string.IsNullOrWhiteSpace(flag) && FlagTracker.Current.HasFlag(flag.Trim());

    private void OnFlagsChanged()
    {
        if (!isActiveAndEnabled) return;
        if (!lidOpen && Has(lidOpenFlag))
        {
            lidOpen = true;
            StartCoroutine(Turn(lid, lidClosedRotation, lidOpenRotation));
        }
        if (!compOpen && Has(compartmentOpenFlag))
        {
            compOpen = true;
            StartCoroutine(Turn(compartment, compartmentClosedRotation, compartmentOpenRotation));
        }
    }

    private IEnumerator Turn(Transform part, Vector3 from, Vector3 to)
    {
        if (part == null) yield break;
        Quaternion a = Quaternion.Euler(from), b = Quaternion.Euler(to);
        for (float t = 0f; t < 1f; t += Time.deltaTime / openSeconds)
        {
            part.localRotation = Quaternion.Slerp(a, b, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        part.localRotation = b;
    }

    private static void Set(Transform part, Vector3 rotation)
    {
        if (part != null) part.localRotation = Quaternion.Euler(rotation);
    }
}
