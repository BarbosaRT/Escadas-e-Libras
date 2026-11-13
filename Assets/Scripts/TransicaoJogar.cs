using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Botão JOGAR: toca o pulo da peça e, depois de um delay, inicia a transição circular
/// (que acontece enquanto a peça ainda pula, ficando por cima dela).
/// </summary>
public class TransicaoJogar : MonoBehaviour
{
    [Header("Elementos")]
    [SerializeField] private Button botaoJogar;
    [Tooltip("Animator da Image do personagem.")]
    [SerializeField] private Animator animador;
    [Tooltip("Nome do STATE de pulo no Animator Controller (o nome do estado, não do clip).")]
    [SerializeField] private string estadoDoPulo = "jump";
    [Tooltip("Usado se o estado não for encontrado.")]
    [SerializeField] private float duracaoPadraoDoPulo = 0.8f;

    [Header("Transição")]
    [Tooltip("Material criado a partir do shader UI/IrisTransition.")]
    [SerializeField] private Material materialIris;
    [Tooltip("Use o conta-gotas para pegar o verde do botão JOGAR.")]
    [SerializeField] private Color corDaTransicao = new Color32(46, 125, 50, 255);
    [SerializeField] private string cenaDestino = "Selecao";
    [Tooltip("Segundos depois do clique até o verde começar a abrir (a peça já está pulando).")]
    [SerializeField] private float atrasoDaTransicao = 0.3f;
    [Tooltip("Duração do verde abrindo e cobrindo a tela.")]
    [SerializeField] private float duracaoCobrir = 0.7f;
    [Tooltip("Duração do buraco abrindo e revelando a cena nova.")]
    [SerializeField] private float duracaoRevelar = 0.8f;
    [Tooltip("Tempo para a peça sumir quando o buraco começa a abrir. 0 = some de uma vez ao fim.")]
    [SerializeField] private float duracaoSumirPersonagem = 0.3f;
    [Tooltip("A íris abre a partir do centro da peça. Desmarcado = centro da tela.")]
    [SerializeField] private bool centrarNoPersonagem = true;

    [Tooltip("Segundos DEPOIS DO CLIQUE em que a cena nova é carregada (com o verde já cobrindo a tela). " +
         "Menor que a duração do pulo = a cena troca antes de o pulo acabar. Negativo = espera o pulo terminar.")]
    [SerializeField] private float momentoDeCarregarCena = 1.2f;
    [Tooltip("Segundos DEPOIS DO CLIQUE em que a peça faz fade-out, mesmo que a animação ainda não tenha acabado. " +
             "Negativo = sem limite (some junto com a revelação).")]
    [SerializeField] private float tempoMaximoDaAnimacao = 3f;

    private bool executando;

    private void Awake()
    {
        if (botaoJogar != null) botaoJogar.onClick.AddListener(Iniciar);
    }

    private void Iniciar()
    {
        if (executando) return;
        executando = true;

        botaoJogar.interactable = false;
        StartCoroutine(Rotina());
    }

    private IEnumerator Rotina()
    {
        float duracaoAnimacao = duracaoPadraoDoPulo;

        if (animador != null)
        {
            animador.enabled = true;
            int hash = Animator.StringToHash(estadoDoPulo);

            if (animador.HasState(0, hash))
            {
                animador.Play(hash, 0, 0f);
                animador.Update(0f);
                duracaoAnimacao = animador.GetCurrentAnimatorStateInfo(0).length;
            }
            else
            {
                Debug.LogWarning("[TransicaoJogar] Estado '" + estadoDoPulo + "' não existe no Animator.", this);
            }
        }

        // Instante (tempo real) em que o pulo termina: a cena só carrega depois disso.
        float instanteDoClique = Time.unscaledTime;
        float fimDaAnimacao = instanteDoClique + duracaoAnimacao;

        // Instante (tempo real) em que a cena pode carregar.
        float instanteDeCarregar = momentoDeCarregarCena >= 0f
            ? instanteDoClique + momentoDeCarregarCena
            : fimDaAnimacao;

        // Instante (tempo real) em que a peça começa o fade-out. Infinito = sem limite.
        float instanteDoFade = tempoMaximoDaAnimacao >= 0f
            ? instanteDoClique + tempoMaximoDaAnimacao
            : float.PositiveInfinity;

        if (atrasoDaTransicao > 0f) yield return new WaitForSecondsRealtime(atrasoDaTransicao);

        var objeto = new GameObject("TransicaoCircular");
        var transicao = objeto.AddComponent<TransicaoCircular>();
        transicao.Iniciar(
            animador != null ? (RectTransform)animador.transform : null,
            materialIris, corDaTransicao, cenaDestino,
            duracaoCobrir, duracaoRevelar, duracaoSumirPersonagem,
            centrarNoPersonagem, instanteDeCarregar, instanteDoFade);
    }
}