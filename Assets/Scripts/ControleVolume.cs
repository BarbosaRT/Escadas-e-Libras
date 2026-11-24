using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

public class ControleVolume : MonoBehaviour
{
    [Header("Música")]
    [SerializeField] private AudioMixer mixerMusica;
    [SerializeField] private Slider sliderMusica;
    [SerializeField] private string parametroMusica = "MusicaVolume";

    [Header("SFX")]
    [SerializeField] private AudioMixer mixerSFX;
    [SerializeField] private Slider sliderSFX;
    [SerializeField] private string parametroSFX = "SFXVolume";

    private const float VolumePadrao = 0.75f;
    private const float VolumeMinimo = 0.0001f;

    private void Awake()
    {
        ConfigurarSlider(mixerMusica, sliderMusica, parametroMusica);
        ConfigurarSlider(mixerSFX, sliderSFX, parametroSFX);
    }

    private void ConfigurarSlider(AudioMixer mixer, Slider slider, string parametro)
    {
        if (mixer == null || slider == null) return;

        slider.minValue = VolumeMinimo;
        slider.maxValue = 1f;

        // Carrega o valor salvo e aplica no mixer
        float salvo = PlayerPrefs.GetFloat(parametro, VolumePadrao);
        slider.SetValueWithoutNotify(salvo);
        AplicarVolume(mixer, parametro, salvo);

        // Atualiza ao mover o slider
        slider.onValueChanged.AddListener(valor =>
        {
            AplicarVolume(mixer, parametro, valor);
            PlayerPrefs.SetFloat(parametro, valor);
        });
    }

    private void AplicarVolume(AudioMixer mixer, string parametro, float valorLinear)
    {
        // Converte linear (0.0001 a 1) para decibéis (-80 a 0)
        float db = Mathf.Log10(Mathf.Clamp(valorLinear, VolumeMinimo, 1f)) * 20f;
        mixer.SetFloat(parametro, db);
    }

    private void OnDestroy()
    {
        if (sliderMusica != null) sliderMusica.onValueChanged.RemoveAllListeners();
        if (sliderSFX != null) sliderSFX.onValueChanged.RemoveAllListeners();
        PlayerPrefs.Save();
    }
}