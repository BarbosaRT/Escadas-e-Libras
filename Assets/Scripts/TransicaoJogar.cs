using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class TransicaoJogar : MonoBehaviour
{
    [Header("Elementos")]
    [SerializeField] private Button botaoJogar;
    [SerializeField] private Animator animador;
    [SerializeField] private string estadoDoPulo = "jump";

    [Header("Salto")]
    [Tooltip("Tempo do clipe até o início do giro.")]
    [SerializeField, Min(0)] private float preparacao = 0.8f;
    [SerializeField, Min(0.01f)] private float duracaoGiro = 0.72f;
    [Tooltip("Centro da peça no pouso em relação ao centro do Canvas.")]
    [SerializeField] private Vector2 pouso = new Vector2(-6f, 200f);

    [Header("Transição")]
    [SerializeField] private Material materialIris;
    [SerializeField] private Color corDaTransicao = new Color32(46, 125, 50, 255);
    [SerializeField] private string cenaDestino = "Seleção";
    [SerializeField, Min(0.01f)] private float duracaoCobrir = 0.53f;
    [SerializeField, Min(0.01f)] private float duracaoRevelar = 0.62f;

    private bool executando;
    private Scene selecao;
    private int quadroDaCarga;
    private GameObject[] raizes;
    private CanvasGroup interfaceSelecao;

    private void Awake()
    {
        if (botaoJogar != null) botaoJogar.onClick.AddListener(Iniciar);
    }

    private void Start()
    {
        // A ativação de uma cena inteira no quadro do pouso interrompe o giro.
        SceneManager.sceneLoaded += PrepararSelecao;
        SceneManager.LoadSceneAsync(cenaDestino, LoadSceneMode.Additive);
    }

    private void PrepararSelecao(Scene cena, LoadSceneMode modo)
    {
        if (modo != LoadSceneMode.Additive || cena.name != cenaDestino) return;
        SceneManager.sceneLoaded -= PrepararSelecao;
        selecao = cena;
        quadroDaCarga = Time.frameCount;
        raizes = System.Array.FindAll(cena.GetRootGameObjects(), raiz => raiz.activeSelf);
        foreach (var raiz in raizes)
        {
            // Mantém o layout e as fontes prontos sem mostrar a seleção ou receber toques.
            if (raiz.TryGetComponent<Canvas>(out _))
            {
                interfaceSelecao = raiz.AddComponent<CanvasGroup>();
                interfaceSelecao.alpha = 0f;
                interfaceSelecao.interactable = false;
                interfaceSelecao.blocksRaycasts = false;
            }
            else raiz.SetActive(false);
        }
    }

    private void OnDestroy() => SceneManager.sceneLoaded -= PrepararSelecao;

    // O primeiro layout acontece no fim do quadro de carga. O quadro seguinte
    // ainda pode incluir esse custo no delta de tempo do Animator.
    internal bool Pronta => raizes != null && Time.frameCount > quadroDaCarga + 1;

    internal void MostrarSelecao()
    {
        SceneManager.SetActiveScene(selecao);
        foreach (var raiz in gameObject.scene.GetRootGameObjects()) raiz.SetActive(false);
        foreach (var raiz in raizes) raiz.SetActive(true);
        if (interfaceSelecao != null)
        {
            interfaceSelecao.alpha = 1f;
            Destroy(interfaceSelecao);
        }
    }

    private void Iniciar()
    {
        if (executando || TransicaoCircular.EmCurso) return;
        executando = true;
        botaoJogar.interactable = false;

        var objeto = new GameObject("TransicaoCircular", typeof(RectTransform));
        objeto.AddComponent<TransicaoCircular>().Iniciar(animador, materialIris, corDaTransicao,
            this, preparacao, duracaoGiro, pouso, duracaoCobrir, duracaoRevelar);
    }

    internal void IniciarPulo()
    {
        if (animador != null)
        {
            animador.updateMode = AnimatorUpdateMode.UnscaledTime;
            int hash = Animator.StringToHash(estadoDoPulo);
            if (animador.HasState(0, hash))
            {
                animador.enabled = true;
                animador.Play(hash, 0, 0f);
                animador.Update(0f);
            }
        }
    }
}
