using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gradiente leve nas bordas da tela com a cor do jogador da vez (GDD 2.1).
/// A textura do gradiente é gerada por código, então não precisa de nenhum sprite.
///
/// USO: crie uma Image em tela cheia como PRIMEIRO filho do Canvas (para ficar atrás
/// de todo o resto da UI) e adicione este script. As âncoras são ajustadas sozinhas.
/// </summary>
[RequireComponent(typeof(Image))]
public class BordaTurnoUI : MonoBehaviour
{
    [Header("Aparência")]
    [Tooltip("Largura do gradiente em relação à tela (0.3 = 30% a partir de cada borda).")]
    [SerializeField, Range(0.05f, 0.5f)] private float larguraBorda = 0.3f;
    [Tooltip("Quanto maior, mais concentrado fica o gradiente na borda.")]
    [SerializeField, Range(0.5f, 6f)] private float suavidade = 2f;
    [Tooltip("Opacidade máxima da cor na borda.")]
    [SerializeField, Range(0f, 1f)] private float intensidade = 0.6f;
    [SerializeField] private float duracaoTransicao = 0.35f;
    [SerializeField] private int resolucaoTextura = 128;

    private Image imagem;
    private Texture2D textura;
    private Sprite sprite;
    private Coroutine transicao;

    private void Awake()
    {
        imagem = GetComponent<Image>();
        imagem.raycastTarget = false;

        var rt = (RectTransform)transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        GerarSprite();
        imagem.sprite = sprite;
        imagem.type = Image.Type.Simple;
        imagem.color = new Color(1f, 1f, 1f, 0f);
    }

    private void OnDestroy()
    {
        if (sprite != null) Destroy(sprite);
        if (textura != null) Destroy(textura);
    }

    /// <summary>Muda a cor do gradiente (com transição suave).</summary>
    public void DefinirCor(Color cor, bool imediato = false)
    {
        Color alvo = new Color(cor.r, cor.g, cor.b, intensidade);
        Color origem = imagem.color;

        // Primeira vez: nasce já na cor certa, só aparecendo (sem passar por branco).
        if (origem.a < 0.01f) origem = new Color(alvo.r, alvo.g, alvo.b, 0f);

        IniciarTransicao(origem, alvo, imediato);
    }

    public void Esconder(bool imediato = false)
    {
        Color origem = imagem.color;
        Color alvo = new Color(origem.r, origem.g, origem.b, 0f);
        IniciarTransicao(origem, alvo, imediato);
    }

    private void IniciarTransicao(Color origem, Color alvo, bool imediato)
    {
        if (transicao != null) StopCoroutine(transicao);

        if (imediato || duracaoTransicao <= 0f || !isActiveAndEnabled)
        {
            imagem.color = alvo;
            return;
        }

        transicao = StartCoroutine(RotinaTransicao(origem, alvo));
    }

    private IEnumerator RotinaTransicao(Color origem, Color alvo)
    {
        for (float t = 0f; t < duracaoTransicao; t += Time.unscaledDeltaTime)
        {
            imagem.color = Color.Lerp(origem, alvo, t / duracaoTransicao);
            yield return null;
        }

        imagem.color = alvo;
        transicao = null;
    }

    private void GerarSprite()
    {
        int n = Mathf.Max(16, resolucaoTextura);

        textura = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            name = "BordaTurno",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = x / (n - 1f);
                float v = y / (n - 1f);

                // Distância até a borda mais próxima (0 na borda, 0.5 no centro).
                float distancia = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float t = 1f - Mathf.Clamp01(distancia / larguraBorda);
                float alpha = Mathf.Pow(t, suavidade);

                // Pixel branco: a cor vem do tint da Image.
                pixels[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        textura.SetPixels32(pixels);
        textura.Apply(false);

        sprite = Sprite.Create(textura, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }
}