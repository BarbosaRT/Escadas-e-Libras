using UnityEngine;

/// <summary>
/// Uma casa do tabuleiro. Funciona como toggle: o Tabuleiro detecta o clique/toque no tile
/// e decide o que selecionar. Quando selecionado, o tile ganha um highlight:
/// cor do jogador da vez + pulso + leve aumento de escala + brilho opcional.
///
/// REQUISITO: um Collider2D (ou Collider 3D) no tile, para o toque ser detectado.
/// </summary>
public class TileTabuleiro : MonoBehaviour
{
    [Header("Peça")]
    [Tooltip("Onde a peça pisa neste tile. Vazio = centro do tile.")]
    [SerializeField] private Transform pontoDePouso;

    [Header("Trampolim")]
    [Tooltip("Sprite (filho do tile) que mostra o sinal em Libras do trampolim. Vazio = usa o primeiro SpriteRenderer filho. " +
             "O Tabuleiro troca o sprite e liga/desliga este objeto; não precisa preencher à mão.")]
    [SerializeField] private SpriteRenderer spriteTrampolim;

    [Header("Highlight de seleção")]
    [Tooltip("Renderers que serão coloridos. Vazio = todos os renderers do tile e dos filhos.")]
    [SerializeField] private Renderer[] renderersTile;
    [Tooltip("Opcional: objeto filho de brilho/contorno (ex.: sprite de glow) que aparece quando selecionado.")]
    [SerializeField] private GameObject objetoBrilho;
    [Tooltip("Quanto a cor do jogador substitui a cor original do tile.")]
    [SerializeField, Range(0f, 1f)] private float forcaDaCor = 0.55f;
    [Tooltip("Escala do tile selecionado (1 = sem aumento).")]
    [SerializeField] private float escalaSelecionado = 1.08f;
    [SerializeField, Range(0f, 0.2f)] private float amplitudePulso = 0.04f;
    [SerializeField] private float velocidadePulso = 4f;
    [SerializeField] private float velocidadeTransicao = 14f;

    private static readonly int IdCor = Shader.PropertyToID("_Color");
    private static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");

    /// <summary>Posição do tile na lista do tabuleiro (0 = Casa 1).</summary>
    public int Indice { get; private set; }

    /// <summary>Quantas casas o jogador recua ao parar neste tile (0 = sem trampolim).</summary>
    public int RecuoTrampolim { get; private set; }
    public bool TemTrampolim => RecuoTrampolim > 0;

    public Vector3 PosicaoDePouso => pontoDePouso != null ? pontoDePouso.position : transform.position;

    private MaterialPropertyBlock bloco;
    private Color[] coresOriginais;
    private Renderer[] renderersBrilho;
    private Vector3 escalaBase;
    private Color corDestaque = Color.white;
    private bool alvoSelecionado;
    private float atrasoRestante;
    private float intensidade;
    private float fase;

    private void Awake()
    {
        bloco = new MaterialPropertyBlock();
        escalaBase = transform.localScale;
        ResolverSpriteTrampolim();

        // Renderers do brilho (ficam separados dos do tile).
        if (objetoBrilho != null)
        {
            renderersBrilho = objetoBrilho.GetComponentsInChildren<Renderer>(true);
            objetoBrilho.SetActive(false);
        }

        // Renderers do tile: os informados, ou todos os filhos exceto o brilho.
        if (renderersTile == null || renderersTile.Length == 0)
        {
            var todos = GetComponentsInChildren<Renderer>(true);
            var lista = new System.Collections.Generic.List<Renderer>();
            foreach (var r in todos)
            {
                if (objetoBrilho != null && r.transform.IsChildOf(objetoBrilho.transform)) continue;
                if (spriteTrampolim != null && r == spriteTrampolim) continue; // o sinal não é tingido pelo highlight
                lista.Add(r);
            }
            renderersTile = lista.ToArray();
        }

        coresOriginais = new Color[renderersTile.Length];
        for (int i = 0; i < renderersTile.Length; i++)
            coresOriginais[i] = LerCorOriginal(renderersTile[i]);
    }

    private void Update()
    {
        if (atrasoRestante > 0f)
        {
            atrasoRestante -= Time.unscaledDeltaTime;
            if (atrasoRestante > 0f) return;
        }

        if (!alvoSelecionado && intensidade <= 0f) return; // nada a animar

        float alvo = alvoSelecionado ? 1f : 0f;
        float t = 1f - Mathf.Exp(-velocidadeTransicao * Time.unscaledDeltaTime);
        intensidade = Mathf.Lerp(intensidade, alvo, t);
        if (!alvoSelecionado && intensidade < 0.003f) intensidade = 0f;

        Aplicar();
    }

    // ---------- API usada pelo Tabuleiro ----------
    public void Inicializar(Tabuleiro dono, int indice)
    {
        Indice = indice;
        fase = indice * 0.35f; // desfasa o pulso: forma uma "onda" ao longo do caminho
    }

    public void DefinirCorDestaque(Color cor) => corDestaque = cor;

    /// <summary>Liga/desliga o highlight. "atraso" cria o efeito de onda ao selecionar várias casas.</summary>
    public void DefinirSelecionado(bool selecionado, float atraso = 0f)
    {
        alvoSelecionado = selecionado;
        atrasoRestante = selecionado ? Mathf.Max(0f, atraso) : 0f;
    }

    /// <summary>
    /// Define (ou remove, com recuo 0) o trampolim deste tile. Com trampolim, o sprite filho recebe
    /// o sinal em Libras e é ativado; sem trampolim, o GameObject do sprite é desativado.
    /// </summary>
    public void DefinirTrampolim(int recuo, Sprite sinal)
    {
        ResolverSpriteTrampolim();

        // Sem sprite para mostrar, o trampolim não é registrado: nunca existe trampolim invisível.
        if (spriteTrampolim == null)
        {
            RecuoTrampolim = 0;
            if (recuo > 0)
                Debug.LogWarning("[TileTabuleiro] '" + name + "' não tem um SpriteRenderer filho para mostrar o trampolim.", this);
            return;
        }

        RecuoTrampolim = Mathf.Max(0, recuo);

        if (RecuoTrampolim > 0)
        {
            spriteTrampolim.sprite = sinal;
            spriteTrampolim.enabled = true; // garante que o componente também esteja ligado
        }
        spriteTrampolim.gameObject.SetActive(RecuoTrampolim > 0);
    }

    /// <summary>Verdadeiro se este tile tem um sprite filho onde o trampolim pode aparecer.</summary>
    public bool PodeMostrarTrampolim()
    {
        ResolverSpriteTrampolim();
        return spriteTrampolim != null;
    }

    public void RemoverTrampolim() => DefinirTrampolim(0, null);

    private void ResolverSpriteTrampolim()
    {
        if (spriteTrampolim != null) return;

        foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr.gameObject == gameObject) continue; // o próprio tile
            if (objetoBrilho != null && sr.transform.IsChildOf(objetoBrilho.transform)) continue;
            spriteTrampolim = sr;
            return;
        }
    }

    // ---------- Visual ----------
    private void Aplicar()
    {
        float pulso01 = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * velocidadePulso + fase);
        float forca = forcaDaCor * intensidade * (0.75f + 0.25f * pulso01);

        for (int i = 0; i < renderersTile.Length; i++)
        {
            if (renderersTile[i] == null) continue;

            Color original = coresOriginais[i];
            Color alvo = new Color(corDestaque.r, corDestaque.g, corDestaque.b, original.a);
            DefinirCorRenderer(renderersTile[i], Color.Lerp(original, alvo, forca));
        }

        float pulsoEscala = 1f + (pulso01 - 0.5f) * 2f * amplitudePulso;
        float escala = Mathf.Lerp(1f, escalaSelecionado * pulsoEscala, intensidade);
        transform.localScale = escalaBase * escala;

        if (objetoBrilho != null)
        {
            bool visivel = intensidade > 0.001f;
            if (objetoBrilho.activeSelf != visivel) objetoBrilho.SetActive(visivel);

            if (visivel)
            {
                Color brilho = corDestaque;
                brilho.a = intensidade * (0.6f + 0.4f * pulso01);
                foreach (var r in renderersBrilho)
                {
                    if (r != null) DefinirCorRenderer(r, brilho);
                }
            }
        }
    }

    private Color LerCorOriginal(Renderer r)
    {
        if (r == null) return Color.white;
        if (r is SpriteRenderer sprite) return sprite.color;

        var material = r.sharedMaterial;
        if (material != null)
        {
            if (material.HasProperty(IdBaseColor)) return material.GetColor(IdBaseColor);
            if (material.HasProperty(IdCor)) return material.GetColor(IdCor);
        }
        return Color.white;
    }

    private void DefinirCorRenderer(Renderer r, Color cor)
    {
        if (r is SpriteRenderer sprite)
        {
            sprite.color = cor;
            return;
        }

        r.GetPropertyBlock(bloco);
        bloco.SetColor(IdCor, cor);
        bloco.SetColor(IdBaseColor, cor);
        r.SetPropertyBlock(bloco);
    }
}