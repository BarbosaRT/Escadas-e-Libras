using System.Collections;
using UnityEngine;

/// <summary>
/// Faz um painel de UI deslizar para dentro e para fora da tela.
/// A posição em que o painel está na cena é a posição "visível" (final).
/// Usado pela roleta, que entra deslizando pelo canto esquerdo (GDD 2.3).
///
/// USO: coloque no mesmo objeto da roleta (ou no pai dela). O objeto deve ser filho
/// direto do Canvas (ou de um painel em tela cheia), pois a borda da tela é calculada
/// em relação ao pai.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PainelDeslizante : MonoBehaviour
{
    public enum Lado { Esquerda, Direita, Topo, Embaixo }

    [SerializeField] private Lado ladoDeOrigem = Lado.Esquerda;
    [SerializeField] private float duracaoEntrada = 0.6f;
    [SerializeField] private float duracaoSaida = 0.4f;
    [Tooltip("Folga extra além da borda da tela, para o painel sumir por completo.")]
    [SerializeField] private float margemExtra = 40f;
    [SerializeField] private AnimationCurve curvaEntrada = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private AnimationCurve curvaSaida = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    public bool Visivel { get; private set; } = true;

    private RectTransform rt;
    private Vector2 posVisivel;
    private int versao;

    private readonly Vector3[] cantosPainel = new Vector3[4];
    private readonly Vector3[] cantosPai = new Vector3[4];

    private void Awake()
    {
        rt = (RectTransform)transform;
        posVisivel = rt.anchoredPosition;
    }

    /// <summary>Desliza para a posição visível. Use com "yield return".</summary>
    public IEnumerator Mostrar() => Animar(true);

    /// <summary>Desliza para fora da tela. Use com "yield return".</summary>
    public IEnumerator Esconder() => Animar(false);

    /// <summary>Joga o painel para fora da tela sem animação.</summary>
    public void EsconderImediato()
    {
        versao++;
        Visivel = false;
        rt.anchoredPosition = CalcularPosEscondida();
    }

    public void MostrarImediato()
    {
        versao++;
        Visivel = true;
        rt.anchoredPosition = posVisivel;
    }

    private IEnumerator Animar(bool mostrar)
    {
        int minhaVersao = ++versao; // uma chamada nova cancela a animação anterior
        Visivel = mostrar;

        Vector2 inicio = rt.anchoredPosition;
        Vector2 fim = mostrar ? posVisivel : CalcularPosEscondida();
        float duracao = mostrar ? duracaoEntrada : duracaoSaida;
        AnimationCurve curva = mostrar ? curvaEntrada : curvaSaida;

        if (duracao <= 0f || (inicio - fim).sqrMagnitude < 0.01f)
        {
            rt.anchoredPosition = fim;
            yield break;
        }

        for (float t = 0f; t < duracao; t += Time.unscaledDeltaTime)
        {
            if (minhaVersao != versao) yield break;
            rt.anchoredPosition = Vector2.LerpUnclamped(inicio, fim, curva.Evaluate(t / duracao));
            yield return null;
        }

        if (minhaVersao == versao) rt.anchoredPosition = fim;
    }

    /// <summary>Posição em que o painel está totalmente fora da tela, no lado de origem.</summary>
    private Vector2 CalcularPosEscondida()
    {
        var pai = rt.parent as RectTransform;
        if (pai == null) return posVisivel + Vector2.left * 2000f;

        // Mede com o painel na posição visível, depois devolve onde estava.
        Vector2 atual = rt.anchoredPosition;
        rt.anchoredPosition = posVisivel;

        rt.GetWorldCorners(cantosPainel);
        pai.GetWorldCorners(cantosPai);

        Vector3 painelMin = pai.InverseTransformPoint(cantosPainel[0]);
        Vector3 painelMax = pai.InverseTransformPoint(cantosPainel[2]);
        Vector3 paiMin = pai.InverseTransformPoint(cantosPai[0]);
        Vector3 paiMax = pai.InverseTransformPoint(cantosPai[2]);

        rt.anchoredPosition = atual;

        Vector2 deslocamento;
        switch (ladoDeOrigem)
        {
            case Lado.Esquerda: deslocamento = new Vector2(paiMin.x - painelMax.x - margemExtra, 0f); break;
            case Lado.Direita: deslocamento = new Vector2(paiMax.x - painelMin.x + margemExtra, 0f); break;
            case Lado.Topo: deslocamento = new Vector2(0f, paiMax.y - painelMin.y + margemExtra); break;
            default: deslocamento = new Vector2(0f, paiMin.y - painelMax.y - margemExtra); break;
        }

        return posVisivel + deslocamento;
    }
}