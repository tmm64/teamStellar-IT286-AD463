/*
 * ====================================================================================================
 * TextOutline.cs  (on any TextMeshPro text, e.g. the interaction prompt and the crosshair on the player HUD)
 * ====================================================================================================
 * AUTHORSHIP & VERIFICATION
 *  - Created by Peter using Claude Code (Anthropic's AI coding assistant).
 *  - Checked and authenticated by Peter: I have checked this script's functionality, its functionality was checked
 *    and authenticated by me, Peter, and I understand everything that was generated in it.
 *
 * WHAT THIS SCRIPT DOES
 *  Gives a text a dark outline (and optionally a soft shadow) so white text stays readable over bright parts of the
 *  scene, e.g. "F — Inspect". It only changes this text's own copy of the font material, so other texts using the same
 *  font aren't affected.
 *
 * HOW TO USE IT
 *  Add Component > Text Outline on the text. Outline Width 0.2-0.3 is a clear outline; 0 turns it off. Shadow adds
 *  a soft dark shadow underneath for extra contrast. Changes show when you press Play (or on the next Play).
 * ====================================================================================================
 */

using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class TextOutline : MonoBehaviour
{
    [Tooltip("How thick the outline is (0 = none, 0.2-0.3 = clear outline, the maximum is 1).")]
    [Range(0f, 1f)] public float outlineWidth = 0.25f;
    public Color outlineColor = new Color(0f, 0f, 0f, 1f);
    [Tooltip("Also draw a soft dark shadow under the text.")]
    public bool shadow = true;
    public Color shadowColor = new Color(0f, 0f, 0f, 0.6f);
    [Tooltip("How far the shadow is offset (x right, y down) and how soft it is.")]
    public Vector2 shadowOffset = new Vector2(0.6f, -0.6f);
    [Range(0f, 1f)] public float shadowSoftness = 0.4f;

    private void Awake() => Apply();

    private void OnValidate()
    {
        if (Application.isPlaying) Apply();
    }

    public void Apply()
    {
        TMP_Text text = GetComponent<TMP_Text>();
        if (text == null) return;
        // fontMaterial (not fontSharedMaterial) gives this text its own copy, so other texts are untouched.
        Material material = text.fontMaterial;
        text.outlineWidth = outlineWidth;
        text.outlineColor = outlineColor;
        if (material.HasProperty(ShaderUtilities.ID_UnderlayColor))
        {
            if (shadow)
            {
                material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                material.SetColor(ShaderUtilities.ID_UnderlayColor, shadowColor);
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, shadowOffset.x);
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, shadowOffset.y);
                material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, shadowSoftness);
            }
            else material.DisableKeyword(ShaderUtilities.Keyword_Underlay);
        }
        text.UpdateMeshPadding();
        text.SetVerticesDirty();
    }
}
