using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cartão de HUD de um jogador: faixa com a cor, nome, casa atual e último sorteio.
/// O cartão do jogador da vez fica maior e opaco; o outro fica menor e translúcido.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class CartaoJogadorUI : MonoBehaviour
{
    [Header("Elementos")]
    [SerializeField] private Image faixaCor;
    [SerializeField] private TMP_Text textoNome;
    [SerializeField] private TMP_Text textoCasa;
    [Tooltip("Opcional.")]
    [SerializeField] private TMP_Text textoUltimoSorteio;
    [Tooltip("Opcional: seta/ícone que aparece só no jogador da vez.")]
    [SerializeField] private GameObject marcadorTurno;

    [Header("Destaque")]
    [SerializeField] private float escalaAtivo = 1.08f;
    [SerializeField, Range(0f, 1f)] private float alphaInativo = 0.6f;
    [SerializeField] private float velocidadeTransicao = 10f;

    private CanvasGroup grupo;
    private Jogador jogador;
    private float escalaAlvo = 1f;
    private float alphaAlvo = 1f;

    private void Awake()
    {
        grupo = GetComponent<CanvasGroup>();
    }

    private void Update()
    {
        float t = 1f - Mathf.Exp(-velocidadeTransicao * Time.unscaledDeltaTime);
        float escala = Mathf.Lerp(transform.localScale.x, escalaAlvo, t);
        transform.localScale = new Vector3(escala, escala, 1f);
        grupo.alpha = Mathf.Lerp(grupo.alpha, alphaAlvo, t);
    }

    public void Configurar(Jogador novoJogador)
    {
        jogador = novoJogador;

        if (faixaCor != null) faixaCor.color = jogador.UnityColor;
        if (textoNome != null) textoNome.text = jogador.nome;

        Atualizar();
        DefinirAtivo(false, true);
    }

    /// <summary>Atualiza os textos (casa atual, último sorteio).</summary>
    public void Atualizar()
    {
        if (jogador == null) return;

        if (textoCasa != null)
            textoCasa.text = jogador.casaAtual <= 0 ? "Início" : "Casa " + jogador.casaAtual;

        if (textoUltimoSorteio != null)
            textoUltimoSorteio.text = jogador.ultimoNumero >= 0 ? "Sorteio: " + jogador.ultimoNumero : "Sorteio: -";
    }

    public void DefinirAtivo(bool ativo, bool imediato = false)
    {
        escalaAlvo = ativo ? escalaAtivo : 1f;
        alphaAlvo = ativo ? 1f : alphaInativo;

        if (marcadorTurno != null) marcadorTurno.SetActive(ativo);

        if (imediato)
        {
            if (grupo == null) grupo = GetComponent<CanvasGroup>();
            transform.localScale = new Vector3(escalaAlvo, escalaAlvo, 1f);
            grupo.alpha = alphaAlvo;
        }
    }
}