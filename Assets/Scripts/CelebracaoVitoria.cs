using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using TMPro;

/// <summary>
/// Quando alguém vence: a câmera dá zoom no vencedor, cai confete e a peça fica pulando.
/// Ao começar uma nova partida (OnTurnoIniciado), tudo volta ao normal.
/// Coloque em qualquer objeto da cena do jogo.
/// </summary>
public class CelebracaoVitoria : MonoBehaviour
{
    [Header("Câmera")]
    [SerializeField] private Camera cam;
    [Tooltip("O CameraFollow é desligado durante a comemoração. Vazio = procura na câmera.")]
    [SerializeField] private CameraFollow cameraFollow;
    [Tooltip("Tamanho (orthographicSize) final da câmera. Menor = mais zoom.")]
    [SerializeField] private float tamanhoDoZoom = 2.5f;
    [SerializeField] private float duracaoDoZoom = 1.2f;
    [Tooltip("Altura do ponto focado em relação aos pés da peça.")]
    [SerializeField] private float alturaDoFoco = 0.4f;

    [Header("Confete")]
    [Tooltip("Opcional: seu sistema de partículas de confete (prefab). Vazio = cria um confete simples por código.")]
    [SerializeField] private ParticleSystem prefabConfete;
    [SerializeField] private int ordemDoConfete = 500;
    [SerializeField] private AudioClip somConfete;
    [SerializeField] private AudioMixerGroup mixerSFX;

    [Header("Peça")]
    [SerializeField] private float alturaDoPulo = 1.6f;

    [Header("UI")]
    [Tooltip("Objeto da UI (desativado na cena) com os botões de voltar etc. como filhos. É ativado quando alguém vence.")]
    [SerializeField] private GameObject painelVitoria;
    [Tooltip("Texto (TextMeshPro) que receberá o nome do jogador vencedor.")]
    [SerializeField] private TMP_Text textoVencedor;

    private Coroutine rotinaZoom;
    private ParticleSystem confete;
    private CanvasGroup grupoVitoria;
    private Vector3 escalaTitulo;
    private PecaJogador pecaVencedora;
    private bool comemorando;
    private Vector3 posicaoOriginalCamera;
    private float tamanhoOriginalCamera;

    private void Start()
    {
        if (cam == null) cam = Camera.main;
        if (cam != null)
        {
            posicaoOriginalCamera = cam.transform.position;
            tamanhoOriginalCamera = cam.orthographicSize;
        }
        if (textoVencedor != null)
        {
            escalaTitulo = textoVencedor.transform.localScale;
            textoVencedor.richText = false;
            textoVencedor.textWrappingMode = TextWrappingModes.NoWrap;
            textoVencedor.enableAutoSizing = true;
            textoVencedor.fontStyle = FontStyles.Bold;
            textoVencedor.color = new Color32(54, 51, 50, 255);
        }
        if (painelVitoria != null)
        {
            grupoVitoria = painelVitoria.GetComponent<CanvasGroup>();
            if (grupoVitoria == null) grupoVitoria = painelVitoria.AddComponent<CanvasGroup>();
            grupoVitoria.alpha = 0f;
            painelVitoria.SetActive(true);
            Canvas.ForceUpdateCanvases();
            painelVitoria.SetActive(false);
        }
        if (cam != null) PrepararConfete();
        if (cameraFollow == null && cam != null) cameraFollow = cam.GetComponent<CameraFollow>();

        if (GameManager.Instance == null)
        {
            Debug.LogWarning("[CelebracaoVitoria] Nenhum GameManager na cena.", this);
            return;
        }

        GameManager.Instance.OnVitoria += Comemorar;
        GameManager.Instance.OnTurnoIniciado += AoIniciarTurno;
    }

    private void OnDestroy()
    {
        if (GameManager.Instance == null) return;

        GameManager.Instance.OnVitoria -= Comemorar;
        GameManager.Instance.OnTurnoIniciado -= AoIniciarTurno;
    }

    private void Comemorar(Jogador vencedor)
    {
        if (comemorando || vencedor == null || vencedor.peca == null || cam == null) return;

        comemorando = true;
        pecaVencedora = vencedor.peca;

        if (cameraFollow != null) cameraFollow.enabled = false;

        SoltarConfete();
        pecaVencedora.ComecarComemoracao(alturaDoPulo);

        if (textoVencedor != null) textoVencedor.text = vencedor.nome + " venceu!";
        MostrarPainel(0f);
        if (painelVitoria != null) painelVitoria.SetActive(true);
        rotinaZoom = StartCoroutine(RotinaZoom(pecaVencedora.PosicaoDosPes, true));
    }

    internal void SoltarConfete()
    {
        if (confete == null) return;
        confete.Play();
        if (somConfete == null) return;
        var fonte = gameObject.AddComponent<AudioSource>();
        fonte.outputAudioMixerGroup = mixerSFX;
        fonte.PlayOneShot(somConfete);
        Destroy(fonte, somConfete.length);
    }

    internal void LimparConfete()
    {
        if (confete != null) confete.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void MostrarPainel(float progresso)
    {
        if (grupoVitoria == null) return;
        grupoVitoria.alpha = Mathf.SmoothStep(0f, 1f, progresso);
        grupoVitoria.interactable = grupoVitoria.blocksRaycasts = progresso >= 0.8f;
        if (textoVencedor != null)
        {
            float escala = 1f - 0.16f * Mathf.Pow(1f - progresso, 3f)
                + 0.035f * Mathf.Sin(Mathf.PI * progresso);
            textoVencedor.transform.localScale = escalaTitulo * escala;
        }
    }

    internal IEnumerator ZoomTutorial(Vector3 pouso) => RotinaZoom(() => pouso, false);

    private IEnumerator RotinaZoom(System.Func<Vector3> posicaoDosPes, bool exibirPainel)
    {
        Vector3 inicio = cam.transform.position;
        float tamanhoInicio = cam.orthographicSize;

        for (float t = 0f; t < duracaoDoZoom; t += Time.unscaledDeltaTime)
        {
            float p = Mathf.SmoothStep(0f, 1f, t / duracaoDoZoom);
            if (exibirPainel) MostrarPainel(Mathf.Clamp01(t / 0.38f));

            // Foca nos pés (e não na peça), para a câmera não balançar a cada pulo.
            Vector3 foco = posicaoDosPes() + Vector3.up * alturaDoFoco;
            Vector3 alvo = new Vector3(foco.x, foco.y, inicio.z);

            cam.transform.position = Vector3.Lerp(inicio, alvo, p);
            cam.orthographicSize = Mathf.Lerp(tamanhoInicio, tamanhoDoZoom, p);
            yield return null;
        }

        Vector3 focoFinal = posicaoDosPes() + Vector3.up * alturaDoFoco;
        cam.transform.position = new Vector3(focoFinal.x, focoFinal.y, inicio.z);
        cam.orthographicSize = tamanhoDoZoom;
        if (exibirPainel)
        {
            MostrarPainel(1f);
            rotinaZoom = null;
        }
    }

    // ---------- Confete ----------
    private void PrepararConfete()
    {
        // Preso à câmera, cai do topo da tela mesmo com o zoom.
        float largura = tamanhoDoZoom * cam.aspect * 2f;
        float distancia = Mathf.Abs(cam.transform.position.z);

        confete = prefabConfete != null ? Instantiate(prefabConfete) : CriarConfeteSimples(largura);
        confete.transform.SetParent(cam.transform, false);
        confete.transform.localPosition = new Vector3(0f, tamanhoDoZoom + 0.5f, distancia);
        confete.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // emite para baixo

        var renderer = confete.GetComponent<ParticleSystemRenderer>();
        if (renderer != null) renderer.sortingOrder = ordemDoConfete;

        confete.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private ParticleSystem CriarConfeteSimples(float largura)
    {
        var objeto = new GameObject("Confete");
        var ps = objeto.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var cores = new Gradient { mode = GradientMode.Fixed };
        cores.SetKeys(
            new[]
            {
                new GradientColorKey(new Color32(244, 67, 54, 255), 0.25f),
                new GradientColorKey(new Color32(255, 193, 7, 255), 0.5f),
                new GradientColorKey(new Color32(33, 150, 243, 255), 0.75f),
                new GradientColorKey(new Color32(76, 175, 80, 255), 1f)
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });

        var main = ps.main;
        main.loop = true;
        main.startLifetime = 4f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0.3f;
        main.startColor = new ParticleSystem.MinMaxGradient(cores) { mode = ParticleSystemGradientMode.RandomColor };

        var emissao = ps.emission;
        emissao.rateOverTime = 70f;

        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Box;
        forma.scale = new Vector3(largura, 0.1f, 0.1f);

        var giro = ps.rotationOverLifetime;
        giro.enabled = true;
        giro.z = new ParticleSystem.MinMaxCurve(-4f, 4f);

        var renderer = objeto.GetComponent<ParticleSystemRenderer>();
        renderer.material = new Material(Shader.Find("Sprites/Default"));

        return ps;
    }

    // ---------- Volta ao normal ----------
    private void AoIniciarTurno(Jogador _)
    {
        if (!comemorando) return;

        comemorando = false;

        if (rotinaZoom != null) StopCoroutine(rotinaZoom);
        rotinaZoom = null;

        LimparConfete();

        if (painelVitoria != null) painelVitoria.SetActive(false);

        if (pecaVencedora != null) pecaVencedora.PararComemoracao();
        pecaVencedora = null;

        cam.transform.position = posicaoOriginalCamera;
        cam.orthographicSize = tamanhoOriginalCamera;
        if (cameraFollow != null) cameraFollow.enabled = true;
    }
}
