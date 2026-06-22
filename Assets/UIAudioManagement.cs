using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class UIAudioManagement : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    AudioSource audios;
    // Start is called before the first frame update
    void Start()
    {
        audios = GetComponent<AudioSource>();
    }


    public void OnPointerEnter(PointerEventData eventData)
    {
        if (audios.isPlaying)
        {
            audios.Stop();
        }
        else
        {
            audios.Play();
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (audios.isPlaying)
        {
            audios.Stop();
        }
    }
}
