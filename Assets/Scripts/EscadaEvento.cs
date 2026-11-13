using System.Collections;
using UnityEngine;

/// <summary>
/// Escada do evento especial. A escada é construída de baixo para cima: uma máscara revela o
/// sprite aos poucos (com fade-in) enquanto um brilhinho percorre a frente da construção.
/// Prefab: um objeto com este script e um SpriteRenderer (filho ou no próprio objeto).
/// </summary>
public class EscadaEvento : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField] private SpriteRenderer render;
    [Tooltip("Sprites da escada: posição 0 = avanço de 1 casa, 1 = 2 casas, 2 = 3 casas (PNG com fundo transparente).")]
    [SerializeField] private Sprite[] spritesPorTamanho = new Sprite[3];

    [Header("Posicionamento")]
    [Tooltip("Gira a escada para acompanhar a reta entre a casa de saída e a de chegada.")]
    [SerializeField] private bool alinharComOTrecho = true;
    [Tooltip("Inclinação natural do desenho (a arte pende ~20° para a direita). Ajuste se a escada ficar torta.")]
    [SerializeField] private float ajusteDeRotacao = 20f;
    [SerializeField] private float multiplicadorDeEscala = 1f;
    [SerializeField] private Vector3 deslocamento = Vector3.zero;

    [Header("Animação")]
    [SerializeField] private float duracaoConstrucao = 1.3f;
    [SerializeField] private float duracaoFadeOut = 0.5f;
    [SerializeField] private Color corBrilho = new Color(1f, 0.93f, 0.55f, 1f);

    private SpriteMask mascara;
    private ParticleSystem brilho;
    private Sprite spriteBranco;

    /// <summary>Escolhe o sprite, escala e posiciona a escada entre os dois pontos (posição dos pés).</summary>
    public void Posicionar(Vector3 inicio, Vector3 fim, int casas)
    {
        if (render == null) render = GetComponentInChildren<SpriteRenderer>();

        int i = Mathf.Clamp(casas - 1, 0, spritesPorTamanho.Length - 1);
        render.sprite = spritesPorTamanho[i];

        Vector3 meio = (inicio + fim) * 0.5f;
        transform.position = new Vector3(meio.x, meio.y, transform.position.z) + deslocamento;

        Vector3 direcao = fim - inicio;
        if (alinharComOTrecho)
        {
            float angulo = Vector2.SignedAngle(Vector2.up, direcao);
            transform.rotation = Quaternion.Euler(0f, 0f, angulo + ajusteDeRotacao);
        }

        float alturaSprite = render.sprite.bounds.size.y;
        if (alturaSprite > 0.001f)
            transform.localScale = Vector3.one * (direcao.magnitude / alturaSprite * multiplicadorDeEscala);

        PrepararMascara();
        PrepararBrilho();

        render.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        SetAlfa(0f);
        mascara.transform.localScale = new Vector3(mascara.transform.localScale.x, 0f, 1f);
    }

    private void PrepararMascara()
    {
        if (mascara != null) return;

        // Sprite branco de 1x1 unidade com o pivô embaixo: crescer a escala Y "sobe" a máscara.
        spriteBranco = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0f), 4f);

        var objeto = new GameObject("MascaraConstrucao");
        objeto.transform.SetParent(render.transform, false);
        mascara = objeto.AddComponent<SpriteMask>();
        mascara.sprite = spriteBranco;

        Bounds b = render.sprite.bounds;
        objeto.transform.localPosition = new Vector3(b.center.x, b.min.y - 0.02f, 0f);
        objeto.transform.localScale = new Vector3(b.size.x * 1.3f, b.size.y + 0.04f, 1f);
    }

    private void PrepararBrilho()
    {
        if (brilho != null) return;

        var objeto = new GameObject("BrilhoConstrucao");
        objeto.transform.SetParent(transform, false);
        brilho = objeto.AddComponent<ParticleSystem>();
        brilho.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = brilho.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        main.startColor = corBrilho;
        main.gravityModifier = -0.05f; // sobem de leve

        var emissao = brilho.emission;
        emissao.rateOverTime = 0f; // ligado só durante a construção

        var forma = brilho.shape;
        forma.shapeType = ParticleSystemShapeType.Box;
        forma.scale = new Vector3(render.sprite.bounds.size.x * transform.lossyScale.x, 0.05f, 0.01f);

        var cor = brilho.colorOverLifetime;
        cor.enabled = true;
        var gradiente = new Gradient();
        gradiente.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        cor.color = gradiente;

        var tamanho = brilho.sizeOverLifetime;
        tamanho.enabled = true;
        tamanho.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var rend = objeto.GetComponent<ParticleSystemRenderer>();
        rend.material = new Material(Shader.Find("Sprites/Default"));
        rend.sortingLayerID = render.sortingLayerID;
        rend.sortingOrder = render.sortingOrder + 1;
    }

    /// <summary>A escada surge de baixo para cima, com fade-in e brilhinho. Use com "yield return".</summary>
    public IEnumerator Construir()
    {
        Bounds b = render.sprite.bounds;
        var emissao = brilho.emission;
        float larguraMascara = mascara.transform.localScale.x;
        float alturaTotal = b.size.y + 0.04f;

        brilho.Play();
        emissao.rateOverTime = 70f;

        for (float t = 0f; t < duracaoConstrucao; t += Time.deltaTime)
        {
            float p = Mathf.SmoothStep(0f, 1f, t / duracaoConstrucao);

            mascara.transform.localScale = new Vector3(larguraMascara, alturaTotal * p, 1f);
            SetAlfa(Mathf.Clamp01(p * 3f)); // fade-in rápido no começo

            // O brilho acompanha a "frente" da construção.
            Vector3 frente = render.transform.TransformPoint(new Vector3(b.center.x, b.min.y + b.size.y * p, 0f));
            brilho.transform.SetPositionAndRotation(frente, render.transform.rotation);
            yield return null;
        }

        mascara.transform.localScale = new Vector3(larguraMascara, alturaTotal, 1f);
        SetAlfa(1f);

        // Estouro final de brilho no topo e para de emitir.
        emissao.rateOverTime = 0f;
        brilho.Emit(25);
    }

    /// <summary>Faz a escada sumir suavemente e se destruir.</summary>
    public void Desfazer() => StartCoroutine(RotinaDesfazer());

    private IEnumerator RotinaDesfazer()
    {
        for (float t = 0f; t < duracaoFadeOut; t += Time.deltaTime)
        {
            SetAlfa(1f - t / duracaoFadeOut);
            yield return null;
        }

        Destroy(gameObject);
    }

    private void SetAlfa(float alfa)
    {
        Color c = render.color;
        c.a = alfa;
        render.color = c;
    }
}