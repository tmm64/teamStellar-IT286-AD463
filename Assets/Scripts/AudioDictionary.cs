using System.Collections;
using System.Collections.Generic;
using UnityEngine;


[CreateAssetMenu(fileName = "AudioDictionary", menuName = "ScriptableObjects/AudioDictionaryScriptableObject", order = 1)]
public class AudioDictionary : ScriptableObject
{
    [SerializeField]
    AudioClipItem[] allAudio;

    public AudioClip getClip(string name)
    {

        foreach (AudioClipItem c in allAudio)
        {
            if (c.clipName == name)
            {
                return c.clipFile;
            }
        }

        //if not found, return null
        return null;
    }
}
