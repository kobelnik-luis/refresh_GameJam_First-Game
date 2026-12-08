using System.Collections;
using UnityEngine;

public class SonsTelaPreta : MonoBehaviour
{
    [SerializeField] private AudioSource[] audioList;

    void Start()
    {
        StartCoroutine(TocarEmSequencia());
    }

    IEnumerator TocarEmSequencia()
    {
        foreach (AudioSource audio in audioList)
        {
            audio.Play();
            yield return new WaitWhile(() => audio.isPlaying);   // espera este áudio terminar
        }
    }
}