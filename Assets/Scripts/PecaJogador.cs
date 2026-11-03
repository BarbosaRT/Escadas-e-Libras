using UnityEngine;

/// <summary>
/// Peça (boneco) de um jogador no tabuleiro.
/// - Pinta o corpo com a cor do jogador (funciona com SpriteRenderer 2D e com Renderers 3D).
/// - Mostra um outline pulsante quando é a vez deste jogador (GDD 2.1).
/// </summary>
public class PecaJogador : MonoBehaviour
{
    [Header("Corpo (será pintado com a cor do jogador)")]
    [SerializeField] private Renderer[] renderersCorpo;

    [Header("Outline de turno")]
    [Tooltip("Objeto filho que representa o contorno (ex.: cópia maior do sprite atrás da peça).")]
    [SerializeField] private GameObject objetoOutline;
    [Tooltip("Renderers do outline, para pintar com a cor abaixo. Pode ficar vazio.")]
    [SerializeField] private Renderer[] renderersOutline;
    [SerializeField] private Color corOutline = Color.white;
    [SerializeField] private float velocidadePulso = 3f;
    [SerializeField, Range(0f, 0.3f)] private float amplitudePulso = 0.06f;

    public Jogador Jogador { get; private set; }

    private static readonly int IdCor = Shader.PropertyToID("_Color");
    private static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");

    private MaterialPropertyBlock bloco;
    private Vector3 escalaOutlineBase = Vector3.one;
    private bool destacada;

    private void Awake()
    {
        bloco = new MaterialPropertyBlock();

        if (objetoOutline != null)
        {
            escalaOutlineBase = objetoOutline.transform.localScale;
            objetoOutline.SetActive(false);
        }
    }

    private void Update()
    {
        if (!destacada || objetoOutline == null) return;

        float pulso = 1f + Mathf.Sin(Time.unscaledTime * velocidadePulso) * amplitudePulso;
        objetoOutline.transform.localScale = escalaOutlineBase * pulso;
    }

    /// <summary>Liga esta peça a um jogador e aplica a cor dele.</summary>
    public void Configurar(Jogador jogador)
    {
        Jogador = jogador;
        jogador.peca = this;

        Pintar(renderersCorpo, jogador.UnityColor);
        Pintar(renderersOutline, corOutline);
        DefinirDestaque(false);
    }

    /// <summary>Liga/desliga o outline de "esta é a peça que deve ser movimentada".</summary>
    public void DefinirDestaque(bool ativo)
    {
        destacada = ativo;
        if (objetoOutline == null) return;

        objetoOutline.SetActive(ativo);
        if (!ativo) objetoOutline.transform.localScale = escalaOutlineBase;
    }

    private void Pintar(Renderer[] renderers, Color cor)
    {
        if (renderers == null) return;

        foreach (var r in renderers)
        {
            if (r == null) continue;

            if (r is SpriteRenderer sprite)
            {
                sprite.color = cor;
                continue;
            }

            // Renderers 3D: MaterialPropertyBlock evita criar cópias de material.
            r.GetPropertyBlock(bloco);
            bloco.SetColor(IdCor, cor);        // Built-in / Unlit
            bloco.SetColor(IdBaseColor, cor);  // URP / HDRP
            r.SetPropertyBlock(bloco);
        }
    }
}