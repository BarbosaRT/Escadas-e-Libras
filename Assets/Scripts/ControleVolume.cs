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

    private bool pendente;
    private float salvarEm;

    private System.Collections.IEnumerator Start()
    {
        ConfigurarSlider(mixerMusica, sliderMusica, parametroMusica);
        ConfigurarSlider(mixerSFX, sliderSFX, parametroSFX);
        Salvar();

        // Reaplica depois da inicializacao das fontes e snapshots da cena.
        yield return null;
        Restaurar(mixerMusica, parametroMusica);
        Restaurar(mixerSFX, parametroSFX);
    }

    private void ConfigurarSlider(AudioMixer mixer, Slider slider, string parametro)
    {
        if (mixer == null) return;
        if (!PlayerPrefs.HasKey(parametro))
        {
            PlayerPrefs.SetFloat(parametro, VolumePadrao);
            pendente = true;
        }
        Restaurar(mixer, parametro);
        if (slider == null) return;

        slider.minValue = VolumeMinimo;
        slider.maxValue = 1f;

        // Carrega o valor salvo e aplica no mixer
        float salvo = PlayerPrefs.GetFloat(parametro, VolumePadrao);
        slider.SetValueWithoutNotify(salvo);


        // Atualiza ao mover o slider
        slider.onValueChanged.AddListener(valor =>
        {
            AplicarVolume(mixer, parametro, valor);
            PlayerPrefs.SetFloat(parametro, valor);
            pendente = true;
            salvarEm = Time.unscaledTime + 0.4f;
        });
    }

    private static void Restaurar(AudioMixer mixer, string parametro)
    {
        if (mixer != null)
            AplicarVolume(mixer, parametro, PlayerPrefs.GetFloat(parametro, VolumePadrao));
    }

    private static void AplicarVolume(AudioMixer mixer, string parametro, float valorLinear)
    {
        // Converte linear (0.0001 a 1) para decibéis (-80 a 0)
        float db = Mathf.Log10(Mathf.Clamp(valorLinear, VolumeMinimo, 1f)) * 20f;
        if (!mixer.SetFloat(parametro, db))
            Debug.LogWarning($"Falha ao aplicar {parametro} no mixer {mixer.name}.");
    }

    private void Update()
    {
        if (pendente && Time.unscaledTime >= salvarEm) Salvar();
    }

    private void OnDisable() => Salvar();
    private void OnApplicationPause(bool pausa)
    {
        if (pausa) Salvar();
    }

    private void Salvar()
    {
        if (!pendente) return;
        PlayerPrefs.Save();
        pendente = false;
    }
}