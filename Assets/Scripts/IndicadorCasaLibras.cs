using UnityEngine;

/// <summary>
/// GameObject (prefab) que mostra o sinal em Libras do número de uma casa.
/// Estrutura esperada do prefab:
///
///   IndicadorCasaLibras   (este script)
///   └── Sprite            (filho com um SpriteRenderer, que recebe o sprite do número)
///
/// Usado pelo Tabuleiro quando o jogador erra: o indicador mostra a casa onde a peça está e vai
/// contando até a casa certa, que é destacada com outra cor.
/// </summary>
public class IndicadorCasaLibras : MonoBehaviour
{
    [Tooltip("SpriteRenderer do filho que mostra o sinal. Vazio = o primeiro SpriteRenderer encontrado nos filhos.")]
    [SerializeField] private SpriteRenderer renderizador;

    [Tooltip("Sinais em Libras em ordem: Elemento 0 = casa 1, Elemento 1 = casa 2 ... Elemento 8 = casa 9.\n" +
             "Casas fora dessa lista (ex.: 10 em diante, ou 0) não mostram nada.")]
    [SerializeField] private Sprite[] spritesPorCasa = new Sprite[9];

    [Header("Cores")]
    [SerializeField] private Color corNormal = Color.white;
    [Tooltip("Cor do sprite quando chega na casa certa.")]
    [SerializeField] private Color corCasaCerta = new Color(0.30f, 0.85f, 0.35f);

    private void Awake()
    {
        if (renderizador == null) renderizador = GetComponentInChildren<SpriteRenderer>();
        if (renderizador != null) renderizador.enabled = false;
    }

    /// <summary>
    /// Mostra o sinal da casa informada. Devolve false (e esconde o sprite) se não houver sinal para ela.
    /// </summary>
    public bool MostrarCasa(int casa, bool casaCerta)
    {
        if (renderizador == null) return false;

        int indice = casa;
        bool temSprite = indice >= 0 && indice < spritesPorCasa.Length && spritesPorCasa[indice] != null;

        renderizador.enabled = temSprite;
        if (temSprite)
        {
            renderizador.sprite = spritesPorCasa[indice];
            renderizador.color = casaCerta ? corCasaCerta : corNormal;
        }
        return temSprite;
    }

    /// <summary>Faz o sprite ser desenhado por cima da peça.</summary>
    public void DesenharAcimaDe(PecaJogador peca)
    {
        if (renderizador == null || peca == null) return;

        var spritesDaPeca = peca.GetComponentsInChildren<SpriteRenderer>();
        if (spritesDaPeca.Length == 0) return;

        int maiorOrdem = int.MinValue;
        foreach (var sprite in spritesDaPeca) maiorOrdem = Mathf.Max(maiorOrdem, sprite.sortingOrder);

        renderizador.sortingLayerID = spritesDaPeca[0].sortingLayerID;
        renderizador.sortingOrder = maiorOrdem + 1;
    }
}